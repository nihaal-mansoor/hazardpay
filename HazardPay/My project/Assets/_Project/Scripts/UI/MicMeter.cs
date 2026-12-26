using System;
using HazardPay.Networking;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Live microphone level for the voice settings page. Records only while the page keeps calling
    /// <see cref="Touch"/> (every frame it's drawn); a frame or two after the page closes the microphone is released.
    /// The level is the RMS of the last 50 ms times the mic gain, the same measure as VoiceSettings.ActivationLevel
    /// (use <see cref="Measure"/> in the voice code so the threshold means the same thing there).
    /// </summary>
    public static class MicMeter
    {
        private const int Rate = 16000;
        private const int Window = 800; // 50 ms

        /// <summary>
        /// Optional override for where the level comes from while voice chat is capturing the mic itself (RMS after gain,
        /// or a negative value when it isn't capturing). Unset: VoiceHub.Level is used whenever voice chat is live.
        /// </summary>
        public static Func<float> ExternalLevel;

        /// <summary>Current input level (RMS after gain), smoothed for display.</summary>
        public static float Level { get; private set; }

        /// <summary>Why there's no level (no microphone, device busy...), or null.</summary>
        public static string Problem { get; private set; }

        private static int lastTouch = -100;
        private static Runner runner;

        /// <summary>Call every frame the meter is on screen.</summary>
        public static void Touch()
        {
            lastTouch = Time.frameCount;
            if (runner != null) return;
            var go = new GameObject("MicMeter") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        /// <summary>
        /// While online with voice on, VoiceHub records the mic itself; its Level is RMS after gain x5 (clamped).
        /// Returns that as plain RMS, or -1 when voice chat isn't capturing.
        /// </summary>
        private static float VoiceHubLevel()
        {
            if (!Net.IsOnline || !VoiceSettings.Enabled || VoiceHub.NoMicrophone) return -1f;
            return VoiceHub.Level / 5f;
        }

        /// <summary>RMS of the samples times the gain: the voice-activation measure.</summary>
        public static float Measure(float[] samples, int count, float gain)
        {
            count = Mathf.Min(count, samples.Length);
            if (count <= 0) return 0f;
            double sum = 0;
            for (int i = 0; i < count; i++) sum += samples[i] * samples[i];
            return (float)Math.Sqrt(sum / count) * gain;
        }

        /// <summary>The saved device if it's still plugged in, else null (the system default).</summary>
        public static string Device
        {
            get
            {
                string want = VoiceSettings.MicDevice;
                if (string.IsNullOrEmpty(want)) return null;
                return Array.IndexOf(Microphone.devices, want) >= 0 ? want : null;
            }
        }

        private class Runner : MonoBehaviour
        {
            private AudioClip clip;
            private string device;
            private readonly float[] buffer = new float[Window];

            private void Update()
            {
                bool wanted = Time.frameCount - lastTouch <= 2;
                if (!wanted)
                {
                    Stop();
                    Level = 0f;
                    Problem = null;
                    return;
                }

                float dt = Time.unscaledDeltaTime;
                float external = ExternalLevel != null ? ExternalLevel() : VoiceHubLevel();
                if (external >= 0f)
                {
                    // Voice chat already has the microphone: show its level instead of opening the device twice.
                    Stop();
                    Problem = null;
                    Show(external, dt);
                    return;
                }

                if (Microphone.devices.Length == 0)
                {
                    Stop();
                    Problem = "No microphone found.";
                    Level = 0f;
                    return;
                }

                string want = Device;
                if (clip == null || want != device)
                {
                    Stop();
                    if (Microphone.IsRecording(want))
                    {
                        Problem = "Microphone in use by voice chat.";
                        Level = 0f;
                        return;
                    }
                    device = want;
                    clip = Microphone.Start(device, true, 1, Rate);
                    if (clip == null)
                    {
                        Problem = "Couldn't open the microphone.";
                        return;
                    }
                }

                Problem = null;
                int pos = Microphone.GetPosition(device);
                if (pos <= 0) return; // not started yet
                int start = pos - Window;
                if (start < 0) start += clip.samples;
                clip.GetData(buffer, start); // wraps around the looping clip
                Show(Measure(buffer, Window, VoiceSettings.MicGain), dt);
            }

            /// <summary>Fast attack, slower release, like a real VU meter.</summary>
            private static void Show(float raw, float dt)
            {
                Level = raw > Level ? raw : Mathf.MoveTowards(Level, raw, dt * 0.5f);
            }

            private void Stop()
            {
                if (clip == null) return;
                Microphone.End(device);
                Destroy(clip);
                clip = null;
            }

            private void OnDisable() => Stop();
        }
    }
}
