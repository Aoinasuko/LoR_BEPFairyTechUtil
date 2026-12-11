using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed partial class Story_Invitation
    {
        private sealed class Reception_Node
        {
            internal readonly int first;
            internal RectTransform holder, closed, levels, line, unlockHint;
            internal UIStoryProgressIconSlot slot;
            internal UICustomSelectablePanel controls;
            internal readonly TextMeshProUGUI[] status;

            internal Reception_Node(int first, int count)
            {
                this.first = first;
                status = new TextMeshProUGUI[count];
            }
        }

        private Reception_Node[] receptions;
        private Reception_Node currentNode;
        private RectTransform stageDismiss;
        private Coroutine pendingFocus;
        private int hoveredStage = -1;
        private bool restoringNodeFocus;

        private bool StagesOpen => currentNode?.levels != null && currentNode.levels.gameObject.activeSelf;

        private void BuildStageDismissArea(RectTransform map)
        {
            stageDismiss = Box(map, "CloseStagesOnMap", 0, 0, 0, 0);
            Stretch(stageDismiss, Vector2.zero, Vector2.zero);
            var button = AddButton(stageDismiss, null, ToggleStages);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            BindStoryMapGestures(stageDismiss.gameObject);
        }

        private void BuildStages(RectTransform axis)
        {
            var original = Array.Find(panel.InvCenterStoryPanel.GetComponentsInChildren<UIStoryProgressIconSlot>(true),
                slot => slot.currentStory == UIStoryLine.Rats && !slot._ischapterIcon);
            receptions = new Reception_Node[line.Nodes.Count];
            for (int i = 0; i < receptions.Length; i++)
            {
                var definition = line.Nodes[i];
                string name = "Node" + (i + 1);
                receptions[i] = BuildReceptionNode(original, axis, name, definition);
                if (i > 0) ConnectNodes(axis, receptions[i - 1], receptions[i], name);
                if (definition.UnlockHint != null) BuildHint(receptions[i], definition.UnlockHint);
            }
            currentNode = receptions[0];
        }

        private void ConnectNodes(RectTransform axis, Reception_Node previous, Reception_Node node, string name)
        {
            var origin = NodeCenter(axis, previous);
            var end = NodeCenter(axis, node);
            var stem = chapterTitle.parent.Find("[Image]Line").GetComponent<Image>();
            node.line = Box(axis, name + "StoryLine", 0, 0, 3, Mathf.Max(0, Vector3.Distance(end, origin) - 116));
            node.line.localPosition = (origin + end) * .5f;
            var delta = end - origin;
            node.line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - 90f);
            var line = node.line.gameObject.AddComponent<Image>();
            line.color = stem.color;
            line.raycastTarget = false;
            node.line.SetSiblingIndex(previous.holder.GetSiblingIndex());
        }

        private static void BuildHint(Reception_Node node, string hintText)
        {
            var icon = (RectTransform)node.closed.Find("[Rect]Icon");
            var hintBox = node.unlockHint = Box(icon, "UnlockHint", 0, -115, 430, 88);
            var bg = hintBox.gameObject.AddComponent<Image>();
            bg.color = new Color(.035f, .032f, .026f, .96f);
            bg.raycastTarget = false;
            Art(hintBox,"Top",null,0,43,430,2,Ivory);
            Art(hintBox,"Bottom",null,0,-43,430,2,Ivory);
            var hint = Label(hintBox,"Text",hintText,0,0,406,76,24,Ivory);
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 18;
            hint.fontSizeMax = 24;
            hintBox.gameObject.SetActive(false);
        }

        private static Vector3 NodeCenter(RectTransform axis, Reception_Node node)
        {
            var icon = (RectTransform)node.closed.Find("[Rect]Icon");
            return axis.InverseTransformPoint(icon.TransformPoint(icon.rect.center));
        }

        private Reception_Node BuildReceptionNode(UIStoryProgressIconSlot original, RectTransform axis,
            string prefix, StoryNode definition)
        {
            int first = definition.First;
            var node = new Reception_Node(first, definition.Count);
            var holder = node.holder = Box(axis, prefix + "Slot", definition.Position.x, definition.Position.y, original.Rect.sizeDelta.x, original.Rect.sizeDelta.y);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(.5f, 0);
            // Configure the clone before Awake binds the native controls to the EventSystem.
            holder.gameObject.SetActive(false);
            var storyControls = node.controls = holder.gameObject.AddComponent<UICustomSelectablePanel>();
            storyControls.panelPosition = panel.InvCenterStoryPanel.SelectablePanel.panelPosition;
            storyControls.UIPhaseType = UIPhase.Invitation;
            storyControls.navigation = new Navigation { mode = Navigation.Mode.None };
            ResetStageEvents(storyControls);

            var storyNode = node.slot = Instantiate(original, holder, false);
            storyNode.gameObject.name = prefix + "StoryProgressIconSlot";
            storyNode.Rect.anchorMin = storyNode.Rect.anchorMax = storyNode.Rect.pivot = new Vector2(.5f, 0);
            storyNode.Rect.anchoredPosition = Vector2.zero;
            storyNode.Rect.localScale = Vector3.one;
            storyNode.Initialized(panel.InvCenterStoryPanel);
            var receptions = new List<StageClassInfo>();
            for (int i = 0; i < node.status.Length; i++)
                receptions.Add(line.GetStage(first + i));
            AccessTools.Field(typeof(UIStoryProgressIconSlot), "storyData").SetValue(storyNode, receptions);
            var closedGroup = node.closed = (RectTransform)storyNode.transform.Find("[Rect]Close");
            var stages = node.levels = (RectTransform)storyNode.transform.Find("[Rect]Open");
            stages.name = prefix + "Stages";

            // The original's large outside-click overlay covers neighbouring panels. Our
            // map already supplies a clipped dismiss area and the native viewport gestures.
            stages.Find("[Rect]Frame/[Image]RaycastTarget").gameObject.SetActive(false);
            closedGroup.GetComponent<Animator>().enabled = false;
            closedGroup.GetComponent<CanvasGroup>().alpha = 1;
            closedGroup.Find("[Image]highlighted (1)").gameObject.SetActive(false);
            var closedIcon = closedGroup.Find("[Rect]Icon");
            closedIcon.Find("[Image]Icon_Frame").gameObject.SetActive(false);
            closedIcon.Find("[Image]Icon_Frame (1)").gameObject.SetActive(false);
            foreach (var graphic in storyNode.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            // Keep the node and the map dismissal surface in the same GraphicRaycaster.
            // Otherwise Unity orders the original slot's nested raycasters separately
            // and can send a click on a visible numeral to the map behind it.
            // Disabled Canvas components still capture their children's renderer in this
            // Unity version. Remove the components on the inactive private clone before Awake.
            foreach (var raycaster in storyNode.GetComponentsInChildren<GraphicRaycaster>(true)) DestroyImmediate(raycaster);
            foreach (var canvas in storyNode.GetComponentsInChildren<Canvas>(true)) DestroyImmediate(canvas);
            foreach (var trigger in storyNode.GetComponentsInChildren<EventTrigger>(true)) trigger.triggers.Clear();

            BindStageControl(storyControls, storyNode.Selectable, prefix + "Reception", () => ToggleNode(node), on =>
            {
                storyNode.SetHighlighted(on);
                if (node.unlockHint != null)
                    node.unlockHint.gameObject.SetActive(on && !line.CanPlayStage(node.first));
            }, () =>
            {
                if (!restoringNodeFocus && OwnsInput) FocusStoryNode(storyNode.Rect);
            });
            var openedIcon = (RectTransform)stages.Find("[Rect]OpenIcon");
            openedIcon.name = "Close" + prefix + "Stages";
            var close = AddButton(openedIcon, openedIcon.Find("[Image]Icon_content").GetComponent<Image>(), () => ToggleNode(node));
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            BindStoryMapGestures(openedIcon.gameObject);

            for (int i = 0; i < storyNode.IconLevels.Length; i++)
            {
                var level = storyNode.IconLevels[i];
                level.root.SetActive(i < receptions.Count);
                if (i >= receptions.Count) continue;
                int index = first + i;
                var rect = (RectTransform)level.root.transform;
                BindStageControl(storyControls, level.selectable, prefix + "Stage" + level.txt_iconContent.text,
                    () => ToggleStage(index), on => HoverStage(index, on));
                var tutorial = level.img_iconFrame.transform.Find("[Image]TutorialhighlightFrame");
                if (tutorial != null) tutorial.gameObject.SetActive(false);
                node.status[i] = Label(rect, prefix + "StageStatus", null, 0, -51, 92, 29, 18, Ivory);
            }
            storyNode.gameObject.SetActive(true);
            holder.gameObject.SetActive(true);
            return node;
        }

        private static void ResetStageEvents(UICustomSelectable target)
        {
            // These UnityEvents are serialized with the original slot's invitations.
            target.SubmitEvent = new UnityEventBasedata();
            target.SelectEvent = new UnityEventBasedata();
            target.DeselectEvent = new UnityEventBasedata();
            target.CancelEvent = new UnityEventBasedata();
            target.XEvent = new UnityEventBasedata();
            target.YEvent = new UnityEventBasedata();
            target.ChildSelectable = null;
        }

        private void BindStageControl(UICustomSelectablePanel controls, UICustomSelectable target, string name,
            UnityAction submit, Action<bool> hover, Action focus = null)
        {
            target.name = name;
            target.parentSelectable = controls;
            target.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            ResetStageEvents(target);
            // Our cancel callback chooses the new focus after collapsing the slot.
            AccessTools.Field(typeof(UICustomSelectable), "CanelToParentEvent").SetValue(target, false);
            target.GetComponent<Image>().raycastTarget = true;
            target.interactable = true;
            BindStoryMapGestures(target.gameObject);
            target.gameObject.AddComponent<Story_StageDirectionalFocus>().Bind(target, hover, focus);
            target.SubmitEvent.AddListener(data =>
            {
                storyDirectionalInput = !(data is PointerEventData);
                submit();
            });
            target.SelectEvent.AddListener(data => hover(true));
            target.DeselectEvent.AddListener(data => hover(false));
            target.CancelEvent.AddListener(data =>
            {
                if (transition != null || !CanUseRoute()) return;
                if (StagesOpen) ToggleStages();
                else Switch(false);
            });
        }

        private void ToggleStages()
        {
            ToggleNode(currentNode);
        }

        private void ToggleNode(Reception_Node node)
        {
            if (transition != null || !CanUseRoute() || !line.CanPlayStage(node.first)) return;
            bool open = node != currentNode || !StagesOpen;
            currentNode = node;
            UISoundManager.instance.PlayEffectSound(open ? UISoundType.Ui_EnemyButton : UISoundType.Ui_Cancel);
            SetStagesOpen(open);
        }

        private void ShowStageNodes(bool returning)
        {
            var setIcon = AccessTools.Method(typeof(UIStoryProgressIconSlot), "SetIcon");
            currentNode = receptions[0];
            foreach (var node in receptions)
            {
                bool visible = line.IsNodeVisible(node.first);
                node.holder.gameObject.SetActive(visible);
                if (node.line != null) node.line.gameObject.SetActive(visible);
                if (!visible) continue;
                bool unlocked = line.CanPlayStage(node.first);
                setIcon.Invoke(node.slot, new object[] { unlocked
                    ? GetReceptionIcon(node.first) : UISpriteDataManager.instance._questionicon[0] });
                int offset = line.LastStartedStageIndex - node.first;
                if (returning && unlocked && offset >= 0 && offset < node.status.Length) currentNode = node;
            }
            SetStagesOpen(returning);
        }

        private UIIconManager.IconSet GetReceptionIcon(int index)
        {
            var sprites = UISpriteDataManager.instance;
            var stage = line.GetStage(index);
            var icon = sprites.GetStoryIcon(stage.storyType);
            if (icon != null && icon != sprites.GetStoryIcon("None") && icon.icon != null) return icon;
            return sprites.GetStoryIcon("Workshop");
        }

        private void SetStagesOpen(bool open)
        {
            hoveredStage = -1;
            foreach (var node in receptions)
            {
                UpdateNode(node, open && currentNode == node);
                if (node.unlockHint != null) node.unlockHint.gameObject.SetActive(false);
            }
            stageDismiss.gameObject.SetActive(open);
            start.parentSelectable = currentNode.controls;
            SetSelection(-1);
            if (pendingFocus != null) StopCoroutine(pendingFocus);
            pendingFocus = StartCoroutine(FocusAfterMapOpens(open));
        }

        private void UpdateNode(Reception_Node node, bool open)
        {
            node.closed.gameObject.SetActive(!open);
            node.levels.gameObject.SetActive(open);
            for (int i = 0; i < node.status.Length; i++)
            {
                int index = node.first + i;
                bool available = line.CanPlayStage(index);
                node.slot.IconLevels[i].selectable.interactable = available;
                var status = node.status[i];
                status.text = available ? StoryLine.Caption("接待済み", "Cleared") : StoryLine.Caption("未解放", "Locked");
                status.color = available ? Ivory : UIColorManager.Manager.GetUIColor(UIColor.Disabled);
                status.gameObject.SetActive(!available || line.HasCleared(index));
            }
            node.slot.SetHighlighted(false);
            node.controls.ChildSelectable = open ? node.slot.IconLevels[0].selectable : node.slot.Selectable;
        }

        private IEnumerator FocusAfterMapOpens(bool open)
        {
            // During return from a reception the normal invitation's OnOpen still has
            // a pending controller selection. Apply ours once the branch is on screen.
            yield return null;
            pendingFocus = null;
            var node = currentNode;
            var child = node.controls.ChildSelectable;
            if (!OwnsInput || !node.slot.isActiveAndEnabled || StagesOpen != open) yield break;
            if (open) FocusStoryNode(node.slot.Rect);
            ConnectStoryControls(child, open ? start : null);
            for (int i = 0; i < receptions.Length; i++)
            {
                var control = receptions[i].controls.ChildSelectable;
                var nav = control.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnDown = i == 0 ? (Selectable)storyReturn : receptions[i - 1].controls.ChildSelectable;
                nav.selectOnUp = i + 1 < receptions.Length && receptions[i + 1].holder.gameObject.activeSelf
                    ? receptions[i + 1].controls.ChildSelectable : null;
                control.navigation = nav;
            }
            if (open)
            {
                var previous = node.slot.IconLevels[0].selectable;
                for (int i = 1; i < node.status.Length; i++)
                {
                    var next = node.slot.IconLevels[i].selectable;
                    if (!next.interactable) break;
                    var row = previous.navigation;
                    row.selectOnRight = next;
                    previous.navigation = row;
                    next.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = previous,
                        selectOnRight = start, selectOnDown = child.navigation.selectOnDown,
                        selectOnUp = child.navigation.selectOnUp };
                    previous = next;
                }
                start.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = previous };
            }
            // Assigning the initial control must preserve the pan and zoom inherited from the chapter map.
            restoringNodeFocus = true;
            try
            {
                if (UIControlManager.isControllerInput)
                    UIControlManager.Instance.SelectSelectableForcely(child, true);
                else if (storyDirectionalInput && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(child.gameObject);
            }
            finally { restoringNodeFocus = false; }
        }

        private void ReleaseStoryNodeFocus()
        {
            if (pendingFocus != null) StopCoroutine(pendingFocus);
            pendingFocus = null;
            var ui = UI.UIController.Instance;
            if (ui == null || ui.CurrentUIPhase != UIPhase.Invitation ||
                panel == null || !panel.InvCenterStoryPanel.isActiveAndEnabled) return;
            if (EventSystem.current == null) return;
            var controls = UIControlManager.Instance;
            if (storyDirectionalInput || UIControlManager.isControllerInput || controls.GetCurrentSelectable() == null)
                controls.SelectSelectableForcely(storyDirectionalInput ? urbanMythControl : panel.InvCenterStoryPanel.SelectablePanel.ChildSelectable, true);
            if (storyDirectionalInput && entry != null && entry.IsActive())
                EventSystem.current.SetSelectedGameObject(entry.gameObject);
        }

        private void ToggleStage(int index)
        {
            if (!StagesOpen || transition != null || !CanUseRoute() || !line.CanPlayStage(index)) return;
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            SetSelection(selectedStage == index ? -1 : index);
            if (selectedStage >= 0) FocusStoryNode(currentNode.slot.Rect);
        }

        private void HoverStage(int index, bool on)
        {
            if (on) hoveredStage = index;
            else if (hoveredStage == index) hoveredStage = -1;
            if (StagesOpen) RefreshStageHighlights();
        }

        private void RefreshStageHighlights()
        {
            var node = currentNode;
            node.slot.currentSelectedLevelIndex = selectedStage >= 0 ? selectedStage - node.first : -1;
            for (int i = 0; i < node.status.Length; i++)
            {
                int index = node.first + i;
                var level = node.slot.IconLevels[i];
                bool selected = index == selectedStage;
                level.root.transform.localScale = Vector3.one * (selected ? 1.1f : 1f);
                var color = !level.selectable.interactable ? UIColor.Disabled :
                    selected || index == hoveredStage ? UIColor.Highlighted : UIColor.Default;
                node.slot.SetLevelUIColor(UIColorManager.Manager.GetUIColor(color), i);
                level.img_iconFrame.gameObject.SetActive(level.selectable.interactable && !selected && !line.HasCleared(index));
            }
        }
    }
}
