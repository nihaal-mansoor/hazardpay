using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The loading screen (reference: NOW LOADING over a greyscale still): a greyscale still of one of our sites, field
    /// notes about a creature you've met (never one you haven't), and Mr. Wick's candle burning down beside a thin bar.
    /// Shown while hosting or joining, and for the orbit → landing hand-off.
    /// </summary>
    public class LoadingScreen : UiScreen
    {
        public static bool IsShowing { get; private set; }
        public bool Active => IsShowing;

        private VisualElement still, barFill;
        private Label title, text, pct;
        private Candle candle;
        private float startedAt, duration;
        private bool connecting;
        private RunState lastState = RunState.Briefing;
        private float progress;

        protected override void Build(VisualElement root)
        {
            VisualElement black = Ui.El(root, "fill");
            black.style.backgroundColor = Color.black;
            still = Ui.El(root, "load-still");
            VisualElement shade = Ui.El(root, "fill");
            shade.style.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
            VisualElement v = Ui.El(root, "vignette");
            v.style.backgroundImage = UiTextures.Vignette;

            VisualElement notes = Ui.El(root, "load-notes");
            title = Ui.Text(notes, "", "load-title");
            text = Ui.Text(notes, "", "load-text");

            VisualElement corner = Ui.El(root, "load-corner");
            candle = new Candle();
            candle.AddToClassList("load-candle");
            corner.Add(candle);
            VisualElement col = Ui.El(corner, "load-col");
            Ui.Text(col, "NOW LOADING", "load-word");
            VisualElement bar = Ui.El(col, "load-bar");
            barFill = Ui.El(bar, "load-bar-fill");
            pct = Ui.Text(col, "0%", "load-pct");
        }

        /// <summary>Screenshots: show for this many seconds (0 hides it).</summary>
        public void Test(float seconds)
        {
            if (seconds <= 0f) { End(); return; }
            Begin(seconds, false);
        }

        public override void Tick() { }

        /// <summary>Called every frame by UiRoot, visible or not: decides when to show.</summary>
        public void TickAlways()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            NetSession session = NetSession.Instance;
            bool nowConnecting = session != null && session.State == NetSession.Status.Connecting && gm.State == RunState.Briefing;

            if (lastState == RunState.Orbit && gm.State == RunState.Landed) Begin(2.6f, false);
            lastState = gm.State;
            if (nowConnecting && !IsShowing) Begin(0f, true);

            if (!IsShowing) return;
            if (barFill == null || pct == null || candle == null) { IsShowing = false; return; } // stale static flag from an earlier play session
            float t = Time.unscaledTime - startedAt;
            if (connecting)
            {
                // Unknown length: creep towards 90% until the relay answers.
                progress = Mathf.Max(progress, 0.9f * (1f - Mathf.Exp(-t / 3f)));
                if (!nowConnecting)
                {
                    connecting = false;
                    duration = t + 0.5f;
                }
            }
            if (!connecting)
            {
                float k = duration > 0f ? Mathf.Clamp01(t / duration) : 1f;
                progress = Mathf.Max(progress, Mathf.SmoothStep(0f, 1f, k));
                if (t >= duration) { End(); return; }
            }
            barFill.style.width = Length.Percent(progress * 100f);
            pct.SetText($"{Mathf.RoundToInt(progress * 100f)}%");
            candle.Burn = progress;
            candle.MarkDirtyRepaint();
        }

        private void Begin(float seconds, bool net)
        {
            IsShowing = true;
            connecting = net;
            duration = seconds;
            startedAt = Time.unscaledTime;
            progress = 0f;
            SetVisible(true);

            // A still of a site, and notes on a creature you've met (or the site, if you've met none yet).
            if (MenuScene.Stills.Count > 0)
            {
                var s = MenuScene.Stills[Random.Range(0, MenuScene.Stills.Count)];
                still.style.backgroundImage = s.still;
                title.SetText(s.site);
            }
            else
            {
                still.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                title.SetText(Names.Planet1);
            }
            text.SetText("");
            if (Content.Creatures != null)
            {
                var met = new System.Collections.Generic.List<CreatureData>();
                foreach (CreatureData c in Content.Creatures) if (Journal.Met(c)) met.Add(c);
                if (met.Count > 0)
                {
                    CreatureData c = met[Random.Range(0, met.Count)];
                    title.SetText(c.displayName);
                    text.SetText(Journal.FieldNotes(c));
                    return;
                }
            }
            foreach (SiteInfo s in Sites.All)
                if (s.Name == title.text && !string.IsNullOrEmpty(s.Blurb)) { text.SetText(s.Blurb); return; }
            text.SetText($"{Names.Mascot} says: Every gram you bring back keeps a family fed. Let's make your family proud!");
        }

        private void End()
        {
            IsShowing = false;
            SetVisible(false);
        }

        /// <summary>Mr. Wick: a smiling tallow candle with a flame for hair and a bow tie, burning down as it loads.</summary>
        private class Candle : VisualElement
        {
            public float Burn;

            public Candle()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                Painter2D p = mgc.painter2D;
                float w = r.width * 0.44f;
                float full = r.height * 0.72f;
                float hgt = Mathf.Lerp(full, full * 0.38f, Burn);
                float x0 = r.width / 2f - w / 2f, yb = r.height - 2f, yt = yb - hgt;
                Color wax = new Color(0.86f, 0.83f, 0.74f, 0.95f), ink = new Color(0.12f, 0.1f, 0.09f, 0.9f);

                // Body, with a drip.
                p.fillColor = wax;
                p.BeginPath();
                p.MoveTo(new Vector2(x0, yb));
                p.LineTo(new Vector2(x0, yt + 4f));
                p.ArcTo(new Vector2(x0, yt), new Vector2(x0 + 4f, yt), 4f);
                p.LineTo(new Vector2(x0 + w - 4f, yt));
                p.ArcTo(new Vector2(x0 + w, yt), new Vector2(x0 + w, yt + 4f), 4f);
                p.LineTo(new Vector2(x0 + w, yb));
                p.ClosePath();
                p.Fill();
                p.BeginPath();
                p.Arc(new Vector2(x0 + w * 0.8f, yt + 9f), 3f, 0f, 360f);
                p.Fill();
                p.fillColor = new Color(0.86f, 0.83f, 0.74f, 0.95f);
                // Face: two eyes and a smile.
                p.fillColor = ink;
                float fy = yt + Mathf.Min(hgt * 0.35f, 16f);
                p.BeginPath(); p.Arc(new Vector2(x0 + w * 0.33f, fy), 2f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(new Vector2(x0 + w * 0.67f, fy), 2f, 0f, 360f); p.Fill();
                p.strokeColor = ink;
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.Arc(new Vector2(x0 + w / 2f, fy + 3f), 5f, 20f, 160f);
                p.Stroke();
                // Bow tie.
                float by = Mathf.Min(yb - 6f, fy + 14f);
                Vector2 bc = new Vector2(x0 + w / 2f, by);
                p.fillColor = new Color(0.62f, 0.2f, 0.14f, 0.95f);
                p.BeginPath();
                p.MoveTo(bc); p.LineTo(bc + new Vector2(-8f, -4f)); p.LineTo(bc + new Vector2(-8f, 4f)); p.ClosePath();
                p.MoveTo(bc); p.LineTo(bc + new Vector2(8f, -4f)); p.LineTo(bc + new Vector2(8f, 4f)); p.ClosePath();
                p.Fill();

                // Wick and flame (flickering).
                p.strokeColor = ink;
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(new Vector2(r.width / 2f, yt));
                p.LineTo(new Vector2(r.width / 2f, yt - 5f));
                p.Stroke();
                float flick = 1f + Mathf.Sin(Time.unscaledTime * 17f) * 0.08f + Mathf.Sin(Time.unscaledTime * 5.3f) * 0.06f;
                Vector2 fb = new Vector2(r.width / 2f, yt - 5f);
                float fh = 16f * flick;
                p.fillColor = new Color(1f, 0.72f, 0.3f, 0.95f);
                p.BeginPath();
                p.MoveTo(fb + new Vector2(0f, 2f));
                p.BezierCurveTo(fb + new Vector2(-7f, 0f), fb + new Vector2(-3f, -fh * 0.6f), fb + new Vector2(0f, -fh));
                p.BezierCurveTo(fb + new Vector2(3f, -fh * 0.6f), fb + new Vector2(7f, 0f), fb + new Vector2(0f, 2f));
                p.Fill();
                p.fillColor = new Color(1f, 0.95f, 0.8f, 0.9f);
                p.BeginPath();
                p.Arc(fb + new Vector2(0f, -4f), 2.2f, 0f, 360f);
                p.Fill();
            }
        }
    }
}
