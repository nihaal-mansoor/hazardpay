using HazardPay.Networking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HazardPay.Core
{
    /// <summary>
    /// Post-processing that ties the image together (docs/art/DROSS-THEME.md, lighting; docs/POLISH-PLAN.md, Pass 1):
    /// bloom on the lamps and the furnace, a vignette, and a colour grade that follows the time of day and the art style:
    ///   A Rust Belt Dusk: warm haze by day, a red dusk, cold blue nights, a sick grey-green inside the plant; light film grain.
    ///   B Company Print:  a limited palette (shadows toned toward the print's shadow ink, highlights toward paper cream),
    ///                     a light vignette, no film grain (the paper grain lives in the world shaders, never on text).
    ///   C Tallow Noir:    hard contrast, drained colour with warm highlights and cold shadows, a heavy vignette.
    /// Taking damage flashes the vignette red. The player's brightness setting is the post-exposure (Settings.Brightness).
    /// Built in code on a global Volume; the camera's post-processing is switched on here.
    /// </summary>
    public class PostFx : MonoBehaviour
    {
        public static PostFx Instance { get; private set; }

        /// <summary>0..1, set by the UI (UiRoot): how much an in-game screen dims and greys the game behind it.</summary>
        public static float MenuDim;
        /// <summary>0..1: the world closes in from the edges (pinned by the Stalker).</summary>
        public static float Narrow;

        /// <summary>The region with spores in the air, and how much the Gas Mask darkens the edge of the view there.</summary>
        private const int MaskRegion = 5;
        private const float MaskShade = 0.1f;

        private Volume volume;
        private Bloom bloom;
        private Vignette vignette;
        private FilmGrain grain;
        private ColorAdjustments colour;
        private ShadowsMidtonesHighlights smh;
        private SplitToning split;
        private Tonemapping tonemap;
        private float hurt;
        private float exposure;

        private void Awake()
        {
            Instance = this;
            var go = new GameObject("PostFx");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);

            vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(Color.black);

            grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.22f);
            grain.response.Override(0.85f);

            colour = profile.Add<ColorAdjustments>(true);
            colour.colorFilter.Override(Color.white);
            colour.saturation.Override(0f);
            colour.contrast.Override(6f);
            colour.postExposure.Override(Settings.Brightness);

            smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));

            split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.5f, 0.5f, 0.5f));
            split.highlights.Override(new Color(0.5f, 0.5f, 0.5f));
            split.balance.Override(0f);

            tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.None);
        }

        /// <summary>A red pulse at the edges of the screen (the player got hurt).</summary>
        public void Hurt(float amount) => hurt = Mathf.Clamp01(Mathf.Max(hurt, amount));

        private bool snap;

        /// <summary>Applies the target grade at once (no easing): for screenshots right after a style or clock change.</summary>
        public void Snap()
        {
            snap = true;
            Update();
            snap = false;
        }

        private struct Grade
        {
            public Color Filter;
            public float Saturation, Contrast, Vignette, VignetteSmooth, Bloom, Grain, Exposure;
            public Vector4 Shadows, Highlights;
            public Color SplitShadows, SplitHighlights;
            public float SplitBalance;
            public TonemappingMode Tonemap;
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                // GetUniversalAdditionalCameraData adds the component when the camera has none (the player camera is made
                // in code without it, and a missing component meant no post-processing at all in first person).
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && !data.renderPostProcessing) data.renderPostProcessing = true;
            }

            // The player's brightness setting (Settings > Video, and the first-launch calibration screen).
            colour.postExposure.value = Settings.Brightness + exposure;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.DayCycle == null) return;

            // Where we are in the day: day, dusk, night (blended), and whether we're inside the plant or the ship.
            bool landed = gm.State == RunState.Landed;
            Vector3 w = new Vector3(1f, 0f, 0f);
            if (landed)
            {
                float hour = Conditions.Current == DayCondition.Eclipse ? 23f : gm.DayCycle.Hour % 24f;
                w = Look.TimeWeights(hour);
            }
            else if (gm.State == RunState.Briefing)
                w = Look.TimeWeights(18.7f); // the menu backdrop (UI/MenuScene) is at early dusk
            bool indoors = gm.Player != null && gm.Player.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
            bool inShip = gm.Ship != null && gm.Player != null && gm.Ship.Contains(gm.Player.transform.position);

            Grade g = ArtStyle.Current switch
            {
                ArtStyleKind.CompanyPrint => PrintGrade(w, indoors),
                ArtStyleKind.TallowNoir => NoirGrade(w, indoors),
                _ => DuskGrade(w, indoors),
            };
            if (inShip && !indoors)
            {
                g.Filter = Color.Lerp(g.Filter, new Color(1.02f, 0.97f, 0.92f), 0.6f);                   // the safe, warm cabin
                g.Saturation = Mathf.Max(g.Saturation, -4f);
                g.Vignette = Mathf.Min(g.Vignette, ArtStyle.Current == ArtStyleKind.TallowNoir ? 0.4f : 0.22f);
            }
            if (!landed && !inShip) g.Vignette = Mathf.Max(g.Vignette, 0.3f);
            // In the Canopy's spores you look out through the Gas Mask: a little darker round the edge.
            if (landed && gm.Player != null && gm.Player.Health.IsAlive && gm.Wears(WornGear.GasMask) && Regions.At(gm.Player.transform.position) == MaskRegion)
                g.Vignette += MaskShade;
            // Low health (under 30%): the colour drains out of the world as you weaken.
            if (gm.Player != null && gm.Player.Health.IsAlive && landed)
            {
                float hp = gm.Player.Health.Current / gm.Player.Health.Max;
                if (hp < 0.3f) g.Saturation -= Mathf.Lerp(65f, 15f, hp / 0.3f);
            }

            float k = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 2.5f); // ease, so walking through the door isn't a hard cut
            colour.colorFilter.value = Color.Lerp(colour.colorFilter.value, g.Filter, k);
            colour.saturation.value = Mathf.Lerp(colour.saturation.value, g.Saturation, k);
            colour.contrast.value = Mathf.Lerp(colour.contrast.value, g.Contrast, k);
            smh.shadows.value = Vector4.Lerp(smh.shadows.value, g.Shadows, k);
            smh.highlights.value = Vector4.Lerp(smh.highlights.value, g.Highlights, k);
            split.shadows.value = Color.Lerp(split.shadows.value, g.SplitShadows, k);
            split.highlights.value = Color.Lerp(split.highlights.value, g.SplitHighlights, k);
            split.balance.value = Mathf.Lerp(split.balance.value, g.SplitBalance, k);
            tonemap.mode.value = g.Tonemap;
            exposure = Mathf.Lerp(exposure, g.Exposure, k);

            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 1.6f);
            vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, g.Vignette, k) + hurt * 0.25f;
            vignette.smoothness.value = Mathf.Lerp(vignette.smoothness.value, g.VignetteSmooth, k);
            vignette.color.value = Color.Lerp(Color.black, new Color(0.55f, 0.02f, 0.02f), hurt);
            if (Narrow > 0.001f)
            {
                vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, 0.72f, Narrow);
                vignette.smoothness.value = Mathf.Lerp(vignette.smoothness.value, 0.35f, Narrow);
                vignette.color.value = Color.Lerp(vignette.color.value, new Color(0.03f, 0f, 0.02f), Narrow);
            }
            grain.intensity.value = Settings.FilmGrain ? g.Grain : 0f;
            bloom.intensity.value = g.Bloom;

            // In-game screens (inventory, store, pause): the game behind goes dark, grey-green and grainy (docs/DESIGN-V2.md 13.2).
            if (MenuDim > 0.001f)
            {
                colour.saturation.value = Mathf.Lerp(colour.saturation.value, -75f, MenuDim);
                colour.colorFilter.value = Color.Lerp(colour.colorFilter.value, new Color(0.62f, 0.72f, 0.68f), MenuDim);
                vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, 0.5f, MenuDim);
                vignette.color.value = Color.Lerp(vignette.color.value, Color.black, MenuDim);
                grain.intensity.value = Mathf.Lerp(grain.intensity.value, 0.45f, MenuDim);
            }
        }

        private static readonly Color Neutral = new Color(0.5f, 0.5f, 0.5f);

        /// <summary>A: warm haze by day, red dusk, cold blue night, sick fluorescent grey-green inside.</summary>
        private static Grade DuskGrade(Vector3 w, bool indoors)
        {
            float dusk = w.y, night = w.z;
            var g = new Grade
            {
                Filter = Color.Lerp(Color.Lerp(new Color(1.02f, 0.97f, 0.9f), new Color(1.03f, 0.93f, 0.86f), dusk), new Color(0.84f, 0.92f, 1.06f), night),
                Saturation = Mathf.Lerp(4f, -6f, dusk) - 18f * night,
                Contrast = 12f,
                Vignette = 0.24f + 0.12f * night + 0.06f * dusk,
                VignetteSmooth = 0.45f,
                Bloom = 0.55f + 0.35f * night,
                Grain = 0.2f + 0.1f * night,
                // Cool shadows against the warm haze: the near shadows read as a separate layer from the lit far haze.
                Shadows = new Vector4(0.93f, 0.96f, 1.08f, -0.03f - 0.02f * night),
                Highlights = new Vector4(1.03f, 1f, 0.95f, 0f),
                SplitShadows = Neutral, SplitHighlights = Neutral, SplitBalance = 0f,
                Tonemap = TonemappingMode.None,
            };
            if (indoors)
            {
                g.Filter = new Color(0.9f, 0.95f, 0.88f);
                g.Saturation = -22f;
                g.Vignette = 0.4f;
                g.Shadows = new Vector4(0.95f, 1f, 1.02f, -0.02f);
            }
            return g;
        }

        /// <summary>B: the company's print. Shadows toned toward the shadow ink, highlights toward paper cream, few hues.</summary>
        private static Grade PrintGrade(Vector3 w, bool indoors)
        {
            float dusk = w.y, night = w.z;
            var g = new Grade
            {
                Filter = Color.Lerp(Color.Lerp(new Color(1.02f, 0.98f, 0.92f), new Color(1.04f, 0.9f, 0.84f), dusk), new Color(0.88f, 0.94f, 1.04f), night),
                Saturation = Mathf.Lerp(-8f, -12f, dusk) - 14f * night,
                Contrast = 20f,
                Vignette = 0.12f + 0.12f * night,
                VignetteSmooth = 0.6f,
                Bloom = 0.4f + 0.3f * night,
                Grain = 0f,
                Shadows = new Vector4(1f, 1f, 1f, 0f),
                Highlights = new Vector4(1.03f, 1.01f, 0.95f, 0.02f),
                SplitShadows = Look.Pick(w, new Color(0.62f, 0.45f, 0.36f), new Color(0.55f, 0.42f, 0.55f), new Color(0.38f, 0.45f, 0.62f)),
                SplitHighlights = new Color(0.64f, 0.58f, 0.46f),
                SplitBalance = -15f,
                Tonemap = TonemappingMode.None,
            };
            if (indoors)
            {
                g.Filter = new Color(0.94f, 0.96f, 0.9f);
                g.Saturation = -24f;
                g.Vignette = 0.3f;
                g.SplitShadows = new Color(0.45f, 0.5f, 0.5f);
            }
            return g;
        }

        /// <summary>C: chiaroscuro. Drained colour, warm highlights (wax, lamps), cold near-black shadows, heavy vignette.</summary>
        private static Grade NoirGrade(Vector3 w, bool indoors)
        {
            float dusk = w.y, night = w.z;
            var g = new Grade
            {
                Filter = Color.Lerp(new Color(1.02f, 0.96f, 0.88f), new Color(0.92f, 0.95f, 1.04f), night),
                Saturation = -26f + 6f * dusk,
                Contrast = 30f,
                Vignette = 0.34f + 0.08f * night,
                Exposure = 0.3f + 0.25f * night,
                VignetteSmooth = 0.55f,
                Bloom = 0.8f + 0.4f * night,
                Grain = 0.22f,
                Shadows = new Vector4(0.9f, 0.95f, 1.1f, -0.06f),
                Highlights = new Vector4(1.08f, 1f, 0.88f, 0.02f),
                SplitShadows = new Color(0.36f, 0.42f, 0.58f),
                SplitHighlights = new Color(0.72f, 0.56f, 0.38f),
                SplitBalance = 25f,
                Tonemap = TonemappingMode.Neutral,
            };
            if (indoors)
            {
                g.Saturation = -30f;
                g.Vignette = 0.55f;
            }
            return g;
        }
    }
}
