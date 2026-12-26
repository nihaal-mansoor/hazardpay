using System;
using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }
    public enum OrganCondition { Intact, Nicked, Burst }
    public enum OrganZone { Torso, Head }

    /// <summary>One kind of organ (or stomach find).</summary>
    public class OrganDef
    {
        public string Id, DisplayName;
        public Rarity Rarity;
        public int BaseValue;
        public OrganZone Zone;
        public bool IsFind;
        public Color Colour => Organs.RarityColour(Rarity);
    }

    /// <summary>An organ cut out of one carcass.</summary>
    public class OrganInstance
    {
        public OrganDef Def;
        public float Size = 1f;
        public OrganCondition Condition;
        public int Value;
        /// <summary>Where it lies along the cut line, 0 to 1.</summary>
        public float Pos;
        public string StampText => Def.IsFind ? $"Find: {Def.DisplayName}" : $"{Def.Rarity}: {Def.DisplayName}" + ConditionNote;
        /// <summary>What the damage means for the price, as shown to the player (empty for a whole organ).</summary>
        public string ConditionNote => Condition == OrganCondition.Nicked ? " (damaged, half price)" : Condition == OrganCondition.Burst ? " (ruined, only good for fuel)" : "";
    }

    /// <summary>
    /// One species' cut (N8): the line to follow and where the bile sac lies beside it, in the body's own frame.
    /// x runs along the body (-1 head end of the line to +1), y is sideways as a share of the body's width.
    /// </summary>
    public class CutPattern
    {
        /// <summary>One polyline per separate cut, 3 to 5 segments in all.</summary>
        public Vector2[][] Strokes;
        /// <summary>How far along the whole cut the bile sac lies (0 to 1), and which side of the line.</summary>
        public float BileAt = 0.5f, BileSide = 1f;

        public int Segments
        {
            get
            {
                int n = 0;
                foreach (Vector2[] s in Strokes) n += s.Length - 1;
                return n;
            }
        }
    }

    /// <summary>Organ data and the seeded roll for one carcass (T3). Pure logic: no scene needed, so the odds can be tested.</summary>
    public static class Organs
    {
        public static readonly int[] BaseValues = { 15, 40, 120, 400, 1500 };
        public const float UncommonChance = 0.40f, RareChance = 0.08f, EpicChance = 0.02f, LegendaryChance = 1f / 200f, FindChance = 1f / 8f;
        public const float TorsoBurstChance = 0.25f;
        /// <summary>A whole carcass thrown in the chute pays this share of an average roll.</summary>
        public const float WholeCarcassShare = 0.3f;

        public static Color RarityColour(Rarity r)
        {
            switch (r)
            {
                case Rarity.Uncommon: return new Color32(0x5E, 0x9E, 0x4A, 255);
                case Rarity.Rare: return new Color32(0x3C, 0x7C, 0xC4, 255);
                case Rarity.Epic: return new Color32(0x8A, 0x4F, 0xBF, 255);
                case Rarity.Legendary: return new Color32(0xE0, 0xA2, 0x1B, 255);
                default: return new Color32(0x9A, 0x95, 0x8C, 255);
            }
        }

        // Placeholder names per species: common, common, uncommon, rare, epic, legendary.
        private static readonly Dictionary<string, string[]> names = new Dictionary<string, string[]>
        {
            { "Scuttler", new[] { "Scuttler liver", "Bladder sac", "Pale gland", "Glass node", "Heartstone", "Hollow crown" } },
            { "Rustback", new[] { "Rustback kidney", "Slag crop", "Plate marrow", "Iron node", "Furnace heart", "Ember core" } },
            { "Pipe Lurker", new[] { "Lurker lung", "Ink sac", "Venom bulb", "Pearl eye", "Drain heart", "Black pearl" } },
            { "Kiter", new[] { "Kiter liver", "Kiter lung", "Bladder sac", "Pale gland", "Drift node", "Heartstone" } },
            { "Bull Kiter", new[] { "Bull liver", "Bull lung", "Great bladder", "Bull gland", "Updraft node", "Bull Kiter heart" } },
            { "Chameleon", new[] { "Chameleon liver", "Coiled tongue", "Colour sac", "Turret eye", "Mirror node", "Prism heart" } },
            { "Stalker", new[] { "Stalker liver", "Shadow gland", "Night bile", "Cold eye", "Silent node", "Stalker heart" } },
            { "Siphon", new[] { "Siphon spleen", "Wick gland", "Static bladder", "Coil node", "Spark heart", "Live wire" } },
        };

        public static OrganDef Def(string species, Rarity rarity, int slot)
        {
            int index = rarity == Rarity.Common ? slot : (int)rarity + 1;
            string[] table;
            string name = names.TryGetValue(species ?? "", out table) ? table[index] : Creatures.SpeciesKits.For(species)?.OrganNames is string[] own ? own[index]
                : $"{species} {new[] { "liver", "bladder", "gland", "node", "heart", "crown" }[index]}";
            return new OrganDef
            {
                Id = $"{species}/{rarity}/{slot}".ToLowerInvariant(),
                DisplayName = name, Rarity = rarity, BaseValue = BaseValues[(int)rarity],
                Zone = (slot + (int)rarity) % 2 == 0 ? OrganZone.Torso : OrganZone.Head
            };
        }

        /// <summary>Per-species table: the organs a carcass of this kind can hold (for the Field Guide, later).</summary>
        public static List<OrganDef> For(string species)
        {
            var list = new List<OrganDef> { Def(species, Rarity.Common, 0), Def(species, Rarity.Common, 1) };
            for (int r = 1; r <= 4; r++) list.Add(Def(species, (Rarity)r, 0));
            return list;
        }

        /// <summary>Rare, Epic and Legendary chances are multiplied by this: night 1.5, gilded 2, big 1.5.</summary>
        public static float RareMultiplier(bool night, bool variant, float size) =>
            (night ? 1.5f : 1f) * (variant ? 2f : 1f) * (size > 1.2f ? 1.5f : 1f);

        public static Vector2[] Line(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return p;
        }

        public static CutPattern Pattern(float bileAt, float bileSide, params Vector2[][] strokes) =>
            new CutPattern { Strokes = strokes, BileAt = bileAt, BileSide = bileSide };

        private static readonly CutPattern plainCut = Pattern(0.5f, 1f, Line(-1f, 0f, -0.33f, 0.12f, 0.33f, -0.12f, 1f, 0f));

        private static readonly Dictionary<string, CutPattern> patterns = new Dictionary<string, CutPattern>
        {
            { "Scuttler", plainCut },
            // A long curve under the bladder.
            { "Kiter", Pattern(0.55f, -1f, Line(-1f, -0.06f, -0.5f, 0.12f, 0f, 0.18f, 0.5f, 0.12f, 1f, -0.06f)) },
            // A zigzag along the flank.
            { "Chameleon", Pattern(0.45f, 1f, Line(-1f, 0.12f, -0.6f, -0.1f, -0.2f, 0.12f, 0.2f, -0.1f, 0.6f, 0.12f, 1f, -0.06f)) },
            // Two separate cuts, one for each bladder.
            { "Bull Kiter", Pattern(0.27f, -1f, Line(-1f, -0.1f, -0.55f, -0.2f, -0.12f, -0.06f), Line(0.12f, 0.06f, 0.55f, 0.2f, 1f, 0.1f)) },
            // A step across the shell plates.
            { "Rustback", Pattern(0.35f, 1f, Line(-1f, -0.16f, -0.2f, -0.16f, 0.2f, 0.16f, 1f, 0.16f)) },
            { "Siphon", Pattern(0.6f, 1f, Line(-1f, 0f, -0.3f, -0.18f, 0.3f, -0.18f, 1f, 0f)) },
            { "Pipe Lurker", Pattern(0.4f, -1f, Line(-1f, 0.18f, -0.35f, -0.04f, 0.35f, 0.04f, 1f, -0.18f)) },
            { "Stalker", Pattern(0.65f, -1f, Line(-1f, -0.18f, 0f, -0.14f, 0.5f, 0.02f, 1f, 0.2f)) },
        };

        public static CutPattern PatternFor(string species) =>
            patterns.TryGetValue(species ?? "", out CutPattern p) ? p : Creatures.SpeciesKits.For(species)?.Cut ?? plainCut;

        /// <summary>A cut with nothing nicked: at least one organ came out whole (so a flattened body doesn't count) and none is nicked.</summary>
        public static bool IsCleanCut(List<OrganInstance> organs)
        {
            bool whole = false;
            foreach (OrganInstance o in organs)
            {
                if (o == null || o.Def == null || o.Def.IsFind) continue;
                if (o.Condition == OrganCondition.Nicked) return false;
                whole |= o.Condition == OrganCondition.Intact;
            }
            return whole;
        }

        /// <summary>What each region's boss heart sells for (region 1 first). Fixed: no region or night pay on top.</summary>
        public static readonly int[] BossHearts = { 250, 450, 750, 1250, 2000 };

        public static int BossHeartValue(string species) => BossHearts[Mathf.Clamp(GameManager.BossRegion(species), 1, BossHearts.Length) - 1];

        /// <summary>The average value of one carcass's organs (no finds, nothing damaged).</summary>
        public static float ExpectedValue(float size, bool night, bool variant, float pay = 1f)
        {
            float m = RareMultiplier(night, variant, size);
            float sum = 2f * BaseValues[0] + UncommonChance * BaseValues[1] + RareChance * m * BaseValues[2]
                        + EpicChance * m * BaseValues[3] + LegendaryChance * m * BaseValues[4];
            return sum * size * pay;
        }

        public static int WholeCarcassValue(string species, float size, bool night, bool variant, bool boss, float pay = 1f)
        {
            float v = ExpectedValue(size, night, variant, pay) + (boss ? BossHeartValue(species) * size : 0f);
            return Mathf.RoundToInt(v * WholeCarcassShare);
        }

        private static OrganInstance Make(OrganDef def, float size, float pay)
        {
            return new OrganInstance
            {
                Def = def, Size = size, Condition = OrganCondition.Intact,
                Value = Mathf.RoundToInt(def.BaseValue * size * pay)
            };
        }

        /// <summary>Damages an organ: nicked halves what it was worth whole, burst makes it worthless. Damage is never undone.</summary>
        public static void SetCondition(OrganInstance o, OrganCondition c)
        {
            OrganCondition before = o.Condition;
            o.Condition = c;
            if (o.Def.IsFind) return; // finds are never damaged
            if (c == OrganCondition.Burst) o.Value = 0;
            else if (c == OrganCondition.Nicked && before == OrganCondition.Intact) o.Value = Mathf.RoundToInt(o.Value * 0.5f);
        }

        private static OrganDef FindDef(System.Random rng)
        {
            double r = rng.NextDouble();
            if (r < 0.05) return new OrganDef { Id = "find/mod", DisplayName = "Weapon mod", Rarity = Rarity.Epic, BaseValue = 200, IsFind = true };
            string[] kinds = { "Spare ammo", "Flare", "Battery", "Credit chip" };
            int[] values = { 10, 15, 12, 25 };
            int k = rng.Next(kinds.Length);
            return new OrganDef { Id = "find/" + kinds[k].ToLowerInvariant(), DisplayName = kinds[k], Rarity = Rarity.Common, BaseValue = values[k], IsFind = true };
        }

        /// <summary>
        /// Rolls the organs of one carcass from its seed. <paramref name="zoneHits"/> (torso, head, limbs) and <paramref name="roadkill"/>
        /// decide which burst; cutting then nicks more. Same seed gives the same organs on every machine.
        /// </summary>
        public static List<OrganInstance> Roll(string species, float size, bool variant, bool night, bool boss, bool roadkill, int[] zoneHits, int seed, float pay = 1f, List<float>[] burstChances = null)
        {
            var rng = new System.Random(seed);
            var list = new List<OrganInstance>();
            float m = RareMultiplier(night, variant, size);

            list.Add(Make(Def(species, Rarity.Common, 0), size, pay));
            list.Add(Make(Def(species, Rarity.Common, 1), size, pay));
            if (rng.NextDouble() < UncommonChance) list.Add(Make(Def(species, Rarity.Uncommon, 0), size, pay));
            if (rng.NextDouble() < RareChance * m) list.Add(Make(Def(species, Rarity.Rare, 0), size, pay));
            if (rng.NextDouble() < EpicChance * m) list.Add(Make(Def(species, Rarity.Epic, 0), size, pay));
            bool legendary = rng.NextDouble() < LegendaryChance * m;
            if (boss || legendary)
            {
                OrganDef heart = Def(species, Rarity.Legendary, 0);
                if (boss)
                {
                    heart.DisplayName = species + " heart";
                    heart.BaseValue = BossHeartValue(species);
                }
                list.Add(Make(heart, size, boss ? 1f : pay));
            }
            if (rng.NextDouble() < FindChance) list.Add(Make(FindDef(rng), 1f, 1f));

            // Spread them along the cut line in a seeded order.
            var order = new List<int>();
            for (int i = 0; i < list.Count; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            for (int i = 0; i < order.Count; i++) list[order[i]].Pos = (i + 0.5f) / order.Count;

            // The kill itself: shots into the torso or head can burst organs there; roadkill bursts everything.
            if (roadkill)
            {
                foreach (OrganInstance o in list) SetCondition(o, OrganCondition.Burst);
            }
            else if (zoneHits != null)
            {
                BurstFrom(list, OrganZone.Torso, zoneHits.Length > 0 ? zoneHits[0] : 0, rng, burstChances != null && burstChances.Length > 0 ? burstChances[0] : null);
                BurstFrom(list, OrganZone.Head, zoneHits.Length > 1 ? zoneHits[1] : 0, rng, burstChances != null && burstChances.Length > 1 ? burstChances[1] : null);
                // A Kiter whose bladder was shot has burst its Bladder sac (the Uncommon organ), if this one carries it.
                if (zoneHits.Length > 3 && zoneHits[3] > 0)
                    foreach (OrganInstance o in list)
                        if (!o.Def.IsFind && o.Def.Rarity == Rarity.Uncommon && species == "Kiter") SetCondition(o, OrganCondition.Burst);
            }
            // A boss's heart is promised: no shot (or bumper) bursts it. A careless cut can still nick it.
            if (boss)
                foreach (OrganInstance o in list)
                    if (!o.Def.IsFind && o.Def.Rarity == Rarity.Legendary)
                    {
                        o.Condition = OrganCondition.Intact;
                        o.Value = Mathf.RoundToInt(o.Def.BaseValue * o.Size);
                    }
            return list;
        }

        /// <summary>Test menu: adds an intact Legendary organ (unless there is one) and spreads the organs along the line again.</summary>
        public static void ForceLegendary(List<OrganInstance> list, string species, float size, float pay)
        {
            foreach (OrganInstance o in list)
                if (!o.Def.IsFind && o.Def.Rarity == Rarity.Legendary) return;
            list.Add(Make(Def(species, Rarity.Legendary, 0), size, pay));
            list.Sort((a, b) => a.Pos.CompareTo(b.Pos));
            for (int i = 0; i < list.Count; i++) list[i].Pos = (i + 0.5f) / list.Count;
        }

        // ---------- co-op: organ lists travel as one string (the host rolls them; S1) ----------

        private const char FieldSep = '\u001f', ItemSep = '\u001e';

        /// <summary>Packs organs into one string for an RPC (definition, size, condition, value, place on the cut line).</summary>
        public static string Encode(List<OrganInstance> organs)
        {
            if (organs == null || organs.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < organs.Count; i++)
            {
                OrganInstance o = organs[i];
                if (i > 0) sb.Append(ItemSep);
                sb.Append(o.Def.Id).Append(FieldSep).Append(o.Def.DisplayName).Append(FieldSep)
                  .Append((int)o.Def.Rarity).Append(FieldSep).Append(o.Def.BaseValue).Append(FieldSep)
                  .Append((int)o.Def.Zone).Append(FieldSep).Append(o.Def.IsFind ? 1 : 0).Append(FieldSep)
                  .Append(o.Size.ToString("R", inv)).Append(FieldSep).Append((int)o.Condition).Append(FieldSep)
                  .Append(o.Value).Append(FieldSep).Append(o.Pos.ToString("R", inv));
            }
            return sb.ToString();
        }

        /// <summary>Unpacks <see cref="Encode"/>. Bad entries are skipped.</summary>
        public static List<OrganInstance> Decode(string text)
        {
            var list = new List<OrganInstance>();
            if (string.IsNullOrEmpty(text)) return list;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (string entry in text.Split(ItemSep))
            {
                string[] f = entry.Split(FieldSep);
                if (f.Length < 10) continue;
                int.TryParse(f[2], out int rarity);
                int.TryParse(f[3], out int baseValue);
                int.TryParse(f[4], out int zone);
                int.TryParse(f[7], out int condition);
                int.TryParse(f[8], out int value);
                float.TryParse(f[6], System.Globalization.NumberStyles.Float, inv, out float size);
                float.TryParse(f[9], System.Globalization.NumberStyles.Float, inv, out float pos);
                list.Add(new OrganInstance
                {
                    Def = new OrganDef { Id = f[0], DisplayName = f[1], Rarity = (Rarity)rarity, BaseValue = baseValue, Zone = (OrganZone)zone, IsFind = f[5] == "1" },
                    Size = size, Condition = (OrganCondition)condition, Value = value, Pos = pos
                });
            }
            return list;
        }

        private static void BurstFrom(List<OrganInstance> list, OrganZone zone, int hits, System.Random rng, List<float> chances = null)
        {
            var inZone = list.FindAll(o => !o.Def.IsFind && o.Def.Zone == zone);
            for (int h = 0; h < hits && inZone.Count > 0; h++)
                // Each hit rolls with the chance its weapon recorded (the default 25% for hits nobody recorded).
                if (rng.NextDouble() < (chances != null && h < chances.Count ? chances[h] : TorsoBurstChance))
                    SetCondition(inZone[rng.Next(inZone.Count)], OrganCondition.Burst);
        }
    }
}
