using System;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed class Story_StageDirectionalFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        private GameObject frame;
        private Action<bool> hover;
        private Action focus;
        private bool drawn;

        internal void Bind(UICustomSelectable target, Action<bool> onHover, Action onFocus)
        {
            frame = target.transform.Find("[Xbox]SelectablePanelHighlightFrame").gameObject;
            hover = onHover;
            focus = onFocus;
        }

        public void OnSelect(BaseEventData data)
        {
            // The PC build can navigate with the EventSystem while the game's
            // isControllerInput flag is false. Use the slot's own focus frame in that case.
            if (data is PointerEventData) return;
            focus?.Invoke();
            if (UIControlManager.isControllerInput) return;
            drawn = true;
            frame.SetActive(true);
            hover(true);
        }

        public void OnDeselect(BaseEventData data)
        {
            if (!drawn) return;
            drawn = false;
            frame.SetActive(false);
            hover(false);
        }

        private void OnDisable() => drawn = false;
    }
}
