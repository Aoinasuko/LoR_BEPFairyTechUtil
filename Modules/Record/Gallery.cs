using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BEPFTU.Record.RecordText;

namespace BEPFTU.Record
{
    public static class Gallery
    {
        public static void Open()
        {
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (!manager || manager.AllCheckOpen()) return;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            var prior = EventSystem.current?.currentSelectedGameObject;
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = new GameObject("BEPFTU.Record", typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)root.transform;
                rect.SetParent(panel.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                root.GetComponent<Image>().color = Color.black;
                root.AddComponent<GalleryWindow>().Build(panel, prior);
            }
            catch
            {
                manager.CloseUI(UIPopupType.Esc);
                throw;
            }
        }
    }

    internal sealed partial class GalleryWindow : MonoBehaviour
    {
        private const int PageSize = 5;
        private const string ButtonFrame = "[Script]CenterPanel/EquippedPageListPanel/[Rect]ApplyAndCancel/[Button]Apply/[Image]buttonImage";
        private const string TitleBand = "[Rect]LeftPanel/[Rect]Frames/[Mask]Image/[Image]TitleBg";
        private const string PanelFrame = "[Rect]LeftPanel/[Rect]Frames/[Rect]Lower/[Image]CenterFrame";
        private const string Rule = "[Script]RightPanel/[Image]Frame";
        private static Color Gold => UIColorManager.Manager.GetUIColor(UIColor.Default);
        private readonly List<Texture2D> thumbnails = new List<Texture2D>();
        private readonly Dictionary<string, Image> marks = new Dictionary<string, Image>();
        private GameObject nativeLayout, previousSelection;
        private bool layoutWasVisible;
        private RectTransform board, rows;
        private TextMeshProUGUI title, counter;
        private Button previous, next;
        private string[] files;
        private string selected;

        internal void Build(UIEscPanel panel, GameObject prior)
        {
            previousSelection = prior;
            nativeLayout = panel.buttons[0].transform.parent.gameObject;
            layoutWasVisible = nativeLayout.activeSelf;
            nativeLayout.SetActive(false);

            board = Box(transform, "Recordings", 0, 0, 1920, 1080);
            board.anchorMin = board.anchorMax = board.pivot = new Vector2(.5f, .5f);
            OnRectTransformDimensionsChange();
            Skin(board, "[Image]Bg", 0, 0, 1920, 1080);
            Skin(board, "[Image]TotalFrame", 96, 27, 1728, 1026);
            Skin(board, TitleBand, 179, 65, 418, 63);
            Label(board, T("録画一覧", "Recordings"), 194, 65, 370, 63, 44).color = Gold;
            title = Label(board, "", 660, 66, 850, 61, 33);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            ActionButton(board, T("戻る", "Back"), 1550, 68, 168, 56, Close);
            BuildPlayer();
            try
            {
                files = Directory.GetFiles(RecordingStore.Root, "*.mp4")
                    .Where(path => RecordedAt(path, out _))
                    .OrderByDescending(path => path, StringComparer.Ordinal).ToArray();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[BEPFTU.Record] " + error);
                message.text = T("録画一覧を読み込めません。", "Could not read the recordings folder.");
                return;
            }
            if (files.Length == 0)
            {
                message.text = T("保存した録画はありません。", "No recordings saved yet.");
                return;
            }
            int page = 0;
            previous = ActionButton(board, T("前へ", "Previous"), 183, 913, 139, 55, () => DrawPage(--page));
            next = ActionButton(board, T("次へ", "Next"), 465, 913, 139, 55, () => DrawPage(++page));
            counter = Label(board, "", 320, 913, 145, 55, 25);
            DrawPage(page);
            SelectFile(files[0]);
        }

        private static bool RecordedAt(string path, out DateTime date) =>
            DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), RecordingStore.NameFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        private void DrawPage(int page)
        {
            ClearPage();
            rows = Box(board, "Clips", 179, 160, 428, 730);
            int pages = (files.Length + PageSize - 1) / PageSize;
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            counter.text = $"{page + 1} / {pages}";
            for (int i = 0; i < PageSize && page * PageSize + i < files.Length; i++)
            {
                string path = files[page * PageSize + i];
                RecordedAt(path, out var date);
                var row = ActionButton(rows, "", 0, i * 147, 428, 132, () => SelectFile(path));
                var mark = Skin(row.transform, Rule, 2, 130, 424, 5);
                mark.enabled = path == selected;
                marks.Add(path, mark);
                DrawThumbnail(row.transform, path);
                Label(row.transform, date.ToString("yyyy-MM-dd"), 221, 25, 193, 39, 29).color = Gold;
                Label(row.transform, date.ToString("HH:mm:ss"), 221, 67, 193, 39, 27);
            }
        }

        private void DrawThumbnail(Transform row, string path)
        {
            string jpg = Path.ChangeExtension(path, ".jpg");
            if (!File.Exists(jpg)) return;
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(jpg), true)) throw new InvalidDataException(jpg);
                float scale = Mathf.Min(192f / texture.width, 108f / texture.height);
                float w = texture.width * scale, h = texture.height * scale;
                var image = Box(row, "Thumbnail", 113 - w / 2, 66 - h / 2, w, h).gameObject.AddComponent<RawImage>();
                image.raycastTarget = false;
                image.texture = texture;
                thumbnails.Add(texture);
            }
            catch (Exception error)
            {
                Destroy(texture);
                Debug.LogWarning("[BEPFTU.Record] " + error);
            }
        }

        private void ClearPage()
        {
            if (rows)
            {
                rows.gameObject.SetActive(false);
                Destroy(rows.gameObject);
            }
            foreach (var texture in thumbnails) Destroy(texture);
            thumbnails.Clear();
            marks.Clear();
        }

        private void SelectFile(string path)
        {
            if (selected == path && player) return;
            selected = path;
            foreach (var row in marks) row.Value.enabled = row.Key == path;
            RecordedAt(path, out var date);
            title.text = date.ToString("yyyy-MM-dd    HH:mm:ss");
            LoadVideo(path);
        }

        private static void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        private void OnDisable()
        {
            UnloadVideo();
            ClearPage();
            if (nativeLayout) nativeLayout.SetActive(layoutWasVisible);
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!board) return;
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920, size.y / 1080);
            if (scale > 0) board.localScale = new Vector3(scale, scale, 1);
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        // Use the library's passive attribution artwork without cloning any of its event handlers.
        private static Image Skin(Transform parent, string path, float x, float y, float width, float height)
        {
            var source = UIPassiveSuccessionPopup.Instance.transform.Find(path).GetComponent<Image>();
            var image = Box(parent, source.name, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.material = source.material;
            image.color = source.color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string caption, float x, float y, float w, float h, float size)
        {
            var text = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(text, FontType.FONT_BODY);
            text.text = caption;
            text.color = new Color32(241, 228, 205, 255);
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * .68f;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = text.raycastTarget = false;
            return text;
        }

        private static Button ActionButton(Transform parent, string caption, float x, float y, float w, float h, Action action)
        {
            var rect = Box(parent, "Action", x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            var frame = Skin(rect, ButtonFrame, 0, 0, w, h);
            frame.color = Color.white;
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = Gold;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 237, 168, 255);
            colors.disabledColor = new Color32(90, 82, 68, 255);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (!button.isActiveAndEnabled || UIAlarmPopup.instance.IsOpened()) return;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
            if (caption.Length > 0) Label(rect, caption, 9, 0, w - 18, h, 28);
            return button;
        }
    }
}
