using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>What DayCycle knows about the light at this moment; <see cref="Look.Apply"/> turns it into shader globals.</summary>
    public struct LookState
    {
        public float Hour;              // 5..28 (night runs past 24)
        public Vector3 LightDir;        // toward the sun by day, the moon by night (the main light's direction)
        public Vector3 SunDir;          // where the sun really is (may be below the horizon)
        public Color SunColour;
        public float SunIntensity;
        public float Ambient;           // 0..0.5
        public float Darkness;          // 0 day .. 1 night
        public float FogDensity;        // the old exponential density, per metre
        public Color FogColour;         // the horizon haze (display colour)
        public Color SkyTop;            // the zenith (display colour)
        public bool Indoors;            // inside the Rendering Plant
        public bool Orbit;              // the ship in space (between landings)
        public bool DustStorm;
    }

    /// <summary>
    /// The look (docs/POLISH-PLAN.md, Pass 1): turns the time of day into the globals that the toon, text, particle and
    /// sky shaders share (Art/Shaders/HPLook.hlsl): height fog with a distance tint and a sun glow, the sky dome, rim
    /// light, wax glow, and the per-style changes for A "Rust Belt Dusk", B "Company Print" and C "Tallow Noir".
    /// Called by DayCycle whenever the light changes (and when the art style changes).
    /// </summary>
    public static class Look
    {
        private static readonly int FogP = Shader.PropertyToID("_HP_FogP");
        private static readonly int Fog0 = Shader.PropertyToID("_HP_Fog0");
        private static readonly int Fog1 = Shader.PropertyToID("_HP_Fog1");
        private static readonly int FogSun = Shader.PropertyToID("_HP_FogSun");
        private static readonly int SunDirId = Shader.PropertyToID("_HP_SunDir");
        private static readonly int LookId = Shader.PropertyToID("_HP_Look");
        private static readonly int ShadowInk = Shader.PropertyToID("_HP_ShadowInk");
        private static readonly int Rim = Shader.PropertyToID("_HP_Rim");
        private static readonly int Wax = Shader.PropertyToID("_HP_Wax");
        private static readonly int SkyTop = Shader.PropertyToID("_HP_SkyTop");
        private static readonly int SkyHorizon = Shader.PropertyToID("_HP_SkyHorizon");
        private static readonly int SunDisc = Shader.PropertyToID("_HP_SunDisc");
        private static readonly int MoonDir = Shader.PropertyToID("_HP_MoonDir");
        private static readonly int SkyNight = Shader.PropertyToID("_HP_SkyNight");
        private static readonly int CloudLit = Shader.PropertyToID("_HP_CloudLit");
        private static readonly int CloudDark = Shader.PropertyToID("_HP_CloudDark");

        /// <summary>The last state applied (so a style switch can re-apply at once).</summary>
        public static LookState Last { get; private set; }

        /// <summary>0 day, 1 dusk, 2 night as weights that sum to ~1 (from the clock).</summary>
        public static Vector3 TimeWeights(float hour)
        {
            if (hour < 5f) hour += 24f;
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(hour - 19f) / 1.6f);
            float night = Mathf.Clamp01((hour - 19.8f) / 1.4f) * Mathf.Clamp01((29.2f - hour) / 1f);
            float dawn = Mathf.Clamp01(1f - Mathf.Abs(hour - 5.5f) / 1.5f);
            dusk = Mathf.Max(dusk, dawn * 0.8f);
            float day = Mathf.Clamp01(1f - dusk - night);
            return new Vector3(day, dusk, night);
        }

        public static void Apply(LookState s)
        {
            Last = s;
            ArtStyleKind style = ArtStyle.Current;
            bool print = style == ArtStyleKind.CompanyPrint;
            bool noir = style == ArtStyleKind.TallowNoir;
            Vector3 w = TimeWeights(s.Hour);
            float dusk = w.y, night = s.Orbit ? 1f : Mathf.Max(w.z, s.Darkness * 0.8f);

            Color fog = s.FogColour;
            Color top = s.SkyTop;
            if (print && !s.Indoors && !s.Orbit)
            {
                // Limited palette by time of day, and the distance fades to "unprinted paper": a light ochre paper by
                // day, rust orange at dusk, blue-grey at night.
                fog = Color.Lerp(fog, Pick(w, new Color(0.88f, 0.7f, 0.5f), new Color(0.8f, 0.5f, 0.3f), new Color(0.13f, 0.14f, 0.19f)), 0.45f);
                top = Color.Lerp(top, Pick(w, new Color(0.7f, 0.56f, 0.42f), new Color(0.38f, 0.2f, 0.21f), new Color(0.05f, 0.06f, 0.1f)), 0.5f);
            }
            else if (noir)
            {
                fog *= Mathf.Lerp(0.88f, 0.55f, night);
                top *= Mathf.Lerp(0.8f, 0.5f, night);
                fog.a = top.a = 1f;
            }

            // ---- Height fog ----
            // Thick in the hollows, thinner overhead; at dusk it pools lower and denser.
            float density = s.FogDensity * 0.8f;
            float falloff = Mathf.Lerp(0.065f, 0.11f, Mathf.Max(dusk, night * 0.7f));
            float baseHeight = 0f;
            float uniform = s.FogDensity * 0.15f;
            if (s.Indoors)
            {
                falloff = 0f;
                uniform = density * 0.15f;
            }
            if (s.DustStorm) falloff *= 0.4f;
            Shader.SetGlobalVector(FogP, new Vector4(density, falloff, baseHeight, uniform));
            SetColour(Fog0, new Color(fog.r, fog.g, fog.b, 1f));
            // Mid distance a little deeper and more saturated than the far haze: the layers read front to back.
            Color near = Color.Lerp(fog, fog * new Color(0.82f, 0.74f, 0.7f), 0.8f);
            if (night > 0.5f) near = fog * 0.85f;
            near.a = s.Indoors ? 30f : 110f;
            SetColour(Fog1, near);
            Color glow = s.SunColour * (s.Indoors ? 0f : Mathf.Lerp(0.22f, 0.85f, dusk) * (1f - night * 0.8f));
            if (night > 0.5f) glow = new Color(0.05f, 0.06f, 0.1f) * night;
            glow.a = Mathf.Lerp(5f, 9f, dusk);
            SetColour(FogSun, glow);
            Shader.SetGlobalVector(SunDirId, s.LightDir);

            // Unity's own fog (anything still on URP Lit or Particles) follows roughly the same density near the ground.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = density + uniform;
            RenderSettings.fogColor = fog;

            // ---- Style switches (HPLook.hlsl _HP_Look) ----
            Shader.SetGlobalVector(LookId, new Vector4((int)style, print ? 1f : 0f, noir ? 1f : 0f, 0.11f));
            Color ink = Pick(w, new Color(0.5f, 0.34f, 0.22f), new Color(0.44f, 0.3f, 0.38f), new Color(0.18f, 0.2f, 0.3f));
            if (s.Indoors) ink = new Color(0.32f, 0.3f, 0.3f);
            ink.a = 4.8f; // dot cell in pixels at 1080p
            Shader.SetGlobalColor(ShadowInk, ink);

            // ---- Rim light: the sky behind the silhouette (cool moonlight at night, dim grey inside) ----
            // At dusk the low red sun rims every silhouette.
            Color rim = Color.Lerp(Color.Lerp(fog * 1.05f, s.SunColour * 1.25f, dusk * 0.7f), new Color(0.42f, 0.52f, 0.8f), night);
            float rimStrength = Mathf.Lerp(0.85f + 0.35f * dusk, 0.7f, night);
            if (s.Indoors) { rim = new Color(0.42f, 0.42f, 0.4f); rimStrength = 0.45f; }
            if (noir) { rim = Color.Lerp(rim, new Color(0.55f, 0.65f, 0.95f), 0.4f); rimStrength *= 1.35f; }
            rim.a = rimStrength;
            SetColour(Rim, rim);

            // ---- Wax glow: tallow is the brightest thing in a dark scene ----
            float wax = s.Indoors ? 0.5f : Mathf.Lerp(0.06f, 0.45f, Mathf.Max(night, s.Darkness));
            if (noir) wax *= 2.2f;
            else if (print) wax *= 1.2f;
            SetColour(Wax, new Color(1f, 0.74f, 0.48f, wax));

            // ---- Sky dome ----
            float sunVisible = s.Orbit ? 0f : Mathf.Clamp01((20.4f - (s.Hour < 5f ? s.Hour + 24f : s.Hour)) / 0.6f);
            float moonVisible = s.Orbit ? 0f : Mathf.Clamp01(((s.Hour < 5f ? s.Hour + 24f : s.Hour) - 20.4f) / 0.8f);
            SetColour(SkyTop, top);
            SetColour(SkyHorizon, fog);
            Color disc = Color.Lerp(s.SunColour, Color.white, 0.15f) * Mathf.Lerp(1.05f, 1.35f, dusk) * sunVisible;
            disc.a = 0.042f;
            SetColour(SunDisc, disc);
            Shader.SetGlobalVector(MoonDir, new Vector4(s.LightDir.x, s.LightDir.y, s.LightDir.z, moonVisible));
            float stars = s.Orbit ? 1.4f : Mathf.Clamp01(night * 1.2f) * (noir ? 0.8f : 1f);
            float cover = s.Orbit ? 0f : s.DustStorm ? 0.9f : Mathf.Lerp(0.55f, 0.75f, dusk);
            Shader.SetGlobalVector(SkyNight, new Vector4(stars, 1f, cover, s.Orbit ? 0f : 1f));
            Color bandDark = Color.Lerp(fog, top, 0.55f) * Mathf.Lerp(0.8f, 0.7f, night);
            Color bandLit = Color.Lerp(fog, s.SunColour, 0.35f) * Mathf.Lerp(1.08f, 0.55f, night);
            if (night > 0.5f) bandLit = Color.Lerp(bandDark, new Color(0.2f, 0.24f, 0.34f), 0.5f);
            SetColour(CloudDark, bandDark);
            SetColour(CloudLit, bandLit);
        }

        /// <summary>
        /// The ink-line colour (InkOutline.shader; it only ever darkens): near-black brown by day and a deep night blue
        /// after dark in A and C; the posters' navy in B.
        /// </summary>
        public static Color InkColour(float darkness)
        {
            if (ArtStyle.Current == ArtStyleKind.CompanyPrint)
                return Color.Lerp(new Color(0.07f, 0.08f, 0.12f), new Color(0.02f, 0.025f, 0.05f), darkness);
            return Color.Lerp(new Color(0.06f, 0.04f, 0.04f), new Color(0.02f, 0.025f, 0.045f), darkness);
        }

        /// <summary>
        /// Display (sRGB) colour -> the linear value the shaders work in (Shader.SetGlobalColor does not convert; Unity's own
        /// fog colour does). Alpha is passed through untouched (several globals use it for a distance or a strength).
        /// </summary>
        private static void SetColour(int id, Color c)
        {
            Color l = c.linear;
            Shader.SetGlobalVector(id, new Vector4(l.r, l.g, l.b, c.a));
        }

        /// <summary>Blends three colours by the day/dusk/night weights.</summary>
        public static Color Pick(Vector3 w, Color day, Color dusk, Color night)
        {
            float sum = Mathf.Max(0.0001f, w.x + w.y + w.z);
            return (day * w.x + dusk * w.y + night * w.z) / sum;
        }
    }
}
