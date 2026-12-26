using System;
using HazardPay.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Core
{
    public enum DayPhase
    {
        Dawn,
        Day,
        Dusk,
        Night
    }

    /// <summary>
    /// Runs the clock for one day on a planet and drives the sun, sky colour, ambient light and fog.
    /// The ship launches when the night ends.
    /// </summary>
    public class DayCycle : MonoBehaviour
    {
        public Light Sun;

        public bool Running { get; private set; }
        public float Elapsed { get; private set; }
        public DayPhase Phase { get; private set; }
        public float Total => B.DayLengthSeconds + ExtraSeconds;
        /// <summary>Night Manager: seconds added to the end of the night (the clock reads ten more minutes).</summary>
        public float ExtraSeconds { get; private set; }
        public float TimeUntilLaunch => Mathf.Max(0f, Total - Elapsed);
        public bool Finished => Running && B != null && Elapsed >= Total; // B is gone while Play mode tears down
        public bool IsNight => Running && (Phase == DayPhase.Night || Conditions.Current == DayCondition.Eclipse);

        public event Action<DayPhase> PhaseChanged;
        public event Action LaunchWarning;

        private bool warned;
        private static GameBalance B => Content.Balance;

        // Clock hours at the start of each phase. Night runs 20:00 to 04:00 (shown as 28 = 4 am next day).
        private const float DawnStart = 5f, DayStart = 7f, DuskStart = 18f, NightStart = 20f, NightEnd = 28f;

        private struct LightKey
        {
            public float Hour, SunPitch, Intensity, Ambient, FogDensity;
            public Color SunColour, FogColour, SkyColour;

            public LightKey(float hour, float pitch, float intensity, Color sun, float ambient, float fog, Color fogColour, Color sky)
            {
                Hour = hour; SunPitch = pitch; Intensity = intensity; SunColour = sun;
                Ambient = ambient; FogDensity = fog; FogColour = fogColour; SkyColour = sky;
            }
        }

        // Rust Belt Dusk (docs/art/DROSS-THEME.md, section 5): dusty dawn, an orange haze all day with the sun a dull
        // coin, then the dread at dusk: the fog closes in and only the sodium lamps hold it back. The fog is height fog
        // now (Core/Look.cs): thick in the hollows and along the ground, thinner up high, so tall silhouettes (cranes,
        // stacks, the ridge) stand against the sky. The last colour is the sky's zenith (the horizon is the fog colour).
        private static readonly LightKey[] Keys =
        {
            // The ship lands at 05:00: the sun is up, or the first herd and the first kill would drown in the dark.
            new LightKey(5f, 6f, 0.6f, new Color(1f, 0.66f, 0.48f), 0.27f, 0.015f, new Color(0.62f, 0.41f, 0.32f), new Color(0.38f, 0.3f, 0.31f)),
            new LightKey(7f, 14f, 0.85f, new Color(1f, 0.8f, 0.62f), 0.34f, 0.012f, new Color(0.74f, 0.5f, 0.34f), new Color(0.52f, 0.4f, 0.34f)),
            new LightKey(12f, 58f, 1.15f, new Color(1f, 0.9f, 0.76f), 0.48f, 0.008f, new Color(0.82f, 0.56f, 0.36f), new Color(0.6f, 0.44f, 0.33f)),
            new LightKey(17.5f, 16f, 0.85f, new Color(1f, 0.62f, 0.36f), 0.32f, 0.013f, new Color(0.7f, 0.4f, 0.25f), new Color(0.46f, 0.3f, 0.24f)),
            new LightKey(19f, 4f, 0.55f, new Color(1f, 0.45f, 0.26f), 0.23f, 0.024f, new Color(0.5f, 0.26f, 0.18f), new Color(0.27f, 0.15f, 0.17f)),
            new LightKey(20f, -6f, 0.15f, new Color(0.6f, 0.35f, 0.4f), 0.14f, 0.036f, new Color(0.26f, 0.14f, 0.12f), new Color(0.12f, 0.08f, 0.11f)),
            // Night: a cold moon rises, so shapes stay readable while it's still dark and dangerous.
            // (Colours here are display colours: anything under ~0.05 reads as pure black.)
            new LightKey(21.5f, 35f, 0.5f, new Color(0.55f, 0.65f, 1f), 0.17f, 0.034f, new Color(0.1f, 0.1f, 0.16f), new Color(0.035f, 0.045f, 0.085f)),
            new LightKey(28f, 30f, 0.45f, new Color(0.55f, 0.65f, 1f), 0.16f, 0.036f, new Color(0.09f, 0.09f, 0.15f), new Color(0.03f, 0.04f, 0.08f)),
        };

        public void StartDay()
        {
            Running = true;
            ExtraSeconds = 0f;
            Elapsed = 0f;
            warned = false;
            Phase = DayPhase.Dawn;
            ApplyLighting();
            PhaseChanged?.Invoke(Phase);
        }

        public void StopDay()
        {
            Running = false;
            ApplyOrbitLighting();
        }

        private bool held;

        /// <summary>Stops the clock at an hour between 07:00 and 20:00 (the fight test).</summary>
        public void HoldAt(float hour)
        {
            held = true;
            Elapsed = hour < DuskStart
                ? Mathf.Lerp(PhaseEnd(DayPhase.Dawn), PhaseEnd(DayPhase.Day), Mathf.InverseLerp(DayStart, DuskStart, hour))
                : Mathf.Lerp(PhaseEnd(DayPhase.Day), PhaseEnd(DayPhase.Dusk) - 0.1f, Mathf.InverseLerp(DuskStart, NightStart, hour));
            Phase = PhaseAt(Elapsed);
            ApplyLighting();
        }

        /// <summary>Night Manager: the ship waits (host), or follow the host's value (crewmates).</summary>
        public void SetExtraSeconds(float seconds)
        {
            if (Mathf.Approximately(seconds, ExtraSeconds)) return;
            if (seconds > ExtraSeconds) warned = false; // the launch warning sounds again
            ExtraSeconds = seconds;
        }

        public void SkipPhase()
        {
            if (!Running) return;
            Elapsed = Mathf.Min(PhaseEnd(Phase) + 0.01f, Total);
        }

        /// <summary>Test menu: jump to the start of dusk (nothing if it is already dusk or night).</summary>
        public void SkipToDusk()
        {
            if (!Running || Phase == DayPhase.Dusk || Phase == DayPhase.Night) return;
            Elapsed = PhaseEnd(DayPhase.Day) + 0.01f;
        }

        /// <summary>Test menu: leave only this many seconds before the launch.</summary>
        public void SkipToLaunch(float secondsLeft)
        {
            if (Running) Elapsed = Mathf.Max(Elapsed, Total - secondsLeft);
        }

        /// <summary>Jumps the clock straight to the start of the night shift (the Shift Clock in the ship).</summary>
        public void SkipToNight()
        {
            if (!Running || Phase == DayPhase.Night) return;
            Elapsed = PhaseEnd(DayPhase.Dusk) + 0.01f;
        }

        /// <summary>Crewmates follow the host's clock (corrected when it drifts by more than a moment).</summary>
        public void SyncElapsed(float hostElapsed)
        {
            if (!Running) return;
            if (Mathf.Abs(Elapsed - hostElapsed) > 0.75f) Elapsed = hostElapsed;
        }

        public float NightStartsIn => Mathf.Max(0f, PhaseEnd(DayPhase.Dusk) - Elapsed);

        private void Update()
        {
            if (!Running || B == null) return;
            if (!held) Elapsed += Time.deltaTime;

            DayPhase now = PhaseAt(Elapsed);
            if (now != Phase)
            {
                Phase = now;
                PhaseChanged?.Invoke(Phase);
            }

            if (!warned && TimeUntilLaunch <= 30f)
            {
                warned = true;
                LaunchWarning?.Invoke();
            }

            ApplyLighting();
        }

        private float PhaseEnd(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: return B.dawnSeconds;
                case DayPhase.Day: return B.dawnSeconds + B.daySeconds;
                case DayPhase.Dusk: return B.dawnSeconds + B.daySeconds + B.duskSeconds;
                default: return Total;
            }
        }

        private DayPhase PhaseAt(float t)
        {
            if (t < PhaseEnd(DayPhase.Dawn)) return DayPhase.Dawn;
            if (t < PhaseEnd(DayPhase.Day)) return DayPhase.Day;
            if (t < PhaseEnd(DayPhase.Dusk)) return DayPhase.Dusk;
            return DayPhase.Night;
        }

        /// <summary>Converts elapsed seconds into a clock hour (5 to 28).</summary>
        public float Hour
        {
            get
            {
                float t = Elapsed;
                float dawnEnd = PhaseEnd(DayPhase.Dawn), dayEnd = PhaseEnd(DayPhase.Day), duskEnd = PhaseEnd(DayPhase.Dusk);
                if (t < dawnEnd) return Mathf.Lerp(DawnStart, DayStart, t / dawnEnd);
                if (t < dayEnd) return Mathf.Lerp(DayStart, DuskStart, (t - dawnEnd) / B.daySeconds);
                if (t < duskEnd) return Mathf.Lerp(DuskStart, NightStart, (t - dayEnd) / B.duskSeconds);
                float into = t - duskEnd;
                if (into <= B.nightSeconds || ExtraSeconds <= 0f) return Mathf.Lerp(NightStart, NightEnd, Mathf.Clamp01(into / B.nightSeconds));
                return NightEnd + (into - B.nightSeconds) / ExtraSeconds * (10f / 60f); // ten minutes of overtime
            }
        }

        public string ClockText
        {
            get
            {
                float h = Hour % 24f;
                int hours = Mathf.FloorToInt(h);
                int minutes = Mathf.FloorToInt((h - hours) * 60f / 10f) * 10;
                return $"{hours:00}:{minutes:00}";
            }
        }

        /// <summary>The main menu's backdrop (UI/MenuScene): light the world as it looks at this hour, without running the day.</summary>
        public void Preview(float hour, Vector3? from = null)
        {
            previewHour = hour;
            previewFrom = from;
            ApplyLighting();
            previewHour = -1f;
            previewFrom = null;
        }

        private Vector3? previewFrom;

        private float previewHour = -1f;

        /// <summary>Re-applies the lighting for the current clock right now (tests: shots taken without waiting a frame).</summary>
        public void ApplyNow()
        {
            if (Running) ApplyLighting(); else ApplyOrbitLighting();
        }

        private void Awake() => Sky.Ensure();

        private void ApplyLighting()
        {
            float hour = previewHour >= 0f ? previewHour : Conditions.Current == DayCondition.Eclipse ? 23f : Hour; // eclipse: night light all day
            int i = 0;
            while (i < Keys.Length - 2 && hour > Keys[i + 1].Hour) i++;
            LightKey a = Keys[i], b = Keys[i + 1];
            float k = Mathf.InverseLerp(a.Hour, b.Hour, hour);

            float pitch = Mathf.Lerp(a.SunPitch, b.SunPitch, k);
            float intensity = Mathf.Lerp(a.Intensity, b.Intensity, k);
            Color sunColour = Color.Lerp(a.SunColour, b.SunColour, k);
            float ambient = Mathf.Lerp(a.Ambient, b.Ambient, k);
            float fog = Mathf.Lerp(a.FogDensity, b.FogDensity, k);
            Color fogColour = Color.Lerp(a.FogColour, b.FogColour, k);
            Color skyColour = Color.Lerp(a.SkyColour, b.SkyColour, k);

            bool storm = Conditions.Current == DayCondition.DustStorm;
            if (storm)
            {
                fog *= 5f;
                fogColour = Color.Lerp(fogColour, new Color(0.5f, 0.37f, 0.25f) * Mathf.Clamp01(ambient * 3f + 0.2f), 0.7f);
                skyColour = Color.Lerp(skyColour, fogColour, 0.75f);
                intensity *= 0.55f;
            }

            // Each region has its own air (Regions.AirAt): a tint, thicker or thinner fog, more or less light.
            if (previewFrom.HasValue || GameManager.Instance != null && GameManager.Instance.Player != null)
            {
                Vector3 view = previewFrom ?? (Camera.main != null ? Camera.main.transform.position : GameManager.Instance.Player.transform.position);
                Regions.AirAt(view, out Color air, out float share, out float thick, out float bright);
                float glow = Mathf.Max(fogColour.r, Mathf.Max(fogColour.g, fogColour.b)); // the tint keeps the hour's brightness
                fogColour = Color.Lerp(fogColour, air * glow, share);
                skyColour = Color.Lerp(skyColour, air * Mathf.Max(skyColour.r, Mathf.Max(skyColour.g, skyColour.b)), share * 0.7f);
                fog *= thick;
                intensity *= bright;
                ambient *= Mathf.Lerp(1f, bright, 0.5f);
            }
            fog *= Player.WeaponController.ScopeFog; // a rifle scope cuts through the haze

            // Indoors (inside Rendering Plant 3, far east of the map): no sun, little ambient, a dark haze.
            // The rooms' own lamps (and your helmet lamp) do the lighting.
            GameManager gm = GameManager.Instance;
            bool indoors = gm != null && gm.Player != null && gm.Player.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
            if (indoors)
            {
                intensity = 0f;
                ambient = Mathf.Min(ambient, 0.07f) + 0.04f;
                fog = 0.035f;
                fogColour = new Color(0.05f, 0.05f, 0.045f);
                skyColour = fogColour;
            }

            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(Mathf.Max(pitch, 2f), -40f, 0f);
                Sun.intensity = pitch > 0f ? intensity : intensity * 0.5f;
                Sun.color = sunColour;
            }

            // Ambient from three directions (sky, horizon, ground) instead of one flat colour, so unlit sides still
            // show their shape. At night the sky is a cold moonlit blue and the ground nearly black.
            float darkness = Mathf.InverseLerp(0.3f, 0.12f, ambient);
            Color ambientTint = Color.Lerp(new Color(0.6f, 0.65f, 1f), new Color(1f, 0.95f, 0.9f), Mathf.Clamp01(ambient * 2.5f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientTint * ambient * Mathf.Lerp(1.3f, 1.7f, darkness);
            RenderSettings.ambientEquatorColor = ambientTint * ambient * 0.95f;
            RenderSettings.ambientGroundColor = ambientTint * ambient * Mathf.Lerp(0.55f, 0.35f, darkness);
            RenderSettings.ambientLight = ambientTint * ambient;
            // Softer light bands in the dark: hard cel steps under a dim moon (or a torch) read as glitches.
            Shader.SetGlobalFloat(BandSoftnessId, indoors ? 0.85f : darkness * 0.8f);

            // Height fog, sky dome, rim light, wax glow and the art style's own changes (Core/Look.cs).
            Vector3 lightDir = Quaternion.Euler(Mathf.Max(pitch, 2f), -40f, 0f) * Vector3.back;
            Look.Apply(new LookState
            {
                Hour = hour, LightDir = lightDir, SunDir = Quaternion.Euler(pitch, -40f, 0f) * Vector3.back,
                SunColour = sunColour, SunIntensity = intensity, Ambient = ambient, Darkness = darkness,
                FogDensity = fog, FogColour = fogColour, SkyTop = skyColour, Indoors = indoors, DustStorm = storm
            });
            SetSkyColour(RenderSettings.fogColor);

            // Ink lines: near-black by day, a deep night blue after dark (the shader never lets a line be brighter
            // than what's under it, so they never glow).
            WorldPalette.Instance?.SetOutlineColour(Look.InkColour(darkness));
        }

        private static readonly int BandSoftnessId = Shader.PropertyToID("_HP_BandSoftness");

        private void ApplyOrbitLighting()
        {
            if (Sun != null) Sun.intensity = 0f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.07f);
            Shader.SetGlobalFloat(BandSoftnessId, 0f);
            Look.Apply(new LookState
            {
                Hour = 23f, LightDir = new Vector3(0.3f, 0.5f, 0.8f).normalized, SunDir = Vector3.down, SunColour = Color.black,
                Ambient = 0.05f, Darkness = 1f, FogDensity = 0.03f, FogColour = new Color(0.005f, 0.005f, 0.015f),
                SkyTop = new Color(0.004f, 0.004f, 0.012f), Orbit = true
            });
            SetSkyColour(new Color(0.005f, 0.005f, 0.015f));
            WorldPalette.Instance?.SetOutlineColour(new Color(0.06f, 0.04f, 0.04f));
        }

        private static void SetSkyColour(Color colour)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = colour;
        }
    }
}
