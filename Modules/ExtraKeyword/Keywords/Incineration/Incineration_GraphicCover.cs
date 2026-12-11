using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Incineration_GraphicCover : MonoBehaviour, IMaterialModifier
    {
        private static Material invisible;
        private Graphic graphic;
        private bool hidden;

        public Material GetModifiedMaterial(Material original)
        {
            if (!hidden) return original;
            if (invisible == null)
            {
                invisible = new Material(Graphic.defaultGraphicMaterial) { name = "B.E.P. hidden hand graphic" };
                invisible.SetInt("_ColorMask", 0);
            }
            return invisible;
        }

        internal void SetHidden(Graphic target, bool value)
        {
            graphic = target;
            hidden = value;
            graphic.SetMaterialDirty();
            if (graphic.isActiveAndEnabled) graphic.Rebuild(CanvasUpdate.PreRender);
        }

        internal void Reveal()
        {
            hidden = false;
            if (graphic != null) SetHidden(graphic, false);
        }
    }
}
