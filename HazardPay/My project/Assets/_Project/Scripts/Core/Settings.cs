using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Player settings, saved on this PC. Changed from the pause menu.
    /// </summary>
    public static class Settings
    {
        private const string Prefix = "HazardPay.Settings.";

        public static float MouseSensitivity
        {
            get => PlayerPrefs.GetFloat(Prefix + "Sensitivity", 0.15f);
            set => PlayerPrefs.SetFloat(Prefix + "Sensitivity", Mathf.Clamp(value, 0.01f, 2f));
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(Prefix + "InvertY", 0) == 1;
            set => PlayerPrefs.SetInt(Prefix + "InvertY", value ? 1 : 0);
        }

        public static float FieldOfView
        {
            get => PlayerPrefs.GetFloat(Prefix + "FOV", 80f);
            set => PlayerPrefs.SetFloat(Prefix + "FOV", Mathf.Clamp(value, 60f, 110f));
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(Prefix + "MasterVolume", 0.8f);
            set
            {
                PlayerPrefs.SetFloat(Prefix + "MasterVolume", Mathf.Clamp01(value));
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static float EffectsVolume
        {
            get => PlayerPrefs.GetFloat(Prefix + "EffectsVolume", 1f);
            set => PlayerPrefs.SetFloat(Prefix + "EffectsVolume", Mathf.Clamp01(value));
        }

        /// <summary>
        /// How strong camera shake and view punches are (0 = off, 1 = normal, 1.5 = extra).
        /// Older saves only had an on/off switch: off becomes 0.
        /// </summary>
        public static float ShakeIntensity
        {
            get => PlayerPrefs.GetFloat(Prefix + "ShakeIntensity", PlayerPrefs.GetInt(Prefix + "ScreenShake", 1) == 1 ? 1f : 0f);
            set => PlayerPrefs.SetFloat(Prefix + "ShakeIntensity", Mathf.Clamp(value, 0f, 1.5f));
        }

        /// <summary>Screen shake on at all (kept for older callers; the slider is <see cref="ShakeIntensity"/>).</summary>
        public static bool ScreenShake
        {
            get => ShakeIntensity > 0.001f;
            set
            {
                if (value == ScreenShake) return;
                ShakeIntensity = value ? 1f : 0f;
            }
        }

        /// <summary>How much the view bobs and sways while walking (0 = none, 1 = normal, 1.5 = extra).</summary>
        public static float HeadBob
        {
            get => PlayerPrefs.GetFloat(Prefix + "HeadBob", 1f);
            set => PlayerPrefs.SetFloat(Prefix + "HeadBob", Mathf.Clamp(value, 0f, 1.5f));
        }

        /// <summary>Crouch: true = press once to crouch, again to stand. False = hold.</summary>
        public static bool ToggleCrouch
        {
            get => PlayerPrefs.GetInt(Prefix + "ToggleCrouch", 0) == 1;
            set => PlayerPrefs.SetInt(Prefix + "ToggleCrouch", value ? 1 : 0);
        }

        /// <summary>Sprint: true = press once to run until you stop. False = hold.</summary>
        public static bool ToggleSprint
        {
            get => PlayerPrefs.GetInt(Prefix + "ToggleSprint", 0) == 1;
            set => PlayerPrefs.SetInt(Prefix + "ToggleSprint", value ? 1 : 0);
        }

        /// <summary>Multiplies every "hold E" time (harvesting, levers, landing): 0.5 = twice as fast, 1.5 = slower.</summary>
        public static float HoldTimeScale
        {
            get => PlayerPrefs.GetFloat(Prefix + "HoldTimeScale", 1f);
            set => PlayerPrefs.SetFloat(Prefix + "HoldTimeScale", Mathf.Clamp(value, 0.5f, 1.5f));
        }

        /// <summary>Picture brightness as post-exposure in stops (-1 darker .. +1 brighter, 0 = as designed).</summary>
        public static float Brightness
        {
            get => PlayerPrefs.GetFloat(Prefix + "Brightness", 0f);
            set => PlayerPrefs.SetFloat(Prefix + "Brightness", Mathf.Clamp(value, -1f, 1f));
        }

        /// <summary>The first-launch brightness screen has been shown.</summary>
        public static bool BrightnessCalibrated
        {
            get => PlayerPrefs.GetInt(Prefix + "BrightnessCalibrated", 0) == 1;
            set => PlayerPrefs.SetInt(Prefix + "BrightnessCalibrated", value ? 1 : 0);
        }

        // ---------- Colourblind mode ----------

        public static readonly string[] ColourblindNames = { "Off", "Deuteranopia", "Protanopia", "Tritanopia" };

        private static int? colourblind;

        /// <summary>0 Off, 1 Deuteranopia (green-weak), 2 Protanopia (red-weak), 3 Tritanopia (blue-weak). Cached: weak points poll it every frame.</summary>
        public static ColourblindMode Colourblind
        {
            get => (ColourblindMode)(colourblind ??= Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Colourblind", 0), 0, 3));
            set
            {
                colourblind = Mathf.Clamp((int)value, 0, 3);
                PlayerPrefs.SetInt(Prefix + "Colourblind", colourblind.Value);
            }
        }

        /// <summary>
        /// The weak-point colour for the HUD (hitmarker, "WEAK POINT" label) and the creatures' glowing weak spots.
        /// Off: the game's cyan. Red-green modes: a bright azure that stands out from rust and hide. Tritanopia: hot pink.
        /// </summary>
        public static Color WeakColour => Colourblind switch
        {
            ColourblindMode.Deuteranopia => new Color(0.25f, 0.55f, 1f),
            ColourblindMode.Protanopia => new Color(0.45f, 0.72f, 1f),
            ColourblindMode.Tritanopia => new Color(1f, 0.28f, 0.6f),
            _ => new Color(0.35f, 1f, 0.9f)
        };

        /// <summary>A weak point's glow colour: its own colour normally, the colourblind colour when a mode is on.</summary>
        public static Color WeakPointColour(Color designed) => Colourblind == ColourblindMode.Off ? designed : WeakColour;

        /// <summary>Reload automatically when the magazine runs dry (if you have rounds).</summary>
        public static bool AutoReload
        {
            get => PlayerPrefs.GetInt(Prefix + "AutoReload", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "AutoReload", value ? 1 : 0);
        }

        /// <summary>Blood on hits (off: dust puffs instead).</summary>
        public static bool Blood
        {
            get => PlayerPrefs.GetInt(Prefix + "Blood", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "Blood", value ? 1 : 0);
        }

        /// <summary>Show subtitles for announcements and distant sounds (UI/Subtitles).</summary>
        public static bool ShowSubtitles
        {
            get => PlayerPrefs.GetInt(Prefix + "Subtitles", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "Subtitles", value ? 1 : 0);
        }

        public static bool FilmGrain
        {
            get => PlayerPrefs.GetInt(Prefix + "FilmGrain", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "FilmGrain", value ? 1 : 0);
        }

        public static int Quality
        {
            get => PlayerPrefs.GetInt(Prefix + "Quality", QualitySettings.GetQualityLevel());
            set
            {
                int level = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
                PlayerPrefs.SetInt(Prefix + "Quality", level);
                QualitySettings.SetQualityLevel(level, true);
            }
        }

        // Switching takes Windows a frame or two; until it's done, report what was asked for (the settings screen
        // redraws every frame, and reading the old state would flip the toggle straight back).
        private static bool? pendingFullscreen;
        private static float pendingUntil;

        public static bool Fullscreen
        {
            get => pendingFullscreen.HasValue && Time.unscaledTime < pendingUntil ? pendingFullscreen.Value : Screen.fullScreen;
            set
            {
                if (value == Fullscreen) return;
                pendingFullscreen = value;
                pendingUntil = Time.unscaledTime + 1.5f;
                PlayerPrefs.SetInt(Prefix + "Fullscreen", value ? 1 : 0);
                if (value)
                {
                    // Borderless full screen at the monitor's own resolution (not the small window size).
                    Resolution display = Screen.currentResolution;
                    Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Resolution display = Screen.currentResolution;
                    int w = Mathf.RoundToInt(display.width * 0.75f), h = Mathf.RoundToInt(display.height * 0.75f);
                    Screen.SetResolution(w, h, FullScreenMode.Windowed);
                }
            }
        }

        /// <summary>Applies saved values at startup.</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            ActionBindings.Load();
            if (PlayerPrefs.HasKey(Prefix + "Quality")) QualitySettings.SetQualityLevel(Quality, true);
            // Your last choice, unless the game was started in a window on purpose (the co-op test launchers).
            bool forcedWindow = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-fullscreen") >= 0;
            if (!Application.isEditor && !forcedWindow) // full screen unless you chose a window
                Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", 1) == 1;
        }

        public static void Save() => PlayerPrefs.Save();
    }

    public enum ColourblindMode
    {
        Off,
        Deuteranopia,
        Protanopia,
        Tritanopia
    }
}
