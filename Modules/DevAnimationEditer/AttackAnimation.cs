using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BEPFTU.DevAnimationEditer
{
    internal enum AttackKind { Single, Ranged, Mass, MassEach }
    internal enum FadeMode { Uniform, Wipe, Particles }

    internal sealed class AttackAnimation
    {
        internal const int MaxSteps = 64;
        internal AttackKind Kind;
        internal bool IsArea => Kind == AttackKind.Mass || Kind == AttackKind.MassEach;
        public List<AnimationStep> Steps = new List<AnimationStep>();
        public List<AnimationImage> Images = new List<AnimationImage>();

        internal static AttackAnimation Create(List<AnimationStep> steps) =>
            new AttackAnimation { Steps = steps };

        internal void Validate()
        {
            if (!Enum.IsDefined(typeof(AttackKind), Kind) || Steps.Count < 1 || Steps.Count > MaxSteps ||
                Steps.Count(s => s.Timing != EffectTiming.NONE) != 1 || Steps.Sum(s => s.Duration) > 60)
                throw new InvalidDataException("Expected 1–64 steps, one impact and up to 60 seconds.");

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long bytes = 0, pixels = 0;
            foreach (var item in Images)
            {
                if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 255 ||
                    item.Name != Path.GetFileName(item.Name) || !names.Add(item.Name))
                    throw new InvalidDataException("Invalid or duplicate image name.");
                pixels += AnimationImage.Pixels(item.Bytes);
                bytes += item.Bytes.Length;
                if (bytes > 24 * 1024 * 1024 || pixels > 32 * 1024 * 1024 || Images.Count > MaxSteps)
                    throw new InvalidDataException("Image budget exceeded (24 MiB / 32 MP).");
            }
            foreach (var step in Steps)
            {
                step.Validate();
                if (!string.IsNullOrEmpty(step.Image) && !names.Contains(step.Image))
                    throw new InvalidDataException("Missing image: " + step.Image);
            }
        }

        internal void ReleaseImages()
        {
            foreach (var image in Images) image.Release();
        }

        internal void PruneImages()
        {
            for (int i = Images.Count - 1; i >= 0; --i)
            {
                var item = Images[i];
                if (Steps.Any(s => string.Equals(item.Name, s.Image, StringComparison.OrdinalIgnoreCase))) continue;
                item.Release();
                Images.RemoveAt(i);
            }
        }
    }

    internal sealed class AnimationStep
    {
        internal static readonly CharMoveState[] Moves = {
            CharMoveState.Stop, CharMoveState.MoveForward, CharMoveState.MoveBack, CharMoveState.MoveRight,
            CharMoveState.MoveLeft, CharMoveState.MoveOpponent, CharMoveState.MoveOpponent_Near,
            CharMoveState.MoveOpponent_Near2, CharMoveState.TeleportFront, CharMoveState.TeleportBack
        };

        public ActionDetail Pose = ActionDetail.Slash;
        public CharMoveState Move = CharMoveState.Stop;
        public float Distance = 1f;
        public float Speed = 1f;
        public float Duration = .25f;
        public bool Turn = true;
        public EffectTiming Timing = EffectTiming.NONE;
        public EffectTiming VisualTiming = EffectTiming.NONE;
        public string Effect = "";
        public string Image = "";
        public bool OnTarget = true;
        public float Knockback = -1;
        public bool Projectile;
        public bool Follow = true;
        public float Red = 1, Green = 1, Blue = 1;
        public float AngleMin, AngleMax;
        public float Hold, Fade;
        public FadeMode FadeMode;
        public float FadeAngle;
        public float EdgeRed = 1f, EdgeGreen = .7f, EdgeBlue = .2f;
        public float ParticleSize = .025f, ParticleSpeed = .6f;
        public string Sound = "";
        public float PitchMin = 1, PitchMax = 1;
        public ImageKey From = ImageKey.Default;
        public ImageKey To = ImageKey.Default;

        internal float Lifetime => Hold + Fade > 0 ? Hold + Fade : Math.Max(.025f, Duration);

        internal AnimationStep Copy() => (AnimationStep)MemberwiseClone();

        private static bool ValidTiming(EffectTiming value) =>
            value == EffectTiming.PRE || value == EffectTiming.POST || value == EffectTiming.NONE;

        internal void Validate()
        {
            if (Pose == ActionDetail.NONE || !Enum.IsDefined(typeof(ActionDetail), Pose) || !Moves.Contains(Move)
                || !ValidTiming(Timing) || !ValidTiming(VisualTiming) || !(Distance >= 0 && Distance <= 30)
                || !(Speed >= .5f && Speed <= 8) || !(Duration >= 0 && Duration <= 5)
                || !(Knockback == -1 || Knockback >= 0 && Knockback <= 30) || Projectile && !OnTarget
                || !(Red >= 0 && Red <= 1 && Green >= 0 && Green <= 1 && Blue >= 0 && Blue <= 1)
                || !(AngleMin >= -360 && AngleMin <= AngleMax && AngleMax <= 360)
                || !(Hold >= 0 && Hold <= 5 && Fade >= 0 && Fade <= 5)
                || !Enum.IsDefined(typeof(FadeMode), FadeMode) || !(FadeAngle >= 0 && FadeAngle <= 360)
                || !(EdgeRed >= 0 && EdgeRed <= 1 && EdgeGreen >= 0 && EdgeGreen <= 1 && EdgeBlue >= 0 && EdgeBlue <= 1)
                || !(ParticleSize >= .005f && ParticleSize <= .2f && ParticleSpeed >= 0 && ParticleSpeed <= 5)
                || !(PitchMin >= .1f && PitchMin <= PitchMax && PitchMax <= 3f)
                || Sound.Length > 256 || Sound.Contains("..") || Sound.StartsWith("/") || Sound.Contains("\\")
                || Effect.Length > 256 || Effect.Contains("..") || !From.Valid || !To.Valid)
                throw new InvalidDataException("Invalid motion, timing, image or sound parameters.");
        }

        // Apply the fade independently of position, rotation and keyed opacity.
        internal ImageKey ImageAt(float age, float angleOffset)
        {
            var key = Sample(age / Lifetime);
            key.Angle += angleOffset;
            if (FadeMode == FadeMode.Uniform && Fade > 0 && age > Hold)
                key.Opacity *= Math.Max(0f, (Lifetime - age) / Fade);
            return key;
        }

        internal ImageKey Sample(float progress)
        {
            float t = Math.Max(0, Math.Min(1, progress));
            return new ImageKey {
                X = From.X + (To.X - From.X) * t, Y = From.Y + (To.Y - From.Y) * t,
                Scale = From.Scale + (To.Scale - From.Scale) * t,
                Angle = From.Angle + (To.Angle - From.Angle) * t,
                Opacity = From.Opacity + (To.Opacity - From.Opacity) * t
            };
        }
    }

    internal struct ImageKey
    {
        public float X, Y, Scale, Angle, Opacity;
        internal static ImageKey Default => new ImageKey { Scale = 1f, Opacity = 1f };
        internal bool Valid => Math.Abs(X) <= 10 && Math.Abs(Y) <= 10 && Scale >= .05f && Scale <= 10
            && Math.Abs(Angle) <= 3600 && Opacity >= 0 && Opacity <= 1;
    }
}
