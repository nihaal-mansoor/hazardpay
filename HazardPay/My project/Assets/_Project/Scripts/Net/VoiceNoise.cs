using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// "It hears you": creatures hear the players' real voices (docs/MECHANICS-PROPOSALS.md, C). A voice level
    /// (0-1: the microphone RMS after gain x5, the same number VoiceHub sends in every packet) becomes a noise radius:
    /// a whisper is almost nothing, normal talk carries about 6-8 m, a shout 18-25 m. The host turns each speaker's
    /// frames into <see cref="Noise"/> at their position (at most every <see cref="Interval"/> s per player); in single
    /// player a small runner reads the microphone itself (only while push-to-talk is held, or in open-mic mode).
    /// Walkie-talkie transmissions also crackle at the receiving radio (<see cref="RadioRadius"/>).
    /// Web analogy: a rate-limited "event" emitter fed by an audio-level meter.
    /// </summary>
    public class VoiceNoise : MonoBehaviour
    {
        /// <summary>Seconds between noises from one speaker.</summary>
        public const float Interval = 0.5f;
        /// <summary>The crackle of a received radio transmission, heard around the receiver (m).</summary>
        public const float RadioRadius = 3f;
        /// <summary>Radius at which the meter turns amber (normal talk) and red (shouting).</summary>
        public const float AmberRadius = 6f, RedRadius = 15f;

        // Level -> radius (metres), piecewise linear.
        private static readonly Vector2[] Curve =
        {
            new Vector2(0.07f, 0f),   // below this: silence or a whisper into the mic
            new Vector2(0.20f, 2f),   // whisper
            new Vector2(0.35f, 6f),   // quiet talk
            new Vector2(0.50f, 8f),   // normal talk
            new Vector2(0.80f, 18f),  // raised voice
            new Vector2(1.00f, 25f)   // shouting
        };

        /// <summary>The noise radius for a voice level (0-1). 0 = nothing creatures could hear.</summary>
        public static float RadiusFor(float level)
        {
            if (level <= Curve[0].x) return 0f;
            for (int i = 1; i < Curve.Length; i++)
            {
                if (level > Curve[i].x) continue;
                float t = Mathf.InverseLerp(Curve[i - 1].x, Curve[i].x, level);
                return Mathf.Lerp(Curve[i - 1].y, Curve[i].y, t);
            }
            return Curve[Curve.Length - 1].y;
        }

        /// <summary>0 quiet enough, 1 amber (talking), 2 red (shouting): for the mic meters.</summary>
        public static int ToneFor(float level)
        {
            float r = RadiusFor(level);
            return r >= RedRadius ? 2 : r >= AmberRadius ? 1 : 0;
        }

        public static Color ToneColour(int tone, Color normal) =>
            tone >= 2 ? new Color(0.95f, 0.25f, 0.2f) : tone == 1 ? new Color(1f, 0.7f, 0.15f) : normal;

        // ---------- Host: speakers ----------

        private static readonly Dictionary<ulong, float> NextAt = new Dictionary<ulong, float>();

        /// <summary>The noise radii made so far (for tests); each call to <see cref="Feed"/> that emitted adds one.</summary>
        public static int Emitted { get; private set; }

        /// <summary>
        /// Host (or solo): one frame of a speaker's voice. Makes noise at their position when it is loud enough and the
        /// throttle allows. Returns the radius emitted, or 0.
        /// </summary>
        public static float Feed(ulong speaker, Vector3 position, float level, float now)
        {
            if (NextAt.TryGetValue(speaker, out float next) && now < next) return 0f;
            float radius = RadiusFor(level);
            if (radius < 1f) return 0f;
            NextAt[speaker] = now + Interval;
            Emitted++;
            Noise.MakeLocal(position, radius);
            return radius;
        }

        public static void ForgetSpeakers() => NextAt.Clear();

        /// <summary>Host: a relayed frame. Skips the dead, and voices whose owner turned "Creatures hear voice chat" off.</summary>
        public static void FromFrame(ulong speaker, NetPlayer from, VoiceCodec.Flags flags, byte level)
        {
            if (from == null || (flags & (VoiceCodec.Flags.End | VoiceCodec.Flags.Dead | VoiceCodec.Flags.Quiet)) != 0) return;
            if (!from.IsAlive.Value) return;
            Feed(speaker, from.transform.position, level / 255f, Time.unscaledTime);
        }

        // ---------- Radio ----------

        private static float nextCrackle;

        /// <summary>A radio transmission is coming in on your walkie: it crackles, small, around you (once every couple of seconds).</summary>
        public static void RadioCrackle(Vector3 receiver)
        {
            if (!VoiceSettings.CreaturesHear || Time.unscaledTime < nextCrackle) return;
            nextCrackle = Time.unscaledTime + 2f;
            Noise.Make(receiver, RadioRadius);
        }

        // ---------- Local microphone ----------

        /// <summary>Your own voice level right now (0-1), whichever path measures it.</summary>
        public static float LocalLevel { get; private set; }
        /// <summary>True while your voice is being counted (talking, mic on, creatures may hear).</summary>
        public static bool LocalActive { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("VoiceNoise") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<VoiceNoise>();
        }

        private void Update()
        {
            LocalActive = false;
            GameManager gm = GameManager.Instance;
            if (!VoiceSettings.Enabled || !VoiceSettings.CreaturesHear || gm == null || gm.Player == null) { LocalLevel = 0f; return; }
            if (Net.IsOnline)
            {
                // Online, VoiceHub captures the mic: its level is the same measure.
                LocalLevel = VoiceHub.Talking ? VoiceHub.Level : 0f;
                LocalActive = VoiceHub.Talking;
                return; // the host emits the noise from the relayed frames
            }

            // Solo: no voice chat, so read the mic ourselves, but only when the player means to talk.
            bool gate = VoiceSettings.PushToTalk ? Keys.Held(GameKey.PushToTalk) : true;
            if (!gate || gm.State != RunState.Landed || !gm.Player.Health.IsAlive) { LocalLevel = 0f; return; }
            MicMeter.Touch();
            float level = Mathf.Clamp01(MicMeter.Level * 5f);
            if (!VoiceSettings.PushToTalk && MicMeter.Level < VoiceSettings.ActivationLevel) level = 0f;
            LocalLevel = level;
            LocalActive = level > 0f;
            if (level > 0f) Feed(Net.LocalId, gm.Player.transform.position, level, Time.unscaledTime);
        }

        /// <summary>Solo: a small meter while you are loud enough to be heard (online, the voice chip shows it).</summary>
        private void OnGUI()
        {
            if (Net.IsOnline || Event.current.type != EventType.Repaint || !LocalActive) return;
            int tone = ToneFor(LocalLevel);
            if (tone == 0 || UIState.AnyMenuOpen) return;
            UiKit.Begin();
            float h = UiKit.Height;
            UiKit.Bar(new Rect(496f, h - 68f, 120f, 6f), LocalLevel, ToneColour(tone, UiKit.Yellow), new Color(1f, 1f, 1f, 0.12f));
        }
    }
}
