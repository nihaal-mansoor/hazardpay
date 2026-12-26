using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Voice chat settings, saved on this PC (the settings menu edits these; Net/NetVoice reads them).
    /// Shared contract between the voice code and the settings menu.
    /// </summary>
    public static class VoiceSettings
    {
        private const string Prefix = "HazardPay.Voice.";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Prefix + "Enabled", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "Enabled", value ? 1 : 0);
        }

        /// <summary>True: talk only while holding the push-to-talk key (T). False: open mic (voice activation).</summary>
        public static bool PushToTalk
        {
            get => PlayerPrefs.GetInt(Prefix + "PushToTalk", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "PushToTalk", value ? 1 : 0);
        }

        /// <summary>"Creatures hear voice chat": your real voice makes noise creatures notice (Net/VoiceNoise). Default on.</summary>
        public static bool CreaturesHear
        {
            get => PlayerPrefs.GetInt(Prefix + "CreaturesHear", 1) == 1;
            set => PlayerPrefs.SetInt(Prefix + "CreaturesHear", value ? 1 : 0);
        }

        /// <summary>How loud crewmates' voices are (0-1).</summary>
        public static float OutputVolume
        {
            get => PlayerPrefs.GetFloat(Prefix + "Output", 1f);
            set => PlayerPrefs.SetFloat(Prefix + "Output", Mathf.Clamp01(value));
        }

        /// <summary>Microphone boost (0.25-3).</summary>
        public static float MicGain
        {
            get => PlayerPrefs.GetFloat(Prefix + "MicGain", 1f);
            set => PlayerPrefs.SetFloat(Prefix + "MicGain", Mathf.Clamp(value, 0.25f, 3f));
        }

        /// <summary>Microphone device name ("" = the system default).</summary>
        public static string MicDevice
        {
            get => PlayerPrefs.GetString(Prefix + "MicDevice", "");
            set => PlayerPrefs.SetString(Prefix + "MicDevice", value ?? "");
        }

        /// <summary>Open-mic threshold (0-1): quieter than this isn't sent.</summary>
        public static float ActivationLevel
        {
            get => PlayerPrefs.GetFloat(Prefix + "Activation", 0.04f);
            set => PlayerPrefs.SetFloat(Prefix + "Activation", Mathf.Clamp(value, 0.005f, 0.3f));
        }
    }
}
