using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class KeyPageInspector
    {
        private static readonly AccessTools.FieldRef<UILibrarianEquipInfoSlot, Image> PassiveFrame =
            typeof(UILibrarianEquipInfoSlot).FieldRefAccess<Image>("Frame");

        private enum PassiveGroup { All, Core, Attributed, Extended }

        private void BuildPassives(RectTransform area, BookModel book, PassiveGroup group = PassiveGroup.All)
        {
            var scroll = ScrollArea(area, "PassivesScroll", 0, 0, area.rect.width, area.rect.height);
            var content = scroll.content;
            var inventory = (UIEquipPageInventoryPanel)controller.GetUIPanel(UIPanelType.ItemList);
            var template = inventory.EquipPagePreviewPanel.GetComponentInChildren<UILibrarianEquipInfoSlot>(true);
            float y = 0f;
            if (group != PassiveGroup.Extended)
                AddOrdinaryPassives(content, template, book, group, ref y);
            if (group == PassiveGroup.All || group == PassiveGroup.Extended)
                foreach (var passive in ExtendedAttribution.GetDisplayedPassives(book))
                    if (!passive.isHide)
                        AddPassiveRow(content, template, new BookPassiveInfo { passive = passive }, ref y, extended: true);

            if (y == 0f)
            {
                Label(content, L10n.Get("InspectNoPassives"), 10, 8, content.rect.width - 20, 40, 23, Muted);
                y = 48f;
            }
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y);
        }

        private void AddOrdinaryPassives(RectTransform content, UILibrarianEquipInfoSlot template, BookModel book,
            PassiveGroup group, ref float y)
        {
            var catalog = Singleton<PassiveXmlList>.Instance;
            var normal = book.GetPassiveInfoList(false);
            var slots = book.GetPassiveModelList();
            // Reward previews can have no initialized passive slots. Inspect the class data
            // without running the game's inventory-mutating TryGainUniquePassive().
            if (normal.Count == 0 && slots.Count == 0)
                foreach (var id in book.ClassInfo.EquipEffect.PassiveList)
                    normal.Add(new BookPassiveInfo { passive = catalog.GetData(id) });

            PassiveXmlInfo range = null;
            if (book.ClassInfo.RangeType == EquipRangeType.Range) range = catalog.GetData(10002);
            else if (book.ClassInfo.RangeType == EquipRangeType.Hybrid) range = catalog.GetData(10003);
            if (group != PassiveGroup.Attributed && range != null && !range.isHide)
                AddPassiveRow(content, template, new BookPassiveInfo { passive = range }, ref y, noCost: true);

            // GetPassiveInfoList supplies the game's display data but drops attribution
            // provenance. Match each occurrence to its committed slot in native order.
            var origins = new Dictionary<LorId, Queue<PassiveGroup>>();
            foreach (var slot in slots)
            {
                var data = slot?.originData;
                if (data?.currentpassive == null || data.currentpassive.id == 9999999) continue;
                var id = data.currentpassive.id;
                if (!origins.TryGetValue(id, out var queue))
                    origins.Add(id, queue = new Queue<PassiveGroup>());
                int owner = slot.BookInstanceId == -1 ? book.instanceId : slot.BookInstanceId;
                int source = data.receivepassivebookId;
                queue.Enqueue(source != -1 && source != owner ? PassiveGroup.Attributed : PassiveGroup.Core);
            }
            foreach (var info in normal)
            {
                if (info?.passive == null) continue;
                var passive = info.passive;
                var origin = origins.TryGetValue(passive.id, out var queue) && queue.Count > 0
                    ? queue.Dequeue() : PassiveGroup.Core;
                if (passive.isHide || passive.id == 9999999 || (group != PassiveGroup.All && group != origin)) continue;
                if (origin == PassiveGroup.Core && range != null && passive.id == range.id) continue;
                AddPassiveRow(content, template, info, ref y);
            }
        }

        private void AddPassiveRow(RectTransform content, UILibrarianEquipInfoSlot template, BookPassiveInfo info,
            ref float y, bool noCost = false, bool extended = false)
        {
            AddNativePassiveRow(content, template, info, ref y, fonts, noCost, extended);
        }

        internal static UILibrarianEquipInfoSlot AddNativePassiveRow(RectTransform content,
            UILibrarianEquipInfoSlot template, BookPassiveInfo info, ref float y,
            Dictionary<TMP_FontAsset, TMP_FontAsset> fonts, bool noCost = false, bool extended = false)
        {
            var row = CreateNativePassiveRow(content, template, fonts);
            BindNativePassiveRow(row, info, ref y, noCost, extended);
            return row;
        }

        internal static UILibrarianEquipInfoSlot CreateNativePassiveRow(RectTransform content,
            UILibrarianEquipInfoSlot template, Dictionary<TMP_FontAsset, TMP_FontAsset> fonts)
        {
            var row = Instantiate(template, content, false);
            row.gameObject.SetActive(true);
            var rect = (RectTransform)row.transform;
            float width = ((RectTransform)template.transform).rect.width;
            float scale = Mathf.Min(1.6f, (content.rect.width - 4f) / width);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rect.anchoredPosition = new Vector2((content.rect.width - width * scale) / 2f, 0);
            rect.localScale = new Vector3(scale, scale, 1f);

            // The original selectable forwards scrolling and controller focus to the
            // inventory panel. Let the inspector viewport handle input on these copies.
            if (row.selectable != null) row.selectable.enabled = false;
            foreach (var graphic in row.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var label in row.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                var loader = label.GetComponent<UITextDataLoader>();
                if (loader != null) loader.enabled = false;
                label.font = MenuWindow.WithJapaneseFallback(label.font, fonts);
            }
            return row;
        }

        internal static void BindNativePassiveRow(UILibrarianEquipInfoSlot row, BookPassiveInfo info, ref float y,
            bool noCost = false, bool extended = false)
        {
            row.name = "Passive " + info.passive.id;
            var rect = (RectTransform)row.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
            var icon = noCost ? UIBookStatsIconType.PassiveOtherSet :
                info.passive.isNegative ? UIBookStatsIconType.PassiveNegative : UIBookStatsIconType.Passive;
            string description = extended ? L10n.Get("AttrEmotionHint") + "\n" + info.desc : info.desc;
            row.SetData(UISpriteDataManager.instance.GetBookStatsIcon(icon), info.name, description, info, noCost);
            if (info.passive.isLock && !noCost) row.Lock();
            if (extended) PassiveFrame(row).color = ExtendedAttributionStyle.FrameColor;

            // The native description starts below the top of the frame. Its preferred
            // height excludes this inset and the bottom margin around the last line.
            float inset = Mathf.Max(0f, -row.euipDesc.rectTransform.anchoredPosition.y);
            float textHeight = Mathf.Max(row.euipName.preferredHeight, row.euipDesc.preferredHeight);
            float height = Mathf.Max(row.rect.rect.height, Mathf.Ceil(textHeight + 2f * inset + 4f));
            foreach (var part in row.rects)
                part.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            y += height * rect.localScale.y;
        }
    }
}
