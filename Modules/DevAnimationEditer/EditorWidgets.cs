using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.DevAnimationEditer
{
    internal sealed partial class AnimationEditor
    {
        private static readonly Color Gold = new Color(.96f, .75f, .39f);
        private static readonly Color Paper = new Color(.95f, .9f, .8f);

        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static Image Line(Transform parent, float x, float y, float width, float height = 2)
        {
            var image = Box(parent, "Rule", x, y, width, height).gameObject.AddComponent<Image>();
            image.color = Gold;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h, float size)
        {
            var label = Box(parent, "Text", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.font = font.font;
            label.fontSharedMaterial = font.fontSharedMaterial;
            label.color = Paper;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .65f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.richText = false;
            label.text = value;
            return label;
        }

        private static void Frame(RectTransform rect, Image source)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = source.color;
            image.material = source.material;
            image.raycastTarget = false;
        }

        private TextMeshProUGUI Button(Transform parent, string value, float x, float y, float w, Action action,
            bool active = false, float height = 50)
        {
            var rect = Box(parent, value, x, y, w, height);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = new Color(.34f, .26f, .14f, .24f);
            Frame(Box(rect, "Background", 0, 0, w, height), background);
            var highlight = Box(rect, "Highlight", 0, 0, w, height);
            Frame(highlight, glow);
            highlight.gameObject.SetActive(active);
            var button = rect.gameObject.AddComponent<EditorButton>();
            button.Highlight = highlight.gameObject;
            button.Active = active;
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (UISoundManager.instance) UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                Run(action);
            });
            var text = Label(rect, value, 0, 0, w - 12, height - 4, 24);
            if (active) text.color = Gold;
            return text;
        }

        private static void Clear(ref RectTransform panel)
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
            panel = null;
        }

        private Action<string> filter;
        private Action<int> turnPage;
        private string query;
        private bool replaceQuery;

        private void KeyInput(EditorInput input)
        {
            if (input.Message == 0x20a) turnPage?.Invoke(input.Key < 0 ? 1 : -1);
            if (input.Message == 0x100)
            {
                if (input.Key == 27) Back();
                else if (input.Key == 33 || input.Key == 34) turnPage?.Invoke(input.Key == 33 ? -1 : 1);
                else if (input.Key == 32 && !modal) PlayPause();
            }
            if (input.Message != 0x102 || filter == null) return;
            char c = (char)input.Key;
            if (c == 1) { replaceQuery = true; return; }
            string next = replaceQuery ? "" : query;
            replaceQuery = false;
            if (c == '\b') next = next.Substring(0, Math.Max(0, next.Length - 1));
            else if (c == 22) next += (GUIUtility.systemCopyBuffer ?? "").Replace("\n", "").Replace("\r", "");
            else if (!char.IsControl(c)) next += c;
            else return;
            query = next.Length <= 48 ? next : next.Substring(0, 48);
            filter(query);
        }

        private void Dismiss()
        {
            Clear(ref modal);
            filter = null;
            turnPage = null;
            query = "";
            replaceQuery = false;
            surface.Repaint = true;
        }

        private void Dialog()
        {
            preview.Silence();
            playing = false;
            RefreshClock();
            Dismiss();
            modal = Box(board, "Dialog", 0, 0, 960, 960);
            modal.gameObject.AddComponent<Image>().color = new Color(.02f, .017f, .012f, 1f);
        }

        private void Confirm(string message, Action yes)
        {
            Dialog();
            Label(modal, message, 0, 53, 888, 90, 33);
            Button(modal, T("続ける", "Continue"), -151, -65, 255, () => { Dismiss(); yes(); });
            Button(modal, T("キャンセル", "Cancel"), 151, -65, 255, Dismiss);
        }

        private void Pick<TItem>(string heading, IList<TItem> items, Func<TItem,string> caption, Action<TItem> choose,
            string searchHint = null)
        {
            Dialog();
            Label(modal, heading, 0, 423, 900, 68, 30).color = Gold;
            Line(modal, 0, 380, 896);
            RectTransform rows = null;
            const int perPage = 10;
            int current = 0;
            var filtered = items;
            void Show(int page)
            {
                surface.Repaint = true;
                Clear(ref rows);
                rows = Box(modal, "Results", 0, 0, 960, 960);
                int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
                current = Mathf.Clamp(page, 0, pages - 1);
                for (int i = 0; i < perPage && current * perPage + i < filtered.Count; i++)
                {
                    var item = filtered[current * perPage + i];
                    Button(rows, caption(item), 0, 264 - 62 * i, 888, () => { Dismiss(); choose(item); });
                }
                Label(rows, $"{current + 1} / {pages}     ({filtered.Count})", 0, -349, 500, 46, 23);
                if (current > 0) Button(rows, T("前へ", "Previous"), -305, -411, 210, () => Show(current - 1));
                if (current + 1 < pages) Button(rows, T("次へ", "Next"), 305, -411, 210, () => Show(current + 1));
                Button(rows, T("戻る", "Back"), 0, -411, 210, Dismiss);
            }
            turnPage = delta => Show(current + delta);
            if (searchHint != null)
            {
                var box = Box(modal, "Search", -57, 336, 770, 50);
                box.gameObject.AddComponent<Image>().color = new Color(.19f, .15f, .11f);
                var text = Label(box, searchHint, 0, 0, 740, 46, 24);
                text.color = Gold;
                filter = value =>
                {
                    text.text = value.Length == 0 ? searchHint : value + " |";
                    filtered = items.Where(v => caption(v).IndexOf(value.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                    Show(0);
                };
                Button(modal, T("消去", "Clear"), 390, 336, 106, () => filter(query = ""));
            }
            Show(0);
        }
    }

    internal sealed class EditorButton : Button
    {
        internal GameObject Highlight;
        internal bool Active;

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (Highlight) Highlight.SetActive(true);
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            if (Highlight) Highlight.SetActive(Active);
        }
    }
}
