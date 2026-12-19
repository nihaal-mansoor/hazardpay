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
        public float Total => B.DayLengthSeconds;
        public float TimeUntilLaunch => Mathf.Max(0f, Total - Elapsed);
        public bool Finished => Running && Elapsed >= Total;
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
            public Color SunColour, FogColour;

            public LightKey(float hour, float pitch, float intensity, Color sun, float ambient, float fog, Color fogColour)
            {
                Hour = hour; SunPitch = pitch; Intensity = intensity; SunColour = sun;
                Ambient = ambient; FogDensity = fog; FogColour = fogColour;
            }
        }

        private static readonly LightKey[] Keys =
        {
            new LightKey(5f, -4f, 0.25f, new Color(1f, 0.6f, 0.4f), 0.14f, 0.018f, new Color(0.38f, 0.27f, 0.24f)),
            new LightKey(7f, 14f, 0.9f, new Color(1f, 0.85f, 0.7f), 0.36f, 0.008f, new Color(0.6f, 0.5f, 0.42f)),
            new LightKey(12f, 58f, 1.25f, new Color(1f, 0.97f, 0.92f), 0.5f, 0.005f, new Color(0.66f, 0.58f, 0.5f)),
            new LightKey(18f, 12f, 0.8f, new Color(1f, 0.6f, 0.35f), 0.3f, 0.01f, new Color(0.6f, 0.38f, 0.28f)),
            new LightKey(20f, -6f, 0.15f, new Color(0.6f, 0.4f, 0.5f), 0.14f, 0.02f, new Color(0.2f, 0.13f, 0.16f)),
            // Night: a cold moon rises, so shapes stay readable while it's still dark and dangerous.
            // (Colours here are display colours: anything under ~0.05 reads as pure black.)
            new LightKey(21.5f, 35f, 0.5f, new Color(0.55f, 0.65f, 1f), 0.17f, 0.024f, new Color(0.1f, 0.12f, 0.2f)),
            new LightKey(28f, 30f, 0.45f, new Color(0.55f, 0.65f, 1f), 0.16f, 0.026f, new Color(0.09f, 0.11f, 0.18f)),
        };

        public void StartDay()
        {
            Running = true;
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

        /// <summary>Test key: jump to the start of the next phase.</summary>
        public void SkipPhase()
        {
            if (!Running) return;
            Elapsed = Mathf.Min(PhaseEnd(Phase) + 0.01f, Total);
        }

        /// <summary>Jumps the clock straight to the start of the night shift (the Shift Clock in the ship).</summary>
        public void SkipToNight()
        {
            if (!Running || Phase == DayPhase.Night) return;
            Elapsed = PhaseEnd(DayPhase.Dusk) + 0.01f;
        }

        public float NightStartsIn => Mathf.Max(0f, PhaseEnd(DayPhase.Dusk) - Elapsed);

        private void Update()
        {
            if (!Running) return;
            Elapsed += Time.deltaTime;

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
                return Mathf.Lerp(NightStart, NightEnd, Mathf.Clamp01((t - duskEnd) / B.nightSeconds));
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

        private void ApplyLighting()
        {
            float hour = Conditions.Current == DayCondition.Eclipse ? 23f : Hour; // eclipse: night light all day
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

            if (Conditions.Current == DayCondition.DustStorm)
            {
                fog *= 5f;
                fogColour = Color.Lerp(fogColour, new Color(0.5f, 0.37f, 0.25f) * Mathf.Clamp01(ambient * 3f + 0.2f), 0.7f);
                intensity *= 0.55f;
            }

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
            }

            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.Euler(Mathf.Max(pitch, 2f), -40f, 0f);
                Sun.intensity = pitch > 0f ? intensity : intensity * 0.5f;
                Sun.color = sunColour;
            }

            Color ambientTint = Color.Lerp(new Color(0.6f, 0.65f, 1f), new Color(1f, 0.95f, 0.9f), Mathf.Clamp01(ambient * 2.5f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambientTint * ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = fog;
            RenderSettings.fogColor = fogColour;
            SetSkyColour(fogColour);

            // Ink lines: near-black by day, a lighter moonlit blue-grey at night so they stay visible.
            float night = Mathf.InverseLerp(0.3f, 0.16f, ambient);
            WorldPalette.Instance?.SetOutlineColour(Color.Lerp(new Color(0.06f, 0.04f, 0.04f), new Color(0.2f, 0.24f, 0.34f), night));
        }

        private void ApplyOrbitLighting()
        {
            if (Sun != null) Sun.intensity = 0f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = new Color(0.005f, 0.005f, 0.015f);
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
