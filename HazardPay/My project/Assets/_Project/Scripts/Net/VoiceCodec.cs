using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// The voice codec (docs/COOP.md, "Voice chat"): 16 kHz mono, 20 ms frames (320 samples), IMA ADPCM at 4 bits a
    /// sample = 160 bytes a frame, about 8 KB/s per speaker. No native plugins.
    /// Every frame carries the encoder state it started from (predictor + step index), so each packet decodes on
    /// its own: a lost packet is a 20 ms gap, never a glitch that spreads.
    /// Web analogy: like a tiny lossy audio format you could encode in plain JavaScript.
    /// </summary>
    public static class VoiceCodec
    {
        public const int SampleRate = 16000;
        public const int FrameSamples = 320;              // 20 ms
        public const int FrameBytes = FrameSamples / 2;   // two 4-bit codes per byte
        public const float FrameSeconds = FrameSamples / (float)SampleRate;

        private static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };

        private static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
            4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
            22385, 24623, 27086, 29794, 32767
        };

        /// <summary>The running encoder state of one speaker (carried from frame to frame for continuity).</summary>
        public struct State
        {
            public short Predictor;
            public byte Index;
        }

        /// <summary>Encodes <see cref="FrameSamples"/> samples (-1..1) into <see cref="FrameBytes"/> bytes. Returns the state the frame started from.</summary>
        public static State Encode(float[] samples, int offset, byte[] output, ref State state)
        {
            State start = state;
            int predictor = state.Predictor, index = state.Index;
            for (int i = 0; i < FrameSamples; i++)
            {
                int sample = Mathf.Clamp(Mathf.RoundToInt(samples[offset + i] * 32767f), -32768, 32767);
                int step = StepTable[index];
                int diff = sample - predictor;
                int code = 0;
                if (diff < 0)
                {
                    code = 8;
                    diff = -diff;
                }
                int delta = step >> 3;
                if (diff >= step) { code |= 4; diff -= step; delta += step; }
                step >>= 1;
                if (diff >= step) { code |= 2; diff -= step; delta += step; }
                step >>= 1;
                if (diff >= step) { code |= 1; delta += step; }
                predictor += (code & 8) != 0 ? -delta : delta;
                predictor = Mathf.Clamp(predictor, -32768, 32767);
                index = Mathf.Clamp(index + IndexTable[code], 0, 88);

                if ((i & 1) == 0) output[i >> 1] = (byte)code;
                else output[i >> 1] |= (byte)(code << 4);
            }
            state.Predictor = (short)predictor;
            state.Index = (byte)index;
            return start;
        }

        /// <summary>Decodes one frame into <paramref name="output"/> (FrameSamples floats, -1..1).</summary>
        public static void Decode(byte[] input, int inputOffset, State start, float[] output)
        {
            int predictor = start.Predictor, index = Mathf.Clamp(start.Index, 0, 88);
            for (int i = 0; i < FrameSamples; i++)
            {
                byte b = input[inputOffset + (i >> 1)];
                int code = (i & 1) == 0 ? b & 0x0F : b >> 4;
                int step = StepTable[index];
                int delta = step >> 3;
                if ((code & 4) != 0) delta += step;
                if ((code & 2) != 0) delta += step >> 1;
                if ((code & 1) != 0) delta += step >> 2;
                predictor += (code & 8) != 0 ? -delta : delta;
                predictor = Mathf.Clamp(predictor, -32768, 32767);
                index = Mathf.Clamp(index + IndexTable[code], 0, 88);
                output[i] = predictor / 32768f;
            }
        }

        // ---------- Packets ----------
        // Up   (crewmate -> host):  [flags:1][seq:2][predictor:2][index:1][level:1][audio:160 or 0]
        // Down (host -> crewmates): [speaker client id:8] + the same bytes
        // An End packet has no audio. Sent unreliable: a late or lost packet is simply skipped.

        public const string UpMessage = "HP.Voice.Up";
        public const string DownMessage = "HP.Voice.Down";
        public const int HeaderBytes = 7;
        public const int MaxPacketBytes = 8 + HeaderBytes + FrameBytes;

        [System.Flags]
        public enum Flags : byte
        {
            None = 0,
            Radio = 1,   // keyed on the walkie-talkie
            End = 2,     // stopped talking (no audio in this packet)
            Dead = 4,    // the speaker is down (spectating)
            Quiet = 8    // the speaker turned off "Creatures hear voice chat": creatures ignore this voice
        }

        /// <summary>True if sequence number <paramref name="a"/> comes after <paramref name="b"/> (wraps at 65536).</summary>
        public static bool Newer(ushort a, ushort b) => (short)(a - b) > 0;
    }
}
