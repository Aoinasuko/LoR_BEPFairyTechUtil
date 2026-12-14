using System.Collections.Generic;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.SwapLibrarian
{
    internal sealed class SwapDrag : MonoBehaviour
    {
        private const float HoldSeconds = .35f;
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private PointerEventData pointer;
        private UILibrarianCharacterListPanel panel;
        private UIPhase phase;
        private float pressedAt;
        private UnitDataModel source;
        private DragPreview preview;

        internal static SwapDrag Current { get; private set; }

        private void OnEnable()
        {
            panel = GetComponent<UILibrarianCharacterListPanel>();
            Current = this;
        }

        private void OnDisable()
        {
            Cancel();
            if (Current == this) Current = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Cancel();
        }

        internal bool Cancel()
        {
            if (source == null) return false;
            source = null;
            pointer = null;
            preview?.Close();
            preview = null;
            return true;
        }

        private bool Available()
        {
            var ui = UI.UIController.Instance;
            if (!ui || !ui.isActiveAndEnabled || !panel.IsActivated || !EventSystem.current) return false;
            switch (ui.CurrentUIPhase)
            {
                case UIPhase.Sephirah:
                case UIPhase.Librarian:
                case UIPhase.Librarian_CardList:
                case UIPhase.Main_ItemList:
                    break;
                default:
                    return false;
            }
            var popups = SingletonBehavior<UIPopupWindowManager>.Instance;
            return popups && !popups.AllCheckOpen() && !ui.AllCheckOpen() &&
                !UIAlarmPopup.instance.IsOpened() && !popups.mainTutorialMnager.IsOpenedTutorialPanel() &&
                !UIPassiveSuccessionPopup.Instance.isActiveAndEnabled && !UICustomizePopup.Instance.IsOpened() &&
                !UICardListDetailFilterPopup.Instance.IsOpened();
        }

        private GameObject Hit(Vector2 position)
        {
            if (pointer == null) pointer = new PointerEventData(EventSystem.current);
            pointer.position = position;
            EventSystem.current.RaycastAll(pointer, hits);
            var top = hits.Count == 0 ? null : hits[0].gameObject;
            hits.Clear();
            return top;
        }

        private UICharacterSlot Assistant(GameObject hit)
        {
            var slot = hit ? hit.GetComponentInParent<UICharacterSlot>() : null;
            if (!slot || slot._isEmptyslot || !slot.Selectable || !slot.Selectable.isActiveAndEnabled ||
                !slot.Selectable.IsInteractable() || !slot.transform.IsChildOf(panel.transform) ||
                slot._unitData?.OwnerSephirah != UI.UIController.Instance.CurrentSephirah) return null;
            return LibrarianSwap.CanDrag(slot._unitData) ? slot : null;
        }

        internal bool TryPress(Vector2 position)
        {
            // Either Update can run first on the press frame.
            if (source != null) return true;
            if (!Available()) return false;
            var slot = Assistant(Hit(position));
            if (!slot) return false;
            source = slot._unitData;
            phase = UI.UIController.Instance.CurrentUIPhase;
            pressedAt = Time.unscaledTime;
            return true;
        }

        private void Update()
        {
            if (source == null && (!Input.GetMouseButtonDown(1) || !TryPress(Input.mousePosition))) return;
            if (Input.GetMouseButtonDown(0)) { Cancel(); return; }
            Vector2 position = Input.mousePosition;
            bool up = Input.GetMouseButtonUp(1);
            var ui = UI.UIController.Instance;
            if ((!Input.GetMouseButton(1) && !up) || !Available() || ui.CurrentUIPhase != phase)
            {
                Cancel();
                return;
            }

            var hit = Hit(position);
            var slot = Assistant(hit);
            if (preview == null)
            {
                if (up)
                {
                    Cancel();
                    if (Time.unscaledTime - pressedAt < HoldSeconds) panel.OnCancel();
                    return;
                }
                if (!slot || slot._unitData != source) { Cancel(); return; }
                if (Time.unscaledTime - pressedAt < HoldSeconds) return;
                preview = new DragPreview(slot);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            }

            // The same five slot objects are rebound on every floor change.
            // Keep the grabbed unit itself and resolve the drop from the latest hit.
            var target = slot && slot._unitData != source ? slot._unitData : null;
            if (up)
            {
                var grabbed = source;
                Cancel();
                if (target == null) return;
                if (!LibrarianSwap.TrySwap(grabbed, target))
                {
                    UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Cancel);
                    return;
                }
                panel.SetLibrarianCharacterListPanel_Default(ui.CurrentSephirah);
                if (phase != UIPhase.Sephirah) slot.OnSelect();
                UISoundManager.instance.PlayEffectSound(UISoundType.Dice_Click);
                return;
            }
            preview.Move(position, target);
            if (hit && !slot) HoverFloor(hit);
        }

        private static void HoverFloor(GameObject hit)
        {
            var ui = UI.UIController.Instance;
            var tab = hit.GetComponentInParent<UISephirahSelectionButton>();
            var floor = hit.GetComponentInParent<UISephirahFloor>();
            var selectable = hit.GetComponentInParent<UICustomSelectable>();
            if (!selectable || !selectable.isActiveAndEnabled || !selectable.IsInteractable()) return;
            var next = tab ? tab.Sephirah : floor ? floor.sephirah : SephirahType.None;
            if (next == SephirahType.None || next == ui.CurrentSephirah ||
                !LibraryModel.Instance.IsOpenedSephirah(next) || LibraryModel.Instance.GetFloor(next) == null) return;
            ui.SetCurrentSephirah(next);
        }
    }
}
