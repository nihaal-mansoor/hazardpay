using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// Reading a note: the sheet slides up into view, held slightly askew, in the typewriter font on stained paper.
    /// The world keeps going behind it (no pause, no cursor): E again, Esc, or walking away puts it down.
    /// </summary>
    public class NoteReader : MonoBehaviour
    {
        public static Note Reading { get; private set; }
        private static float openedAt, closedAt = -10f;
        private static Lore.Page lastPage;
        private static Texture2D paper;
        private static GUIStyle titleStyle, bodyStyle, signStyle;

        public static void Open(Note note)
        {
            Reading = note;
            lastPage = note.Page;
            Journal.NoteRead(note.Page);
            openedAt = Time.unscaledTime;
            Sfx.Play2D(Sfx.Harvest, 0.35f); // paper rustle
        }

        public static void Close()
        {
            if (Reading == null) return;
            Reading = null;
            closedAt = Time.unscaledTime;
            Sfx.Play2D(Sfx.Harvest, 0.25f);
        }

        private void Update()
        {
            if (Reading == null) return;
            GameManager gm = GameManager.Instance;
            bool away = gm == null || gm.Player == null || Reading == null ||
                        Vector3.Distance(gm.Player.transform.position, Reading.transform.position) > 3f;
            Keyboard kb = Keyboard.current;
            if (away || UIState.AnyMenuOpen || (kb != null && kb.escapeKey.wasPressedThisFrame) || !gm.Player.Health.IsAlive) Close();
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            float open = Reading != null ? Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.25f) : 1f - Mathf.Clamp01((Time.unscaledTime - closedAt) / 0.18f);
            if (open <= 0f) return;
            UiKit.Begin();
            EnsureStyles();
            GUI.depth = -5;

            float sw = Screen.width / UiKit.Scale, sh = Screen.height / UiKit.Scale;
            float e = 1f - (1f - open) * (1f - open);
            const float w = 560f, h = 720f;
            var r = new Rect(sw / 2f - w / 2f + 40f, sh / 2f - h / 2f + (1f - e) * 500f, w, h);

            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-2.2f, r.center * UiKit.Scale);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.35f * e);
            GUI.DrawTexture(new Rect(r.x + 10f, r.y + 14f, r.width, r.height), Texture2D.whiteTexture); // shadow
            GUI.color = new Color(1f, 1f, 1f, e);
            GUI.DrawTexture(r, paper);

            Lore.Page page = lastPage;
            var inner = new Rect(r.x + 52f, r.y + 58f, r.width - 104f, r.height - 116f);
            GUI.Label(new Rect(inner.x, inner.y, inner.width, 60f), page.Title, titleStyle);
            GUI.Label(new Rect(inner.x, inner.y + 70f, inner.width, inner.height - 140f), page.Body, bodyStyle);
            if (!string.IsNullOrEmpty(page.Signed))
                GUI.Label(new Rect(inner.x, inner.yMax - 60f, inner.width, 40f), page.Signed, signStyle);
            GUI.color = old;
            GUI.matrix = m;

            // How to put it down, out of the way.
            if (Reading != null)
            {
                UiKit.KeyChip(new Rect(sw / 2f - 70f, sh - 70f, 34f, 30f), "E");
                GUI.Label(new Rect(sw / 2f - 28f, sh - 70f, 200f, 30f), "Put down", UiKit.SmallBold);
            }
        }

        private static void EnsureStyles()
        {
            if (paper != null && titleStyle != null) return;
            Font f = WorldPalette.Instance != null && WorldPalette.Instance.paperFont != null ? WorldPalette.Instance.paperFont : null;
            Color ink = new Color(0.16f, 0.13f, 0.11f);
            titleStyle = new GUIStyle(GUI.skin.label) { font = f, fontSize = 28, wordWrap = true, alignment = TextAnchor.UpperLeft };
            titleStyle.normal.textColor = ink;
            bodyStyle = new GUIStyle(titleStyle) { fontSize = 21 };
            bodyStyle.normal.textColor = new Color(0.2f, 0.17f, 0.15f);
            signStyle = new GUIStyle(titleStyle) { fontSize = 20, alignment = TextAnchor.UpperRight };
            signStyle.normal.textColor = new Color(0.32f, 0.2f, 0.15f);
            paper = MakePaper();
        }

        /// <summary>Old office paper: off-white with grain, darker edges, a fold line, a coffee ring and a rust smear.</summary>
        private static Texture2D MakePaper()
        {
            const int W = 280, H = 360;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var baseCol = new Color(0.87f, 0.83f, 0.71f);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H;
                float grain = (Mathf.PerlinNoise(x * 0.35f, y * 0.35f) - 0.5f) * 0.05f + (Mathf.PerlinNoise(x * 0.03f + 7f, y * 0.03f) - 0.5f) * 0.08f;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float burn = Mathf.Clamp01(1f - edge / 0.06f) * 0.22f;
                float fold = Mathf.Abs(v - 0.52f) < 0.004f ? 0.06f : 0f;
                float ringD = Mathf.Abs(Vector2.Distance(new Vector2(u, v), new Vector2(0.78f, 0.2f)) - 0.08f);
                float ring = ringD < 0.006f ? 0.12f * (0.6f + Mathf.PerlinNoise(x * 0.2f, y * 0.2f) * 0.6f) : 0f;
                float smear = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u * 1.6f, v), new Vector2(0.2f, 0.88f)) / 0.12f) * 0.18f
                              * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                Color c = baseCol * (1f + grain - burn - fold - ring);
                c = Color.Lerp(c, new Color(0.45f, 0.2f, 0.1f), smear);
                c.a = 1f;
                px[y * W + x] = c;
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
