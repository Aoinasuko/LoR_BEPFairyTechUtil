using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class ShopLockedAppearance : MonoBehaviour, IMaterialModifier
    {
        private static readonly int[] FontColors =
        {
            Shader.PropertyToID("_FaceColor"), Shader.PropertyToID("_OutlineColor"),
            Shader.PropertyToID("_UnderlayColor"), Shader.PropertyToID("_GlowColor")
        };
        private static Shader imageShader;
        private static readonly int Saturation = Shader.PropertyToID("_Sat");
        private static readonly int Brightness = Shader.PropertyToID("_Val");
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private Material source, copy;
        private bool font;

        internal static void Apply(RectTransform tile)
        {
            if (!imageShader) imageShader = Shader.Find("Custom/UI/Default-SoftMask-HSV");
            foreach (var graphic in tile.GetComponentsInChildren<Graphic>(true))
            {
                bool isText = graphic is TMP_Text || graphic is TMP_SubMeshUI;
                if (!isText && !(graphic is Image) && !(graphic is RawImage)) continue;
                graphic.color = Gray(graphic.color, .80f);
                if (graphic is TMP_Text text) text.enableVertexGradient = false;
                var appearance = graphic.gameObject.AddComponent<ShopLockedAppearance>();
                appearance.font = isText;
                graphic.SetMaterialDirty();
            }
        }

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!isActiveAndEnabled || !baseMaterial || (!font && !imageShader)) return baseMaterial;
            if (source == baseMaterial && copy) return copy;
            Release();
            source = baseMaterial;
            if (font)
            {
                copy = new Material(source);
                foreach (int property in FontColors)
                    if (copy.HasProperty(property)) copy.SetColor(property, Gray(copy.GetColor(property), 1f));
            }
            else
            {
                // The final native UI material includes the mask's stencil setup. Keep those
                // settings on the private copy and use the game's RectMask2D-aware HSV shader.
                copy = new Material(imageShader);
                copy.CopyPropertiesFromMaterial(source);
                copy.SetFloat(Saturation, 0f);
                copy.SetFloat(Brightness, 1f);
                copy.SetColor(Tint, Gray(copy.GetColor(Tint), 1f));
            }
            copy.hideFlags = HideFlags.DontSave;
            return copy;
        }

        private static Color Gray(Color color, float brightness)
        {
            float level = color.grayscale * brightness;
            return new Color(level, level, level, color.a);
        }

        private void Release()
        {
            if (copy) Destroy(copy);
            copy = source = null;
        }

        private void OnDisable() => Release();
    }
}
