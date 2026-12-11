using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class KeyPageInspector : MonoBehaviour
    {
        private const string LeftFrame = "[Rect]LeftPanel/[Rect]Frames/[Rect]Lower/";
        private const string ButtonArt = "[Script]CenterPanel/EquippedPageListPanel/[Rect]ApplyAndCancel/[Button]Apply/";
        private const float ColumnGap = 14;
        private static readonly Color Paper = new Color32(243, 228, 202, 255);
        private static readonly Color Muted = new Color32(190, 179, 159, 255);
        private static KeyPageInspector current;
        internal static bool IsOpen => current != null;

        private BookModel book;
        private Transform skin;
        private Canvas canvas;
        private UI.UIController controller;
        private RectTransform sheet;
        private RectTransform overview;
        private RectTransform passiveGroups;
        private bool viewingGroups;
        private TextMeshProUGUI pageTitle, navigationText;
        private GameObject previousSelection;
        private TMP_FontAsset font;
        private Color gold;
        private readonly Dictionary<TMP_FontAsset, TMP_FontAsset> fonts = new Dictionary<TMP_FontAsset, TMP_FontAsset>();
        private int lastWidth, lastHeight;

        internal static void Open(BookModel book)
        {
            if (IsOpen || book?.ClassInfo == null || UIPassiveSuccessionPopup.Instance == null) return;
            var root = new GameObject("KeyPageInspector", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            current = root.AddComponent<KeyPageInspector>();
            try
            {
                current.book = book;
                current.skin = UIPassiveSuccessionPopup.Instance.transform;
                current.controller = UI.UIController.Instance;
                current.canvas = root.GetComponent<Canvas>();
                current.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                current.canvas.sortingOrder = 32760;
                root.AddComponent<Image>().color = Color.black;
                current.previousSelection = EventSystem.current?.currentSelectedGameObject;
                current.controller.PhaseEnterEvent += current.OnPhaseChanged;
                L10n.LanguageChanged += current.Draw;
                current.Draw();
            }
            catch
            {
                Close();
                throw;
            }
        }

        internal static void Close()
        {
            if (!IsOpen) return;
            var old = current;
            current = null;
            old.gameObject.SetActive(false);
            if (old.previousSelection != null && old.previousSelection.activeInHierarchy)
                EventSystem.current?.SetSelectedGameObject(old.previousSelection);
            Destroy(old.gameObject);
        }

        private void OnPhaseChanged(UIPhase phase)
        {
            if (current != this) return;
            previousSelection = null;
            Close();
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (controller != null) controller.PhaseEnterEvent -= OnPhaseChanged;
            L10n.LanguageChanged -= Draw;
            foreach (var copy in fonts.Values) Destroy(copy);
        }

        private void LateUpdate()
        {
            if (lastWidth != Screen.width || lastHeight != Screen.height) Draw();
        }

        private static Color EmblemColor(BookXmlInfo info)
        {
            if (CoreFusionStore.IsForbidden(info)) return ForbiddenPageStyle.Red;
            var type = info.GetType();
            // The provider keys its palette by the rarity author's package and numeric rarity.
            // The same number can mean a different color on a book from another package.
            if (info.Rarity > Rarity.Unique && type.FullName == "CustomRarityUtil.Xml.BookXmlInfoWrapper")
            {
                var package = type.GetField("RarityPackageId")?.GetValue(info) as string;
                var list = type.Assembly.GetType("CustomRarityUtil.Xml.CardRarityXmlList");
                var registry = list?.BaseType?.GetProperty("Instance")?.GetValue(null, null);
                var getRarity = list?.GetMethod("GetCardRarityXmlInfo", new[] { typeof(string), typeof(Rarity) });
                if (package != null && registry != null && getRarity != null)
                {
                    try
                    {
                        var definition = getRarity.Invoke(registry, new object[] { package, info.Rarity });
                        if (definition?.GetType().GetProperty("FrameColor")?.GetValue(definition, null) is Color color)
                            return color;
                    }
                    catch (TargetInvocationException error)
                    {
                        Debug.LogWarning("[PageAppend] Could not read key page rarity color for " + info.id + ": " + error.GetBaseException().Message);
                    }
                }
            }
            return UIColorManager.Manager.GetEquipRarityColor(info.Rarity);
        }

        private void Draw()
        {
            if (current != this) return;
            if (sheet != null)
            {
                sheet.gameObject.SetActive(false);
                Destroy(sheet.gameObject);
            }
            lastWidth = Mathf.Max(1, Screen.width);
            lastHeight = Mathf.Max(1, Screen.height);
            canvas.scaleFactor = Mathf.Min(lastWidth / 1920f, lastHeight / 1080f);
            float width = lastWidth / canvas.scaleFactor;
            float height = lastHeight / canvas.scaleFactor;
            sheet = Box(transform, "Key page details", 0, 0, width, height);
            gold = UIColorManager.Manager.GetUIColor(UIColor.Default);
            Skin(sheet, "[Image]Bg", 0, 0, width, height);
            Skin(sheet, "[Image]TotalFrame", 2, 2, width - 4, height - 4);

            // The native outer-frame sprite has transparent margins around its gold rim.
            float margin = width * .028f + 12;
            float insetY = height * .040f + 10;
            float closeX = width - margin - 238;
            float titleX = margin + 78;
            var title = pageTitle = Label(sheet, book.GetName(), titleX, insetY, closeX - titleX - 18, 60, 39, gold);
            var setter = SingletonBehavior<LocalizedFontSetter>.Instance;
            setter.SetLocalizedFont(title, FontType.FONT_BODY);
            font = MenuWindow.WithJapaneseFallback(title.font, fonts);
            title.font = font;
            title.enableWordWrapping = false;
            title.fontSizeMax = title.fontSize;
            title.fontSizeMin = 22;
            title.enableAutoSizing = true;
            title.overflowMode = TextOverflowModes.Ellipsis;
            var icon = Box(sheet, "Key page emblem", margin + 10, insetY + 3, 54, 54).gameObject.AddComponent<Image>();
            icon.sprite = book.bookIcon;
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = EmblemColor(book.ClassInfo);
            var close = Box(sheet, "Close", closeX, insetY + 3, 238, 54);
            var buttonFrame = Skin(close, ButtonArt + "[Image]buttonImage", 0, 0, 238, 54);
            buttonFrame.raycastTarget = true;
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = buttonFrame;
            closeButton.onClick.AddListener(() => { if (!BackToOverview()) Close(); });
            navigationText = Label(close, "", 10, 0, 218, 54, 23, Paper, TextAlignmentOptions.Center);

            float inside = width - margin * 2 - ColumnGap * 2;
            float statsWidth = inside * .254f;
            float passivesWidth = inside * .421f;
            float deckWidth = inside - statsWidth - passivesWidth;
            float top = insetY + 72;
            float columnHeight = height - top - insetY;
            float rightX = width - margin * 2 - deckWidth;
            float deckHeight = Mathf.Round((columnHeight - ColumnGap) * .60f);
            overview = Box(sheet, "Overview", margin, top, width - margin * 2, columnHeight);
            passiveGroups = null;
            BuildStats(Column(overview, "Stats", "InspectStats", 0, 0, statsWidth, columnHeight), book);
            BuildPassives(Column(overview, "Passives", "InspectOpenPassives", statsWidth + ColumnGap, 0, passivesWidth,
                columnHeight, () => SetPassiveView(true)), book);
            BuildDeck(Column(overview, "Deck", "InspectDeck", rightX, 0, deckWidth, deckHeight), book);
            BuildGifts(Column(overview, "Gifts", "InspectGifts", rightX, deckHeight + ColumnGap,
                deckWidth, columnHeight - deckHeight - ColumnGap), book);
            SetPassiveView(viewingGroups);
            EventSystem.current?.SetSelectedGameObject(UIControlManager.isControllerInput ? close.gameObject : null);
        }

        internal static bool BackToOverview()
        {
            if (!IsOpen || !current.viewingGroups) return false;
            current.SetPassiveView(false);
            return true;
        }

        private void SetPassiveView(bool open)
        {
            if (open && passiveGroups == null)
            {
                float height = overview.rect.height;
                float width = (overview.rect.width - 2 * ColumnGap) / 3f;
                passiveGroups = Box(sheet, "Passive groups", overview.anchoredPosition.x, -overview.anchoredPosition.y,
                    overview.rect.width, height);
                BuildPassives(Column(passiveGroups, "Core", "InspectCoreSkills", 0, 0, width, height), book, PassiveGroup.Core);
                BuildPassives(Column(passiveGroups, "Attributed", "InspectAttributedSkills", width + ColumnGap, 0,
                    width, height), book, PassiveGroup.Attributed);
                BuildPassives(Column(passiveGroups, "Extended", "InspectExtendedSkills", 2 * (width + ColumnGap), 0,
                    width, height), book, PassiveGroup.Extended);
            }
            viewingGroups = open;
            overview.gameObject.SetActive(!open);
            if (passiveGroups != null) passiveGroups.gameObject.SetActive(open);
            pageTitle.text = open ? L10n.Format("InspectPassiveListTitle", book.GetName()) : book.GetName();
            navigationText.text = L10n.Get(open ? "InspectListBack" : "InspectClose");
        }

        private RectTransform Column(RectTransform parent, string name, string title, float x, float y,
            float width, float height, UnityAction onClick = null)
        {
            var panel = Box(parent, name, x, y, width, height);
            Skin(panel, LeftFrame + "Image", 4, 4, width - 8, height - 8);
            Skin(panel, LeftFrame + "[Image]CenterFrame", 0, 0, width, height);
            Skin(panel, "[Rect]LeftPanel/[Rect]Frames/[Mask]Image/[Image]TitleBg", 13, 9, width - 26, 54);
            if (onClick != null)
            {
                float buttonWidth = Mathf.Min(400, width - 40);
                var face = Skin(panel, ButtonArt + "[Image]buttonImage", (width - buttonWidth) / 2, 10, buttonWidth, 52);
                face.raycastTarget = true;
                var button = panel.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                button.onClick.AddListener(onClick);
            }
            Label(panel, L10n.Get(title), 19, 11, width - 38, 50, 29, gold, TextAlignmentOptions.Center);
            var body = Box(panel, name + " body", 15, 65, width - 30, height - 82);
            body.gameObject.AddComponent<RectMask2D>();
            return body;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h) =>
            NativePageWidgets.Box(parent, name, x, y, w, h);

        private Image Skin(Transform parent, string path, float x, float y, float w, float h) =>
            NativePageWidgets.Skin(skin, parent, path, x, y, w, h);

        private TextMeshProUGUI Label(Transform parent, string text, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft) =>
            NativePageWidgets.Label(font, parent, text, x, y, w, h, size, color, align);

        internal static ScrollRect ScrollArea(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var root = Box(parent, name, x, y, w, h);
            var viewport = Box(root, "Viewport", 0, 0, w - 18, h);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48;
            scroll.viewport = viewport;
            scroll.content = Box(viewport, "Content", 0, 0, w - 18, h);
            var track = Box(root, "Scrollbar", w - 14, 0, 14, h);
            track.gameObject.AddComponent<Image>().color = new Color(.18f, .14f, .10f);
            var handle = Box(track, "Handle", 0, 0, 0, 0);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            var face = handle.gameObject.AddComponent<Image>();
            face.color = new Color(.76f, .58f, .32f);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.targetGraphic = face;
            bar.handleRect = handle;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }
    }
}
