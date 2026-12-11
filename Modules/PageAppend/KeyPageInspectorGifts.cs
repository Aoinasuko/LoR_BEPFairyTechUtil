using System.Collections.Generic;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class KeyPageInspector
    {
        private void BuildGifts(RectTransform area, BookModel book)
        {
            var owner = book.owner ?? book.basicBookOwner;
            // A librarian retains their default book while wearing a different one.
            bool equipped = owner != null && owner.bookItem == book;
            var gifts = equipped ? owner.giftInventory?.GetEquippedList() : null;
            float width = area.rect.width;
            float height = area.rect.height;
            var grid = Box(area, "Battle symbols", 0, 0, width, height);
            if (!equipped)
            {
                var message = Label(grid, L10n.Get("InspectGiftsUnequipped"),
                    8, 0, width - 16, height, 22, Muted, TextAlignmentOptions.Center);
                message.overflowMode = TextOverflowModes.Truncate;
                return;
            }

            // The appearance editor reserves a fixed slot for each of its nine body parts.
            // Keep additional equipped symbols from mods, including duplicate positions.
            const int perPage = 9;
            var slots = new List<GiftModel>(new GiftModel[perPage]);
            if (gifts != null)
            {
                foreach (var gift in gifts)
                {
                    if (gift?.ClassInfo == null) continue;
                    int part = (int)gift.ClassInfo.Position;
                    if (part >= 0 && part < perPage && slots[part] == null) slots[part] = gift;
                    else slots.Add(gift);
                }
            }
            var template = controller.GetUIPanel(UIPanelType.LibrarianInfo)
                .GetComponentInChildren<UIGiftPreviewSlot>(true);
            var nameFont = grid.gameObject.AddComponent<InspectorGiftNameFont>();
            int count = (slots.Count + perPage - 1) / perPage;
            bool empty = !slots.Exists(gift => gift != null);
            float gridHeight = count > 1 || empty ? height - 33 : height;
            var pages = new RectTransform[count];
            for (int page = 0; page < count; page++)
            {
                var body = Box(grid, "Page " + (page + 1), 0, 0, width, gridHeight);
                pages[page] = body;
                for (int i = 0; i < perPage; i++)
                {
                    int index = page * perPage + i;
                    float w = width / 3, h = gridHeight / 3;
                    var slot = Box(body, "Symbol slot " + (i + 1), (i % 3) * w + 2, (i / 3) * h + 2, w - 4, h - 4);
                    DrawGiftSlot(slot, index < slots.Count ? slots[index] : null, template, nameFont);
                }
                body.gameObject.SetActive(page == 0);
            }
            if (count > 1) AddGiftPageButtons(grid, pages, gridHeight, width);
            else if (empty)
                Label(grid, L10n.Get("InspectGiftsEmpty"), 4, gridHeight, width - 8, 31, 18, Muted,
                    TextAlignmentOptions.Center);
        }

        private void DrawGiftSlot(RectTransform slot, GiftModel gift, UIGiftPreviewSlot template, InspectorGiftNameFont nameFont)
        {
            float w = slot.rect.width, h = slot.rect.height;
            float frameWidth = Mathf.Min(w, h * 1.95f);
            float frameX = (w - frameWidth) / 2;
            if (template != null)
            {
                var frame = NativePageWidgets.Skin(template.transform, slot, "[Image]Frame", frameX, 0, frameWidth, h);
                frame.color = gift != null ? gold : UIColorManager.Manager.GetUIColor(UIColor.Disabled);
                NativePageWidgets.Skin(template.transform, slot, "[Image]Frame/[Image]Bg",
                    frameX + frameWidth * .065f, h * .075f, frameWidth * .87f, h * .85f);
            }
            if (gift == null) return;

            // isShowEquipGift controls appearance on the librarian only.
            float nameHeight = Mathf.Min(42, h * .42f);
            float iconTop = h * .10f;
            float iconHeight = h - nameHeight - iconTop - h * .08f;
            var icon = Box(slot, "Symbol icon", frameX + frameWidth * .12f, iconTop,
                frameWidth * .76f, iconHeight).gameObject.AddComponent<InspectorGiftIcon>();
            var appearance = Resources.Load<GiftAppearance>(gift.GetResourcePath());
            if (appearance is GiftAppearance_Aura)
                icon.sprite = UISpriteDataManager.instance.GiftAuraIcon;
            else if (appearance != null)
            {
                // A custom prefab can have side art but no front preview renderer.
                try { icon.sprite = appearance.GetGiftPreview(); }
                catch (System.NullReferenceException) { }
            }
            icon.enabled = icon.sprite != null;
            icon.raycastTarget = false;
            var name = gift.GetName();
            if (string.IsNullOrWhiteSpace(name)) name = gift.GiftName;
            var label = Label(slot, name, frameX + frameWidth * .07f, iconTop + iconHeight,
                frameWidth * .86f, nameHeight, 19, gold, TextAlignmentOptions.Center);
            label.font = nameFont.ForName(label.font, name);
            label.name = "Symbol name";
            label.fontSizeMax = 19;
            label.fontSizeMin = 10;
            label.enableAutoSizing = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void AddGiftPageButtons(RectTransform grid, RectTransform[] pages, float top, float width)
        {
            float buttonWidth = Mathf.Min(130, width * .32f);
            var prev = GiftPageButton(grid, "Previous symbols", L10n.Get("UiPreviousPage"), 2, top, buttonWidth);
            var next = GiftPageButton(grid, "Next symbols", L10n.Get("UiNextPage"), width - buttonWidth - 2, top, buttonWidth);
            var number = Label(grid, "", buttonWidth + 4, top, width - 2 * buttonWidth - 8, 31,
                19, Paper, TextAlignmentOptions.Center);
            int currentPage = 0;
            void Show(int index)
            {
                pages[currentPage].gameObject.SetActive(false);
                currentPage = Mathf.Clamp(index, 0, pages.Length - 1);
                pages[currentPage].gameObject.SetActive(true);
                prev.interactable = currentPage > 0;
                next.interactable = currentPage + 1 < pages.Length;
                number.text = (currentPage + 1) + " / " + pages.Length;
            }
            prev.onClick.AddListener(() => Show(currentPage - 1));
            next.onClick.AddListener(() => Show(currentPage + 1));
            Show(0);
        }

        private Button GiftPageButton(RectTransform grid, string objectName, string caption, float x, float y, float w)
        {
            var rect = Box(grid, objectName, x, y, w, 31);
            var art = Skin(rect, ButtonArt + "[Image]buttonImage", 0, 0, w, 31);
            art.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            Label(rect, caption, 5, 0, w - 10, 31, 18, Paper, TextAlignmentOptions.Center);
            return button;
        }
    }

    internal sealed class InspectorGiftNameFont : MonoBehaviour
    {
        private TMP_FontAsset scopedFont;
        private TMP_FontAsset generatedSymbols;

        internal TMP_FontAsset ForName(TMP_FontAsset primary, string name)
        {
            // The vanilla name of Gloria's Battle Symbol ends in a black star. LoR's
            // Japanese TMP atlas omits it, even though its bundled Japanese typeface has it.
            const char star = '★';
            if (string.IsNullOrEmpty(name) || name.IndexOf(star) < 0 || primary == null || primary.HasCharacter(star, true))
                return primary;
            if (scopedFont != null) return scopedFont;
            if (generatedSymbols != null) return primary;

            var fallback = System.Array.Find(Resources.FindObjectsOfTypeAll<TMP_FontAsset>(),
                asset => asset.atlasPopulationMode == AtlasPopulationMode.Static && asset.HasCharacter(star));
            if (fallback == null)
            {
                var native = System.Array.Find(Resources.FindObjectsOfTypeAll<Font>(), face => face.name == "NotoSansCJKjp-Regular");
                if (native == null) return primary;
                generatedSymbols = TMP_FontAsset.CreateFontAsset(native, 60, 5, GlyphRenderMode.SDFAA, 128, 128);
                // This TMP build can return a null glyph when adding a batch. Its
                // single-character lookup rasterizes the character directly from the TTF.
                if (TMP_FontAssetUtilities.GetCharacterFromFontAsset(star, generatedSymbols, false,
                    FontStyles.Normal, FontWeight.Regular, out _, out _) == null) return primary;
                fallback = generatedSymbols;
            }
            scopedFont = Instantiate(primary);
            scopedFont.name = primary.name + " (Battle Symbols)";
            scopedFont.atlasPopulationMode = AtlasPopulationMode.Static;
            var list = primary.fallbackFontAssetTable;
            scopedFont.fallbackFontAssetTable = list == null ? new List<TMP_FontAsset>() : new List<TMP_FontAsset>(list);
            scopedFont.fallbackFontAssetTable.Add(fallback);
            return scopedFont;
        }

        private void OnDestroy()
        {
            if (scopedFont != null) Destroy(scopedFont);
            if (generatedSymbols == null) return;
            foreach (var atlas in generatedSymbols.atlasTextures)
                if (atlas != null) Destroy(atlas);
            Destroy(generatedSymbols.material);
            Destroy(generatedSymbols);
        }
    }

    // Gift previews are character sprites. Their transparent canvas can be many times
    // larger than the actual accessory. Fit the original sprite mesh and atlas UVs to the icon.
    internal sealed class InspectorGiftIcon : Image
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (sprite == null) return;
            var vertices = sprite.vertices;
            if (vertices.Length == 0) return;
            var min = vertices[0];
            var max = min;
            for (int i = 1; i < vertices.Length; i++)
            {
                min = Vector2.Min(min, vertices[i]);
                max = Vector2.Max(max, vertices[i]);
            }
            Vector2 size = max - min;
            if (size.x <= 0 || size.y <= 0) return;
            Vector2 center = (min + max) / 2;
            Rect rect = GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width / size.x, rect.height / size.y);
            var uvs = sprite.uv;
            var triangles = sprite.triangles;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 position = rect.center + (vertices[i] - center) * scale;
                mesh.AddVert(position, color, uvs[i]);
            }
            for (int i = 0; i < triangles.Length; i += 3)
                mesh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
        }
    }
}
