using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    // Multiply the rendered pixels' vertex color. Rarity, Banned frames, locked
    // states and hover highlights can still change their source colors normally.
    internal sealed class ExtendedHand_Tint : BaseMeshEffect
    {
        private Color factor = Color.white;

        internal void SetFactor(Color value)
        {
            if (factor == value) return;
            factor = value;
            enabled = value != Color.white;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.color = (Color)vertex.color * factor;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
