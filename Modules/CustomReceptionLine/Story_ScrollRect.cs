using UI;
using UnityEngine.EventSystems;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed class Story_ScrollRect : UICustomScrollRect
    {
        private UIStoryProgressPanel cameraController;
        private System.Func<bool> acceptsInput;
        private System.Action stopMotion;

        internal void Setup(UIStoryProgressPanel camera, System.Func<bool> accepts, System.Action stop)
        {
            cameraController = camera;
            acceptsInput = accepts;
            stopMotion = stop;
        }

        public override void OnScroll(PointerEventData data)
        {
            if (!acceptsInput()) return;
            stopMotion();
            cameraController.OnMouseWheel(data);
        }

        public override void OnBeginDrag(PointerEventData data)
        {
            if (!acceptsInput() || data.button == PointerEventData.InputButton.Right) return;
            stopMotion();
            data.eligibleForClick = false;
            base.OnBeginDrag(data);
        }

        public override void OnDrag(PointerEventData data)
        {
            if (acceptsInput()) base.OnDrag(data);
            else
            {
                base.OnEndDrag(data);
                StopMovement();
            }
        }
    }
}
