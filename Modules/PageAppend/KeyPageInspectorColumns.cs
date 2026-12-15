using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class KeyPageInspector
    {
        private void BuildStats(RectTransform area, BookModel book)
        {
            float width = area.rect.width;
            float height = area.rect.height;
            float rowHeight = Mathf.Min(48f, height * .055f);
            float portraitHeight = Mathf.Max(0, height - 12 * rowHeight - 44);
            var image = Box(area, "Key Page portrait", 12, 2, width - 24, portraitHeight).gameObject.AddComponent<Image>();
            // Image.preserveAspect fits against the RectTransform's pivot. A top-left pivot
            // pins narrow character illustrations to the outer edge of the column.
            image.rectTransform.pivot = new Vector2(.5f, .5f);
            image.rectTransform.sizeDelta = new Vector2(width - 24, portraitHeight);
            image.rectTransform.anchoredPosition = new Vector2(width / 2, -2 - portraitHeight / 2);
            image.sprite = book.GetThumbSprite() ?? book.bookIcon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = image.sprite != null;

            float y = portraitHeight + 10;
            var icons = UISpriteDataManager.instance;
            var preview = ((UIEquipPageInventoryPanel)UI.UIController.Instance.GetUIPanel(UIPanelType.ItemList)).EquipPagePreviewPanel;
            var nativeStats = preview.GetComponentInChildren<UICharacterStatInfoPanel>(true);
            // The native Light graphic belongs to the stat panel rather than the icon dictionary.
            var lightIcon = nativeStats?.playpointText?.transform.parent?.GetComponent<Image>()?.sprite;
            var owner = book.owner ?? book.basicBookOwner;
            bool equipped = owner?.bookItem == book;
            AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(UIBookStatsIconType.HP)?.icon,
                TextDataModel.GetText("ui_ability_hp"), (equipped ? owner.MaxHp : book.HP).ToString());
            AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(UIBookStatsIconType.Break)?.icon,
                TextDataModel.GetText("ui_ability_break"), (equipped ? owner.Break : book.Break).ToString());
            AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(UIBookStatsIconType.SpeedDice)?.icon,
                TextDataModel.GetText("ui_ability_speeddice"), book.GetSpeedDiceText());
            AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(UIBookStatsIconType.SpeedDice)?.icon,
                TextDataModel.GetText("ui_ability_speeddicenumber"), book.SpeedDiceNum.ToString());
            AddStat(area, ref y, rowHeight, lightIcon, L10n.Get("InspectBaseLight"),
                book.GetStartPlayPoint() + " / " + book.GetMaxPlayPoint());
            AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(UIBookStatsIconType.SoulCard)?.icon,
                L10n.Get("InspectOpeningHand"), book.GetStartDraw().ToString());
            Skin(area, "[Script]RightPanel/[Image]Frame", 8, y + 6, width - 16, 4);
            y += 18;
            foreach (bool stagger in new[] { false, true })
            {
                var resistIcons = stagger
                    ? new[] { UIBookStatsIconType.BRSlash, UIBookStatsIconType.BRPenetrate, UIBookStatsIconType.BRHit }
                    : new[] { UIBookStatsIconType.ResistSlash, UIBookStatsIconType.ResistPenetrate, UIBookStatsIconType.ResistHit };
                var types = new[] { BehaviourDetail.Slash, BehaviourDetail.Penetrate, BehaviourDetail.Hit };
                var originals = stagger ? new[] { book.sBpResist, book.pBpResist, book.hBpResist }
                    : new[] { book.sHpResist, book.pHpResist, book.hHpResist };
                for (int i = 0; i < types.Length; i++)
                {
                    var type = types[i];
                    string key = (stagger ? "ui_resistance_break_" : "ui_resistance_") + type.ToString().ToLowerInvariant();
                    var resistance = stagger ? book.GetResistBP(type) : book.GetResistHP(type);
                    string rating = stagger ? book.GetResistBP_Text(type, resistance) : book.GetResistHP_Text(type, resistance);
                    string multiplier = BookModel.GetResistRate(resistance).ToString("0.0##", CultureInfo.InvariantCulture);
                    var value = AddStat(area, ref y, rowHeight, icons.GetBookStatsIcon(resistIcons[i])?.icon,
                        TextDataModel.GetText(key), L10n.Format("InspectResistance", rating, multiplier));
                    if (resistance > originals[i]) value.color = new Color32(73, 169, 255, 255);
                    if (resistance < originals[i]) value.color = new Color32(255, 87, 87, 255);
                }
            }
        }

        private TextMeshProUGUI AddStat(RectTransform area, ref float y, float h, Sprite sprite, string caption, string value)
        {
            float w = area.rect.width;
            float iconSize = Mathf.Min(36, h - 4);
            var icon = Box(area, caption, 12, y + (h - iconSize) / 2, iconSize, iconSize).gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.color = gold;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var number = Label(area, value, 0, y, w, h, 25, gold, TextAlignmentOptions.MidlineRight);
            float valueWidth = Mathf.Clamp(Mathf.Ceil(number.GetPreferredValues(value, Mathf.Infinity, Mathf.Infinity).x) + 5,
                w * .18f, w * .49f);
            float valueX = w - valueWidth - 10;
            number.rectTransform.anchoredPosition = new Vector2(valueX, -y);
            number.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, valueWidth);
            FitStatText(number, 15);
            float nameX = 20 + iconSize;
            var name = Label(area, caption, nameX, y, valueX - nameX - 6, h, 24, Paper);
            FitStatText(name, 15);
            y += h;
            return number;
        }

        private static void FitStatText(TextMeshProUGUI label, float minimum)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = minimum;
            label.enableAutoSizing = true;
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void BuildDeck(RectTransform area, BookModel book)
        {
            var scroll = ScrollArea(area, "Combat pages", 0, 0, area.rect.width, area.rect.height);
            var content = scroll.content;
            float width = area.rect.width - 18;
            float y = 8f;
            var pagePanel = UI.UIController.Instance.GetUIPanel(UIPanelType.Page);
            var template = pagePanel.GetComponentInChildren<UIEquipDeckCardSlot>(true);
            int decks = book.IsMultiDeck() && !book.IsFixedDeck() ? book.GetDeckAll_nocopy().Count : 1;
            float gridHeight = area.rect.height - (decks > 1 ? 44 : 0) - 12;
            for (int i = 0; i < decks; i++)
            {
                if (decks > 1)
                {
                    Label(content, L10n.Format("InspectDeckNumber", i + 1), 10, y, width - 20, 40, 25, gold);
                    y += 44;
                }
                var cards = decks == 1 ? book.GetCardListFromCurrentDeck() : book.GetCardListByIndex(i);
                if (cards.Count == 0)
                {
                    Label(content, L10n.Get("InspectDeckEmpty"), 12, y, width - 24, 64, 22, Muted, TextAlignmentOptions.Center);
                    y += 68;
                }
                else y = AddCardGrid(content, template, cards, width, gridHeight, y);
            }

            // CreateSoulCard grants only the first configured card for each Emotion Level.
            var grants = new List<DiceCardXmlInfo>();
            var levels = new List<int>();
            foreach (var byLevel in book.equipeffect.CardList.GroupBy(c => c.emotionLevel).OrderBy(g => g.Key))
            {
                var card = ItemXmlDataList.instance.GetCardItem(byLevel.First().cardId, true);
                if (card == null || card.isError) continue;
                grants.Add(card);
                levels.Add(byLevel.Key);
            }
            if (grants.Count > 0)
            {
                Label(content, L10n.Get("InspectGrantedPages"), 10, y, width - 20, 40, 25, gold);
                y = AddCardGrid(content, template, grants, width, gridHeight, y + 44, levels);
            }
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y);
            scroll.verticalNormalizedPosition = 1f;
        }

        private float AddCardGrid(RectTransform content, UIEquipDeckCardSlot template,
            List<DiceCardXmlInfo> cards, float width, float gridHeight, float y, List<int> levels = null)
        {
            const int columns = 3;
            float cellWidth = width / columns;
            // The visible face occupies only 92 x 136 units of the native 128 x 188 slot.
            float scale = Mathf.Min((cellWidth - 14) / 92f, (gridHeight / 3f - 12) / 136f);
            float faceHeight = 136 * scale;
            float rowHeight = faceHeight + 12 + (levels == null ? 0 : 26);
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                float x = i % columns * cellWidth;
                float top = y + i / columns * rowHeight;
                var slot = NativePageWidgets.CardFace(template, content, x + cellWidth / 2, top + 6 + faceHeight / 2, scale);
                slot.SetData(new DiceCardItemModel(card));
                slot.SetGrayScaleArtwork(false);
                NativeCardPreview.TitleOf(slot).gameObject.SetActive(false);
                if (levels != null)
                    Label(content, L10n.Format("InspectGrantedLevel", levels[i]), x + 2, top + faceHeight + 8,
                        cellWidth - 4, 26, 17, Muted, TextAlignmentOptions.Center);
            }
            return y + Mathf.CeilToInt(cards.Count / (float)columns) * rowHeight;
        }
    }
}
