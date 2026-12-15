using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Void_Fade : MonoBehaviour
    {
        private (Graphic graphic, Color tint)[] parts;

        internal static Void_Fade Bind(Image face, bool active)
        {
            var fade = face.GetComponent<Void_Fade>();
            if (fade == null && active) fade = face.gameObject.AddComponent<Void_Fade>();
            // All native binders restore the new die's colors before calling us.
            if (fade != null) fade.enabled = active;
            return active ? fade : null;
        }

        internal void Tint(params (Graphic graphic, Color tint)[] graphics) => parts = graphics;

        private void LateUpdate()
        {
            if (parts == null) return;
            // Use the same phase when a queued die moves into the current roll slot.
            float level = .72f + .28f * Mathf.Cos(Time.unscaledTime * (2f * Mathf.PI / 1.45f));
            foreach (var (part, tint) in parts)
            {
                if (part == null) continue;
                var value = part is Image ? level : Mathf.Lerp(.32f, 1f, level);
                part.color = new Color(tint.r * value, tint.g * value, tint.b * value, part.color.a);
            }
        }
    }
}
