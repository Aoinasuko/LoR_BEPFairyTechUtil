using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class CoreFusionWindow : PageWorkbenchPanel
    {
        private enum IngredientKind { Basis, Material, Legacy }
        private const int RowsPerPage = 6;
        private static CoreFusionWindow current;
        internal static bool IsOpen => current != null;
        private readonly Dictionary<TMP_FontAsset, TMP_FontAsset> fonts = new Dictionary<TMP_FontAsset, TMP_FontAsset>();
        private readonly List<LorId> selected = new List<LorId>();
        private readonly IngredientList[] lists = { new IngredientList(), new IngredientList(), new IngredientList() };
        private UI.UIController controller;
        private RectTransform sheet, panels, footer;
        private TextMeshProUGUI heading;
        private UIInvenEquipPageSlot bookTemplate;
        private UIEquipDeckCardSlot cardTemplate;
        private bool confirming, editing, forbidden;
        private int transfer = -1;
        private string status = "";
        private BookModel basis, material;
        private DiceCardXmlInfo legacy;
        private List<BookModel> books;
        private List<DiceCardXmlInfo> cards;
        internal static void Open(TMP_FontAsset nativeFont)
        {
            if (IsOpen) return;
            var ui = UI.UIController.Instance;
            ui.CallUIPhase(UIPhase.DUMMY);
            if (ui.CurrentUIPhase != UIPhase.DUMMY) return;
            var root = new GameObject("Core Page Fusion", typeof(RectTransform));
            root.transform.SetParent(ui.PanelRoot, false);
            Fill((RectTransform)root.transform);
            current = root.AddComponent<CoreFusionWindow>();
            current.controller = ui;
            try { current.Build(nativeFont); }
            catch { current.Close(); throw; }
        }

        private void Build(TMP_FontAsset nativeFont)
        {
            font = MenuWindow.WithJapaneseFallback(nativeFont, fonts);
            gold = UIColorManager.Manager.GetUIColor(UIColor.Default);
            skin = UIPassiveSuccessionPopup.Instance.transform;
            if (skin.parent.parent == transform.parent) transform.SetSiblingIndex(skin.parent.GetSiblingIndex());
            gameObject.AddComponent<Image>().color = Color.black;
            sheet = Box(transform, "Fusion workbench", 0, 0, 1920, 1080);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(.5f, .5f);
            Resize();
            Skin(sheet, "[Image]Bg", 0, 0, 1920, 1080);
            Skin(sheet, "[Image]TotalFrame", 99, 35, 1722, 1009);
            Skin(sheet, LeftFrames + "[Mask]Image/[Image]TitleBg", 148, 82, 534, 66);
            heading = Line(sheet, L10n.Get("FusionTitle"), 171, 81, 489, 65, 38, gold);
            bookTemplate = controller.GetUIPanel(UIPanelType.ItemList).GetComponentInChildren<UIInvenEquipPageSlot>(true);
            cardTemplate = controller.GetUIPanel(UIPanelType.Page).GetComponentInChildren<UIEquipDeckCardSlot>(true);
            ActiveControl = sheet.gameObject;
            controller.PhaseEnterEvent += OnPhase;
            L10n.LanguageChanged += OnLanguage;
            RefreshBooks();
            Draw();
            base.OnOpen();
        }

        private void RefreshBooks()
        {
            books = CoreFusionStore.Books().OrderByDescending(b => b.ClassInfo.Chapter)
                .ThenBy(b => b.GetName(), StringComparer.CurrentCulture).ThenBy(b => b.instanceId).ToList();
            RefreshLegacyMaterials();
        }

        private void RefreshLegacyMaterials()
        {
            cards = CoreFusionStore.LegacyMaterials(forbidden).OrderBy(c => c.Name, StringComparer.CurrentCulture).ToList();
            if (legacy != null)
            {
                var chosenId = legacy.id;
                legacy = cards.FirstOrDefault(card => card.id == chosenId);
            }
        }

        private void OnLanguage()
        {
            if (editing) RememberScroll();
            var setter = SingletonBehavior<LocalizedFontSetter>.Instance;
            if (setter != null) setter.SetLocalizedFont(heading, ExMenuActions.MenuFontType);
            font = MenuWindow.WithJapaneseFallback(heading.font, fonts);
            heading.font = font;
            heading.text = L10n.Get("FusionTitle");
            previewBook = null;
            previewCard = null;
            status = "";
            RefreshBooks();
            Draw();
        }

        private void OnRectTransformDimensionsChange() => Resize();
        private void Resize()
        {
            if (sheet == null) return;
            var size = ((RectTransform)transform).rect.size;
            var scale = Mathf.Min(size.x / 1920f, size.y / 1080f);
            if (scale > 0) sheet.localScale = Vector3.one * scale;
        }

        private void OnPhase(UIPhase phase)
        {
            if (phase != UIPhase.DUMMY) Release();
        }

        private void Release()
        {
            if (current != this) return;
            HideIngredientPreview();
            current = null;
            controller.PhaseEnterEvent -= OnPhase;
            L10n.LanguageChanged -= OnLanguage;
            base.OnClose();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (controller != null) controller.PhaseEnterEvent -= OnPhase;
            L10n.LanguageChanged -= OnLanguage;
            foreach (var copy in fonts.Values) Destroy(copy);
        }

        private void Close()
        {
            if (controller.CurrentUIPhase == UIPhase.DUMMY) controller.AbortUIPhase();
            if (current == this) Release();
        }

        internal static void HandleEscape()
        {
            if (!IsOpen) return;
            if (current.confirming) return;
            var input = EventSystem.current?.currentSelectedGameObject?.GetComponentInParent<TMP_InputField>();
            if (input != null && input.isFocused)
            {
                if (string.IsNullOrEmpty(Input.compositionString))
                {
                    input.DeactivateInputField();
                    EventSystem.current?.SetSelectedGameObject(null);
                }
            }
            else if (current.editing) current.BackToIngredients();
            else current.Close();
        }

        private void BackToIngredients()
        {
            RememberScroll();
            confirming = editing = false;
            status = "";
            RefreshLegacyMaterials();
            Draw();
        }

        private void Draw()
        {
            HideIngredientPreview();
            Retire(panels);
            Retire(footer);
            panels = Box(sheet, "Composition", 152, 151, 1616, 757);
            footer = Box(sheet, "Actions", 155, 921, 1610, 88);
            if (editing) DrawEditor();
            else DrawIngredients();
        }
        private RectTransform Column(RectTransform root, string name, string title, int x, int width)
        {
            var column = Box(root, name, x, 0, width, 757);
            Section(column, 0, 0, width, 757);
            Skin(column, LeftFrames + "[Mask]Image/[Image]TitleBg", 13, 10, width - 26, 49);
            Line(column, L10n.Get(title), 26, 7, width - 52, 53, 29, gold, TextAlignmentOptions.Center);
            return column;
        }

        private TextMeshProUGUI Line(Transform parent, string text, float x, float y, float w, float h, int size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = Label(parent, text, x, y, w, h, size, color, align);
            FitLine(label, 16);
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        private long Cost() => selectedPassiveCost + CoreFusionLore.Cost(legacy);

        private void Commit()
        {
            confirming = false;
            if (CoreFusionStore.TryCreateNamed(basis, material, transfer, selected, legacy, fusionName, forbidden, out var error))
            {
                status = L10n.Format("UiCreatedNotice", basis.GetName());
                basis = material = null;
                legacy = null;
                transfer = -1;
                editing = forbidden = false;
                selected.Clear();
                ResetEditor();
                foreach (var list in lists) { list.Query = ""; list.Page = 0; }
            }
            else status = error;
            RefreshBooks();
            Draw();
        }
    }
}
