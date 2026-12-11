using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace InscribedReceptions
{
    internal static class ChallengeArt
    {
        private static UIIconManager.IconSet icon;

        internal static UIIconManager.IconSet Icon()
        {
            if (icon != null) return icon;
            var path = Path.Combine(Entry.ModDirectory, "ArtWork", "makaizou.png");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
                throw new InvalidDataException("Cannot decode " + path);
            texture.name = "Inscribed Receptions";
            texture.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            sprite.name = texture.name;
            icon = new UIIconManager.IconSet { type = Entry.PackageId, icon = sprite, iconGlow = sprite };
            return icon;
        }
    }

    internal sealed class InvitationNode : MonoBehaviour
    {
        private static readonly MethodInfo SetIcon = AccessTools.Method(typeof(UIStoryProgressIconSlot), "SetIcon");
        internal StageClassInfo Stage { get; private set; }
        internal UIStoryProgressIconSlot Slot { get; private set; }
        private TextMeshProUGUI caption;

        internal void Initialize(UIStoryProgressPanel panel)
        {
            Slot = GetComponent<UIStoryProgressIconSlot>();
            Slot.Initialized(panel);
            Slot.currentStory = UIStoryLine.None;
            // Cloning a native slot also copies references to its original story's lines.
            AccessTools.Field(typeof(UIStoryProgressIconSlot), "connectLineList").SetValue(Slot, new List<GameObject>());
            var go = new GameObject("Reception title", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            caption = go.AddComponent<TextMeshProUGUI>();
            caption.font = Slot.IconLevels[0].txt_iconContent.font;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 16;
            caption.fontSizeMax = 27;
            caption.richText = false;
            caption.raycastTarget = false;
            caption.alignment = TextAlignmentOptions.Center;
            var rect = caption.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(302, 66);
            rect.anchoredPosition = new Vector2(0, -106);
        }

        internal void Bind(StageClassInfo stage)
        {
            Stage = stage;
            name = "InscribedReception-" + stage.id.packageId + "-" + stage.id.id;
            Slot.SetSlotData(new List<StageClassInfo> { stage });
            SetIcon.Invoke(Slot, new object[] { ChallengeArt.Icon() });
            caption.text = stage.stageName + "\n" + ChallengeRun.Score;
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(caption, FontType.FONT_HEAD);
            caption.color = UIColorManager.Manager.GetUIColor(UIColor.Default);
        }
    }

    internal sealed class InvitationMap : MonoBehaviour
    {
        private InvitationNode node;
        private Selectable originalRight;

        internal void Refresh(UIStoryProgressPanel panel, UIStoryProgressIconSlot anchor)
        {
            var stage = LibraryModel.Instance.GetChapter() >= 7 ? ChallengeRun.Preview() : null;
            var navigation = anchor.Selectable.navigation;
            if (stage == null || stage.currentState == StoryState.Close)
            {
                if (node != null)
                {
                    node.gameObject.SetActive(false);
                    if (navigation.selectOnRight == node.Slot.Selectable)
                    {
                        navigation.selectOnRight = originalRight;
                        anchor.Selectable.navigation = navigation;
                    }
                }
                return;
            }
            if (node == null)
            {
                var clone = Instantiate(anchor, anchor.transform.parent, false);
                node = clone.gameObject.AddComponent<InvitationNode>();
                node.Initialize(panel);
            }
            node.gameObject.SetActive(true);
            node.Bind(stage);
            node.Slot.Rect.anchoredPosition = anchor.Rect.anchoredPosition + Vector2.right * 340f;
            if (navigation.selectOnRight != node.Slot.Selectable) originalRight = navigation.selectOnRight;
            navigation.selectOnRight = node.Slot.Selectable;
            anchor.Selectable.navigation = navigation;
            node.Slot.Selectable.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = anchor.Selectable,
                selectOnRight = originalRight
            };
        }
    }

    [HarmonyPatch(typeof(UIStoryProgressPanel), "SetStoryLine")]
    internal static class InvitationMapPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIStoryProgressPanel __instance, List<UIStoryProgressIconSlot> ___iconList)
        {
            var ui = UI.UIController.Instance;
            if (ui.CurrentUIPhase != UIPhase.Invitation) return;
            var invitation = (UIInvitationPanel)ui.GetUIPanel(UIPanelType.Invitation);
            if (invitation.InvCenterStoryPanel != __instance) return;
            var anchor = ___iconList.Find(slot => slot.currentStory == UIStoryLine.HanaAssociation);
            if (anchor == null) return;
            var map = __instance.GetComponent<InvitationMap>() ?? __instance.gameObject.AddComponent<InvitationMap>();
            map.Refresh(__instance, anchor);
        }
    }
}
