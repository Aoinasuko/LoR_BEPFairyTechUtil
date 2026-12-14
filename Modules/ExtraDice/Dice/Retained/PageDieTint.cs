using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    // Unity copies the Image color when a populated page slot is instantiated.
    // Keep its original color on the same object so the copy can restore it too.
    internal sealed class PageDieTint : MonoBehaviour
    {
        [SerializeField] private Color original;
        [SerializeField] private bool applied;

        internal void Apply(Image icon, Color tint)
        {
            if (!applied) original = icon.color;
            applied = true;
            tint.a = icon.color.a;
            icon.color = tint;
        }

        internal void Restore(Image icon)
        {
            if (!applied) return;
            original.a = icon.color.a;
            icon.color = original;
            applied = false;
        }
    }
}
