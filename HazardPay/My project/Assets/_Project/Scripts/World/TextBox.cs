using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The box a world text must stay inside (its local x/y, metres), recorded when it's made. For its first frames
    /// (and after every text change, see TextFit.Refit) it measures the text as actually rendered and shrinks it if it
    /// spills over: fonts differ in line height and spacing, so estimates alone aren't enough.
    /// </summary>
    public class TextBox : MonoBehaviour
    {
        public float Width;
        public float Height;
        /// <summary>Short texts don't grow beyond this (so a one-word sign isn't huge).</summary>
        public float MaxCharacterSize = 1f;

        private int checks = 4;
        private TextMesh text;
        private MeshRenderer meshRenderer;

        /// <summary>Measure again over the next frames (the text changed).</summary>
        public void Verify() => checks = 4;

        /// <summary>How big the text renders right now (local metres), or zero before it's generated.</summary>
        public Vector2 RenderedSize
        {
            get
            {
                if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
                if (meshRenderer == null) return Vector2.zero;
                Vector3 s = meshRenderer.localBounds.size;
                return new Vector2(s.x, s.y);
            }
        }

        private void LateUpdate()
        {
            if (checks <= 0) return;
            checks--;
            if (text == null) text = GetComponent<TextMesh>();
            Vector2 size = RenderedSize;
            if (text == null || size.x <= 0f || size.y <= 0f) return;
            float k = Mathf.Min(1f, Width / size.x, Height / size.y);
            if (k >= 0.999f) return;
            text.characterSize *= k * 0.97f;
            checks = 3; // measure again once it has regenerated
        }
    }
}
