using System.IO;
using System.Linq;

namespace BEPFTU.DevAnimationEditer
{
    internal static class Examples
    {
        internal static AttackAnimation Create(AttackKind kind)
        {
            var animation = new AttackAnimation { Kind = kind };
            var steps = animation.Steps;
            bool single = kind == AttackKind.Single;
            if (kind == AttackKind.Ranged)
            {
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Fire, Duration = .4f, Image = "Flare.png", OnTarget = false,
                    From = Key(.26f, .03f, .1f, -65, 0), To = Key(.38f, .03f, .8f)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Fire, Duration = .5f, Image = "WhiteSlash.png", Projectile = true,
                    Red = .15f, Green = .65f, Sound = "MotionSound/Cry_Main_Laser_Shot",
                    From = Key(.38f, .03f, .95f), To = Key(0, .03f, 1.85f)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Fire, Duration = .6f, Timing = EffectTiming.PRE, Knockback = 4.5f,
                    Image = "Burst.png", Follow = false, Hold = .2f, Fade = .4f,
                    From = Key(0, .12f, .5f), To = Key(0, .12f, 1.7f)
                });
                return WithImages(animation);
            }
            if (single)
            {
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Guard, Duration = .5f, Image = "Arc.png", OnTarget = false,
                    From = Key(.25f, -.15f, .3f, -80, 0), To = Key(.25f, .12f, .95f, -15, .85f)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Move, Move = CharMoveState.MoveForward, Distance = 5, Duration = .32f,
                    Image = "Arc.png", OnTarget = false, From = steps[0].To, To = Key(.45f, .12f, 1.5f, 35)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Slash, Timing = EffectTiming.PRE, VisualTiming = EffectTiming.PRE,
                    Duration = .26f, Image = "Arc.png", From = Key(-.26f, .12f, 1.5f, 35),
                    To = Key(.08f, -.05f, 1.75f, -65)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Slash, Duration = .44f, Image = "Arc.png",
                    From = steps[2].To, To = Key(.3f, -.15f, 2f, -110, 0)
                });
            }
            else
            {
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Guard, Duration = .69f, Image = "Flare.png", OnTarget = false,
                    From = Key(.2f, 0, .35f, -100, .25f), To = Key(.36f, .08f, 1.48f, 45)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Penetrate, Move = CharMoveState.MoveForward, Distance = 2, Duration = .59f,
                    Image = "Flare.png", From = Key(0, .1f, .25f, 45, .6f), To = Key(0, .02f, 1.15f, 185)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Hit, Timing = EffectTiming.PRE, Duration = .3f, Image = "Burst.png",
                    From = Key(0, .18f, 1.05f), To = Key(0, .12f, 1.58f)
                });
                steps.Add(new AnimationStep {
                    Pose = ActionDetail.Hit, Duration = .56f, Image = "Burst.png",
                    From = steps[2].To, To = Key(0, .18f, 1.86f, 0, 0)
                });
            }
            steps.Add(new AnimationStep {
                Pose = ActionDetail.Default, Move = CharMoveState.MoveBack,
                Distance = single ? 5 : 2, Duration = single ? .68f : .56f
            });
            return WithImages(animation);
        }

        internal static AttackAnimation FadeComparison()
        {
            var animation = new AttackAnimation();
            var center = Key(0, .12f, 2.15f);
            foreach (var mode in new[] { FadeMode.Uniform, FadeMode.Wipe, FadeMode.Particles })
            {
                bool last = mode == FadeMode.Particles;
                animation.Steps.Add(new AnimationStep {
                    Pose = ActionDetail.Fire, Duration = 1.8f, Image = "Flare.png", From = center, To = center,
                    Hold = .35f, Fade = 1.25f, FadeMode = mode, Follow = false,
                    Timing = last ? EffectTiming.POST : EffectTiming.NONE
                });
            }
            return WithImages(animation);
        }

        internal static AttackAnimation AzureFlurry()
        {
            var animation = new AttackAnimation();
            var center = Key(0, .03f, 2.15f);
            for (int i = 0; i < 5; i++)
            {
                bool last = i == 4;
                animation.Steps.Add(new AnimationStep {
                    Pose = i % 2 == 0 ? ActionDetail.Slash : ActionDetail.Slash2,
                    Duration = last ? .75f : .3f, Timing = last ? EffectTiming.PRE : EffectTiming.NONE,
                    Knockback = last ? 4.5f : -1f, Image = "WhiteSlash.png", From = center, To = center, Follow = false,
                    Hold = .5f, Fade = .25f, Red = .15f, Green = .65f, Blue = 1f,
                    AngleMin = -85f, AngleMax = 85f, Sound = "MotionSound/Sword_Hori",
                    PitchMin = .85f, PitchMax = 1.15f
                });
            }
            return WithImages(animation);
        }

        private static AttackAnimation WithImages(AttackAnimation animation)
        {
            foreach (string name in animation.Steps.Select(s => s.Image).Where(s => s.Length > 0).Distinct())
                using (var stream = typeof(Examples).Assembly.GetManifestResourceStream(name))
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    animation.Images.Add(new AnimationImage { Name = name, Bytes = buffer.ToArray() });
                }
            return animation;
        }

        private static ImageKey Key(float x, float y, float scale, float angle = 0, float opacity = 1) =>
            new ImageKey { X = x, Y = y, Scale = scale, Angle = angle, Opacity = opacity };
    }
}
