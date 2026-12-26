using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// One ground mask for the whole map: roads, dirt patches and creature tracks are painted into a texture that the
    /// ground shader samples in world XZ, instead of being laid as separate decal meshes (which stacked and flickered
    /// at junctions). Channels: R = road, G = dark stains (oil, nests), B = tracks, A = dusty patches. Every shape is
    /// combined with max(), so overlapping roads merge into one surface by construction. Built from fixed data, so every
    /// machine in a co-op game generates the same texture.
    /// </summary>
    public static class GroundMask
    {
        public const int Resolution = 2048;
        private static Color32[] data;
        private static Texture2D tex;
        private static float originX, originZ, size;
        public static float LastBuildMs;

        public static void Begin(float halfExtent)
        {
            size = halfExtent * 2f;
            originX = originZ = -halfExtent;
            data = new Color32[Resolution * Resolution];
            tex = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, true, true)
            {
                name = "GroundMask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4
            };
            LastBuildMs = 0f;
        }

        /// <summary>Points the material at the mask (the texture object is filled in by <see cref="Apply"/>).</summary>
        public static void Bind(Material m)
        {
            m.SetTexture("_GroundMask", tex);
            m.SetVector("_MaskRect", new Vector4(originX, originZ, size, size));
            m.SetFloat("_GroundMaskOn", 1f);
            m.SetColor("_RoadColor", RoadColour);
            m.SetColor("_RoadWorn", new Color(0.72f, 0.58f, 0.43f));
        }

        /// <summary>How much of the road channel covers this point (0..1), read from the CPU copy of the mask.</summary>
        public static float Road(float x, float z)
        {
            if (data == null) return 0f;
            int i = Mathf.FloorToInt((x - originX) / size * Resolution), j = Mathf.FloorToInt((z - originZ) / size * Resolution);
            return i < 0 || j < 0 || i >= Resolution || j >= Resolution ? 0f : data[j * Resolution + i].r / 255f;
        }

        public static readonly Color RoadColour = new Color(0.62f, 0.49f, 0.36f);

        public static void Apply()
        {
            if (tex == null) return;
            tex.SetPixelData(data, 0);
            tex.Apply(true, false);
            int road = 0; foreach (var px in data) if (px.r > 127) road++;
            Debug.Log($"[GroundMask] {Resolution}x{Resolution}, rasterise {LastBuildMs:0} ms, road texels {road} ({road * (size / Resolution) * (size / Resolution):0} m2)");


        }

        private static void Put(int x, int y, int channel, byte v)
        {
            ref Color32 c = ref data[y * Resolution + x];
            switch (channel)
            {
                case 0: if (v > c.r) c.r = v; break;
                case 1: if (v > c.g) c.g = v; break;
                case 2: if (v > c.b) c.b = v; break;
                default: if (v > c.a) c.a = v; break;
            }
        }

        /// <summary>A soft disc: full inside (radius - soft), fading to nothing at radius.</summary>
        public static void Disc(float x, float z, float radius, float soft, int channel, float strength = 1f)
        {
            Ellipse(x, z, radius, radius, 0f, soft, channel, strength);
        }

        /// <summary>A soft ellipse with semi-axes ax (local x) and az (local z), rotated by yaw degrees about Y.</summary>
        public static void Ellipse(float x, float z, float ax, float az, float yawDeg, float soft, int channel, float strength = 1f)
        {
            if (data == null) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            float texel = size / Resolution;
            float reach = Mathf.Max(ax, az);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((x - reach - originX) / texel)), x1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt((x + reach - originX) / texel));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((z - reach - originZ) / texel)), y1 = Mathf.Min(Resolution - 1, Mathf.CeilToInt((z + reach - originZ) / texel));
            float rad = yawDeg * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float minAxis = Mathf.Max(0.0001f, Mathf.Min(ax, az));
            for (int j = y0; j <= y1; j++)
            {
                float pz = originZ + (j + 0.5f) * texel - z;
                for (int i = x0; i <= x1; i++)
                {
                    float px = originX + (i + 0.5f) * texel - x;
                    // local coordinates (rotation about Y by yaw takes local x to (cos, -sin))
                    float lx = px * c - pz * s, lz = px * s + pz * c;
                    float d = Mathf.Sqrt(lx * lx / (ax * ax) + lz * lz / (az * az)); // 1 at the rim
                    float v = Mathf.Clamp01((1f - d) * minAxis / Mathf.Max(0.0001f, soft));
                    if (v <= 0f) continue;
                    Put(i, j, channel, (byte)(v * strength * 255f));
                }
            }
            LastBuildMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
        }
    }
}
