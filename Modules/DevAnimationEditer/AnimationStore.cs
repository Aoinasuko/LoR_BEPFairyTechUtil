using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace BEPFTU.DevAnimationEditer
{
    internal static class AnimationStore
    {
        private const string Header = "// LoR dice animation - ";
        private const string StepStart = "        new Step(";
        private const string ImageStart = "        { \"";
        // Number of literals in a Step constructor, counting the two expanded Keys.
        private enum SourceFormat { Images = 21, Audio = 34, Dissolve = 41 }
        // Leave room for other scripts in the assembly's 16 MiB CLR user string heap.
        private const int InlineBudget = 1024 * 1024;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        internal static AnimationImage GetImage(AttackAnimation animation, string name) =>
            string.IsNullOrEmpty(name) ? null : animation.Images.Find(
                x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

        internal static Sprite GetSprite(AttackAnimation animation, string name) => GetImage(animation, name)?.Decode();

        internal static string Identifier(string file)
        {
            string id = Path.GetFileNameWithoutExtension(file);
            if (!string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(id, @"\A[A-Za-z0-9_]{1,96}\z"))
                throw new InvalidDataException("Use a .cs filename with 1–96 characters (A-Z, a-z, 0-9, _).");
            return id;
        }

        private static string Template(string name)
        {
            using (var stream = typeof(AnimationStore).Assembly.GetManifestResourceStream(name + ".cs.txt"))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd().TrimEnd().Replace("\r\n", "\n");
        }

        private static string ResourceName(byte[] data)
        {
            using (var hash = SHA256.Create())
                return "Anim_" + BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "") +
                    (data[0] == 137 ? ".png" : ".jpg");
        }

        private static string Number(float value) => value.ToString("R", Invariant) + "f";
        private static string Boolean(bool value) => value ? "true" : "false";
        private static string Key(ImageKey key) => "new Key(" + string.Join(", ",
            Number(key.X), Number(key.Y), Number(key.Scale), Number(key.Angle), Number(key.Opacity)) + ")";

        // No raw string delimiters, line breaks or field separators from imported text.
        private static string Quote(string value) => "\"" + Regex.Replace(value, @"[^a-zA-Z0-9_ ./+-]",
            m => "\\u" + ((int)m.Value[0]).ToString("X4", Invariant)) + "\"";

        private static string StepLine(AnimationStep step, SourceFormat format)
        {
            var line = StepStart + string.Join(", ", "ActionDetail." + step.Pose, "CharMoveState." + step.Move,
                Number(step.Distance), Number(step.Speed), Number(step.Duration), Boolean(step.Turn),
                "EffectTiming." + step.Timing, "EffectTiming." + step.VisualTiming, Quote(step.Effect), Quote(step.Image),
                Boolean(step.OnTarget), Key(step.From), Key(step.To));
            if (format != SourceFormat.Images)
                line += ", " + string.Join(", ", Boolean(step.Follow),
                    Number(step.Red), Number(step.Green), Number(step.Blue),
                    Number(step.AngleMin), Number(step.AngleMax), Number(step.Hold), Number(step.Fade),
                    Quote(step.Sound), Number(step.PitchMin), Number(step.PitchMax), Number(step.Knockback), Boolean(step.Projectile));
            if (format == SourceFormat.Dissolve)
                line += ", " + string.Join(", ", "FadeMode." + step.FadeMode, Number(step.FadeAngle),
                    Number(step.EdgeRed), Number(step.EdgeGreen), Number(step.EdgeBlue),
                    Number(step.ParticleSize), Number(step.ParticleSpeed));
            return line + "),";
        }

        private static string SharedCode(string name)
        {
            var source = Template(name);
            return source.Substring(source.IndexOf('{') + 1, source.LastIndexOf('}') - source.IndexOf('{') - 1).Trim('\n');
        }

        // Older exports must exactly match their original player. Hash only the
        // fixed portion, rebuilding the ranged factory with its original ID.
        private static string LegacyPlayer(string source, SourceFormat format, bool area)
        {
            int start = source.IndexOf("\n    public override ", StringComparison.Ordinal) + 1;
            int end = source.IndexOf("\n\n    private static readonly Dictionary<string, string> Images", StringComparison.Ordinal);
            if (start == 0 || end <= start) throw InvalidSource();
            string player = source.Substring(start, end - start);
            string digest;
            if (format == SourceFormat.Images)
                digest = area ? "64014fe795215730d10424e208f1711be2d7be869cfe95786456ec80be1b1169"
                    : "94ff0eaca3725bc4c300892c608cb3f6324e366855d41ef810b6c4772d53ea25";
            else
                digest = area ? "eb023e795aa635b217bdfdd3ea02a72ec82f061564682d4055c700242189a4a8"
                    : "dda89a01421c51e065989a9c986a4c3d9f3b3eafcefddabf008b26de72577274";
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(player))).Replace("-", "").ToLowerInvariant() != digest)
                    throw InvalidSource();
            return player;
        }

        private static string Generate(string id, AttackAnimation animation, Dictionary<string, byte[]> resources,
            SourceFormat format = SourceFormat.Dissolve, string oldPlayer = null)
        {
            animation.Validate();
            var kind = animation.Kind;
            bool area = animation.IsArea;
            if (area)
            {
                // The manager forces impact after 5 s and advances after another 15 s.
                float before = 0f, after = 0f;
                bool hit = false;
                foreach (var step in animation.Steps)
                {
                    hit |= step.Timing == EffectTiming.PRE;
                    if (hit) after += Math.Max(.025f, step.Duration);
                    else before += Math.Max(.025f, step.Duration);
                    hit |= step.Timing == EffectTiming.POST;
                }
                if (before > 4.9001f || after > 14.9001f)
                    throw new InvalidDataException("Mass attack duration limit: 4.9 s before impact, 14.9 s after.");
            }

            var images = new List<string>();
            int remaining = InlineBudget;
            foreach (var image in animation.Images)
            {
                string value;
                if (image.Bytes.Length <= remaining)
                {
                    value = Convert.ToBase64String(image.Bytes);
                    remaining -= image.Bytes.Length;
                }
                else
                {
                    string name = ResourceName(image.Bytes);
                    resources[name] = image.Bytes;
                    value = "@" + name;
                }
                images.Add("        { " + Quote(image.Name) + ", \"" + value + "\" },");
            }
            var range = kind == AttackKind.Mass ? "FarArea" : kind == AttackKind.MassEach ? "FarAreaEach" : "Far";
            bool legacy = format == SourceFormat.Images;
            bool dissolve = format == SourceFormat.Dissolve;
            string script = Template(legacy ? "Legacy" : "Script");
            if (oldPlayer != null) script = script.Replace("$player\n\n$common", oldPlayer);
            return script.Replace("$ranged", kind == AttackKind.Ranged ? Template("Ranged") : "")
                .Replace("$kind", kind.ToString()).Replace("$id", id)
                .Replace("$range", kind != AttackKind.Single ? "\n// Spec Range=\"" + range + "\"" : "")
                .Replace("$fadeFields", dissolve ? "\n    // Fade mode, image direction (0 down, 90 right), edge R/G/B, particle size, particle speed" : "")
                .Replace("$steps", string.Join("\n", animation.Steps.Select(s => StepLine(s, format))))
                .Replace("$player", Template(area ? "Area" : "Single")).Replace("$common", Template("Common"))
                .Replace("$recoil", legacy ? "" : Template("Recoil"))
                .Replace("$sound", legacy ? "" : SharedCode("VanillaSounds"))
                .Replace("$dissolve", dissolve ? "\n\n" + SharedCode("ImageDissolve") : "")
                .Replace("$decoder", resources.Count > 0 ? Template("Resources") :
                    "    private static byte[] ImageBytes(string data) => Convert.FromBase64String(data);")
                .Replace("$images", string.Join("\n", images)) + "\n";
        }

        private static string Unquote(string value)
        {
            if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"') throw InvalidSource();
            return Regex.Replace(value.Substring(1, value.Length - 2), @"\\u([A-F0-9]{4})",
                m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, Invariant)).ToString());
        }

        private static float ParseNumber(string field) =>
            float.Parse(field.TrimEnd('f'), NumberStyles.Float, Invariant);

        private static ImageKey ParseKey(string[] fields, int i) => new ImageKey {
            X = ParseNumber(fields[i]), Y = ParseNumber(fields[i + 1]), Scale = ParseNumber(fields[i + 2]),
            Angle = ParseNumber(fields[i + 3]), Opacity = ParseNumber(fields[i + 4])
        };

        private static AnimationStep ParseStep(string line, SourceFormat format)
        {
            var fields = line.Substring(StepStart.Length).Replace("new Key(", "").Replace(")", "")
                .TrimEnd(',').Split(new[] { ", " }, StringSplitOptions.None);
            if (fields.Length != (int)format) throw InvalidSource();
            var step = new AnimationStep {
                Pose = (ActionDetail)Enum.Parse(typeof(ActionDetail), fields[0].Replace("ActionDetail.", "")),
                Move = (CharMoveState)Enum.Parse(typeof(CharMoveState), fields[1].Replace("CharMoveState.", "")),
                Distance = ParseNumber(fields[2]), Speed = ParseNumber(fields[3]), Duration = ParseNumber(fields[4]),
                Turn = bool.Parse(fields[5]),
                Timing = (EffectTiming)Enum.Parse(typeof(EffectTiming), fields[6].Replace("EffectTiming.", "")),
                VisualTiming = (EffectTiming)Enum.Parse(typeof(EffectTiming), fields[7].Replace("EffectTiming.", "")),
                Effect = Unquote(fields[8]), Image = Unquote(fields[9]), OnTarget = bool.Parse(fields[10]),
                From = ParseKey(fields, 11), To = ParseKey(fields, 16)
            };
            if (format != SourceFormat.Images)
            {
                step.Follow = bool.Parse(fields[21]);
                step.Red = ParseNumber(fields[22]);
                step.Green = ParseNumber(fields[23]);
                step.Blue = ParseNumber(fields[24]);
                step.AngleMin = ParseNumber(fields[25]);
                step.AngleMax = ParseNumber(fields[26]);
                step.Hold = ParseNumber(fields[27]);
                step.Fade = ParseNumber(fields[28]);
                step.Sound = Unquote(fields[29]);
                step.PitchMin = ParseNumber(fields[30]);
                step.PitchMax = ParseNumber(fields[31]);
                step.Knockback = ParseNumber(fields[32]);
                step.Projectile = bool.Parse(fields[33]);
            }
            if (format == SourceFormat.Dissolve)
            {
                step.FadeMode = (FadeMode)Enum.Parse(typeof(FadeMode), fields[34].Replace("FadeMode.", ""));
                step.FadeAngle = ParseNumber(fields[35]);
                step.EdgeRed = ParseNumber(fields[36]);
                step.EdgeGreen = ParseNumber(fields[37]);
                step.EdgeBlue = ParseNumber(fields[38]);
                step.ParticleSize = ParseNumber(fields[39]);
                step.ParticleSpeed = ParseNumber(fields[40]);
            }
            return step;
        }

        private static AnimationImage ParseImage(string file, string line)
        {
            var fields = line.Substring(ImageStart.Length - 1).Split(new[] { ", " }, StringSplitOptions.None);
            if (fields.Length != 2 || !fields[1].EndsWith("\" },", StringComparison.Ordinal)) throw InvalidSource();
            string value = fields[1].Substring(1, fields[1].Length - 5);
            byte[] bytes;
            if (value.StartsWith("@", StringComparison.Ordinal))
            {
                string name = value.Substring(1);
                if (!Regex.IsMatch(name, @"\AAnim_[0-9A-F]{64}\.(png|jpg)\z")) throw InvalidSource();
                string path = Path.Combine(Path.GetDirectoryName(file), name);
                if (new FileInfo(path).Length > AnimationImage.MaxBytes) throw InvalidSource();
                bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0 || ResourceName(bytes) != name) throw InvalidSource();
            }
            else bytes = Convert.FromBase64String(value);
            return new AnimationImage { Name = Unquote(fields[0]), Bytes = bytes };
        }

        private static InvalidDataException InvalidSource() =>
            new InvalidDataException("Expected an unmodified C# animation from this editor.");

        // Only parse the literal initializers. Never load, compile or execute a chosen C# file.
        internal static AttackAnimation Read(string file)
        {
            string id = Identifier(file);
            if (new FileInfo(file).Length > 3 * 1024 * 1024) throw InvalidSource();
            string source = File.ReadAllText(file).Replace("\r\n", "\n");
            if (!source.StartsWith(Header, StringComparison.Ordinal)) throw InvalidSource();
            var result = new AttackAnimation();
            try
            {
                var lines = source.Split('\n');
                if (!Enum.TryParse(lines[0].Substring(Header.Length), out result.Kind)) throw InvalidSource();
                var format = source.Contains("\n    internal enum FadeMode ") ? SourceFormat.Dissolve :
                    source.Contains("\n    internal static class VanillaSounds") ? SourceFormat.Audio : SourceFormat.Images;
                int bytes = 0;
                foreach (string line in lines)
                {
                    if (line.StartsWith(StepStart, StringComparison.Ordinal)) result.Steps.Add(ParseStep(line, format));
                    if (line.StartsWith(ImageStart, StringComparison.Ordinal))
                    {
                        var image = ParseImage(file, line);
                        result.Images.Add(image);
                        bytes += image.Bytes.Length;
                    }
                    if (bytes > 24 * 1024 * 1024 || result.Steps.Count > AttackAnimation.MaxSteps ||
                        result.Images.Count > AttackAnimation.MaxSteps) throw InvalidSource();
                }
                if (format == SourceFormat.Images && result.Kind == AttackKind.Ranged) throw InvalidSource();
                var player = format == SourceFormat.Dissolve ? null : LegacyPlayer(source, format, result.IsArea);
                if (Generate(id, result, new Dictionary<string, byte[]>(), format, player) != source) throw InvalidSource();
                return result;
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is OverflowException)
            {
                throw InvalidSource();
            }
        }

        internal static int Write(string file, AttackAnimation animation, bool overwrite)
        {
            var resources = new Dictionary<string, byte[]>();
            string code = Generate(Identifier(file), animation, resources);
            bool exists = File.Exists(file);
            if (exists)
            {
                if (!overwrite) throw new IOException("File already exists.");
                Read(file); // Protect unrelated C# or changes to the generated class.
            }
            foreach (var item in resources)
            {
                string path = Path.Combine(Path.GetDirectoryName(file), item.Key);
                if (File.Exists(path))
                {
                    if (new FileInfo(path).Length != item.Value.Length || !File.ReadAllBytes(path).SequenceEqual(item.Value))
                        throw new IOException("A different image already exists at " + path);
                }
                else
                    using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        stream.Write(item.Value, 0, item.Value.Length);
            }
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, code, new UTF8Encoding(false));
                if (exists) File.Replace(temp, file, file + ".bak");
                else File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return resources.Count;
        }
    }
}
