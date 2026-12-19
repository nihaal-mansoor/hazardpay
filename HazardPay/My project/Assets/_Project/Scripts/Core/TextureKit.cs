using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>What a surface is made of. Picks the detail texture the toon shader lays over the colour.</summary>
    public enum Surface
    {
        Grime,    // default: dirt, stains, specks
        Metal,    // riveted panels, scratches, rust streaks
        Painted,  // painted metal with chipped edges
        Ground,   // dusty dirt with pebbles and cracks
        Rock,     // strata and cracks
        Wood,     // planks and grain
        Organic,  // mottled hide (creatures; projected in object space so it moves with them)
        Bone,     // porous, slightly stained
        Fabric,   // suits: weave and wear
        Clean     // no detail (glows, screens, UI-like plates)
    }

    /// <summary>
    /// Generates tileable detail textures in code (no image files, no downloads). Each is greyscale around 0.5
    /// (neutral) with darker grime and lighter scratches; metal also has rust-coloured streaks.
    /// The toon shader multiplies the object's colour by it (see Toon.shader, SurfaceDetail).
    /// </summary>
    public static class TextureKit
    {
        public struct Settings
        {
            public float Scale;       // tiles per metre
            public float Strength;    // 0..1
            public bool ObjectSpace;
        }

        private const int Size = 256;
        private static readonly Dictionary<Surface, Texture2D> cache = new Dictionary<Surface, Texture2D>();

        public static Settings For(Surface s)
        {
            switch (s)
            {
                case Surface.Metal: return new Settings { Scale = 0.45f, Strength = 0.75f };
                case Surface.Painted: return new Settings { Scale = 0.5f, Strength = 0.7f };
                case Surface.Ground: return new Settings { Scale = 0.16f, Strength = 0.8f };
                case Surface.Rock: return new Settings { Scale = 0.12f, Strength = 0.75f };
                case Surface.Wood: return new Settings { Scale = 0.8f, Strength = 0.7f };
                case Surface.Organic: return new Settings { Scale = 2.2f, Strength = 0.65f, ObjectSpace = true };
                case Surface.Bone: return new Settings { Scale = 0.6f, Strength = 0.5f };
                case Surface.Fabric: return new Settings { Scale = 3f, Strength = 0.45f, ObjectSpace = true };
                case Surface.Clean: return new Settings { Scale = 1f, Strength = 0f };
                default: return new Settings { Scale = 0.35f, Strength = 0.55f };
            }
        }

        public static Texture2D Get(Surface s)
        {
            if (cache.TryGetValue(s, out Texture2D t) && t != null) return t;
            var pixels = new Color[Size * Size];
            var rng = new System.Random(1000 + (int)s);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                pixels[y * Size + x] = Base(s, x, y);
            Extras(s, pixels, rng);

            t = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Detail_" + s, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
                anisoLevel = 4, hideFlags = HideFlags.DontSave
            };
            t.SetPixels(pixels);
            t.Apply(true, true);
            cache[s] = t;
            return t;
        }

        // ---------- Noise (periodic, so every texture tiles seamlessly) ----------

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>Smooth value noise with a lattice of <paramref name="cells"/> per tile, wrapping at the edges.</summary>
        private static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int W(int a) => ((a % cells) + cells) % cells;
            float a00 = Hash(W(x0), W(y0), seed), a10 = Hash(W(x0 + 1), W(y0), seed);
            float a01 = Hash(W(x0), W(y0 + 1), seed), a11 = Hash(W(x0 + 1), W(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy);
        }

        private static float Fbm(float u, float v, int cells, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u, v, cells << o, seed + o * 17) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static Color G(float v) => new Color(v, v, v, 1f);

        private static Color Base(Surface s, int px, int py)
        {
            float u = px / (float)Size, v = py / (float)Size;
            float grime = Fbm(u, v, 4, 5, 3);
            float speck = Hash(px, py, 7) > 0.985f ? -0.12f : 0f;
            switch (s)
            {
                case Surface.Metal:
                {
                    // 2 x 2 panels per tile with dark seams, a faint sheen gradient per panel, grime.
                    float seam = Mathf.Min(Mathf.Abs((u * 2f) % 1f - 0f), Mathf.Abs((u * 2f) % 1f - 1f));
                    float seamV = Mathf.Min(Mathf.Abs((v * 2f) % 1f), Mathf.Abs((v * 2f) % 1f - 1f));
                    float line = (seam < 0.012f || seamV < 0.012f) ? -0.2f : 0f;
                    float panel = Hash(Mathf.FloorToInt(u * 2f), Mathf.FloorToInt(v * 2f), 5) * 0.06f;
                    return G(0.5f + (grime - 0.5f) * 0.35f + line + panel + speck);
                }
                case Surface.Painted:
                {
                    // Paint with chips: where the noise dips, bare darker metal shows through.
                    float chips = Fbm(u, v, 8, 4, 11);
                    float bare = chips < 0.36f ? -0.18f : chips < 0.39f ? 0.08f : 0f; // chip, with a light edge
                    return G(0.52f + (grime - 0.5f) * 0.25f + bare + speck);
                }
                case Surface.Ground:
                {
                    float big = Fbm(u, v, 3, 4, 21);
                    float fine = Fbm(u, v, 32, 2, 22);
                    float pebble = Hash(px / 3, py / 3, 23) > 0.97f ? 0.1f : 0f;
                    return G(0.5f + (big - 0.5f) * 0.45f + (fine - 0.5f) * 0.25f + pebble + speck);
                }
                case Surface.Rock:
                {
                    float strata = Mathf.Sin((v + Fbm(u, v, 4, 3, 31) * 0.3f) * Mathf.PI * 12f) * 0.06f;
                    return G(0.5f + (grime - 0.5f) * 0.4f + strata + speck);
                }
                case Surface.Wood:
                {
                    // Four planks per tile with gaps and stretched grain.
                    float plank = (u * 4f) % 1f;
                    float gap = plank < 0.03f ? -0.25f : 0f;
                    float grain = Fbm(u * 0.25f + Mathf.Floor(u * 4f) * 0.37f, v, 16, 3, 41);
                    float tint = Hash(Mathf.FloorToInt(u * 4f), 0, 42) * 0.08f - 0.04f;
                    return G(0.5f + (grain - 0.5f) * 0.35f + gap + tint);
                }
                case Surface.Organic:
                {
                    // Mottled hide: soft dark spots over fine bumps.
                    float spots = Fbm(u, v, 6, 3, 51);
                    float spot = spots > 0.6f ? -(spots - 0.6f) * 0.9f : 0f;
                    float bumps = Fbm(u, v, 24, 2, 52);
                    return G(0.52f + spot + (bumps - 0.5f) * 0.18f);
                }
                case Surface.Bone:
                {
                    float pores = Hash(px / 2, py / 2, 61) > 0.94f ? -0.1f : 0f;
                    return G(0.52f + (grime - 0.5f) * 0.3f + pores);
                }
                case Surface.Fabric:
                {
                    float weave = ((px / 2 + py / 2) % 2 == 0) ? 0.03f : -0.03f;
                    return G(0.5f + (grime - 0.5f) * 0.3f + weave);
                }
                case Surface.Clean:
                    return G(0.5f);
                default:
                    return G(0.5f + (grime - 0.5f) * 0.5f + speck);
            }
        }

        /// <summary>Scratches and rust streaks (metal), cracks (ground, rock), stains (grime).</summary>
        private static void Extras(Surface s, Color[] p, System.Random rng)
        {
            Color rust = new Color(0.62f, 0.4f, 0.28f);
            switch (s)
            {
                case Surface.Metal:
                    for (int i = 0; i < 40; i++) Line(p, rng, 6, 28, 0.66f, 0.5f);                    // scratches
                    for (int i = 0; i < 4; i++)
                    {
                        // Rivets along the seams, with rust running down from some of them.
                        int seamX = (rng.Next(2) * 128 + 6) % Size;
                        for (int k = 0; k < 8; k++)
                        {
                            int y = (k * 32 + 10) % Size;
                            Dot(p, seamX, y, 2, 0.34f);
                            if (rng.NextDouble() < 0.3) Streak(p, seamX, y, rng.Next(20, 70), rust);
                        }
                    }
                    break;
                case Surface.Painted:
                    for (int i = 0; i < 25; i++) Line(p, rng, 4, 18, 0.68f, 0.6f);
                    break;
                case Surface.Ground:
                case Surface.Rock:
                    for (int i = 0; i < 10; i++) Crack(p, rng, s == Surface.Rock ? 60 : 35);
                    break;
                case Surface.Grime:
                    for (int i = 0; i < 6; i++) Blot(p, rng.Next(Size), rng.Next(Size), rng.Next(10, 26), 0.82f);
                    break;
                case Surface.Bone:
                    for (int i = 0; i < 4; i++) Blot(p, rng.Next(Size), rng.Next(Size), rng.Next(12, 30), 0.9f);
                    break;
            }
        }

        private static void Set(Color[] p, int x, int y, Color c, float blend)
        {
            x = ((x % Size) + Size) % Size;
            y = ((y % Size) + Size) % Size;
            int i = y * Size + x;
            p[i] = Color.Lerp(p[i], c, blend);
        }

        private static void Line(Color[] p, System.Random rng, int minLen, int maxLen, float value, float blend)
        {
            int x = rng.Next(Size), y = rng.Next(Size), len = rng.Next(minLen, maxLen);
            float a = (float)rng.NextDouble() * Mathf.PI;
            for (int i = 0; i < len; i++)
                Set(p, x + Mathf.RoundToInt(Mathf.Cos(a) * i), y + Mathf.RoundToInt(Mathf.Sin(a) * i), G(value), blend);
        }

        private static void Dot(Color[] p, int cx, int cy, int r, float value)
        {
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r) Set(p, cx + x, cy + y, G(value), 0.8f);
        }

        private static void Streak(Color[] p, int x, int y, int len, Color c)
        {
            for (int i = 0; i < len; i++)
            {
                float f = 1f - i / (float)len;
                Set(p, x, y - i, c, 0.55f * f);
                Set(p, x + 1, y - i, c, 0.35f * f);
            }
        }

        private static void Crack(Color[] p, System.Random rng, int len)
        {
            int x = rng.Next(Size), y = rng.Next(Size);
            for (int i = 0; i < len; i++)
            {
                Set(p, x, y, G(0.3f), 0.7f);
                x += rng.Next(-1, 2);
                y += rng.Next(0, 2);
            }
        }

        private static void Blot(Color[] p, int cx, int cy, int r, float value)
        {
            for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float d = Mathf.Sqrt(x * x + y * y) / r;
                if (d < 1f) Set(p, cx + x, cy + y, G(value * 0.5f), (1f - d) * 0.4f); // a darker stain
            }
        }
    }
}
