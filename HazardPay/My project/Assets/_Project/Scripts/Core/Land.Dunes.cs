using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The ground of Glass Dunes (Region 4): crescent dunes on a flat sea of sand. All dunes were blown the same way: a long, easy
    /// slope up the back and a short, steep one down the front, both walkable and drivable. Laid out in the region's own frame:
    /// u runs along the way in (the gate is at -185, the middle at 0), v to its left.
    /// </summary>
    public static partial class Land
    {
        /// <summary>The wide empty pan where the Sun Eel has room to circle.</summary>
        public const float DunesArena = 44f;
        public const float DunesArenaU = 80f, DunesArenaV = 6f;

        private const float DuneHeight = 6.8f, DuneHalfWidth = 32f, DuneBack = 36f, DuneFront = 15f, DuneHorns = 16f; // of a dune of size 1
        private const float DuneWindU = -0.55f, DuneWindV = 0.835f;

        // u, v, size.
        private static readonly Vector3[] dunes =
        {
            new Vector3(-112f, 40f, 0.8f), new Vector3(-108f, -52f, 0.92f), new Vector3(-62f, 42f, 0.95f), new Vector3(-70f, -66f, 0.7f),
            new Vector3(-58f, 104f, 0.85f), new Vector3(-26f, -74f, 1f), new Vector3(-10f, 58f, 0.62f), new Vector3(20f, 112f, 0.95f),
            new Vector3(10f, -122f, 0.8f), new Vector3(64f, 72f, 0.95f), new Vector3(48f, -52f, 0.72f), new Vector3(66f, -104f, 0.95f),
            new Vector3(112f, 68f, 0.8f), new Vector3(122f, -58f, 0.85f), new Vector3(-108f, 92f, 0.6f), new Vector3(-60f, -118f, 0.75f),
        };

        private static Vector2? dunesDir;
        private static Vector2 DunesAxis => dunesDir ?? (dunesDir = Regions.Get(4).EntryDir).Value;

        /// <summary>A point of Glass Dunes in world space (y = 0).</summary>
        public static Vector3 DunesPoint(float u, float v)
        {
            Vector2 c = Regions.Get(4).Centre, d = DunesAxis;
            return new Vector3(c.x + d.x * u - d.y * v, 0f, c.y + d.y * u + d.x * v);
        }

        public static Vector3 DunesDir(float u, float v) => DunesPoint(u, v) - DunesPoint(0f, 0f);

        /// <summary>Flat spots for its landmarks (Disc, Cap).</summary>
        private static void DunesPads()
        {
            Disc(DunesPoint(DunesArenaU, DunesArenaV), DunesArena, 10f);
            Disc(DunesPoint(0f, 0f), 27f, 9f);                                            // the Ring stands here
            Cap(V(DunesPoint(-36f, -37f)), V(DunesPoint(-10f, -40f)), 8f, 7f);            // the Wave
            foreach (Vector2 at in DunesSpires) Disc(DunesPoint(at.x, at.y), 9f, 7f);
        }

        /// <summary>Where the clusters of glass spires stand (u, v).</summary>
        public static readonly Vector2[] DunesSpires =
        {
            new Vector2(-86f, 68f), new Vector2(36f, 58f), new Vector2(60f, 128f), new Vector2(94f, -98f), new Vector2(-90f, -90f)
        };

        /// <summary>The raw height here, before the pads and the border ridge: 0 between the dunes.</summary>
        private static float DunesShape(float x, float z)
        {
            Vector2 c = Regions.Get(4).Centre, dir = DunesAxis;
            float dx = x - c.x, dz = z - c.y;
            float u = dx * dir.x + dz * dir.y, v = dz * dir.x - dx * dir.y;
            float h = 0f;
            foreach (Vector3 d in dunes)
            {
                float du = u - d.x, dv = v - d.y, s = d.z, wide = DuneHalfWidth * s;
                float q = dv * DuneWindU - du * DuneWindV;
                if (q > wide || q < -wide) continue;
                float edge = q / wide;
                float past = du * DuneWindU + dv * DuneWindV - DuneHorns * s * edge * edge; // metres past the crest; the horns reach ahead
                float slope;
                if (past < 0f) slope = S01(1f + past / (DuneBack * s));
                else if (past < DuneFront * s) slope = Mathf.Pow(1f - past / (DuneFront * s), 1.4f);
                else continue;
                h = Mathf.Max(h, DuneHeight * s * S01(1.12f * (1f - Mathf.Abs(edge))) * slope);
            }
            return h;
        }

        // ---------- colours ----------

        private static readonly Color DunesHollow = new Color(0.45f, 0.67f, 0.79f), DunesPan = new Color(0.62f, 0.79f, 0.87f), DunesCrest = new Color(0.93f, 0.96f, 0.97f);

        /// <summary>Blue in the hollows, paler patches on the pans, white on the crests. Elsewhere the colour stays as it is.</summary>
        private static Color DunesColour(Color ground, float x, float z, float height, float up)
        {
            float w = Regions.Weight(4, x, z);
            if (w < 0.01f) return ground;
            Color c = Color.Lerp(DunesHollow, DunesPan, S01((VNoise(x * 0.03f + 5f, z * 0.03f + 17f) - 0.35f) / 0.3f));
            c = Color.Lerp(c, DunesCrest, S01(height / 4.5f));
            c = Color.Lerp(c, DunesHollow, S01((0.9f - up) / 0.12f) * 0.45f); // the steep front stays bluer, so the crest line reads from afar
            return Color.Lerp(ground, c, w);
        }
    }
}
