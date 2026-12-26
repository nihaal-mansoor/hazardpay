using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The ground of The Ribs (Region 3): flat canyon floors at y = 0 between long ridges. Every ridge has a long slope on one side
    /// (a Shellback rolls down it) and a cliff on the other (a Shellback crashes into it). Everything here is laid out in the
    /// region's own frame: u runs along the way in (the gate is at -185, the middle at 0), v to its left.
    /// </summary>
    public static partial class Land
    {
        /// <summary>The middle of the region is open and flat this far out: the Landslide's arena.</summary>
        public const float RibsArena = 38f;

        private const float RidgeTop = 4f; // half the width of a ridge's flat top

        // u0, v0, u1, v1 (the top of the ridge), the side its long slope is on (+1 left of the line, -1 right), height, slope run, cliff run.
        private static readonly float[][] ribsRidges =
        {
            // Along the canyon from the gate to the middle.
            new[] { -126f, 48f, -100f, 50f, -1f, 8f, 28f, 5f },
            new[] { -124f, -32f, -100f, -36f, -1f, 7.5f, 28f, 5f },
            // Round the arena.
            new[] { -46f, 52f, -34f, 64f, -1f, 8f, 27f, 5f },
            new[] { -46f, -56f, -28f, -72f, 1f, 8f, 27f, 5f },
            new[] { 18f, 86f, 44f, 74f, -1f, 9f, 30f, 5f },
            new[] { 14f, -96f, 36f, -92f, 1f, 8.5f, 30f, 5f },
            // The canyon beyond it: a slope on the right, a cliff on the left.
            new[] { 72f, 33f, 106f, 39f, 1f, 8f, 28f, 5f },
            new[] { 58f, -46f, 100f, -43f, 1f, 8.5f, 29f, 5f },
            // The far corners.
            new[] { -44f, 110f, -14f, 122f, -1f, 6f, 22f, 4.5f },
            new[] { 84f, 96f, 106f, 74f, -1f, 6.5f, 23f, 4.5f },
            new[] { 78f, -98f, 102f, -78f, 1f, 6.5f, 22f, 4.5f },
            new[] { -66f, -104f, -40f, -118f, 1f, 6.5f, 23f, 4.5f },
        };

        /// <summary>One rib arch: where its middle stands (u, v), how far it is turned (0 = straight across the way in), and its size.</summary>
        public struct RibArch
        {
            public float U, V, Turn, HalfSpan, Height, Leg;
            /// <summary>0 both ribs stand, 1 only the left one, -1 only the right one.</summary>
            public int Only;
        }

        private static RibArch Arch(float u, float v, float turn, float half, float height, float leg, int only = 0) =>
            new RibArch { U = u, V = v, Turn = turn, HalfSpan = half, Height = height, Leg = leg, Only = only };

        /// <summary>The arches, from the gate inwards. The three in the arena have the thickest legs: the Landslide has to run into them.</summary>
        public static readonly RibArch[] RibsArches =
        {
            Arch(-124f, 0f, 0f, 12.5f, 13f, 1.15f),
            Arch(-106f, -1.5f, 0f, 12.5f, 14.5f, 1.2f),
            Arch(-88f, -4.5f, 0f, 12.5f, 16f, 1.25f),
            Arch(-70f, -7f, 0f, 13f, 17.5f, 1.3f),
            Arch(-52f, -6.5f, 0f, 13.5f, 19f, 1.4f),

            Arch(-22f, 0f, 0f, 17.5f, 21f, 2f),
            Arch(0f, 0f, 0f, 25f, 25f, 2.3f),
            Arch(22f, 0f, 0f, 17.5f, 21f, 2f),

            Arch(56f, 5f, 0f, 12f, 18f, 1.4f),
            Arch(74f, 5f, 0f, 12f, 16f, 1.3f, 1),
            Arch(92f, 7f, 0f, 12f, 15f, 1.25f),
            Arch(110f, 8f, 0f, 12f, 13.5f, 1.2f, -1),
            Arch(130f, 4f, 25f, 9f, 24f, 2f, 1), // the Tusk: one lone rib at the far end
        };

        /// <summary>A point of The Ribs in world space (on the floor, y = 0).</summary>
        public static Vector3 RibsPoint(float u, float v)
        {
            Region r = Regions.Get(3);
            Vector2 d = r.EntryDir;
            return new Vector3(r.Centre.x + d.x * u - d.y * v, 0f, r.Centre.y + d.y * u + d.x * v);
        }

        /// <summary>The direction (u, v) of The Ribs in world space.</summary>
        public static Vector3 RibsDir(float u, float v) => RibsPoint(u, v) - RibsPoint(0f, 0f);

        /// <summary>Flat spots for its landmarks (Disc, Cap).</summary>
        private static void RibsPads() => Disc(RibsPoint(0f, 0f), RibsArena, 6f);

        /// <summary>The raw height here, before the pads and the border ridge: 0 in the valleys.</summary>
        private static float RibsShape(float x, float z)
        {
            Region r = Regions.Get(3);
            Vector2 dir = ribsDir ?? (ribsDir = r.EntryDir).Value;
            float dx = x - r.Centre.x, dz = z - r.Centre.y;
            float u = dx * dir.x + dz * dir.y, v = dz * dir.x - dx * dir.y;
            u += (VNoise(x * 0.035f + 7f, z * 0.035f) - 0.5f) * 5f; // so no edge runs dead straight
            v += (VNoise(x * 0.035f, z * 0.035f + 31f) - 0.5f) * 5f;
            float h = 0f;
            foreach (float[] g in ribsRidges)
            {
                float au = g[2] - g[0], av = g[3] - g[1], pu = u - g[0], pv = v - g[1];
                float len2 = au * au + av * av;
                float t = Mathf.Clamp01((pu * au + pv * av) / len2);
                float nu = pu - au * t, nv = pv - av * t;
                float reach = RidgeTop + g[6], d2 = nu * nu + nv * nv;
                if (d2 >= reach * reach) continue;
                float d = Mathf.Sqrt(d2);
                if (d <= RidgeTop) { h = Mathf.Max(h, g[5]); continue; }
                // How much it faces the long slope (1), the cliff (0) or an end of the ridge (in between).
                float facing = (nv * au - nu * av) * g[4] / (d * Mathf.Sqrt(len2));
                float run = Mathf.Lerp(g[7], g[6], S01(facing * 0.5f + 0.5f));
                h = Mathf.Max(h, g[5] * S01(1f - (d - RidgeTop) / run));
            }
            return h;
        }

        private static Vector2? ribsDir;

        // ---------- colours ----------

        private static readonly Color RibsCliff = new Color(0.66f, 0.29f, 0.24f), RibsTop = new Color(0.95f, 0.69f, 0.5f), RibsBand = new Color(0.91f, 0.47f, 0.37f);

        /// <summary>The Ribs paint their own rock: coral bands up the slopes, pale tops, deep red cliffs. Elsewhere the colour stays as it is.</summary>
        private static Color RibsColour(Color ground, float x, float z, float height, float up)
        {
            float w = height > 0.05f ? Regions.Weight(3, x, z) : 0f;
            if (w < 0.01f) return ground;
            Color c = Color.Lerp(ground, RibsBand, 0.8f * S01(Mathf.Sin(height * 1.9f) * 1.5f + 0.5f) * S01(height / 1.5f));
            c = Color.Lerp(c, RibsTop, S01((height - 5.5f) / 2.5f) * 0.8f);
            c = Color.Lerp(c, RibsCliff, S01((0.88f - up) / 0.25f));
            return Color.Lerp(ground, c, w);
        }

        /// <summary>Inside The Ribs the cliffs belong to the ground's own mesh, so they take <see cref="RibsColour"/> and not the grey rock.</summary>
        private static bool RibsGround(Vector3 p) => Regions.Weight(3, p.x, p.z) > 0.5f;
    }
}
