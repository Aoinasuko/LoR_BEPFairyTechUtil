using System;
using System.Collections.Generic;
using System.Reflection;
using Battle.DiceAttackEffect;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPFTU.DevAnimationEditer
{
    // Read the game's sprite and animation curve, never instantiate an effect
    // prefab. Its scripts normally expect live battle units and a battle camera.
    internal sealed class PreviewEffects : IDisposable
    {
        private readonly Transform parent;
        private readonly int layer;
        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private readonly Dictionary<string, Visual> cache = new Dictionary<string, Visual>(StringComparer.Ordinal);
        private AttackEffectInfoManager paths;

        internal PreviewEffects(Transform parent, Camera camera)
        {
            this.parent = parent;
            layer = camera.gameObject.layer;
        }

        private sealed class Visual
        {
            private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
            private static readonly FieldInfo OffsetField = typeof(DiceAttackEffect).GetField("offset", Fields);
            private static readonly FieldInfo ScaleField = typeof(DiceAttackEffect).GetField("additionalScale", Fields);

            internal Sprite Sprite;
            internal Color Color;
            internal AnimationClip Clip;
            internal ActionDetail Pivot;
            internal Vector3 Offset, Scale;

            internal static Visual Load(string path)
            {
                if (!path.StartsWith(AttackEffectInfoManager.atkEffectResourcesPath, StringComparison.Ordinal))
                    return null;
                var prefab = Resources.Load<GameObject>(path);
                if (prefab == null) return null;
                var effect = prefab.GetComponent<DiceAttackEffect>();
                var sprite = prefab.GetComponent<SpriteRenderer>();
                var animator = prefab.GetComponent<Animator>();
                if (effect == null || effect.GetType() != typeof(DiceAttackEffect) ||
                    sprite == null || sprite.sprite == null || animator == null ||
                    animator.runtimeAnimatorController == null) return null;

                // Dawn_H and the other standard dice effects use this one clip
                // to animate opacity. Scripted and multi-state effects stay in battle.
                var clips = animator.runtimeAnimatorController.animationClips;
                if (clips.Length != 1 || clips[0] == null || clips[0].name != "Anim_Default") return null;
                string suffix = prefab.name.Substring(prefab.name.LastIndexOf('_') + 1);
                return new Visual
                {
                    Sprite = sprite.sprite,
                    Color = sprite.color,
                    Clip = clips[0],
                    Pivot = suffix.Contains("H") ? ActionDetail.Hit : suffix.Contains("J") ? ActionDetail.Slash :
                        suffix.Contains("Z") ? ActionDetail.Penetrate : suffix.Contains("G") ? ActionDetail.Guard : ActionDetail.Default,
                    Offset = OffsetField?.GetValue(effect) is Vector2 offset ? offset : Vector2.zero,
                    // The native initial scale is doubled again for a maximum roll.
                    Scale = 4f * (Vector3.one + (ScaleField?.GetValue(effect) is Vector3 extra ? extra : Vector3.zero))
                };
            }
        }

        private Visual Get(string name)
        {
            if (cache.TryGetValue(name, out var result)) return result;
            try
            {
                if (paths == null)
                {
                    // Use a local copy, even when opened before the first reception.
                    paths = new AttackEffectInfoManager();
                    paths.Load();
                }
                result = Visual.Load(paths.GetPath(name));
            }
            catch (Exception e) { Debug.LogWarning("[BEPFTU.DevAnimationEditer] " + name + ": " + e.Message); }
            return cache[name] = result;
        }

        internal void Show(AttackAnimation animation, int index, float progress, Vector3 attackerCenter,
            Vector3 targetCenter, float facing, CharacterAppearance attacker = null)
        {
            // Sample every overlapping flash by its age. Pauses, reverse seeks and
            // loops work without running an Animator or advancing Unity's clock.
            int used = 0;
            float sinceEnd = (progress - 1f) * Mathf.Max(.025f, animation.Steps[index].Duration);
            for (int i = index; i >= 0 && sinceEnd < 1f; --i)
            {
                var step = animation.Steps[i];
                float sinceStart = sinceEnd + Mathf.Max(.025f, step.Duration);
                float age = step.VisualTiming == EffectTiming.POST ? sinceEnd : sinceStart;
                sinceEnd = sinceStart;
                if (step.VisualTiming == EffectTiming.NONE || age < 0f || age >= 1f ||
                    string.IsNullOrEmpty(step.Effect) || step.Effect == "None") continue;
                var visual = Get(step.Effect);
                if (visual == null || age >= visual.Clip.length) continue;
                if (used == pool.Count)
                {
                    var node = new GameObject("Attack effect preview") { layer = layer };
                    node.transform.SetParent(parent, false);
                    var renderer = node.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = 3;
                    pool.Add(renderer);
                }
                var image = pool[used++];
                image.enabled = true;
                image.sprite = visual.Sprite;
                image.color = visual.Color;
                var pivot = attacker == null ? null : attacker.GetAtkEffectPivot(visual.Pivot);
                if (pivot != null)
                {
                    image.transform.SetPositionAndRotation(pivot.TransformPoint(visual.Offset), pivot.rotation);
                    image.transform.localScale = Vector3.Scale(pivot.lossyScale, visual.Scale);
                }
                else
                {
                    image.transform.SetPositionAndRotation(attackerCenter, Quaternion.Euler(0, facing > 0 ? 180 : 0, 0));
                    image.transform.localScale = visual.Scale / 7f;
                }
                visual.Clip.SampleAnimation(image.gameObject, age);
            }
            for (int i = used; i < pool.Count; ++i) pool[i].enabled = false;
        }

        internal void Hide()
        {
            foreach (var image in pool) image.enabled = false;
        }

        public void Dispose()
        {
            foreach (var image in pool)
                if (image != null) Object.Destroy(image.gameObject);
            pool.Clear();
            cache.Clear();
        }
    }
}
