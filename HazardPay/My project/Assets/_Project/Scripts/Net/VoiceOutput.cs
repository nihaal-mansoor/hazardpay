using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Plays one crewmate's voice (made by <see cref="NetVoice"/> on a child of their contractor, at head height).
    /// A jitter buffer of decoded 16 kHz samples is drained on the audio thread and resampled to the output rate.
    /// The AudioSource plays a looping clip of all ones; OnAudioFilterRead multiplies the voice into it, so Unity's
    /// own 3D panning and distance rolloff apply to the voice (a streaming PCMReaderCallback clip would be read in
    /// large chunks ahead of time and add a lot of delay).
    /// Also does the walkie-talkie sound (band-pass 300-3400 Hz, light distortion, hiss, squelch clicks) and the
    /// muffling when there's a wall between you.
    /// Web analogy: an AudioWorklet fed from a WebSocket.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceOutput : MonoBehaviour
    {
        /// <summary>Start playing once this much is buffered (80 ms): absorbs network jitter.</summary>
        private const int Prebuffer = 1280;
        /// <summary>More than this buffered (400 ms) means we're falling behind: skip ahead to keep the delay down.</summary>
        private const int MaxBuffered = 6400;
        private const int TrimTo = 1600;

        private readonly object sync = new object();
        private readonly float[] ring = new float[VoiceCodec.SampleRate]; // one second
        private long written;
        private double readPos;
        private bool playing;

        private int outRate = 48000;
        private double step = 1d / 3d;

        // Set from the main thread, read on the audio thread.
        private volatile bool radio;
        private volatile float muffle;
        private volatile float gain = 1f;
        private volatile bool startClick, endClickPending;

        // Audio-thread state.
        private float hpIn, hpOut, lp1, lp2, muffleLp;
        private int clickLeft, clickLength;
        private uint rng = 0x9E3779B9u;

        public AudioSource Source { get; private set; }

        /// <summary>Walkie-talkie sound (2D, band-passed) instead of a voice in the room.</summary>
        public bool Radio { get => radio; set => radio = value; }
        /// <summary>0 clear, 1 behind a wall.</summary>
        public float Muffle { get => muffle; set => muffle = Mathf.Clamp01(value); }
        public float Gain { get => gain; set => gain = Mathf.Max(0f, value); }

        public int Buffered
        {
            get
            {
                lock (sync) return (int)(written - readPos);
            }
        }

        private void Awake()
        {
            outRate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            step = VoiceCodec.SampleRate / (double)outRate;

            Source = GetComponent<AudioSource>();
            var ones = new float[outRate];
            for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
            AudioClip clip = AudioClip.Create("VoiceCarrier", ones.Length, 1, outRate, false);
            clip.SetData(ones, 0);
            Source.clip = clip;
            Source.loop = true;
            Source.playOnAwake = false;
            Source.dopplerLevel = 0f;
            Source.spread = 0f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = 1.5f;
            Source.maxDistance = NetVoice.HearingRange;
            Source.spatialBlend = 1f;
            Source.priority = 32; // voices are never the ones that get culled
            Source.Play();
        }

        /// <summary>Adds decoded samples (16 kHz).</summary>
        public void Write(float[] samples, int count)
        {
            lock (sync)
            {
                for (int i = 0; i < count; i++) ring[(written + i) % ring.Length] = samples[i];
                written += count;
                TrimLocked();
            }
        }

        /// <summary>Fills a gap left by lost packets, so the words after it stay in time.</summary>
        public void WriteSilence(int count)
        {
            lock (sync)
            {
                for (int i = 0; i < count; i++) ring[(written + i) % ring.Length] = 0f;
                written += count;
                TrimLocked();
            }
        }

        private void TrimLocked()
        {
            if (written - readPos > MaxBuffered) readPos = written - TrimTo;
        }

        /// <summary>The squelch click when a radio transmission starts.</summary>
        public void ClickStart() => startClick = true;

        /// <summary>The squelch click when it ends (played once what's buffered has run out).</summary>
        public void ClickEnd() => endClickPending = true;

        private float Noise()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0xFFFFFF) / 8388608f - 1f;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            bool isRadio = radio;
            float m = muffle, g = gain;
            float dt = 1f / outRate;
            float hpA = HighPassCoefficient(300f, dt);
            float lpK = LowPassCoefficient(3400f, dt);
            float muffleK = LowPassCoefficient(Mathf.Lerp(18000f, 650f, m), dt);

            if (startClick)
            {
                startClick = false;
                clickLength = clickLeft = outRate / 22; // ~45 ms
            }

            lock (sync)
            {
                for (int f = 0; f < frames; f++)
                {
                    float s = 0f;
                    double available = written - readPos;
                    if (!playing && available >= Prebuffer) playing = true;
                    if (playing)
                    {
                        if (available < 2d) playing = false; // ran dry: wait for the next burst
                        else
                        {
                            long i0 = (long)readPos;
                            float frac = (float)(readPos - i0);
                            float a = ring[i0 % ring.Length], b = ring[(i0 + 1) % ring.Length];
                            s = a + (b - a) * frac;
                            readPos += step;
                        }
                    }

                    if (endClickPending && !playing && clickLeft <= 0)
                    {
                        endClickPending = false;
                        clickLength = clickLeft = outRate / 11; // ~90 ms "kssht"
                    }

                    if (isRadio)
                    {
                        // Band-pass (300 Hz high-pass, two 3.4 kHz low-pass poles), driven into a soft clip, plus hiss.
                        hpOut = hpA * (hpOut + s - hpIn);
                        hpIn = s;
                        lp1 += lpK * (hpOut - lp1);
                        lp2 += lpK * (lp1 - lp2);
                        float driven = lp2 * 3.2f;
                        s = driven / (1f + Mathf.Abs(driven)) * 0.9f;
                        if (playing) s += Noise() * 0.012f;
                    }
                    else if (m > 0.001f)
                    {
                        muffleLp += muffleK * (s - muffleLp);
                        s = Mathf.Lerp(s, muffleLp * 1.15f, Mathf.Min(1f, m * 1.5f)) * (1f - 0.35f * m);
                    }

                    if (clickLeft > 0)
                    {
                        float env = clickLeft / (float)clickLength;
                        s += Noise() * 0.22f * env * env + (clickLeft % 40 < 20 ? 0.05f : -0.05f) * env;
                        clickLeft--;
                    }

                    s *= g;
                    int o = f * channels;
                    for (int c = 0; c < channels; c++) data[o + c] *= s;
                }
            }
        }

        private static float HighPassCoefficient(float cutoff, float dt)
        {
            float rc = 1f / (2f * Mathf.PI * cutoff);
            return rc / (rc + dt);
        }

        private static float LowPassCoefficient(float cutoff, float dt)
        {
            float rc = 1f / (2f * Mathf.PI * cutoff);
            return dt / (rc + dt);
        }
    }
}
