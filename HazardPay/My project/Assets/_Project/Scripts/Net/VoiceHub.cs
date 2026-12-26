using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// The voice chat switchboard, one per machine (docs/COOP.md, "Voice chat"). Creates itself; only does anything
    /// while a co-op session is running (nothing is ever recorded in single player).
    /// - Captures your microphone (16 kHz mono, <see cref="VoiceSettings"/>: device, gain, push-to-talk or voice
    ///   activation), encodes 20 ms frames (<see cref="VoiceCodec"/>) and sends them to the host, unreliable.
    /// - On the host, relays every frame to the crewmates who could hear it (in range, on the radio, or dead).
    /// - Hands received frames to the speaker's <see cref="NetVoice"/>.
    /// - Draws the speaking icons over heads, the radio/dead talkers list, and your own TALKING chip.
    /// Web analogy: a WebSocket hub that forwards audio frames between peers, with a little canvas overlay.
    /// </summary>
    public class VoiceHub : MonoBehaviour
    {
        private static VoiceHub instance;

        public static bool LocalHasRadio { get; private set; }
        public static bool LocalAlive { get; private set; } = true;
        public static bool Talking { get; private set; }
        public static bool TalkingOnRadio { get; private set; }
        public static float Level { get; private set; }
        /// <summary>No microphone found (voice chat is listen-only).</summary>
        public static bool NoMicrophone { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("VoiceHub");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VoiceHub>();
        }

        // ---------- Microphone ----------

        private bool micOn;
        private string micName;          // null = the system default
        private AudioClip micClip;
        private int micRate, micPos, micChunk;
        private float[] micChunkBuf;
        private double resampleAt;
        private float resamplePrev, antiAlias;

        private readonly float[] pending = new float[8192]; // 16 kHz samples waiting to make a frame
        private int pendingCount;
        private readonly float[] frame = new float[VoiceCodec.FrameSamples];
        private readonly float[] preroll = new float[VoiceCodec.FrameSamples];
        private bool hasPreroll;

        // ---------- Sending ----------

        private VoiceCodec.State encoder;
        private ushort seq;
        private bool open, openRadio;
        private float hangUntil;
        private readonly byte[] adpcm = new byte[VoiceCodec.FrameBytes];
        private readonly byte[] packet = new byte[VoiceCodec.MaxPacketBytes];
        private readonly byte[] received = new byte[VoiceCodec.MaxPacketBytes];
        private readonly List<ulong> targets = new List<ulong>(4);
        private CustomMessagingManager registered;
        private float nextDeviceCheck;

        private void Update()
        {
            UpdateLocalState();
            NetworkManager nm = NetworkManager.Singleton;
            if (!Net.IsOnline || nm == null)
            {
                StopMic();
                registered = null;
                Attach.Clear();
                return;
            }

            Register(nm);
            EnsureVoices();

            NetPlayer me = NetPlayer.For(nm.LocalClientId);
            bool want = VoiceSettings.Enabled && me != null && me.IsSpawned;
            if (Time.unscaledTime >= nextDeviceCheck)
            {
                nextDeviceCheck = Time.unscaledTime + 2f; // Microphone.devices allocates: don't ask every frame
                NoMicrophone = Microphone.devices.Length == 0;
            }
            if (!want || NoMicrophone)
            {
                StopMic();
                return;
            }

            string device = ResolveDevice(VoiceSettings.MicDevice);
            if (!micOn || device != micName) StartMic(device);
            if (micOn) Capture();
        }

        private void OnDisable() => StopMic();

        private static void UpdateLocalState()
        {
            GameManager gm = GameManager.Instance;
            var p = gm != null ? gm.Player : null;
            LocalAlive = p == null || p.Health.IsAlive;
            LocalHasRadio = p != null && Content.Walkie != null && p.Inventory.CountItem(Content.Walkie) > 0;
        }

        /// <summary>Crewmates on prefabs made before voice chat get their voice component here.</summary>
        private static readonly HashSet<NetPlayer> Attach = new HashSet<NetPlayer>();

        private static void EnsureVoices()
        {
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || Attach.Contains(p)) continue;
                if (!p.TryGetComponent(out NetVoice _)) p.gameObject.AddComponent<NetVoice>();
                Attach.Add(p);
            }
            Attach.RemoveWhere(p => p == null);
        }

        private static string ResolveDevice(string wanted)
        {
            if (string.IsNullOrEmpty(wanted)) return null;
            foreach (string d in Microphone.devices)
                if (d == wanted) return d;
            return null; // unplugged: fall back to the default
        }

        private void StartMic(string device)
        {
            StopMic();
            Microphone.GetDeviceCaps(device, out int min, out int max);
            int rate = min == 0 && max == 0 ? VoiceCodec.SampleRate : Mathf.Clamp(VoiceCodec.SampleRate, min, max);
            micClip = Microphone.Start(device, true, 1, rate);
            micName = device;
            micOn = true; // even if it failed: don't retry every frame (a settings change retries)
            if (micClip == null) return;
            micRate = micClip.frequency;
            micChunk = ChunkSize(micClip.samples, micRate);
            micChunkBuf = new float[micChunk];
            micPos = 0;
            resampleAt = 0d;
            resamplePrev = antiAlias = 0f;
            pendingCount = 0;
        }

        /// <summary>Reads in chunks that divide the clip length exactly, so a read never runs past the end of the loop.</summary>
        private static int ChunkSize(int clipSamples, int rate)
        {
            for (int c = Mathf.Max(32, rate / 100); c >= 32; c--)
                if (clipSamples % c == 0) return c;
            return clipSamples;
        }

        private void StopMic()
        {
            if (micOn && micClip != null) Microphone.End(micName);
            if (micClip != null) Destroy(micClip);
            micClip = null;
            micOn = false;
            if (open) SendEnd();
            open = false;
            Talking = TalkingOnRadio = false;
            Level = 0f;
        }

        private void Capture()
        {
            if (micClip == null) return;
            int pos = Microphone.GetPosition(micName);
            int len = micClip.samples;
            if (pos < 0 || pos >= len) return;
            int available = (pos - micPos + len) % len;
            if (available > len / 2)
            {
                // We fell far behind (a hitch): jump to now.
                micPos = (pos - pos % micChunk + len) % len;
                return;
            }
            while (available >= micChunk)
            {
                micClip.GetData(micChunkBuf, micPos);
                micPos = (micPos + micChunk) % len;
                available -= micChunk;
                Resample(micChunkBuf, micChunk);
            }
            while (pendingCount >= VoiceCodec.FrameSamples)
            {
                System.Array.Copy(pending, 0, frame, 0, VoiceCodec.FrameSamples);
                pendingCount -= VoiceCodec.FrameSamples;
                System.Array.Copy(pending, VoiceCodec.FrameSamples, pending, 0, pendingCount);
                ProcessFrame();
            }
        }

        /// <summary>Mic rate -> 16 kHz (linear, with a gentle low-pass first when downsampling).</summary>
        private void Resample(float[] input, int n)
        {
            if (micRate == VoiceCodec.SampleRate)
            {
                int take = Mathf.Min(n, pending.Length - pendingCount);
                System.Array.Copy(input, 0, pending, pendingCount, take);
                pendingCount += take;
                return;
            }
            if (micRate > VoiceCodec.SampleRate)
            {
                float k = Mathf.Clamp01(2f * Mathf.PI * 7000f / micRate);
                for (int i = 0; i < n; i++) input[i] = antiAlias += k * (input[i] - antiAlias);
            }
            double ratio = micRate / (double)VoiceCodec.SampleRate;
            double p = resampleAt;
            while (p < n - 1 && pendingCount < pending.Length)
            {
                int i = (int)System.Math.Floor(p);
                float f = (float)(p - i);
                float a = i < 0 ? resamplePrev : input[i];
                float b = input[i + 1];
                pending[pendingCount++] = a + (b - a) * f;
                p += ratio;
            }
            resampleAt = p - n;
            resamplePrev = input[n - 1];
        }

        private void ProcessFrame()
        {
            float gain = VoiceSettings.MicGain;
            double sum = 0d;
            for (int i = 0; i < frame.Length; i++)
            {
                float s = Mathf.Clamp(frame[i] * gain, -1f, 1f);
                frame[i] = s;
                sum += s * s;
            }
            float rms = Mathf.Sqrt((float)(sum / frame.Length));
            Level = Mathf.Max(Mathf.Clamp01(rms * 5f), Level * 0.8f);

            float now = Time.unscaledTime;
            bool ptt = Keys.Held(GameKey.PushToTalk);
            bool radio = ptt && LocalHasRadio && LocalAlive;
            bool gate;
            if (VoiceSettings.PushToTalk) gate = ptt;
            else
            {
                if (rms >= VoiceSettings.ActivationLevel) hangUntil = now + 0.4f;
                gate = ptt || now < hangUntil;
            }

            if (gate)
            {
                if (!open || radio != openRadio)
                {
                    if (open) SendEnd(); // switching between room and radio: a fresh burst
                    open = true;
                    openRadio = radio;
                    if (radio) Sfx.Play2D(Sfx.UiTick, 0.5f); // your own walkie clicks as you key it
                    if (!VoiceSettings.PushToTalk && hasPreroll) Send(preroll, radio); // don't clip the first syllable
                }
                Send(frame, radio);
            }
            else if (open) SendEnd();

            System.Array.Copy(frame, preroll, frame.Length);
            hasPreroll = true;
            Talking = open;
            TalkingOnRadio = open && openRadio;
        }

        // ---------- Network ----------

        private void Register(NetworkManager nm)
        {
            CustomMessagingManager cmm = nm.CustomMessagingManager;
            if (cmm == null || cmm == registered) return;
            cmm.RegisterNamedMessageHandler(VoiceCodec.UpMessage, OnUp);
            cmm.RegisterNamedMessageHandler(VoiceCodec.DownMessage, OnDown);
            registered = cmm;
        }

        private void Send(float[] samples, bool radio)
        {
            VoiceCodec.State start = VoiceCodec.Encode(samples, 0, adpcm, ref encoder);
            VoiceCodec.Flags flags = radio ? VoiceCodec.Flags.Radio : VoiceCodec.Flags.None;
            if (!LocalAlive) flags |= VoiceCodec.Flags.Dead;
            if (!VoiceSettings.CreaturesHear) flags |= VoiceCodec.Flags.Quiet;
            int n = WriteHeader(flags, start);
            System.Array.Copy(adpcm, 0, packet, n, VoiceCodec.FrameBytes);
            Deliver(n + VoiceCodec.FrameBytes);
        }

        private void SendEnd()
        {
            bool wasRadio = openRadio;
            open = false;
            openRadio = false;
            Talking = TalkingOnRadio = false;
            if (wasRadio) Sfx.Play2D(Sfx.UiTick, 0.35f);
            VoiceCodec.Flags flags = VoiceCodec.Flags.End | (wasRadio ? VoiceCodec.Flags.Radio : VoiceCodec.Flags.None);
            if (!LocalAlive) flags |= VoiceCodec.Flags.Dead;
            if (!VoiceSettings.CreaturesHear) flags |= VoiceCodec.Flags.Quiet;
            Deliver(WriteHeader(flags, default));
        }

        private int WriteHeader(VoiceCodec.Flags flags, VoiceCodec.State state)
        {
            seq++;
            packet[0] = (byte)flags;
            packet[1] = (byte)seq;
            packet[2] = (byte)(seq >> 8);
            packet[3] = (byte)state.Predictor;
            packet[4] = (byte)(state.Predictor >> 8);
            packet[5] = state.Index;
            packet[6] = (byte)Mathf.RoundToInt(Mathf.Clamp01(Level) * 255f);
            return VoiceCodec.HeaderBytes;
        }

        private void Deliver(int length)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            if (nm.IsServer)
            {
                Relay(nm, nm.LocalClientId, packet, length);
                return;
            }
            if (!nm.IsConnectedClient) return;
            var writer = new FastBufferWriter(length, Allocator.Temp);
            using (writer)
            {
                writer.WriteBytesSafe(packet, length);
                nm.CustomMessagingManager.SendNamedMessage(VoiceCodec.UpMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.Unreliable);
            }
        }

        /// <summary>Host: a crewmate's frame arrived.</summary>
        private void OnUp(ulong sender, FastBufferReader reader)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            int length = Mathf.Min(reader.Length - reader.Position, VoiceCodec.HeaderBytes + VoiceCodec.FrameBytes);
            if (length < VoiceCodec.HeaderBytes) return;
            byte[] buffer = received;
            reader.ReadBytesSafe(ref buffer, length);
            Relay(nm, sender, buffer, length);
        }

        /// <summary>Host: pass a frame on to everyone who could hear it, and play it here.</summary>
        private void Relay(NetworkManager nm, ulong speaker, byte[] data, int length)
        {
            var flags = (VoiceCodec.Flags)data[0];
            NetPlayer from = NetPlayer.For(speaker);
            VoiceNoise.FromFrame(speaker, from, flags, data[6]); // creatures hear real voices
            targets.Clear();
            foreach (ulong id in nm.ConnectedClientsIds)
            {
                if (id == speaker) continue;
                if (id == nm.LocalClientId)
                {
                    Play(speaker, data, 0, length); // the host listens too
                    continue;
                }
                if ((flags & VoiceCodec.Flags.End) != 0 || CouldHear(from, NetPlayer.For(id), flags)) targets.Add(id);
            }
            if (targets.Count == 0) return;
            var writer = new FastBufferWriter(8 + length, Allocator.Temp);
            using (writer)
            {
                writer.WriteValueSafe(speaker);
                writer.WriteBytesSafe(data, length);
                nm.CustomMessagingManager.SendNamedMessage(VoiceCodec.DownMessage, targets, writer, NetworkDelivery.Unreliable);
            }
        }

        /// <summary>Host: saves bandwidth by not sending what the listener couldn't hear anyway.</summary>
        private static bool CouldHear(NetPlayer speaker, NetPlayer listener, VoiceCodec.Flags flags)
        {
            if (speaker == null || listener == null) return true;
            bool speakerAlive = speaker.IsAlive.Value && (flags & VoiceCodec.Flags.Dead) == 0;
            if (!listener.IsAlive.Value) return speakerAlive ? NetVoice.DeadHearLiving : true;
            if (!speakerAlive) return false;
            if ((flags & VoiceCodec.Flags.Radio) != 0) return true; // they may carry a walkie: their machine decides
            return Vector3.Distance(speaker.transform.position, listener.transform.position) <= NetVoice.HearingRange + 5f;
        }

        /// <summary>Crewmate: a frame relayed by the host.</summary>
        private void OnDown(ulong sender, FastBufferReader reader)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.IsServer) return;
            if (reader.Length - reader.Position < 8 + VoiceCodec.HeaderBytes) return;
            reader.ReadValueSafe(out ulong speaker);
            int length = Mathf.Min(reader.Length - reader.Position, VoiceCodec.HeaderBytes + VoiceCodec.FrameBytes);
            byte[] buffer = received;
            reader.ReadBytesSafe(ref buffer, length);
            Play(speaker, buffer, 0, length);
        }

        private static void Play(ulong speaker, byte[] data, int offset, int length)
        {
            NetVoice voice = NetVoice.For(speaker);
            if (voice == null) return;
            var flags = (VoiceCodec.Flags)data[offset];
            ushort sequence = (ushort)(data[offset + 1] | (data[offset + 2] << 8));
            var state = new VoiceCodec.State
            {
                Predictor = (short)(data[offset + 3] | (data[offset + 4] << 8)),
                Index = data[offset + 5]
            };
            bool hasAudio = length >= VoiceCodec.HeaderBytes + VoiceCodec.FrameBytes;
            voice.Receive(flags, sequence, state, data[offset + 6], data, offset + VoiceCodec.HeaderBytes, hasAudio);
        }

        // ---------- Indicators ----------

        private void OnGUI()
        {
            if (!Net.IsOnline || Event.current.type != EventType.Repaint) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == RunState.Briefing || gm.State == RunState.GameOver || gm.State == RunState.Victory) return;
            if (ShipCinematic.Playing || UIState.AnyMenuOpen) return;

            UiKit.Begin();
            GUI.depth = 1;
            float h = UiKit.Height;
            Camera cam = Camera.main;

            // Over the heads of crewmates talking in the room; a list (top left) of those on the radio or dead.
            float listY = 150f;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || !p.IsSpawned || p.IsOwner || !p.TryGetComponent(out NetVoice v) || !v.Speaking) continue;
                bool inRoom = !v.SpeakingOnRadio && !v.SpeakingDead && p.IsAlive.Value;
                if (inRoom && cam != null)
                {
                    Vector3 sp = cam.WorldToScreenPoint(p.transform.position + Vector3.up * 2.15f);
                    if (sp.z > 0f && sp.z < 60f)
                    {
                        float x = sp.x / UiKit.Scale, y = (Screen.height - sp.y) / UiKit.Scale;
                        DrawBars(new Rect(x - 20f, y - 58f, 40f, 30f), v.Level, UiKit.Yellow, p.Slot);
                    }
                }
                else if (!inRoom)
                {
                    var r = new Rect(40f, listY, 280f, 34f);
                    UiKit.Box(r);
                    DrawBars(new Rect(r.x + 6f, r.y + 3f, 34f, 28f), v.Level, v.SpeakingDead ? UiKit.Red : UiKit.Amber, p.Slot);
                    string how = v.SpeakingDead ? $"<color={UiKit.Tag(UiKit.Red)}>DOWN</color>" : $"<color={UiKit.Tag(UiKit.Amber)}>RADIO</color>";
                    UiKit.Shadow(new Rect(r.x + 48f, r.y + 7f, r.width - 56f, 24f), $"{p.DisplayName}  ·  {how}", UiKit.SmallBold, Color.white);
                    listY += 40f;
                }
            }

            // Yours, bottom left (beside the health bar; on its own while you're down).
            bool showSelf = Talking || !VoiceSettings.PushToTalk || (NoMicrophone && Keys.Held(GameKey.PushToTalk));
            if (!showSelf || !VoiceSettings.Enabled) return;
            var chip = gm.PlayerDeadThisDay ? new Rect(40f, h - 64f, 200f, 44f) : new Rect(496f, h - 114f, 200f, 44f);
            if (NoMicrophone)
            {
                UiKit.Box(chip);
                UiKit.Shadow(chip, "NO MICROPHONE", UiKit.SmallCenter, UiKit.Red);
                return;
            }
            Color c = !Talking ? UiKit.Dim : TalkingOnRadio ? UiKit.Amber : UiKit.Yellow;
            UiKit.Box(chip, Talking ? UiKit.NavyBox : new Color(0.05f, 0.06f, 0.09f, 0.6f));
            DrawBars(new Rect(chip.x + 8f, chip.y + 7f, 34f, 30f), Level, c, 0);
            string label = !Talking ? "OPEN MIC" : TalkingOnRadio ? "RADIO" : "TALKING";
            UiKit.Shadow(new Rect(chip.x + 50f, chip.y + 4f, chip.width - 58f, 22f), label, UiKit.SmallBold, c);
            // Level meter, with the open-mic threshold marked.
            var meter = new Rect(chip.x + 50f, chip.y + 30f, chip.width - 62f, 6f);
            UiKit.Bar(meter, Level, Talking && VoiceSettings.CreaturesHear ? VoiceNoise.ToneColour(VoiceNoise.ToneFor(Level), c) : c, new Color(1f, 1f, 1f, 0.12f));
            if (!VoiceSettings.PushToTalk)
            {
                float mark = meter.x + meter.width * Mathf.Clamp01(VoiceSettings.ActivationLevel * 5f);
                UiKit.Rect(new Rect(mark - 1f, meter.y - 3f, 2f, meter.height + 6f), UiKit.White);
            }
        }

        /// <summary>The speaking icon: four bars that bounce with the voice.</summary>
        private static void DrawBars(Rect r, float level, Color colour, int seed)
        {
            const int bars = 4;
            float gap = 3f, bw = (r.width - gap * (bars - 1)) / bars;
            float t = Time.unscaledTime * 11f + seed * 1.7f;
            for (int i = 0; i < bars; i++)
            {
                float wobble = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t + i * 1.3f));
                float bh = r.height * Mathf.Clamp(0.18f + level * 1.1f * wobble, 0.18f, 1f);
                var bar = new Rect(r.x + i * (bw + gap), r.yMax - bh, bw, bh);
                UiKit.Rect(new Rect(bar.x + 1.5f, bar.y + 1.5f, bar.width, bar.height), new Color(0f, 0f, 0f, 0.6f));
                UiKit.Rect(bar, colour);
            }
        }
    }
}
