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

        public static bool ScreenShake
        {
            get => PlayerPrefs.GetInt(Prefix + "ScreenShake", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "ScreenShake", value ? 1 : 0);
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

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set => Screen.fullScreen = value;
        }

        /// <summary>Applies saved values at startup.</summary>
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (PlayerPrefs.HasKey(Prefix + "Quality")) QualitySettings.SetQualityLevel(Quality, true);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
