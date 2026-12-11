using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class ExtendedHand_Frame : Image
    {
        // Neighbouring flat-top hexagons share part of their rectangular UI bounds.
        // Keep transparent corners from intercepting a click meant for a neighbour.
        public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var point))
                return false;
            var bounds = rectTransform.rect;
            point -= bounds.center;
            float x = Mathf.Abs(point.x) / bounds.width;
            float y = Mathf.Abs(point.y) / bounds.height;
            return y <= .5f && x + y * .5f <= .5f;
        }
    }
}
