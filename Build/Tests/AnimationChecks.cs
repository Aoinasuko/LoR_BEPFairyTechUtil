using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BEPFTU.DevAnimationEditer;
using Move = RencounterManager.MovingAction;
using Vector2 = UnityEngine.Vector2;

internal static class AnimationChecks
{
    // A 2 x 1 RGBA PNG with one gold pixel and one transparent pixel.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUA" +
        "AAAJcEhZcwAADsMAAA7DAcdvqGQAAAAQSURBVBhXY7i1VOE/AxAAABEXAp/AqMpXAAAAAElFTkSuQmCC");
    private const string Windup = "準備 \"A\"\\B";

    internal static void Run()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEPFTU-anims-" + Guid.NewGuid().ToString("N")));
        try
        {
            foreach (AttackKind kind in Enum.GetValues(typeof(AttackKind)))
            {
                CheckExport(folder, kind);
                CheckExample(folder, kind);
            }
            CheckFlurry(folder);
            CheckFades(folder);
            CheckSweep();
            string file = Path.Combine(folder.FullName, "Gold_Single.cs");
            var resource = CheckLargeImage(folder, file);
            CheckCompilation(folder, resource);
            CheckAreaLimits(folder);
            CheckInvalidData(file);

            var first = File.ReadAllBytes(file);
            var loaded = AnimationStore.Read(file);
            loaded.Steps[1].Duration = 1f;
            Reject<IOException>(() => AnimationStore.Write(file, loaded, false), "Non-overwriting export replaced a file.");
            AnimationStore.Write(file, loaded, true);
            Program.Require(AnimationStore.Read(file).Steps[1].Duration == 1f && File.ReadAllBytes(file + ".bak").SequenceEqual(first) &&
                folder.GetFiles("*.tmp").Length == 0, "Save lost the prior animation or leaked temporary files.");
            Console.WriteLine("PASS standalone C# compilation, single, ranged and mass attacks, images, fades, sound, timing, knockback and safe saves.");
        }
        finally { folder.Delete(true); }
        VanillaChecks.Run();
    }

    private static void CheckFlurry(DirectoryInfo folder)
    {
        string path = Path.Combine(folder.FullName, "Gold_AzureFlurry.cs");
        var example = Examples.AzureFlurry();
        Program.Require(AnimationStore.Write(path, example, false) == 0, "Flurry must embed its texture.");
        var loaded = AnimationStore.Read(path);
        var steps = loaded.Steps;
        Program.Require(steps.Count == 5 && steps.Take(4).All(s => s.Duration == .3f) && steps[4].Duration == .75f &&
            steps[4].Timing == EffectTiming.PRE && steps[4].Knockback == 4.5f && Math.Abs(steps.Sum(s => s.Duration) - 1.95f) < .00001f,
            "Incorrect flurry clock or impact.");
        Program.Require(steps.All(s => s.OnTarget && !s.Follow && s.Red == .15f && s.Green == .65f && s.Blue == 1 &&
            s.Hold == .5f && s.Fade == .25f && s.AngleMin == -85 && s.AngleMax == 85 &&
            s.Sound == "MotionSound/Sword_Hori" && SoundCatalog.Names.Contains(s.Sound) &&
            s.PitchMin == .85f && s.PitchMax == 1.15f), "Flurry settings lost during C# round trip.");
        var layer = steps[0];
        Program.Require(layer.ImageAt(.5f, 41f).Opacity == 1 && layer.ImageAt(.625f, 41f).Opacity == .5f &&
            layer.ImageAt(.75f, 41f).Opacity == 0 && layer.ImageAt(.625f, 41f).Angle == 41f &&
            layer.ImageAt(.625f, 41f).X == layer.ImageAt(0f, 41f).X, "Incorrect overlap, hold, angle or fade.");
        layer.Knockback = 31;
        Reject<InvalidDataException>(loaded.Validate, "Excessive knockback accepted.");
        layer.Knockback = 0;
        loaded.Validate();
        layer.AngleMax = -95;
        Reject<InvalidDataException>(loaded.Validate, "Inverted angle range accepted.");
        layer.AngleMax = 85;
        layer.PitchMax = .8f;
        Reject<InvalidDataException>(loaded.Validate, "Inverted pitch range accepted.");
        layer.PitchMax = float.NaN;
        Reject<InvalidDataException>(loaded.Validate, "Non-finite pitch accepted.");
        layer.PitchMax = layer.PitchMin;
        loaded.Validate();
        layer.Fade = -1;
        Reject<InvalidDataException>(loaded.Validate, "Negative fade accepted.");
        layer.Fade = .25f;
        layer.Red = float.NaN;
        Reject<InvalidDataException>(loaded.Validate, "Non-finite tint accepted.");
    }

    private static void CheckFades(DirectoryInfo folder)
    {
        var sample = Examples.FadeComparison();
        var modes = new[] { FadeMode.Uniform, FadeMode.Wipe, FadeMode.Particles };
        Program.Require(sample.Steps.Select(s => s.FadeMode).SequenceEqual(modes) &&
            sample.Steps.All(s => s.Image.Length > 0 && s.Fade > 0 && s.Lifetime <= s.Duration),
            "The fade example must show all three modes before their steps end.");
        var wipe = sample.Steps[1];
        wipe.FadeAngle = 90f;
        wipe.EdgeRed = .2f;
        wipe.EdgeGreen = .6f;
        wipe.EdgeBlue = 1f;
        wipe.Fade = .75f;
        var sparks = sample.Steps[2];
        sparks.FadeAngle = 315f;
        sparks.EdgeRed = .8f;
        sparks.EdgeGreen = .3f;
        sparks.EdgeBlue = .45f;
        sparks.ParticleSize = .065f;
        sparks.ParticleSpeed = 1.35f;
        string file = Path.Combine(folder.FullName, "Gold_FadeComparison.cs");
        Program.Require(AnimationStore.Write(file, sample, false) == 0, "Fade example must embed its image.");
        var loaded = AnimationStore.Read(file);
        for (int i = 0; i < modes.Length; ++i)
        {
            var expected = sample.Steps[i];
            var step = loaded.Steps[i];
            Program.Require(step.FadeMode == modes[i] && step.FadeAngle == expected.FadeAngle &&
                step.Hold == expected.Hold && step.Fade == expected.Fade &&
                step.EdgeRed == expected.EdgeRed && step.EdgeGreen == expected.EdgeGreen && step.EdgeBlue == expected.EdgeBlue &&
                step.ParticleSize == expected.ParticleSize && step.ParticleSpeed == expected.ParticleSpeed,
                "Lost fade settings for " + modes[i]);
            // Wipes clip the geometry and must preserve the interpolated opacity.
            step.From.Opacity = 1f;
            step.To.Opacity = .25f;
            float age = step.Hold + step.Fade * .5f;
            float opacity = step.Sample(age / step.Lifetime).Opacity * (i == 0 ? .5f : 1f);
            Program.Require(Math.Abs(step.ImageAt(age, 0f).Opacity - opacity) < .00001f,
                "Incorrect keyed opacity for " + modes[i]);
        }

        void Invalid(Action<AnimationStep> edit)
        {
            var copy = sparks.Copy();
            edit(copy);
            Reject<InvalidDataException>(copy.Validate, "Invalid dissolve setting accepted.");
        }
        Invalid(s => s.FadeMode = (FadeMode)42);
        Invalid(s => s.FadeAngle = 361f);
        Invalid(s => s.FadeAngle = float.NaN);
        Invalid(s => s.EdgeRed = -.1f);
        Invalid(s => s.EdgeGreen = 1.1f);
        Invalid(s => s.EdgeBlue = float.NaN);
        Invalid(s => s.ParticleSize = 0f);
        Invalid(s => s.ParticleSize = .21f);
        Invalid(s => s.ParticleSpeed = -.1f);
        Invalid(s => s.ParticleSpeed = 5.1f);
    }

    private static void CheckSweep()
    {
        // Image coordinates are centered on the sprite. A non-square texture
        // exposes accidental use of its long edge for both sweep directions.
        var points = new Vector2[6];
        void Clip(float angle, float progress, float area, Func<Vector2, bool> retained)
        {
            var sweep = new ImageDissolve.Sweep(new Vector2(4, 2), angle, progress);
            int count = sweep.Clip(points);
            float twiceArea = 0;
            for (int i = 0; i < count; ++i)
            {
                var p = points[i];
                var q = points[(i + 1) % count];
                Program.Require(Math.Abs(p.x) <= 2.0001f && Math.Abs(p.y) <= 1.0001f && retained(p),
                    "Incorrect side retained at " + angle + " degrees.");
                twiceArea += p.x * q.y - p.y * q.x;
            }
            Program.Require(Math.Abs(Math.Abs(twiceArea) * .5f - area) < .0001f,
                "Incorrect remaining area at " + angle + " degrees.");
        }
        Clip(0, 0f, 8f, p => true);
        Clip(0, .5f, 4f, p => p.y <= .0001f);
        Clip(90, .75f, 2f, p => p.x >= .9999f);
        Clip(180, .5f, 4f, p => p.y >= -.0001f);
        Clip(270, .5f, 4f, p => p.x <= .0001f);
        Clip(45, .5f, 4f, p => p.x >= p.y - .0001f);
        Clip(360, 1f, 0f, p => p.y <= -.9999f);

        var band = new Vector2[8];
        for (int angle = 0; angle <= 360; angle += 5)
        {
            var sweep = new ImageDissolve.Sweep(new Vector2(4, 2), angle, .5f);
            int count = sweep.Band(-.05f, .1f, points, band);
            Program.Require(count >= 4, "Missing light band.");
            for (int i = 0; i < count; ++i)
            {
                var p = band[i];
                Program.Require(Math.Abs(p.x) <= 2.0001f && Math.Abs(p.y) <= 1.0001f &&
                    sweep.Depth(p) >= -.0501f && sweep.Depth(p) <= .1001f,
                    "Glow sampled outside the sprite or the requested band at " + angle + " degrees.");
            }
        }
    }

    private static void CheckExample(DirectoryInfo folder, AttackKind kind)
    {
        var sample = Examples.Create(kind);
        var path = Path.Combine(folder.FullName, "Gold_Example_" + kind + ".cs");
        Program.Require(AnimationStore.Write(path, sample, false) == 0, "Examples should be self-contained.");
        var loaded = AnimationStore.Read(path);
        if (kind == AttackKind.Ranged)
            Program.Require(loaded.Steps.Count(s => s.Projectile) == 1 && loaded.Steps.Any(s => s.Knockback == 4.5f) &&
                File.ReadAllText(path).Contains("Spec Range=\"Far\""), "Ranged shot, range or knockback lost.");
        Program.Require(loaded.Kind == kind && loaded.Steps.Count == sample.Steps.Count &&
            loaded.Images.Count > 0 && loaded.Images.All(image => AnimationImage.Pixels(image.Bytes) > 0) &&
            loaded.Steps.Any(step => step.OnTarget && step.Timing != EffectTiming.NONE && step.Image.Length > 0),
            "The sample did not preserve its range, target or impact image.");
    }

    private static void CheckExport(DirectoryInfo folder, AttackKind kind)
    {
        string id = "Gold_" + kind;
        string file = Path.Combine(folder.FullName, id + ".cs");
        var source = AttackAnimation.Create(new List<AnimationStep>
        {
            new AnimationStep
            {
                Pose = ActionDetail.Move, Move = CharMoveState.TeleportFront, Distance = 2f,
                Duration = 0f, Turn = false, VisualTiming = EffectTiming.POST, Effect = Windup
            },
            new AnimationStep
            {
                Pose = ActionDetail.Hit, Move = CharMoveState.MoveForward, Distance = 3f, Speed = 2f,
                Duration = .5f, VisualTiming = EffectTiming.PRE, Timing = EffectTiming.POST, Effect = "impact",
                Image = "金.png", OnTarget = kind != AttackKind.Single,
                From = new ImageKey { X = -1, Y = 2, Scale = 1, Angle = -90, Opacity = 0 },
                To = new ImageKey { X = 2, Y = 0, Scale = 2, Angle = 30, Opacity = 1 }
            }
        });
        source.Kind = kind;
        if (kind == AttackKind.Mass) source.Steps[1].Knockback = 30f;
        if (kind == AttackKind.MassEach) source.Steps[1].Knockback = 0f;
        source.Images.Add(new AnimationImage { Name = "金.png", Bytes = Png });
        Program.Require(AnimationStore.Write(file, source, false) == 0, "A small image was not inlined.");
        var loaded = AnimationStore.Read(file);
        Program.Require(AnimationStore.Identifier(file) == id && loaded.Kind == kind &&
            loaded.Steps.Count == 2 && loaded.Steps[0].Effect == Windup &&
            loaded.Images.Single().Bytes.SequenceEqual(Png) && AnimationImage.Pixels(loaded.Images[0].Bytes) == 2 &&
            loaded.Steps[1].Image == "金.png" && loaded.Steps[1].OnTarget == source.Steps[1].OnTarget,
            "C# export lost the animation ID, attack type, effect, image data or anchor.");
        var step = loaded.Steps[1];
        Program.Require(step.Knockback == source.Steps[1].Knockback, "Lost knockback for " + kind);
        var mid = step.Sample(.5f);
        Program.Require(mid.X == .5f && mid.Y == 1f && mid.Scale == 1.5f && mid.Angle == -30f && mid.Opacity == .5f &&
            step.Sample(-1f).X == -1f && step.Sample(2f).Opacity == 1f, "Incorrect image interpolation or clipping.");
    }

    private static string CheckLargeImage(DirectoryInfo folder, string original)
    {
        var animation = AnimationStore.Read(original);
        var bytes = new byte[1024 * 1024 + 1];
        Png.CopyTo(bytes, 0);
        animation.Images[0].Bytes = bytes;
        string file = Path.Combine(folder.FullName, "Gold_Large.cs");
        Program.Require(AnimationStore.Write(file, animation, false) == 1, "Missing large embedded resource.");
        string resource;
        using (var sha = SHA256.Create())
            resource = "Anim_" + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") + ".png";
        Program.Require(File.ReadAllBytes(Path.Combine(folder.FullName, resource)).SequenceEqual(bytes) &&
            File.ReadAllText(file).Contains("\"@" + resource + "\"") &&
            AnimationStore.Read(file).Images.Single().Bytes.SequenceEqual(bytes),
            "The hashed image could not be reimported next to its generated script.");
        return resource;
    }

    private static void CheckAreaLimits(DirectoryInfo folder)
    {
        var file = Path.Combine(folder.FullName, "Limits.cs");
        var area = AttackAnimation.Create(new List<AnimationStep>
        {
            new AnimationStep { Duration = 4.9f, Timing = EffectTiming.POST },
            new AnimationStep { Duration = 5f },
            new AnimationStep { Duration = 5f },
            new AnimationStep { Duration = 4.9f }
        });
        area.Kind = AttackKind.Mass;
        AnimationStore.Write(file, area, false);
        area.Steps[0].Duration = 4.91f;
        Reject<InvalidDataException>(() => AnimationStore.Write(file, area, true), "Area windup exceeded 4.9 s.");
        area.Kind = AttackKind.MassEach;
        area.Steps[0].Duration = 4.9f;
        area.Steps[0].Timing = EffectTiming.NONE;
        area.Steps[1].Timing = EffectTiming.PRE;
        area.Steps[3].Duration = 4.91f;
        Reject<InvalidDataException>(() => AnimationStore.Write(file, area, true), "Area recovery exceeded 14.9 s.");
        Program.Require(AnimationStore.Read(file).Kind == AttackKind.Mass && !File.Exists(file + ".bak"),
            "Invalid area export changed the previous animation.");
    }

    // Compile the scripts together as a mod with no references to this package.
    private static void CheckCompilation(DirectoryInfo folder, string resource)
    {
        var compiler = typeof(AnimationChecks).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "CscPath").Value;
        bool sdk = Path.GetExtension(compiler) == ".dll";
        var references = new[] { typeof(object), typeof(Uri), typeof(Enumerable), typeof(BehaviourActionBase),
            typeof(UnityEngine.Object), typeof(UnityEngine.ImageConversion), typeof(UnityEngine.AudioClip) };
        var arguments = string.Join(" ", references.Select(t => "/r:\"" + t.Assembly.Location + "\"").Distinct());
        using (var process = Process.Start(new ProcessStartInfo
        {
            FileName = sdk ? "dotnet" : compiler,
            Arguments = (sdk ? "\"" + compiler + "\" " : "") +
                "/noconfig /nologo /nostdlib /target:library /langversion:7.3 /codepage:65001 /out:Mod.dll " +
                arguments + " /resource:" + resource + ",Mod.Images." + resource + " Gold_*.cs",
            WorkingDirectory = folder.FullName, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true
        }))
        {
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Program.Require(process.ExitCode == 0, "Generated C# did not compile.\n" + output);
        }
        var mod = Assembly.Load(File.ReadAllBytes(Path.Combine(folder.FullName, "Mod.dll")));
        var decode = mod.GetType("BehaviourAction_Gold_Large", true)
            .GetMethod("ImageBytes", BindingFlags.NonPublic | BindingFlags.Static);
        var decoded = (byte[])decode.Invoke(null, new object[] { "@" + resource });
        Program.Require(decoded.SequenceEqual(File.ReadAllBytes(Path.Combine(folder.FullName, resource))),
            "The standalone mod could not read its embedded image.");
        foreach (AttackKind kind in Enum.GetValues(typeof(AttackKind)))
        {
            var type = mod.GetType("BehaviourAction_Gold_" + kind, true);
            bool single = kind == AttackKind.Single || kind == AttackKind.Ranged;
            var method = type.GetMethod(single ? "GetMovingAction" : "SetFarAreaAtkEffect");
            Program.Require(type.IsPublic && method?.DeclaringType == type &&
                method.GetBaseDefinition().DeclaringType == typeof(BehaviourActionBase),
                "Missing game action override for " + kind);
            if (single) CheckPlayback(type);
            if (kind == AttackKind.Ranged)
            {
                var page = (LOR_DiceSystem.DiceCardXmlInfo)type.GetMethod("CreatePage").Invoke(null, new object[] {
                    new LorId("sample.mod", 40), "Light", "Ray", 2, 3, 8, LOR_DiceSystem.BehaviourDetail.Penetrate
                });
                var shot = page.DiceBehaviourList.Single();
                Program.Require(page.Spec.Ranged == LOR_DiceSystem.CardRange.Far && shot.ActionScript == "Gold_Ranged" &&
                    page.Spec.Cost == 2 && shot.Min == 3 && shot.Dice == 8 && shot.MotionDetail == LOR_DiceSystem.MotionDetail.F,
                    "Generated ranged page does not use the exported behaviour.");
            }
        }
    }

    private static void CheckPlayback(Type type)
    {
        var build = type.GetMethod("BuildMoves", BindingFlags.NonPublic | BindingFlags.Static);
        var buildMoves = (Func<List<Move>>)build.CreateDelegate(typeof(Func<List<Move>>));
        var moves = buildMoves();
        var first = moves[0];
        var hit = moves[1];
        Program.Require(first.moveState == CharMoveState.TeleportFront && first.dstDistance == 2f && first.delay == 0f &&
            !first.updateDirectionAfterAction && hit.actionDetail == ActionDetail.Hit && hit.moveState == CharMoveState.MoveForward &&
            hit.dstRatio == 3f && hit.speed == 2f && hit.delay == .5f, "Motion parameters changed during playback.");
        Program.Require(first.customEffectRes == Windup && first.atkEffectTiming == EffectTiming.POST &&
            first.damagedEffectTiming == EffectTiming.NONE &&
            hit.atkEffectTiming == EffectTiming.PRE && hit.customEffectRes == "impact" && hit.damagedEffectTiming == EffectTiming.POST &&
            hit.recoverEffectTiming == EffectTiming.POST && first.callAtkEffectEvent && !hit.callAtkEffectEvent,
            "Separate visuals must preserve a single damage, recovery and attack callback.");
        moves.RemoveAt(0);
        Program.Require(buildMoves().Count == 2, "Playback consumed the stored animation.");
    }

    private static void CheckInvalidData(string file)
    {
        Reject<InvalidDataException>(() => AnimationStore.Identifier("bad id.cs"), "Invalid ID accepted.");
        Reject<InvalidDataException>(() => AnimationStore.Identifier("Gold_01.xml"), "XML export is still accepted.");
        // A baseline JPEG header specifying a 3 x 2 image. Check dimensions before Unity decoding.
        byte[] jpeg = { 255, 216, 255, 224, 0, 4, 0, 0, 255, 192, 0, 11, 8, 0, 2, 0, 3, 1, 1, 17, 0, 255, 217, 0 };
        Program.Require(AnimationImage.Pixels(jpeg) == 6, "JPEG dimensions were not read after the marker segment.");
        var oversized = (byte[])Png.Clone();
        oversized[18] = 0x20;
        Reject<InvalidDataException>(() => AnimationImage.Pixels(oversized), "Oversized image accepted.");
        Reject<InvalidDataException>(() => AnimationImage.Pixels(new byte[30]), "Invalid image header accepted.");
        var invalid = AnimationStore.Read(file);
        invalid.Steps[0].Timing = EffectTiming.PRE;
        Reject<InvalidDataException>(invalid.Validate, "Duplicate impact accepted.");
        invalid.Steps[0].Timing = EffectTiming.NONE;
        invalid.Steps[1].Duration = float.NaN;
        Reject<InvalidDataException>(invalid.Validate, "Non-finite duration accepted.");
        invalid.Steps[1].Duration = .5f;
        invalid.Steps[0].Move = CharMoveState.Custom;
        Reject<InvalidDataException>(invalid.Validate, "Custom move without a delegate accepted.");
        invalid.Steps[0].Move = CharMoveState.Stop;
        invalid.Images.Clear();
        Reject<InvalidDataException>(invalid.Validate, "Broken image reference accepted.");
        var unrelated = Path.Combine(Path.GetDirectoryName(file), "MyMod.cs");
        const string code = "class MyMod : ModInitializer {}";
        File.WriteAllText(unrelated, code);
        Reject<InvalidDataException>(() => AnimationStore.Write(unrelated, AnimationStore.Read(file), true),
            "An unrelated C# file was overwritten.");
        Program.Require(File.ReadAllText(unrelated) == code, "Unexpected write to unrelated C#.");
        var edited = Path.Combine(Path.GetDirectoryName(file), "Gold_Mass.cs");
        var original = AnimationStore.Read(edited);
        File.AppendAllText(edited, code);
        Reject<InvalidDataException>(() => AnimationStore.Write(edited, original, true),
            "Manual edits in a generated C# file were overwritten.");
        Program.Require(File.ReadAllText(edited).EndsWith(code, StringComparison.Ordinal), "Lost manual C# changes.");
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidDataException(message);
    }
}
