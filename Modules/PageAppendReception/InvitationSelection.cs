using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;

namespace InscribedReceptions
{
    internal static class InvitationSelection
    {
        internal static InvitationNode Current(UIInvitationPanel panel)
        {
            if (panel == null || panel.CurrentApplyState != InvitationApply_State.Fixed ||
                panel.currentSelectedStorySlot == null || UI.UIController.Instance.CurrentUIPhase != UIPhase.Invitation)
                return null;
            var node = panel.currentSelectedStorySlot.GetComponent<InvitationNode>();
            return node != null && node.Stage == panel.CurrentStage ? node : null;
        }

        internal static bool IsShown(StageClassInfo stage)
        {
            if (stage == null || UI.UIController.Instance.CurrentUIPhase != UIPhase.Invitation) return false;
            var panel = (UIInvitationPanel)UI.UIController.Instance.GetUIPanel(UIPanelType.Invitation);
            return Current(panel)?.Stage == stage;
        }
    }

    [HarmonyPatch(typeof(UIStoryProgressIconSlot), "ClickMainIcon")]
    internal static class InvitationNodeClick
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIStoryProgressIconSlot __instance, UIStoryProgressPanel ___StoryProgressPanel)
        {
            // Select the challenge's single level immediately.
            if (__instance.GetComponent<InvitationNode>() != null && ___StoryProgressPanel.currentSlot == __instance &&
                __instance.currentSelectedLevelIndex < 0)
                __instance.OnPointerClickLevelIcon(0);
        }
    }

    [HarmonyPatch(typeof(UIInvitationRightMainPanel), "GetBookRecipe")]
    internal static class InvitationNodeRecipe
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIInvitationPanel ___invPanel, ref StageClassInfo __result)
        {
            var node = InvitationSelection.Current(___invPanel);
            // This invitation is selected on the map and costs no books.
            if (node != null) __result = node.Stage;
        }
    }

    [HarmonyPatch(typeof(UIInvitationRightMainPanel), "SetInvBookApplyState")]
    internal static class InvitationNodeFocus
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIInvitationRightMainPanel __instance, UIInvitationPanel ___invPanel, InvitationApply_State state)
        {
            if (state != InvitationApply_State.Fixed) return;
            var node = InvitationSelection.Current(___invPanel);
            if (node == null) return;
            var send = __instance.button_SendButton.selectable;
            __instance.SelectablePanel.ChildSelectable = send;
            if (UIControlManager.isControllerInput) UIControlManager.Instance.SelectSelectableForcely(send);
        }
    }

    [HarmonyPatch(typeof(UIInvitationRightMainPanel), "ConfirmSendInvitation")]
    internal static class InvitationChallengeStart
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(UIInvitationRightMainPanel __instance, UIInvitationPanel ___invPanel)
        {
            var node = InvitationSelection.Current(___invPanel);
            if (node == null) return true;
            __instance.confirmAreaRoot.SetActive(false);
            if (LibraryModel.Instance.PlayHistory.Start_TheBlueReverberationPrimaryBattle == 1) return false;
            if (!ChallengeRun.TryStart(out var error)) UIAlarmPopup.instance.SetAlarmText(error);
            else UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIInvitationRightMainPanel), "SetLowerIconData")]
    internal static class InvitationRecipient
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIInvitationRightMainPanel __instance, StageClassInfo stage, TextMeshProUGUI ___txt_receiverName)
        {
            if (!InvitationSelection.IsShown(stage)) return;
            ___txt_receiverName.text = Singleton<StageNameXmlList>.Instance.GetName(stage);
            __instance.LowerIcon.sprite = ChallengeArt.Icon().icon;
            __instance.LowerIcon.color = Color.white;
            __instance.LowerIcon.SetNativeSize();
            __instance.LowerIconGlow.enabled = false;
        }
    }

    [HarmonyPatch(typeof(UIInvitationStageInfoPanel), "SetData")]
    internal static class InvitationStageTitle
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIInvitationStageInfoPanel __instance, StageClassInfo stage, TextMeshProUGUI ___txt_enemyNametext)
        {
            if (!InvitationSelection.IsShown(stage)) return;
            ___txt_enemyNametext.text = Singleton<StageNameXmlList>.Instance.GetName(stage);
            __instance.img_enemyTitleIcon.sprite = ChallengeArt.Icon().icon;
            __instance.img_enemyTitleIcon.color = Color.white;
            __instance.img_enemyTitleIcon.SetNativeSize();
            __instance.img_enemyTitleIconBg.enabled = false;
        }
    }
}
