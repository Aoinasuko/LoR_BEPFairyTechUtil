using System;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed class Story_ChapterSwitch : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerDownHandler, ISubmitHandler
    {
        private Button button;
        private GameObject focusFrame;
        private UICustomSelectable adjacent;
        private Selectable previousLeft;
        private Action<bool> input;

        internal void Bind(Button control, GameObject frame, UICustomSelectable chapterControl, Action<bool> onInput)
        {
            button = control;
            focusFrame = frame;
            adjacent = chapterControl;
            input = onInput;
            if (isActiveAndEnabled) Connect();
        }

        private void OnEnable() => Connect();

        private void Connect()
        {
            if (adjacent == null || adjacent.navigation.selectOnLeft == button) return;
            var row = adjacent.navigation;
            previousLeft = row.selectOnLeft;
            row.selectOnLeft = button;
            adjacent.navigation = row;
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnRight = adjacent, selectOnLeft = previousLeft,
                selectOnUp = row.selectOnUp, selectOnDown = row.selectOnDown
            };
        }

        private void OnDisable()
        {
            if (focusFrame != null) focusFrame.SetActive(false);
            if (adjacent == null || adjacent.navigation.selectOnLeft != button) return;
            var row = adjacent.navigation;
            row.selectOnLeft = previousLeft;
            adjacent.navigation = row;
        }

        public void OnSelect(BaseEventData data)
        {
            bool directional = !(data is PointerEventData);
            focusFrame.SetActive(directional);
            input(directional);
        }

        public void OnDeselect(BaseEventData data) => focusFrame.SetActive(false);
        public void OnSubmit(BaseEventData data) => input(true);
        public void OnPointerDown(PointerEventData data)
        {
            focusFrame.SetActive(false);
            input(false);
        }
    }
}
