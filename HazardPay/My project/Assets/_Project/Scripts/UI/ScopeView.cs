using HazardPay.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The Sniper Rifle's scope picture: a clear round view with a dark surround, a thin cross with thicker posts, and the
    /// zoom. The weapon decides when it is up (WeaponController.Scope); this only draws it, under the rest of the HUD.
    /// </summary>
    public class ScopeView
    {
        private const int TextureSize = 1024;
        /// <summary>Radius of the clear view, as a share of the screen height.</summary>
        private const float ClearRadius = 0.455f;
        private const float ThinLine = 2f, Post = 7f, Dot = 5f;
        /// <summary>Where the thin cross turns into the thick posts, as a share of the clear radius.</summary>
        private const float PostsFrom = 0.55f;
        private const float DarkLight = 0.12f;

        private static readonly Color Surround = new Color(0.02f, 0.025f, 0.025f, 1f);
        private static readonly Color DayLine = new Color(0.06f, 0.055f, 0.05f, 0.9f);
        private static Texture2D ring;

        private readonly VisualElement root, circle, left, right;
        private readonly VisualElement[] thin = new VisualElement[2], posts = new VisualElement[4];
        private readonly VisualElement dot;
        private readonly Label zoom;
        private float laidOutFor;

        public ScopeView(VisualElement parent)
        {
            root = Fill(Ui.El(parent));
            left = Bar();
            right = Bar();
            circle = Fill(Ui.El(root));
            circle.style.backgroundImage = Ring;
            for (int i = 0; i < thin.Length; i++) thin[i] = Line(DayLine);
            for (int i = 0; i < posts.Length; i++) posts[i] = Line(DayLine);
            dot = Line(Ui.Amber);
            zoom = Ui.Text(root, "");
            zoom.style.position = Position.Absolute;
            zoom.style.fontSize = 20f;
            zoom.style.color = Ui.Grey;
            root.Show(false);
        }

        public void Tick(bool allowed)
        {
            float shown = allowed ? WeaponController.ScopeShown : 0f;
            root.Show(shown > 0f);
            if (shown <= 0f) return;
            root.style.opacity = shown;
            LayOut();
            // A dark cross can't be seen at night: it glows faintly then.
            Color line = RenderSettings.ambientLight.maxColorComponent < DarkLight ? new Color(Ui.Amber.r, Ui.Amber.g, Ui.Amber.b, 0.5f) : DayLine;
            foreach (VisualElement e in thin) e.style.backgroundColor = line;
            foreach (VisualElement e in posts) e.style.backgroundColor = line;
            zoom.SetText($"{Mathf.RoundToInt(WeaponController.ScopeZoom)}x   ·   mouse wheel");
        }

        /// <summary>Everything is placed from the screen's height, so the view stays round on any screen shape.</summary>
        private void LayOut()
        {
            float w = root.layout.width, h = root.layout.height;
            if (float.IsNaN(w) || h < 1f || Mathf.Approximately(laidOutFor, w * 10000f + h)) return;
            laidOutFor = w * 10000f + h;
            float cx = w * 0.5f, cy = h * 0.5f, r = h * ClearRadius, inner = r * PostsFrom, side = Mathf.Max(0f, cx - cy);
            Place(circle, side, 0f, h, h);
            Place(left, 0f, 0f, side + 1f, h);
            Place(right, w - side - 1f, 0f, side + 1f, h);
            Place(thin[0], cx - inner, cy - ThinLine / 2f, inner * 2f, ThinLine);
            Place(thin[1], cx - ThinLine / 2f, cy - inner, ThinLine, inner * 2f);
            Place(posts[0], cx - r, cy - Post / 2f, r - inner, Post);
            Place(posts[1], cx + inner, cy - Post / 2f, r - inner, Post);
            Place(posts[2], cx - Post / 2f, cy - r, Post, r - inner);
            Place(posts[3], cx - Post / 2f, cy + inner, Post, r - inner);
            Place(dot, cx - Dot / 2f, cy - Dot / 2f, Dot, Dot);
            zoom.style.left = cx + r * 0.2f;
            zoom.style.top = cy + r * 0.72f;
        }

        private VisualElement Bar() => Line(Surround);

        private VisualElement Line(Color colour)
        {
            VisualElement e = Ui.El(root);
            e.style.position = Position.Absolute;
            e.style.backgroundColor = colour;
            return e;
        }

        private static VisualElement Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
            return e;
        }

        private static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.right = e.style.bottom = StyleKeyword.Auto;
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        /// <summary>Clear in the middle, a soft shadow towards the rim, then the dark surround.</summary>
        private static Texture2D Ring
        {
            get
            {
                if (ring != null) return ring;
                ring = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[TextureSize * TextureSize];
                float pixel = 1f / TextureSize;
                for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                {
                    float u = (x + 0.5f) * pixel - 0.5f, v = (y + 0.5f) * pixel - 0.5f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ClearRadius * 0.84f, ClearRadius, d)) * 0.6f;
                    float rim = Mathf.InverseLerp(ClearRadius - pixel, ClearRadius + pixel, d);
                    var c = Surround;
                    c.a = Mathf.Lerp(shade, 1f, rim);
                    px[y * TextureSize + x] = c;
                }
                ring.SetPixels32(px);
                ring.Apply(false, true);
                return ring;
            }
        }
    }
}
