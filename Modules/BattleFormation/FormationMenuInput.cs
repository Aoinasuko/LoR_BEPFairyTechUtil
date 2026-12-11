using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPSaveBattleFormation
{
    internal sealed partial class FormationMenu
    {
        private Transform deckNameSkin;
        private static readonly Color EditCyan = new Color32(34, 255, 228, 255);

        private TMP_InputField CreateNameField(Transform row)
        {
            const float width = 675, height = 43, textWidth = width - 70;
            if (!deckNameSkin)
                deckNameSkin = controller.GetUIPanel(UIPanelType.Page).GetComponentInChildren<UIDeckInfoPopup>(true).transform;

            var rect = Box(row, "Formation name", 122, 6, width, height);
            rect.gameObject.SetActive(false);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, .78f);

            // The library deck editor places a patterned panel beneath its nine-sliced
            // name frame. Tile its pattern to preserve the lattice on our wider field.
            var clipped = Box(rect, "Pattern area", 3, 2, width - 6, height - 4);
            clipped.gameObject.AddComponent<RectMask2D>();
            var pattern = NameArt(clipped, "[Image]NameBg", 0, -9, width - 6, height + 18);
            pattern.type = Image.Type.Tiled;
            pattern.pixelsPerUnitMultiplier *= 80 / height;
            var frame = NameArt(rect, "[Image]NameEdit", 0, 0, width, height);
            frame.pixelsPerUnitMultiplier *= 80 / height;
            var quill = NameArt(rect, "[Image]NameEdit/[Button]ApplyNameButton", width - 50, 0, height, height);
            quill.color = EditCyan;
            quill.preserveAspect = true;

            var viewport = Box(rect, "Text area", 14, 2, textWidth, height - 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hint = Label(viewport, L10n.Get("NameHint"), 0, 0, textWidth, height - 4, 24, Muted);
            hint.fontStyle = FontStyles.Italic;
            var text = Label(viewport, "", 0, 0, textWidth, height - 4, 26, Paper);
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;

            // All artwork, including the quill, passes pointer events to this field.
            // Each row owns its input and has no callbacks from the native deck editor.
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = hit;
            input.transition = Selectable.Transition.None;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = hint;
            input.fontAsset = text.font;
            input.richText = false;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = FormationController.MaxNameLength;
            input.customCaretColor = true;
            input.caretColor = EditCyan;
            input.caretWidth = 2;
            input.selectionColor = new Color(EditCyan.r, EditCyan.g, EditCyan.b, .28f);
            input.onSelect.AddListener(_ => text.color = EditCyan);
            input.onDeselect.AddListener(_ => text.color = Paper);
            rect.gameObject.SetActive(true);
            return input;
        }

        private Image NameArt(Transform parent, string path, float x, float y, float width, float height)
        {
            var source = deckNameSkin.Find(path).GetComponent<Image>();
            var art = Box(parent, source.name, x, y, width, height).gameObject.AddComponent<Image>();
            art.sprite = source.sprite;
            art.type = source.type;
            art.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            art.color = source.color;
            art.raycastTarget = false;
            return art;
        }
    }
}
