using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Placeholder sound effects generated in code (no audio files needed yet).
    /// Real sounds replace these in the audio pass.
    /// </summary>
    public static class Sfx
    {
        private const int Rate = 44100;
        private static AudioSource source2D;

        private static AudioClip shot, swing, hit, kill, sell, siren, tell, hurt, rare, pickup, deny, door, roar, empty, reload;

        public static AudioClip Shot => shot != null ? shot : (shot = Noise("shot", 0.25f, 0.9f, 14f, 0.55f));
        public static AudioClip Swing => swing != null ? swing : (swing = Noise("swing", 0.14f, 0.35f, 22f, 0.12f));
        public static AudioClip Hit => hit != null ? hit : (hit = Tone("hit", 0.06f, 1400f, 1700f, 0.35f, 40f));
        public static AudioClip Kill => kill != null ? kill : (kill = Notes("kill", 0.07f, 0.4f, 900f, 1350f));
        public static AudioClip Sell => sell != null ? sell : (sell = Notes("sell", 0.08f, 0.4f, 660f, 880f, 1320f));
        public static AudioClip Siren => siren != null ? siren : (siren = Tone("siren", 2.2f, 380f, 900f, 0.3f, 0.4f, true));
        public static AudioClip Tell => tell != null ? tell : (tell = Notes("tell", 0.045f, 0.5f, 2600f, 0f, 2600f, 0f, 2600f));
        public static AudioClip Hurt => hurt != null ? hurt : (hurt = Tone("hurt", 0.25f, 180f, 70f, 0.8f, 9f));
        public static AudioClip Rare => rare != null ? rare : (rare = Notes("rare", 0.09f, 0.35f, 1568f, 2093f, 2637f));
        public static AudioClip Pickup => pickup != null ? pickup : (pickup = Tone("pickup", 0.08f, 500f, 900f, 0.3f, 18f));
        public static AudioClip Deny => deny != null ? deny : (deny = Tone("deny", 0.16f, 210f, 150f, 0.25f, 8f, true));
        public static AudioClip Door => door != null ? door : (door = Noise("door", 0.9f, 0.5f, 2.5f, 0.04f));
        public static AudioClip Roar => roar != null ? roar : (roar = Noise("roar", 1.6f, 1f, 1.6f, 0.025f));
        public static AudioClip Empty => empty != null ? empty : (empty = Tone("empty", 0.03f, 3000f, 2500f, 0.25f, 60f, true));
        public static AudioClip Reload => reload != null ? reload : (reload = Notes("reload", 0.05f, 0.3f, 1200f, 0f, 800f));

        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (source2D == null)
            {
                var go = new GameObject("Sfx2D");
                source2D = go.AddComponent<AudioSource>();
                source2D.spatialBlend = 0f;
                source2D.ignoreListenerPause = true;
            }
            source2D.PlayOneShot(clip, volume);
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        // ---------- Generators ----------

        private static AudioClip Noise(string name, float duration, float volume, float decay, float smoothing)
        {
            int n = Mathf.CeilToInt(Rate * duration);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float filtered = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                filtered += smoothing * (white - filtered); // Simple low-pass: lower = deeper sound.
                float attack = Mathf.Clamp01(t / 0.004f);
                data[i] = filtered * volume * attack * Mathf.Exp(-t * decay) * (1f / Mathf.Max(0.15f, smoothing));
            }
            Normalise(data, volume);
            return Make(name, data);
        }

        private static AudioClip Tone(string name, float duration, float startHz, float endHz, float volume,
            float decay, bool square = false)
        {
            int n = Mathf.CeilToInt(Rate * duration);
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float hz = Mathf.Lerp(startHz, endHz, t / duration);
                phase += 2.0 * Mathf.PI * hz / Rate;
                float s = Mathf.Sin((float)phase);
                if (square) s = Mathf.Sign(s) * 0.6f;
                float attack = Mathf.Clamp01(t / 0.005f);
                data[i] = s * volume * attack * Mathf.Exp(-t * decay);
            }
            return Make(name, data);
        }

        /// <summary>A sequence of short notes. A frequency of 0 is a gap.</summary>
        private static AudioClip Notes(string name, float noteDuration, float volume, params float[] frequencies)
        {
            int per = Mathf.CeilToInt(Rate * noteDuration);
            var data = new float[per * frequencies.Length];
            for (int k = 0; k < frequencies.Length; k++)
            {
                float hz = frequencies[k];
                if (hz <= 0f) continue;
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 12f);
                    data[k * per + i] = Mathf.Sin(2f * Mathf.PI * hz * t) * volume * env;
                }
            }
            return Make(name, data);
        }

        private static void Normalise(float[] data, float peak)
        {
            float max = 0f;
            foreach (float s in data) max = Mathf.Max(max, Mathf.Abs(s));
            if (max < 0.0001f) return;
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
