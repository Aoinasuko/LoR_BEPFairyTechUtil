using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.Base
{
    // Gift previews are character sprites. Their transparent canvas can be many times
    // larger than the actual accessory. Fit the original sprite mesh and atlas UVs to the icon.
    internal sealed class BattleSymbolIcon : BaseMeshEffect
    {
        internal static Image Create(GameObject target)
        {
            var image = target.AddComponent<Image>();
            target.AddComponent<BattleSymbolIcon>();
            return image;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !(graphic is Image image) || image.sprite == null) return;
            var sprite = image.sprite;
            var vertices = sprite.vertices;
            if (vertices.Length == 0) return;
            var min = vertices[0];
            var max = min;
            for (int i = 1; i < vertices.Length; i++)
            {
                min = Vector2.Min(min, vertices[i]);
                max = Vector2.Max(max, vertices[i]);
            }
            Vector2 size = max - min;
            if (size.x <= 0 || size.y <= 0) return;
            Vector2 center = (min + max) / 2;
            Rect rect = image.GetPixelAdjustedRect();
            float scale = Mathf.Min(rect.width / size.x, rect.height / size.y);
            var uvs = sprite.uv;
            var triangles = sprite.triangles;
            mesh.Clear();
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 position = rect.center + (vertices[i] - center) * scale;
                mesh.AddVert(position, image.color, uvs[i]);
            }
            for (int i = 0; i < triangles.Length; i += 3)
                mesh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
        }
    }
}
