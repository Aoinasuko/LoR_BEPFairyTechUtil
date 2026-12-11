using System;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPRaidBattle
{
    internal sealed class EmotionSwitchView : MonoBehaviour
    {
        private static EmotionSwitchView openView;
        private object preparedOffer;
        private object displayedOffer;
        private LevelUpUI ui;
        private RectTransform footer;
        private Button nativeHide;
        private Image floorIcon;
        private Image hiddenFloorIcon;
        private bool prepared;
        private bool hasBoth;
        private bool showingSub;
        private bool perFloor;
        private Action<bool> showCards;

        internal static EmotionOffer<T> CurrentPair<T>() where T : class
        {
            if (openView == null || !RaidBattle.Active || !RaidBattle.Locked) return null;
            return openView.displayedOffer as EmotionOffer<T>;
        }

        internal bool PreparingPair(bool ego)
        {
            return prepared && (ego ? preparedOffer is EmotionOffer<EmotionEgoXmlInfo> :
                preparedOffer is EmotionOffer<EmotionCardXmlInfo>);
        }

        internal static EmotionSwitchView For(LevelUpUI ui)
        {
            var view = ui.GetComponent<EmotionSwitchView>();
            if (view == null)
            {
                view = ui.gameObject.AddComponent<EmotionSwitchView>();
                view.ui = ui;
            }
            return view;
        }

        internal void Prepare(EmotionOffer<EmotionCardXmlInfo> offer)
        {
            Prepare(offer, useSub =>
            {
                var cards = useSub ? offer.Sub : offer.Main;
                for (int i = 0; i < ui.candidates.Length; i++)
                {
                    var slot = ui.candidates[i];
                    slot.gameObject.SetActive(i < cards.Count);
                    if (i < cards.Count) slot.Init(cards[i]);
                }
            });
        }

        internal void Prepare(EmotionOffer<EmotionEgoXmlInfo> offer)
        {
            Prepare(offer, useSub =>
            {
                var cards = useSub ? offer.Sub : offer.Main;
                for (int i = 0; i < ui.egoSlotList.Length; i++)
                {
                    var slot = ui.egoSlotList[i];
                    slot.gameObject.SetActive(i < cards.Count);
                    if (i < cards.Count) slot.SetEgoCardForPopup(cards[i]);
                }
            });
        }

        private void Prepare<T>(EmotionOffer<T> offer, Action<bool> redraw) where T : class
        {
            prepared = offer.Current.Count > 0;
            preparedOffer = offer.PerFloor && prepared ? offer : null;
            hasBoth = offer.HasBoth;
            showingSub = offer.ShowingSub;
            perFloor = offer.PerFloor;
            showCards = prepared ? redraw : null;
        }

        internal void OnOpen(GameObject frame, Image icon, Image hiddenIcon)
        {
            RestoreFooter();
            if (!prepared || !RaidBattle.Active)
            {
                preparedOffer = null;
                showCards = null;
                return;
            }
            prepared = false;
            displayedOffer = preparedOffer;
            preparedOffer = null;
            if (displayedOffer != null) openView = this;
            floorIcon = icon;
            hiddenFloorIcon = hiddenIcon;
            UpdateIcon();

            var original = frame.transform.Find("[Button]HideBtn");
            if (original == null) return;
            nativeHide = original.GetComponent<Button>();
            // The native Hide button is inside a rotated background, behind the cards.
            // This last sibling of the selection group draws over both cards and the emotion gauge.
            footer = (RectTransform)new GameObject("BepRaidRewardFooter", typeof(RectTransform)).transform;
            footer.SetParent(ui.cardSelectionGroup.transform, false);
            footer.anchorMin = footer.anchorMax = footer.pivot = new Vector2(0.5f, 0.5f);
            footer.anchoredPosition = Vector2.zero;
            footer.sizeDelta = ((RectTransform)ui.transform).rect.size;
            var hide = MakeButton("BepRaidBattleHide", 0);
            var button = MakeButton(perFloor ? "BepRaidRewardStep" : "BepRaidBattleSwitch", 1);
            // The Hide clone retains its serialized OnClickHide event. The switch needs a fresh one.
            button.onClick = new Button.ButtonClickedEvent();
            if (!perFloor) button.onClick.AddListener(Switch);
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            var loader = label.GetComponent<UITextDataLoader>();
            if (loader != null) loader.key = string.Empty;
            if (perFloor)
            {
                string step = !hasBoth ? "1/1" : showingSub ? "2/2" : "1/2";
                label.text = RaidText.Get(showingSub ? "SubStep" : "MainStep", step);
                // Keep the native frame as a status label, with no focus, click, or disabled tint.
                button.transition = Selectable.Transition.None;
                button.targetGraphic.raycastTarget = false;
            }
            else label.text = RaidText.Get("Switch");
            hide.interactable = true;
            button.interactable = !perFloor && hasBoth;
            nativeHide.gameObject.SetActive(false);
        }

        private Button MakeButton(string name, int row)
        {
            var button = Instantiate(nativeHide, footer, false);
            button.name = name;
            var rect = (RectTransform)button.transform;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            float height = footer.rect.height * 0.052f;
            rect.sizeDelta = new Vector2(footer.rect.width * 0.16f, height);
            // Leave the far-right column for the emotion percentages.
            rect.anchoredPosition = new Vector2(-footer.rect.width * 0.14f,
                footer.rect.height * 0.031f + row * (height + footer.rect.height * 0.008f));
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            var textRect = label.rectTransform;
            textRect.localScale = Vector3.one;
            textRect.localRotation = Quaternion.identity;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(5f, 0f);
            textRect.offsetMax = new Vector2(-5f, 0f);
            label.alignment = TextAlignmentOptions.Center;
            label.margin = Vector4.zero;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = height * 0.42f;
            label.fontSizeMax = height * 0.72f;
            label.raycastTarget = false;
            var controllerIcon = rect.Find("[Controller]Icon Selectable");
            if (controllerIcon != null) controllerIcon.gameObject.SetActive(false);
            return button;
        }

        internal void Close()
        {
            RestoreFooter();
            prepared = false;
            preparedOffer = null;
            showCards = null;
        }

        private void RestoreFooter()
        {
            if (openView == this) openView = null;
            displayedOffer = null;
            if (footer != null)
            {
                footer.gameObject.SetActive(false);
                Destroy(footer.gameObject);
                footer = null;
            }
            if (nativeHide != null)
            {
                nativeHide.gameObject.SetActive(true);
                nativeHide = null;
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(openView, this)) openView = null;
        }

        private void Switch()
        {
            if (perFloor || !hasBoth || showCards == null || !RaidBattle.Active || ui.selectedCard ||
                !ui.IsEnabled || !ui.cardSelectionGroup.interactable || !ui.cardSelectionGroup.blocksRaycasts) return;
            showingSub = !showingSub;
            showCards(showingSub);
            UpdateIcon();
            ui.SetFocus();
        }

        internal void UpdateIcon()
        {
            if (showCards == null || !RaidBattle.Active) return;
            var floor = showingSub ? RaidBattle.Sub : RaidBattle.Main;
            var sprite = UISpriteDataManager.instance._floorIconSet[(int)floor].icon;
            floorIcon.sprite = sprite;
            hiddenFloorIcon.sprite = sprite;
        }
    }

    [HarmonyPatch(typeof(LevelUpUI), "InitBase")]
    internal static class EmotionSwitchOpen
    {
        private static void Prefix(LevelUpUI __instance, bool isEgo, ref int selectedCount)
        {
            if (!RaidBattle.PerFloorRewards(isEgo)) return;
            var view = __instance.GetComponent<EmotionSwitchView>();
            if (view == null || !view.PreparingPair(isEgo)) return;
            // Vanilla uses the length of the picked-card history as a five-slot UI index.
            // Two picks per level can double the history; the indicator tracks the earned level.
            var team = Singleton<StageController>.Instance.GetCurrentStageFloorModel().team;
            int index = isEgo ? team.emotionLevel - team.egoSelectionPoint : team.currentSelectEmotionLevel - 1;
            selectedCount = Mathf.Clamp(index, 0, __instance._emotionLevels.Length - 1);
        }

        private static void Postfix(LevelUpUI __instance, bool isEgo, GameObject ___ob_AbnormalityLayout,
            GameObject ___ob_EgoLayout, Image ___FloorIconImage, Image ___ego_FloorIconImage, Image ___NeedSelectAb_FloorIconImage)
        {
            var view = __instance.GetComponent<EmotionSwitchView>();
            if (view != null)
                view.OnOpen(isEgo ? ___ob_EgoLayout : ___ob_AbnormalityLayout,
                    isEgo ? ___ego_FloorIconImage : ___FloorIconImage, ___NeedSelectAb_FloorIconImage);
        }
    }

    [HarmonyPatch(typeof(LevelUpUI), nameof(LevelUpUI.OnClickHide))]
    internal static class EmotionSwitchHide
    {
        private static void Postfix(LevelUpUI __instance)
        {
            var view = __instance.GetComponent<EmotionSwitchView>();
            if (view != null) view.UpdateIcon();
        }
    }

    [HarmonyPatch(typeof(LevelUpUI), nameof(LevelUpUI.SetRootCanvas))]
    internal static class EmotionSwitchClose
    {
        private static void Postfix(LevelUpUI __instance, bool enable)
        {
            if (enable) return;
            var view = __instance.GetComponent<EmotionSwitchView>();
            if (view != null) view.Close();
        }
    }
}
