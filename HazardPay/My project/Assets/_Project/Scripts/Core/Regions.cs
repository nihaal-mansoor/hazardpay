using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>One of the five regions of a planet (docs/HUNTING.md). Pure data: the land, flora, gates and spawner read it.</summary>
    public sealed class Region
    {
        public int Id;
        public string Name;
        public Vector2 Centre;
        /// <summary>The region is the disc of this radius around the centre; the border ridge crests 5 m inside it.</summary>
        public float Radius;
        public float ValueTier;
        public Color GroundA, GroundB;
        /// <summary>Is this region's land built? Data, not code.</summary>
        public bool Built;
        /// <summary>The first pass in this region's own ridge (only The Flats have any): where it leads and its direction (degrees, 0 = +x, 90 = +z).</summary>
        public int PassTo;
        public float PassAngle;
        /// <summary>Species placeholders until T10 (creature names in Content).</summary>
        public string[] Species;
        /// <summary>Residents this region keeps alive by day / at night (dealt out among Species).</summary>
        public int DayPopulation, NightPopulation;

        public float CrestRadius => Radius - 5f;
        public Vector2 PassDir => new Vector2(Mathf.Cos(PassAngle * Mathf.Deg2Rad), Mathf.Sin(PassAngle * Mathf.Deg2Rad));
        /// <summary>The middle of the pass, on the ridge crest.</summary>
        public Vector2 PassPoint => Centre + PassDir * CrestRadius;

        /// <summary>The way in: every region but the first has its own gate in the ridge round The Flats, straight towards it.</summary>
        public Vector2 EntryDir => (Centre - Regions.All[0].Centre).normalized;
        public Vector2 EntryPoint => Regions.All[0].Centre + EntryDir * Regions.All[0].CrestRadius;

        /// <summary>The colour of the air there, how much of it (0 to 1), and how thick the fog and how bright the light are (1 = as in The Flats).</summary>
        public Color Air = Color.white;
        public float AirAmount, Fog = 1f, Light = 1f;
    }

    /// <summary>
    /// The five regions, where they are, and which are open. The Flats lie in the middle with the ship; the other four sit around
    /// them, each behind its own gate and 400 m from the ship, so no region means a longer drive home than another.
    /// </summary>
    public static class Regions
    {
        public const int Count = 5;
        public const float PassWidth = 15f;

        public static readonly Region[] All = Make();

        private static Region[] Make()
        {
            Vector2 ship = new Vector2(WorldBuilder.ShipCenter.x, WorldBuilder.ShipCenter.z);
            Vector2 At(float dist, float deg) => ship + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * dist;
            Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }

            var r = new[]
            {
                new Region { Id = 1, Name = "The Flats", Centre = ship, Radius = 220f, ValueTier = 1f, Built = true,
                    GroundA = C("#B9B65A"), GroundB = C("#F2E3A0"), Species = new[] { "Kiter", "Chameleon" }, DayPopulation = 14, NightPopulation = 9 },
                new Region { Id = 2, Name = "Bloomfen", Centre = At(400f, 0f), Radius = 175f, ValueTier = 1.8f, Built = true,
                    GroundA = C("#4FA394"), GroundB = C("#6B5BA8"), Species = new[] { "Bellows", "Stilt" }, DayPopulation = 12, NightPopulation = 9,
                    Air = C("#62D2B8"), AirAmount = 0.8f, Fog = 1.2f },
                new Region { Id = 3, Name = "The Ribs", Centre = At(400f, 53f), Radius = 175f, ValueTier = 3f, Built = true,
                    GroundA = C("#D9825B"), GroundB = C("#E9785F"), Species = new[] { "Shellback", "Echo Hound" }, DayPopulation = 12, NightPopulation = 9,
                    Air = C("#F0A080"), AirAmount = 0.4f },
                new Region { Id = 4, Name = "Glass Dunes", Centre = At(400f, 106f), Radius = 175f, ValueTier = 5f, Built = true,
                    GroundA = C("#7FB6D1"), GroundB = C("#E3EEF2"), Species = new[] { "Prism Eel", "Mirage Stag" }, DayPopulation = 12, NightPopulation = 9,
                    Air = C("#8CCBF2"), AirAmount = 0.9f, Fog = 0.6f, Light = 1.35f },
                new Region { Id = 5, Name = "The Canopy", Centre = At(400f, 159f), Radius = 175f, ValueTier = 8f, Built = true,
                    GroundA = C("#8A6BB8"), GroundB = C("#C9B6F0"), Species = new[] { "Mocker", "Dropper" }, DayPopulation = 12, NightPopulation = 9,
                    Air = C("#9C86D0"), AirAmount = 0.7f, Fog = 1.6f, Light = 0.55f },
            };
            r[0].PassTo = 2; // the first gate; every region's own way in is EntryPoint
            return r;
        }

        public static Region Get(int id) => id >= 1 && id <= Count ? All[id - 1] : null;

        /// <summary>The region a point is in (inside its radius), or 0 for none (outside the ridge, between regions).</summary>
        public static int At(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (Region r in All)
                if (r.Built && (q - r.Centre).sqrMagnitude <= r.Radius * r.Radius) return r.Id;
            return 0;
        }

        /// <summary>What organs are worth where a body fell (1 in the Flats, up to 8 in the Canopy). Between regions the nearest one counts.</summary>
        public static float ValueTierAt(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            Region nearest = All[0];
            float best = float.MaxValue;
            foreach (Region r in All)
            {
                if (!r.Built) continue;
                float outside = (q - r.Centre).magnitude - r.Radius;
                if (outside < best) { best = outside; nearest = r; }
            }
            return nearest.ValueTier;
        }

        /// <summary>
        /// The ground colour at a point: each built region's ground colour inside its ridge, easing into its neighbour's over
        /// about 40 m outside it. Pure data, so every machine in a co-op game paints the same land.
        /// </summary>
        public static Color GroundAt(float x, float z)
        {
            Vector4 sum = Vector4.zero;
            float total = 0f;
            foreach (Region r in All)
            {
                if (!r.Built) continue;
                float d = new Vector2(x - r.Centre.x, z - r.Centre.y).magnitude;
                float over = Mathf.Max(0f, d - r.CrestRadius) / 40f;
                float w = Mathf.Exp(-over * over * 4f);
                sum += new Vector4(r.GroundA.r, r.GroundA.g, r.GroundA.b, 1f) * w;
                total += w;
            }
            if (total < 0.0001f) return All[0].GroundA;
            return new Color(sum.x / total, sum.y / total, sum.z / total, 1f);
        }

        /// <summary>The air at a point: a tint, its share, and factors for fog and light, easing from one region into the next.</summary>
        public static void AirAt(Vector3 p, out Color tint, out float amount, out float fog, out float light)
        {
            Vector4 c = Vector4.zero;
            float total = 0f;
            amount = 0f; fog = 0f; light = 0f;
            foreach (Region r in All)
            {
                float w = r.Built ? Weight(r.Id, p.x, p.z) : 0f;
                if (w < 0.001f) continue;
                c += (Vector4)r.Air * w;
                amount += r.AirAmount * w;
                fog += r.Fog * w;
                light += r.Light * w;
                total += w;
            }
            if (total < 0.001f) { tint = Color.white; amount = 0f; fog = light = 1f; return; }
            tint = c / total;
            amount /= total; fog /= total; light /= total;
        }

        /// <summary>How much of this point's ground belongs to a region (0..1): 1 inside its ridge, fading out 40 m beyond.</summary>
        public static float Weight(int id, float x, float z)
        {
            Region r = Get(id);
            if (r == null) return 0f;
            float over = Mathf.Max(0f, new Vector2(x - r.Centre.x, z - r.Centre.y).magnitude - r.CrestRadius) / 40f;
            return Mathf.Exp(-over * over * 4f);
        }

        public static bool IsUnlocked(int id)
        {
            if (id <= 1) return true;
            GameManager gm = GameManager.Instance;
            return gm != null && (gm.RegionsUnlocked & (1 << (id - 1))) != 0;
        }

        public static void Unlock(int id)
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && id >= 1 && id <= Count) gm.RegionsUnlocked |= 1 << (id - 1);
        }

        /// <summary>The land chunk grid covers every built region plus a margin: the bounds come from the data.</summary>
        public static Rect WorldBounds(float margin = 70f)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (Region r in All)
            {
                if (!r.Built) continue;
                x0 = Mathf.Min(x0, r.Centre.x - r.Radius); x1 = Mathf.Max(x1, r.Centre.x + r.Radius);
                z0 = Mathf.Min(z0, r.Centre.y - r.Radius); z1 = Mathf.Max(z1, r.Centre.y + r.Radius);
            }
            return Rect.MinMaxRect(x0 - margin, z0 - margin, x1 + margin, z1 + margin);
        }

        /// <summary>The invisible wall: 40 m outside the ridge of the outermost built region on each side.</summary>
        public static Rect WallBounds()
        {
            Rect b = WorldBounds(0f);
            const float outside = 40f; // beyond the ridge crest
            return Rect.MinMaxRect(b.xMin + 5f - outside, b.yMin + 5f - outside, b.xMax - 5f + outside, b.yMax - 5f + outside);
        }
    }
}
