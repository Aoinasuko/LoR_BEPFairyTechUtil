using HarmonyLib;
using UnityEngine;

namespace BEPFTU.CustomBattleSymbol
{
    // Use the native gift's head attachment, sorting, visibility and motion handling.
    // Separate renderers avoid mutating shared prefabs or inheriting a prefab's animator.
    internal sealed class SymbolAppearance : GiftAppearance
    {
        private SpriteRenderer Child(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            return child.AddComponent<SpriteRenderer>();
        }

        private void SetArt(GiftAppearance template, SymbolArtwork art, Sprite front)
        {
            var layers = template != null ? template.GetSpriteRenderers() : null;
            var forward = layers?[0] ?? layers?[1];
            var profile = layers?[2] ?? layers?[3] ?? forward;
            _frontSpriteRenderer = Child("Front");
            _sideSpriteRenderer = Child("Side");
            // CharacterAppearance also visits both rear layers when rebuilding its masks.
            _frontBackSpriteRenderer = Child("Front back");
            _sideBackSpriteRenderer = Child("Side back");
            Fit(_frontSpriteRenderer, forward, front, art.Front);
            Fit(_sideSpriteRenderer, profile, SymbolArtwork.Load(art.Side.Path) ?? front, art.Side);
        }

        private static void Fit(SpriteRenderer target, SpriteRenderer source, Sprite sprite, SymbolArtwork.View view)
        {
            target.sprite = sprite;
            var center = Vector3.zero;
            float width = 1;
            if (source != null && source.sprite != null)
            {
                // The native sprite rect includes the whole head canvas. Its tight
                // mesh gives the actual accessory's center and width in that pose.
                var vertices = source.sprite.vertices;
                if (vertices.Length > 0)
                {
                    var min = vertices[0];
                    var max = min;
                    foreach (var v in vertices)
                    {
                        min = Vector2.Min(min, v);
                        max = Vector2.Max(max, v);
                    }
                    center = source.transform.TransformPoint((max + min) * .5f);
                    float size = source.transform.TransformVector(Vector3.right * (max.x - min.x)).magnitude;
                    if (size > 0) width = size;
                    target.transform.localRotation = source.transform.rotation;
                }
            }
            target.transform.localPosition = center + new Vector3(view.X, view.Y, 0) * width;
            target.transform.localScale = Vector3.one * (width * view.Scale);
        }

        [HarmonyPatch(typeof(CharacterAppearance), "CreateGiftData")]
        private static class Attach
        {
            private static bool Prefix(CharacterAppearance __instance, GiftModel gift, string resPath, ref GiftAppearance __result)
            {
                var symbol = Catalog.Find(gift);
                var art = symbol?.Artwork;
                if (art == null || __instance.CustomAppearance == null) return true;
                var front = SymbolArtwork.Load(art.Front.Path);
                if (front == null) return true;

                var gifts = __instance.GiftAppearances;
                var position = gift.ClassInfo.Position;
                gifts.TryGetValue(position, out var old);
                var current = old as SymbolAppearance;
                if (current == null || current.GiftID != symbol.Info.id)
                {
                    var root = new GameObject("BEPFTU Symbol " + symbol.Info.Name);
                    root.transform.SetParent(__instance.transform, false);
                    current = root.AddComponent<SymbolAppearance>();
                    current.SetResourceName(root.name);
                    current.SetArt(Resources.Load<GiftAppearance>(resPath), art, front);
                    if (old != null)
                    {
                        old.gameObject.SetActive(false);
                        Destroy(old.gameObject);
                    }
                    gifts[position] = current;
                }
                current.Init(gift, __instance.GetLayerName());
                var motion = __instance.GetCurrentMotion();
                if (motion != null) current.RefreshAppearance(__instance.CustomAppearance, motion);
                __result = current;
                return false;
            }
        }
    }
}
