using System;
using System.Collections.Generic;
using System.Linq;
using UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPFTU.DevAnimationEditer
{
    // This stage owns its appearances. It never borrows the Library's
    // portrait cameras, changes a unit's texture index or starts a battle routine.
    internal sealed class PreviewStage : IDisposable
    {
        private const string LayerName = "CharacterAppearance_UI";
        private const int TargetCount = 3;
        // The effect anchor in Keter is 1.5 local units above the unit's feet,
        // and the map applies a scale of 1.5. One image unit is twice that height.
        private const float Unit = 4.5f;
        private readonly float[,] victimOrigins = new float[AttackAnimation.MaxSteps, TargetCount];
        private readonly GameObject world = new GameObject("BEPFTU Animation Preview");
        private readonly RawImage viewport;
        private readonly RenderTexture texture;
        private readonly Camera camera;
        private readonly KeterStage stage;
        private readonly PreviewEffects effects;
        private readonly Actor attacker;
        private readonly Actor[] targets = new Actor[TargetCount];
        private readonly List<ImageDissolve> images = new List<ImageDissolve>();
        private readonly Vector2[] origins = new Vector2[AttackAnimation.MaxSteps];
        private readonly float[] rolls = new float[AttackAnimation.MaxSteps];
        private readonly System.Random random = new System.Random();
        private readonly List<Sound.SoundEffectPlayer> sounds = new List<Sound.SoundEffectPlayer>();
        private bool disposed;

        internal PreviewStage(RectTransform parent)
        {
            try
            {
                Reroll();
                world.layer = LayerMask.NameToLayer(LayerName);
                world.transform.position = new Vector3(3000, -3000, 1000);
                texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { name = world.name };
                camera = Child("Camera").AddComponent<Camera>();
                camera.targetTexture = texture;
                camera.orthographic = true;
                camera.orthographicSize = 1;
                camera.aspect = (float)texture.width / texture.height;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 20;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.075f, .065f, .06f);
                camera.cullingMask = LayerMask.GetMask(LayerName, "Effect");
                camera.useOcclusionCulling = false;

                viewport = new GameObject("Preview", typeof(RectTransform)).AddComponent<RawImage>();
                viewport.rectTransform.SetParent(parent, false);
                viewport.rectTransform.anchorMin = Vector2.zero;
                viewport.rectTransform.anchorMax = Vector2.one;
                viewport.rectTransform.anchoredPosition = Vector2.zero;
                viewport.rectTransform.sizeDelta = Vector2.zero;
                viewport.texture = texture;
                viewport.raycastTarget = false;

                stage = new KeterStage(world.transform);
                effects = new PreviewEffects(world.transform, camera);
                // Prefer the current Keter lineup. Use other unlocked librarians
                // as sparring partners when the floor has fewer than four units.
                var units = LibraryModel.Instance.GetOpenedFloorList().OrderByDescending(f => f.Sephirah == SephirahType.Keter)
                    .SelectMany(f => f.GetUnitDataList())
                    .Where(u => u != null && !u.IsLockUnit()).Take(1 + targets.Length).ToList();
                attacker = new Actor(Child("Attacker"), units.FirstOrDefault(), Role.Attacker, stage);
                for (int i = 0; i < targets.Length; i++)
                {
                    var unit = units.Count > 1 ? units[1 + i % (units.Count - 1)] : units.FirstOrDefault();
                    targets[i] = new Actor(Child("Target " + i), unit, i == 0 ? Role.Primary : Role.Flank, stage);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name) { layer = LayerMask.NameToLayer(LayerName) };
            child.transform.SetParent(world.transform, false);
            return child;
        }

        // Roll once per trigger, never per frame or when scrubbing.
        internal void Reroll()
        {
            for (int i = 0; i < rolls.Length; i++) rolls[i] = (float)random.NextDouble();
        }

        internal bool PlaySound(AnimationStep step)
        {
            if (step.Sound.Length == 0) return false;
            sounds.RemoveAll(s => s == null);
            float pitch = Mathf.Lerp(step.PitchMin, step.PitchMax, (float)random.NextDouble());
            var player = VanillaSounds.Play(step.Sound, pitch);
            if (player == null) return false;
            sounds.Add(player);
            return true;
        }

        internal void Silence()
        {
            foreach (var sound in sounds)
                if (sound != null) sound.ManualDestroy();
            sounds.Clear();
        }

        // Recompute the path from the start so jumps, backwards scrubbing and edits
        // to earlier actions give exactly the same frame as forward playback.
        internal void Show(AttackAnimation animation, int index, int distance, float progress, float tail)
        {
            if (disposed || index < 0 || index >= animation.Steps.Count) return;
            bool idle = progress < 0;
            progress = Mathf.Clamp01(progress);
            bool area = animation.IsArea;
            float x = distance / Unit, facing = -1f, sinceImpact = float.PositiveInfinity;
            float impactX = x, push = -1, spread = area ? 1.14f : 0f;
            float TargetX(int slot)
            {
                float start = slot == 0 ? 0 : slot == 1 ? -spread : spread;
                if (float.IsPositiveInfinity(sinceImpact)) return start;
                float amount = 1 - Mathf.Clamp01(sinceImpact / .24f);
                float recoil = push < 0 ? .14f * amount : push / Unit * (1f - amount * amount);
                return start + (start <= impactX ? -recoil : recoil);
            }
            for (int i = 0; !idle && i <= index; i++)
            {
                var part = animation.Steps[i];
                for (int j = 0; j < TargetCount; ++j) victimOrigins[i, j] = TargetX(j);
                float origin = victimOrigins[i, 0];
                origins[i] = new Vector2(origin + Position(part, x - origin, facing, 0f), facing);
                float t = i == index ? progress : 1f;
                if (part.Timing == EffectTiming.PRE) { sinceImpact = 0; impactX = x; push = part.Knockback; }
                sinceImpact += Mathf.Max(.025f, part.Duration) * t;
                x = origin + Position(part, x - origin, facing, t);
                if (part.Timing == EffectTiming.POST && t >= 1) { sinceImpact = 0; impactX = x; push = part.Knockback; }
                if (part.Turn && x != TargetX(0) && (t >= 1 || part.Move == CharMoveState.TeleportBack ||
                    part.Move == CharMoveState.TeleportFront)) facing = Mathf.Sign(TargetX(0) - x);
            }

            sinceImpact += tail;
            var step = animation.Steps[index];
            float hit = Mathf.Clamp01(1f - sinceImpact / .24f);
            bool reacting = sinceImpact < .5f;
            float left = Mathf.Min(x, TargetX(area ? 1 : 0)), right = Mathf.Max(x, TargetX(area ? 2 : 0));
            float shake = hit > 0 ? .042f * Mathf.Sin(100f * sinceImpact) * hit : 0;
            float zoom = hit > 0 ? .09f * Mathf.Sin(Mathf.PI * hit) : 0;
            camera.transform.localPosition = new Vector3((left + right) * .5f + shake, .4f * shake, -10);
            camera.orthographicSize = Mathf.Max((area ? 2.94f : 2.72f) - zoom, (right - left + 3f) / (2f * camera.aspect));
            stage.Focus(camera);
            attacker.Place(x, facing, idle ? ActionDetail.Default : step.Pose);

            for (int i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                bool visible = area || i == 0;
                target.Visible = visible;
                if (!visible) continue;

                float targetX = TargetX(i);
                float targetY = !area ? -.3f : i == 0 ? -.54f : .12f;
                // Hold the original hit direction while the attacker passes
                // through, including in a one-step dash with an early impact.
                float from = reacting ? impactX : x;
                float direction = from == targetX ? facing : Mathf.Sign(targetX - from);
                target.Place(targetX, -direction,
                    reacting ? ActionDetail.Damaged : ActionDetail.Default, hit, targetY);
            }
            DrawLayers(animation, idle || tail > 0 ? -1 : index, progress, facing, area);
            if (idle || tail > 0) effects.Hide();
            else effects.Show(animation, index, progress, attacker.Center, targets[0].Center, facing, attacker.Skin);
        }

        private void DrawLayers(AttackAnimation animation, int index, float progress, float facing, bool area)
        {
            int used = 0;
            float age = 0;
            for (int i = index; i >= 0; --i)
            {
                var step = animation.Steps[i];
                age += Mathf.Max(.025f, step.Duration) * (i == index ? progress : 1);
                if (i < index && age >= step.Lifetime - .00001f) continue;
                if (age > step.Lifetime + .00001f) continue;
                var source = AnimationStore.GetImage(animation, step.Image);
                var sprite = source?.Decode();
                if (sprite == null) continue;
                var mask = step.FadeMode != FadeMode.Uniform && step.Fade > 0 ? source.Mask : null;
                var key = step.ImageAt(age, Mathf.Lerp(step.AngleMin, step.AngleMax, rolls[i]));
                int count = step.OnTarget && area ? TargetCount : 1;
                for (int j = 0; j < count; j++)
                {
                    if (used == images.Count) images.Add(new ImageDissolve(Child("Image " + used)));
                    var display = images[used++];
                    var image = display.Image;
                    image.sortingOrder = 5 + i * TargetCount + TargetCount - j;
                    image.sprite = sprite;
                    var center = step.OnTarget ? targets[j].Center : attacker.Center;
                    if (!step.Follow)
                    {
                        // Use the original world anchor, unaffected by camera tracking
                        // or hit recoil, even when seeking backwards through a dash.
                        float startX = step.OnTarget ? victimOrigins[i, j] : origins[i].x;
                        center.x = world.transform.position.x + startX;
                    }
                    if (step.Projectile)
                    {
                        var launch = attacker.Center;
                        launch.x = world.transform.position.x + origins[i].x;
                        center = Vector3.Lerp(launch, center, age / step.Lifetime);
                    }
                    float sign = step.Follow ? facing : origins[i].y;
                    DrawImage(image, key, step, center, sign);
                    display.Draw(mask, step.FadeMode, age - step.Hold, step.Fade, step.FadeAngle,
                        new Color(step.EdgeRed, step.EdgeGreen, step.EdgeBlue), step.ParticleSize, step.ParticleSpeed);
                }
            }
            for (int i = used; i < images.Count; i++) images[i].Hide();
        }

        private static void DrawImage(SpriteRenderer image, ImageKey key, AnimationStep step, Vector3 center, float facing)
        {
            var offset = new Vector3(facing * key.X, key.Y, 0);
            image.transform.SetPositionAndRotation(center + offset, Quaternion.Euler(0, 0, facing * key.Angle));
            var size = image.sprite.bounds.size;
            float scale = key.Scale / Mathf.Max(.0001f, Mathf.Max(size.x, size.y));
            image.transform.localScale = new Vector3(scale, scale, 1);
            image.flipX = facing < 0;
            image.color = new Color(step.Red, step.Green, step.Blue, key.Opacity);
        }

        // Horizontal approximation in character heights, with the opponent at zero.
        // Room boundaries and the exact SmoothDamp travel time depend on the battle.
        private static float Position(AnimationStep step, float x, float facing, float t)
        {
            float toward = x == 0 ? facing : -Mathf.Sign(x);
            float distance = step.Distance / Unit;
            float end;
            switch (step.Move)
            {
                case CharMoveState.MoveForward: end = x + toward * distance; break;
                case CharMoveState.MoveBack: end = x - toward * distance; break;
                case CharMoveState.MoveRight: end = x + distance; break;
                case CharMoveState.MoveLeft: end = x - distance; break;
                case CharMoveState.MoveOpponent: end = 0; break;
                case CharMoveState.MoveOpponent_Near: end = Mathf.Clamp(x, -2f / 7f, 2f / 7f); break;
                case CharMoveState.MoveOpponent_Near2: end = Mathf.Clamp(x, -1, 1); break;
                case CharMoveState.TeleportFront: return -toward * Mathf.Clamp(step.Distance * .5f, .2f, 3f);
                case CharMoveState.TeleportBack: return toward * Mathf.Clamp(step.Distance * .5f, .2f, 3f);
                default: return x;
            }
            return Mathf.Lerp(x, Mathf.Clamp(end, -16, 16), 1f - Mathf.Pow(1f - t, 2f * step.Speed));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (viewport != null) Object.Destroy(viewport.gameObject);
            if (camera != null) { camera.enabled = false; camera.targetTexture = null; }
            Silence();
            foreach (var display in images) display.Dispose();
            effects?.Dispose();
            stage?.Dispose();
            if (texture != null) { texture.Release(); Object.Destroy(texture); }
            if (world == null) return;
            world.SetActive(false);
            foreach (var skin in world.GetComponentsInChildren<CharacterAppearance>(true))
                if (!string.IsNullOrEmpty(skin.resourceName))
                    Singleton<AssetBundleManagerRemake>.Instance.ReleaseSdObject(skin.resourceName);
            Object.Destroy(world);
        }

        // Sort the attacker in front of the primary target and its flanks.
        private enum Role { Flank, Primary, Attacker }

        private sealed class Actor
        {
            private readonly Transform root, pivot;
            private readonly CharacterAppearance skin;
            private readonly SpriteRenderer[] sprites;
            private readonly Color[] colors;
            private ActionDetail current = ActionDetail.NONE;
            private float previousHit;
            internal Vector3 Center => pivot.position;
            internal CharacterAppearance Skin => skin;
            internal bool Visible
            {
                set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); }
            }

            internal Actor(GameObject parent, UnitDataModel unit, Role role, KeterStage stage)
            {
                root = parent.transform;
                pivot = new GameObject("Pose") { layer = parent.layer }.transform;
                pivot.SetParent(root, false);
                pivot.gameObject.AddComponent<SortingGroup>().sortingOrder = (int)role;
                stage.AddShadow(root);
                try
                {
                    if (unit != null) skin = SdCharacterUtil.CreateSkin(unit, Faction.Player, pivot);
                    if (skin != null)
                    {
                        skin.ChangeLayer(LayerName);
                        // Match BattleUnitView's RotationCenter and height customization.
                        // Sprite bounds include transparent padding and vary with the pose.
                        float factor = .8f / 3f * (unit.customizeData?.height ?? 170) / 170f;
                        skin.transform.localScale *= factor;
                        skin.transform.localPosition = skin.transform.localPosition * factor + Vector3.down * .48f;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[BEPFTU.DevAnimationEditer] Preview skin: " + e.Message);
                    foreach (Transform child in pivot) child.gameObject.SetActive(false);
                    skin = null;
                }
                if (skin == null)
                {
                    var marker = pivot.gameObject.AddComponent<SpriteRenderer>();
                    marker.sprite = UISpriteDataManager.instance.GetBookStatsIcon(role == Role.Attacker ?
                        UIBookStatsIconType.SpeedDice : UIBookStatsIconType.HP)?.icon;
                    if (marker.sprite != null) pivot.localScale = Vector3.one * (.5f / Mathf.Max(.01f, marker.sprite.bounds.size.y));
                }
                sprites = pivot.GetComponentsInChildren<SpriteRenderer>(true);
                colors = sprites.Select(s => s.color).ToArray();
            }

            internal void Place(float x, float direction, ActionDetail pose, float hit = 0, float y = -.3f)
            {
                root.localPosition = new Vector3(x, y, 0);
                pivot.localRotation = Quaternion.Euler(0, direction > 0 ? 180 : 0, -16 * hit);
                if (skin != null && current != pose)
                {
                    current = pose;
                    // ChangeMotion maps missing Slash2/Hit2/Penetrate2 to their base motion
                    // and otherwise falls back to the skin's Default or first motion.
                    skin.ChangeMotion(pose);
                }
                if (previousHit == hit) return;
                previousHit = hit;
                for (int i = 0; i < sprites.Length; i++)
                {
                    var color = colors[i];
                    if (sprites[i] != null) sprites[i].color = Color.Lerp(color, new Color(1, .15f, .1f, color.a), hit);
                }
            }
        }
    }
}
