using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Voice chat for one crewmate (docs/COOP.md, "Voice chat"). Lives on every NetPlayer (added by the prefab, or by
    /// <see cref="VoiceHub"/> if the prefab predates it). On the machines of everyone else it plays that crewmate's
    /// voice from their head: 3D in the room (linear rolloff to <see cref="HearingRange"/>, muffled through walls),
    /// or flat with a radio filter when they key a walkie-talkie and you carry one too.
    /// Capturing, sending and relaying are done once per machine by <see cref="VoiceHub"/>.
    /// Dead crewmates (spectating) talk only to each other, and still hear the living (see <see cref="DeadHearLiving"/>).
    /// </summary>
    public class NetVoice : MonoBehaviour
    {
        /// <summary>A voice fades out linearly to silence at this distance (metres).</summary>
        public const float HearingRange = 25f;

        /// <summary>
        /// Lethal Company style: the dead can't be heard by the living, but they still hear the living around them
        /// (relative to the spectator camera). Set false to make the dead hear only each other.
        /// </summary>
        public static readonly bool DeadHearLiving = true;

        // ---------- For the HUD ----------

        /// <summary>You carry a walkie-talkie (hotbar or bag): holding push-to-talk also goes out over the radio.</summary>
        public static bool LocalHasRadio => VoiceHub.LocalHasRadio;
        /// <summary>Your mic is open and being sent right now.</summary>
        public static bool LocalTalking => VoiceHub.Talking;
        /// <summary>You're talking over the walkie-talkie right now.</summary>
        public static bool LocalOnRadio => VoiceHub.TalkingOnRadio;
        /// <summary>Your microphone level (0-1), after the mic gain.</summary>
        public static float LocalLevel => VoiceHub.Level;

        /// <summary>The voice component of a crewmate (added on the fly if missing).</summary>
        public static NetVoice For(ulong clientId)
        {
            NetPlayer p = NetPlayer.For(clientId);
            if (p == null) return null;
            return p.TryGetComponent(out NetVoice v) ? v : p.gameObject.AddComponent<NetVoice>();
        }

        // ---------- One crewmate ----------

        /// <summary>This crewmate is talking right now (as heard on this machine).</summary>
        public bool Speaking => !ended && Time.unscaledTime - lastPacket < 0.3f;
        /// <summary>Talking over the walkie-talkie (heard on the radio here).</summary>
        public bool SpeakingOnRadio => Speaking && heardOnRadio;
        /// <summary>Talking from beyond the grave (spectating).</summary>
        public bool SpeakingDead => Speaking && (burstFlags & VoiceCodec.Flags.Dead) != 0;
        /// <summary>Their mic level (0-1), for the speaking icon.</summary>
        public float Level { get; private set; }

        public NetPlayer Player { get; private set; }

        private VoiceOutput output;
        private ushort lastSeq;
        private bool haveSeq;
        private float lastPacket = -10f;
        private bool ended = true;
        private bool heardOnRadio;
        private VoiceCodec.Flags burstFlags;
        private float muffleTarget, muffle;
        private float nextOcclusionCheck;

        private static readonly float[] Decoded = new float[VoiceCodec.FrameSamples];
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private void Awake()
        {
            Player = GetComponent<NetPlayer>();
        }

        private void OnDestroy()
        {
            if (output != null) Destroy(output.gameObject);
        }

        private bool IsRemote => Player != null && Player.IsSpawned && !Player.IsOwner;

        private void EnsureOutput()
        {
            if (output != null) return;
            var go = new GameObject("Voice");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.62f, 0f); // mouth height
            go.AddComponent<AudioSource>();
            output = go.AddComponent<VoiceOutput>();
            output.Source.volume = 0f;
        }

        /// <summary>A packet of this crewmate's voice arrived (from the host, or captured by the host itself).</summary>
        public void Receive(VoiceCodec.Flags flags, ushort seq, VoiceCodec.State state, byte level, byte[] audio, int audioOffset, bool hasAudio)
        {
            if (!IsRemote) return;
            EnsureOutput();
            float now = Time.unscaledTime;
            bool recent = now - lastPacket < 1f;

            // Late or duplicate: skip it (a fresh start after a long pause accepts anything, e.g. after a rejoin).
            if (haveSeq && recent && !VoiceCodec.Newer(seq, lastSeq)) return;
            int gap = haveSeq && recent ? (ushort)(seq - lastSeq) - 1 : 0;
            lastSeq = seq;
            haveSeq = true;

            if ((flags & VoiceCodec.Flags.End) != 0)
            {
                EndBurst();
                return;
            }

            bool newBurst = ended;
            if (newBurst)
            {
                ended = false;
                burstFlags = flags;
                heardOnRadio = HearsOnRadio(flags);
                if (heardOnRadio) output.ClickStart();
            }
            else if (gap > 0 && gap <= 3) output.WriteSilence(gap * VoiceCodec.FrameSamples);

            if (hasAudio)
            {
                VoiceCodec.Decode(audio, audioOffset, state, Decoded);
                output.Write(Decoded, VoiceCodec.FrameSamples);
            }
            Level = level / 255f;
            lastPacket = now;
        }

        private void EndBurst()
        {
            if (ended) return;
            ended = true;
            if (heardOnRadio && output != null) output.ClickEnd();
        }

        /// <summary>A radio transmission is heard on the radio if you're alive and carry a walkie-talkie yourself.</summary>
        private static bool HearsOnRadio(VoiceCodec.Flags flags) =>
            (flags & VoiceCodec.Flags.Radio) != 0 && (flags & VoiceCodec.Flags.Dead) == 0 && VoiceHub.LocalAlive && VoiceHub.LocalHasRadio;

        private void Update()
        {
            if (!IsRemote || output == null) return;
            if (!ended && Time.unscaledTime - lastPacket > 0.3f) EndBurst(); // the End packet got lost
            if (!Speaking) Level = Mathf.MoveTowards(Level, 0f, Time.unscaledDeltaTime * 4f);
            if (SpeakingOnRadio && VoiceHub.LocalAlive)
            {
                // The radio crackles at your hip: creatures near YOU hear it (small).
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Player != null) VoiceNoise.RadioCrackle(gm.Player.transform.position);
            }
            ApplyMode();
        }

        /// <summary>How this voice should sound here: 3D in the room, flat on the radio, or not at all.</summary>
        private void ApplyMode()
        {
            AudioSource src = output.Source;
            float volume = VoiceSettings.OutputVolume;
            bool speakerAlive = Player.IsAlive.Value && (burstFlags & VoiceCodec.Flags.Dead) == 0;
            bool localAlive = VoiceHub.LocalAlive;
            bool radio = false, flat = false;
            float gain = 1f;

            if (!speakerAlive)
            {
                // The dead talk among themselves, everywhere, as if over the same channel.
                flat = true;
                if (localAlive) volume = 0f;
            }
            else if (!localAlive)
            {
                flat = true;
                if (!DeadHearLiving) volume = 0f;
                else
                {
                    // Spectating: hear the living around the camera you're watching through.
                    Camera cam = Camera.main;
                    Vector3 ear = cam != null ? cam.transform.position : transform.position;
                    float d = Vector3.Distance(ear, output.transform.position);
                    volume *= Mathf.Clamp01(1f - (d - 1.5f) / (HearingRange - 1.5f));
                }
            }
            else if (heardOnRadio) // stays on the radio until the next burst decides, so the tail and the end click sound right
            {
                radio = flat = true;
                gain = 1.5f; // the band-pass takes a lot of the loudness away
            }

            src.spatialBlend = flat ? 0f : 1f;
            src.volume = volume;
            output.Radio = radio;
            output.Gain = gain;

            // Through walls: muffled (checked a few times a second; 3D only).
            if (!flat && Time.unscaledTime >= nextOcclusionCheck)
            {
                nextOcclusionCheck = Time.unscaledTime + 0.12f;
                muffleTarget = Occluded() ? 1f : 0f;
            }
            if (flat) muffleTarget = 0f;
            muffle = Mathf.MoveTowards(muffle, muffleTarget, Time.unscaledDeltaTime * 5f);
            output.Muffle = muffle;
        }

        private bool Occluded()
        {
            GameManager gm = GameManager.Instance;
            Transform ear = gm != null && gm.Player != null && gm.Player.Camera != null ? gm.Player.Camera.transform : Camera.main != null ? Camera.main.transform : null;
            if (ear == null) return false;
            Vector3 from = ear.position, to = output.transform.position;
            Vector3 dir = to - from;
            float distance = dir.magnitude;
            if (distance < 0.5f || distance > HearingRange) return false;
            int n = Physics.RaycastNonAlloc(from, dir / distance, Hits, distance - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform t = Hits[i].transform;
                if (t == null || t.IsChildOf(transform)) continue; // the speaker's own body
                if (gm != null && gm.Player != null && t.IsChildOf(gm.Player.transform)) continue;
                if (Hits[i].rigidbody != null && !Hits[i].rigidbody.isKinematic) continue; // loose props and items don't block sound
                return true;
            }
            return false;
        }
    }
}
