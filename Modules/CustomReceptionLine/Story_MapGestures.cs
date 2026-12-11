using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.CustomReceptionLine
{
    // Native selectable and EventTrigger components consume their own pointer events.
    // Forward the map gestures from those child controls to the same native ScrollRect.
    internal sealed class Story_MapGestures : MonoBehaviour, IScrollHandler, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private Story_ScrollRect scroll;

        internal void Setup(Story_ScrollRect viewport) => scroll = viewport;
        public void OnScroll(PointerEventData data) => scroll.OnScroll(data);
        public void OnInitializePotentialDrag(PointerEventData data) => scroll.OnInitializePotentialDrag(data);
        public void OnBeginDrag(PointerEventData data) => scroll.OnBeginDrag(data);
        public void OnDrag(PointerEventData data) => scroll.OnDrag(data);
        public void OnEndDrag(PointerEventData data) => scroll.OnEndDrag(data);
    }
}
