using System.Runtime.CompilerServices;
using BEPFTU.Base;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.CustomBattleSymbol
{
    internal static class ArtworkIcons
    {
        private sealed class Slot
        {
            internal bool PreserveAspect;
            internal Vector3 Scale;
            internal Sprite Icon;
        }

        // The game reuses slot images when scrolling and when switching librarians.
        private static readonly ConditionalWeakTable<Image, Slot> Overrides = new ConditionalWeakTable<Image, Slot>();

        private static void Apply(GiftModel gift, Image image, Image mask = null)
        {
            if (image == null) return;
            var icon = gift == null ? null : SymbolArtwork.Icon(gift);
            if (icon == null)
            {
                if (!Overrides.TryGetValue(image, out var previous)) return;
                Overrides.Remove(image);
                image.preserveAspect = previous.PreserveAspect;
                // A missing prefab or an empty slot can leave the old sprite in place.
                // Otherwise keep the native sprite and scale, including the smaller aura icon.
                if (image.sprite == previous.Icon)
                {
                    image.sprite = null;
                    image.enabled = false;
                    image.rectTransform.localScale = previous.Scale;
                }
                return;
            }

            var slot = Overrides.GetValue(image, i => new Slot
            {
                PreserveAspect = i.preserveAspect,
                Scale = i.rectTransform.localScale
            });
            slot.Icon = icon;
            image.sprite = icon;
            image.preserveAspect = true;
            image.rectTransform.localScale = Vector3.one;
            image.enabled = true;
            if (mask != null) mask.enabled = true;
        }

        [HarmonyPatch(typeof(UIGiftInvenSlot), nameof(UIGiftInvenSlot.SetData))]
        private static class Inventory
        {
            private static void Postfix(GiftModel __0, Image ___img_Gift) => Apply(__0, ___img_Gift);
        }

        [HarmonyPatch(typeof(UIGiftPreviewSlot), nameof(UIGiftPreviewSlot.UpdateSlot))]
        private static class Preview
        {
            private static void Postfix(GiftModel ___Gift, Image ___img_Gift) => Apply(___Gift, ___img_Gift);
        }

        [HarmonyPatch(typeof(UIGiftDataSlot), nameof(UIGiftDataSlot.SetData))]
        private static class Result
        {
            private static void Postfix(GiftModel __0, Image ___img_giftImage, Image ___img_giftMask)
            {
                Apply(__0, ___img_giftImage, ___img_giftMask);
                // Result rows are reused for native gifts as well.
                var fit = ___img_giftImage.GetComponent<BattleSymbolIcon>();
                bool custom = Catalog.Find(__0) != null;
                if (fit == null && custom) fit = ___img_giftImage.gameObject.AddComponent<BattleSymbolIcon>();
                if (fit != null) fit.enabled = custom;
            }
        }
    }
}
