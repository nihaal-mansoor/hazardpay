using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Keeps the planet populated, site by site (docs/LEVEL-DESIGN.md, 3.1). Every site has day and night
    /// residents; the spawner keeps each one topped up, so there's always something to hunt where you'd expect it.
    /// A cleared site stays quiet for a while before it refills. Creatures stay near home unless they're hunting you.
    /// Armoured and frenzied variants become more common as the days go on.
    /// Residents spawn calm: how dangerous they are is their temperament (docs/DESIGN-V2.md section 2), not a flag.
    /// </summary>
    public class CreatureSpawner : MonoBehaviour
    {
        private class Slot
        {
            public SiteInfo Site;
            public Resident Resident;
            public bool Night;
            public readonly List<Creature> Members = new List<Creature>();
        }

        private readonly List<Slot> slots = new List<Slot>();
        private bool night;
        private float nextTick;

        private const int MaxAlive = 40;
        /// <summary>The night population cap, solo (docs/DESIGN-V2.md 2.5), scaled by crew size.</summary>
        private const int NightMaxAlive = 18;
        private const float DayRefill = 25f, NightRefill = 30f;
        private const float FieldHomeRadius = 20f;
        private const float RegionHomeRadius = 45f, SpawnReach = 320f, DespawnReach = 420f;
        /// <summary>Herds live close enough to find on foot; the first one of a landing grazes in sight of the ramp.</summary>
        private const float HerdReach = 170f, FirstHerdNear = 55f, FirstHerdFar = 80f;

        private static GameManager GM => GameManager.Instance;

        /// <summary>Nothing appears closer than this to a contractor (further at night: nothing pops out of the dark next to you).</summary>
        private static float MinPlayerDistance => GM != null && GM.DayCycle.IsNight ? 35f : 20f;

        /// <summary>The ship, its ramp and the buggy pad with some room around them: nothing starts or lies in wait there (it may walk in).</summary>
        public static bool AtTheShip(Vector3 p) => Flat(new Vector2(p.x - WorldBuilder.ShipCenter.x, p.z - WorldBuilder.ShipCenter.z)).magnitude < 50f;

        /// <summary>1 on the first day of the run, then +1 per day survived.</summary>
        private static int DayIndex => (GM.Cycle - 1) * GM.DaysPerCycle + GM.Day;

        public void BeginDay()
        {
            DespawnAll();
            AttackTokens.Clear();
            night = GM.DayCycle.IsNight; // true all day in an eclipse
            slots.Clear();
            foreach (SiteInfo site in Sites.All)
            {
                if (site.Region > 0 && (!Regions.IsUnlocked(site.Region) || !WorldBuilder.RegionNavReady(site.Region))) continue; // only unlocked regions with a navmesh are populated
                site.NextRefill = 0f;
                foreach (Resident r in site.Day) slots.Add(new Slot { Site = site, Resident = r });
                foreach (Resident r in site.Night) slots.Add(new Slot { Site = site, Resident = r, Night = true });
            }
            FirstHerd();
            FillAll();
            SpawnSalvage();
            nextTick = Time.time + 2f;
        }

        /// <summary>Test menu: a region was opened while landed, so its animals move in now.</summary>
        public void OpenRegions()
        {
            foreach (SiteInfo site in Sites.All)
            {
                if (site.Region < 2 || !Regions.IsUnlocked(site.Region) || !WorldBuilder.RegionNavReady(site.Region) || slots.Exists(s => s.Site == site)) continue;
                foreach (Resident r in site.Day) slots.Add(new Slot { Site = site, Resident = r });
                foreach (Resident r in site.Night) slots.Add(new Slot { Site = site, Resident = r, Night = true });
            }
        }

        /// <summary>Every landing starts with a herd in front of the ramp, in plain sight, so a hunt never opens with a search or a long walk.</summary>
        private void FirstHerd()
        {
            Slot s = slots.FirstOrDefault(x => x.Night == night && x.Resident.Herd && x.Site.Region == Regions.At(WorldBuilder.ShipCenter + Vector3.forward * FirstHerdNear));
            if (s == null || NearestCrew(WorldBuilder.ShipCenter) > SpawnReach) return;
            Vector3? best = null;
            int seen = -1;
            for (int i = 0; i < 40 && seen < 3; i++)
            {
                Vector3 p = WorldBuilder.ShipCenter + Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * Vector3.forward * Random.Range(FirstHerdNear, FirstHerdFar);
                p.y = Land.Height(p.x, p.z);
                if (Regions.At(p) != s.Site.Region || !NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                int n = SeenFromRamp(hit.position);
                if (n <= seen) continue;
                seen = n;
                best = hit.position;
            }
            if (best.HasValue) SpawnHerd(s.Resident.Data, best.Value, Random.Range(KiterHerd.MinSize, KiterHerd.MaxSize + 1), s, RegionHomeRadius);
        }

        /// <summary>Of three animals grazing there (the middle and both sides), how many someone at the foot of the ramp sees past the dunes and rocks.</summary>
        private static int SeenFromRamp(Vector3 herd)
        {
            Vector3 eye = WorldBuilder.ShipCenter + Vector3.forward * 16f;
            eye.y = Land.Height(eye.x, eye.z) + 1.7f;
            Vector3 aside = Vector3.Cross(Vector3.up, (herd - eye).normalized) * 5f;
            int n = 0;
            for (int k = -1; k <= 1; k++)
            {
                Vector3 animal = herd + aside * k;
                animal.y = Land.Height(animal.x, animal.z) + 1.4f;
                if (!Physics.Linecast(eye, animal, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) n++;
            }
            return n;
        }

        /// <summary>Fresh salvage at each site every landing (what's left outside is cleared when the ship launches).</summary>
        private void SpawnSalvage()
        {
            foreach (SiteInfo site in Sites.All)
            foreach ((ItemData item, int min, int max) in site.Salvage)
            {
                int n = Random.Range(min, max + 1);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = site.SpawnPoints.Count > 0
                        ? site.SpawnPoints[Random.Range(0, site.SpawnPoints.Count)] + Flat(Random.insideUnitCircle * 3.5f)
                        : site.Centre + Flat(Random.insideUnitCircle * site.Radius * 0.7f);
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                    WorldItem.Spawn(item, 1, Mathf.RoundToInt(item.sellValue * Networking.Net.LootScale), hit.position + Vector3.up * 0.4f);
                }
            }
        }

        public void EndDay()
        {
            DespawnAll();
            slots.Clear();
            AttackTokens.Clear();
        }

        /// <summary>
        /// The shift change: calm day residents slip away (unless they're close to you, so nothing pops out of
        /// existence in front of you), and the night residents move in.
        /// </summary>
        public void OnNightStarted()
        {
            night = true;
            foreach (Slot s in slots)
            {
                if (s.Night) continue;
                Prune(s);
                foreach (Creature c in s.Members.ToArray())
                {
                    if (NearestCrew(c.transform.position) < 35f) continue;
                    s.Members.Remove(c);
                    Destroy(c.gameObject);
                }
            }
            FillAll();
        }

        private void DespawnAll()
        {
            foreach (Creature c in Creature.Alive.ToArray())
                if (c != null) Destroy(c.gameObject);
        }

        private void FillAll()
        {
            foreach (Slot s in slots)
            {
                if (s.Night != night) continue;
                Prune(s);
                int target = Target(s);
                // A few misses are normal (the random spot was taken or outside the region): keep trying, or the site starts empty.
                for (int tries = target + 6; s.Members.Count < target && tries > 0 && HasRoom(s); tries--) SpawnInto(s);
            }
        }

        private void Update()
        {
            if (GM == null || !Networking.Net.IsServer || GM.State != RunState.Landed || Time.time < nextTick) return;
            nextTick = Time.time + 1f;
            DespawnFar();
            if (GM.Director != null && !GM.Director.AllowRefill) return; // a breather after a big fight

            // Bigger crews empty sites faster, so the sites refill faster (docs/ECONOMY.md P3).
            float interval = (night ? NightRefill : DayRefill) / Networking.Net.PopulationScale;
            foreach (Slot s in slots)
            {
                if (s.Night != night) continue;
                Prune(s);
                if (s.Members.Count >= Target(s) || Time.time < s.Site.NextRefill || !HasRoom(s)) continue;
                if (SpawnInto(s)) s.Site.NextRefill = Time.time + interval;
            }
        }

        /// <summary>How many of this resident the site keeps (fewer on a calm day).</summary>
        private static int Target(Slot s) => Mathf.Max(1, Mathf.RoundToInt(s.Resident.Count * Conditions.Population * Networking.Net.PopulationScale));

        /// <summary>The plant interior has its own allowance, so the outside population can't starve it (and vice versa).</summary>
        private const int PlantMaxAlive = 14;

        private static bool Indoors(Vector3 p) => p.x > WorldBuilder.InteriorOrigin.x - 20f;

        /// <summary>Room under the cap for this slot: outdoor sites share the outdoor cap, the plant's tiers share their own.</summary>
        private static bool HasRoom(Slot s)
        {
            bool indoor = Indoors(s.Site.Centre);
            int alive = Creature.Alive.Count(c => c != null && !c.IsBoss && Indoors(c.transform.position) == indoor);
            return alive < (indoor ? Mathf.RoundToInt(PlantMaxAlive * Networking.Net.PopulationScale) : Cap);
        }

        /// <summary>The cap on living creatures, raised for a bigger crew (lower at night: 18 solo).</summary>
        private static int Cap => GM != null && GM.DayCycle.IsNight
            ? Mathf.RoundToInt(NightMaxAlive * Networking.Net.PopulationScale)
            : Mathf.RoundToInt(MaxAlive * Mathf.Min(1.5f, Networking.Net.PopulationScale));

        /// <summary>Distance to the closest contractor (anyone, in co-op).</summary>
        private static float NearestCrew(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Transform != null) best = Mathf.Min(best, Vector3.Distance(p, t.Transform.position));
            return best;
        }

        /// <summary>A director hunt (docs/DESIGN-V2.md 2.5): a Scuttler pack with a leader, sent after one contractor.</summary>
        public List<Creature> SpawnHunt(Vector3 at, int count, ICreatureTarget target)
        {
            var pack = new CreaturePack();
            var made = new List<Creature>();
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3f;
                Creature c = SpawnAt(SpeciesKits.HunterOf(Regions.At(at))?.Data ?? Content.Scuttler, at + new Vector3(o.x, 0f, o.y), false, leader: i == 0);
                if (c == null) continue;
                c.Pack = pack;
                pack.Members.Add(c);
                if (pack.Leader == null) pack.Leader = c;
                c.BeginHunt(target);
                made.Add(c);
            }
            return made;
        }

        /// <summary>Spawns a herd of <paramref name="size"/> within about 7 m of a point (for a slot, or for tests when slot is null).</summary>
        public KiterHerd SpawnHerd(CreatureData data, Vector3 at, int size, object slot = null, float homeRadius = 14f)
        {
            var herd = new KiterHerd { Centre = at };
            for (int i = 0; i < size; i++)
            {
                Vector2 o = Random.insideUnitCircle * 6.5f;
                Creature c = SpawnAt(data, at + new Vector3(o.x, 0f, o.y), false);
                if (c == null) continue;
                herd.Add(c);
                c.SetHome(at, Mathf.Min(homeRadius, 14f)); // the herd stays together; it drifts as a whole (KiterHerd.Migrate)
                if (slot is Slot s) s.Members.Add(c);
            }
            return herd;
        }

        private static void Prune(Slot s) => s.Members.RemoveAll(c => c == null || c.IsDead);

        /// <summary>Spawns one unit (a single, or a whole pack) for a slot. False if no good spot was free.</summary>
        private bool SpawnInto(Slot s)
        {
            Resident r = s.Resident;
            Vector3? at = r.Ambush ? AmbushPoint(s.Site) : SpawnPoint(s.Site, r.Herd ? HerdReach : SpawnReach);
            if (at == null) return false;

            // A grazing herd (Kiters): 5 to 9 animals in one go. Only a whole missing herd is replaced, not single kills.
            if (r.Herd)
            {
                if (s.Members.Count + KiterHerd.MinSize > Target(s)) return false;
                int size = Random.Range(KiterHerd.MinSize, KiterHerd.MaxSize + 1);
                KiterHerd herd = SpawnHerd(r.Data, at.Value, size, s, s.Site.Region > 0 ? RegionHomeRadius : FieldHomeRadius);
                return herd.Members.Count > 0;
            }

            // Resident.Aggressive is no longer used: residents spawn calm and their temperament does the rest.
            if (r.Pack)
            {
                var pack = new CreaturePack();
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 3f;
                    Creature c = SpawnAt(r.Data, at.Value + new Vector3(o.x, 0f, o.y), false, leader: i == 0);
                    if (c == null) continue;
                    c.Pack = pack;
                    c.Sleeping = r.Sleeping;
                    c.Fierce = r.Fierce;
                    pack.Members.Add(c);
                    if (pack.Leader == null) pack.Leader = c;
                    Settle(c, s);
                }
                return pack.Members.Count > 0;
            }

            Creature one = SpawnAt(r.Data, at.Value, false, ambush: r.Ambush);
            if (one == null) return false;
            one.Sleeping = r.Sleeping;
            one.Fierce = r.Fierce;
            Settle(one, s);
            return true;
        }

        /// <summary>
        /// Residents live around their site (leashed: they give up a chase at home radius + 25 m). Roamers of the open
        /// ground get a home of their own where they appeared, so they're leashed too.
        /// </summary>
        private static void Settle(Creature c, Slot s)
        {
            s.Members.Add(c);
            if (s.Resident.Ambush) return;
            if (s.Site.Region > 0) c.SetHome(c.transform.position, RegionHomeRadius); // stays in its part of the region
            else if (!s.Site.Hidden) c.SetHome(s.Site.Centre, s.Site.Radius);
            else c.SetHome(c.transform.position, FieldHomeRadius);
        }

        private Vector3? SpawnPoint(SiteInfo site, float reach)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 p;
                if (site.Region > 0) { p = RegionPoint(site, reach); if (float.IsInfinity(p.x)) return null; }
                else if (site.Hidden) p = RandomOpenPoint();
                else if (site.SpawnPoints.Count > 0 && attempt < 8)
                    p = site.SpawnPoints[Random.Range(0, site.SpawnPoints.Count)] + Flat(Random.insideUnitCircle * 2f);
                else p = site.Centre + Flat(Random.insideUnitCircle * site.Radius * 0.8f);

                if (NearestCrew(p) < MinPlayerDistance || AtTheShip(p)) continue;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                if (GM.Ship.Contains(hit.position)) continue;
                if (GM.InShipLight(hit.position)) continue;
                return hit.position;
            }
            return null;
        }

        private static Vector3? AmbushPoint(SiteInfo site)
        {
            if (site.AmbushPoints.Count == 0) return null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 spot = site.AmbushPoints[Random.Range(0, site.AmbushPoints.Count)];
                if (NearestCrew(spot) < MinPlayerDistance) continue;
                if (Creature.Alive.Any(c => c != null && Vector3.Distance(c.transform.position, spot) < 4f)) continue;
                return spot;
            }
            return null;
        }

        /// <summary>A random point of the region within <paramref name="reach"/> of a contractor (and not too close to anyone).</summary>
        private static Vector3 RegionPoint(SiteInfo site, float reach)
        {
            var crew = new List<Vector3>();
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Transform != null) crew.Add(t.Transform.position);
            if (crew.Count == 0 && GM.Player != null) crew.Add(GM.Player.transform.position);
            if (crew.Count == 0) return Vector3.positiveInfinity;
            for (int i = 0; i < 24; i++)
            {
                Vector3 c = crew[Random.Range(0, crew.Count)];
                float dist = Mathf.Lerp(MinPlayerDistance + 6f, reach, Random.value);
                Vector2 d = Random.insideUnitCircle.normalized * dist;
                var p = new Vector3(c.x + d.x, Land.Height(c.x + d.x, c.z + d.y), c.z + d.y);
                if (Regions.At(p) == site.Region) return p;
            }
            return Vector3.positiveInfinity; // nobody near enough: nothing spawns
        }

        /// <summary>Creatures far from every contractor vanish quietly (they respawn later nearer to someone).</summary>
        private void DespawnFar()
        {
            foreach (Slot s in slots)
                foreach (Creature c in s.Members.ToArray())
                {
                    if (c == null || c.IsDead || s.Site.Region == 0 || c.IsBoss) continue;
                    if (NearestCrew(c.transform.position) <= DespawnReach) continue;
                    s.Members.Remove(c);
                    Destroy(c.gameObject);
                }
        }

        private static Vector3 Flat(Vector2 v) => new Vector3(v.x, 0f, v.y);

        private CreatureVariant RollVariant()
        {
            float chance = Mathf.Min(0.4f, 0.07f * (DayIndex - 1));
            if (Random.value >= chance) return CreatureVariant.Normal;
            return Random.value < 0.5f ? CreatureVariant.Armored : CreatureVariant.Frenzied;
        }

        /// <summary>Spawns a creature in a ring around a point (boss minions, test key).</summary>
        public Creature SpawnNear(Vector3 centre, CreatureData data, bool rare, bool aggressive, float minDistance, float maxDistance)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 p = centre + new Vector3(dir.x, 0f, dir.y) * Random.Range(minDistance, maxDistance);
                if (GM.Ship.Contains(p)) continue;
                Creature c = SpawnAt(data, p, aggressive, rare: rare);
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>The Burrow Mother, with any wounds from an earlier summon this run (docs/DESIGN-V2.md section 4).</summary>
        public Creature SpawnBoss(Vector3 position) => SpawnBoss(position, Content.BurrowMother, 1f);

        /// <summary>A region's boss (the lure, T9), optionally a bigger one.</summary>
        public Creature SpawnBoss(Vector3 position, CreatureData data, float scale)
        {
            Creature.NextScale = scale;
            Creature boss = SpawnAt(data, position, aggressive: true, rare: false, variant: CreatureVariant.Normal);
            Creature.NextScale = 1f;
            int region = GameManager.BossRegion(data.displayName);
            if (boss != null && region > 0) boss.ApplyBossWounds(GM.BossHealth(region), GM.BossSacs(region));
            return boss;
        }

        public Creature SpawnAt(CreatureData data, Vector3? point, bool aggressive = false, bool ambush = false, bool? rare = null,
            CreatureVariant? variant = null, bool leader = false)
        {
            if (point == null) return null;
            if (!NavMesh.SamplePosition(point.Value, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return null;
            if (GM.Ship.Contains(hit.position)) return null;

            // Gilded creatures are twice as likely at night (docs/ECONOMY.md P4).
            float rareChance = data.rareVariantChance * (GM.DayCycle.IsNight ? GM.Balance.nightRareMultiplier : 1f);
            bool isRare = rare ?? (data.rareLoot != null && Random.value < rareChance);
            CreatureVariant v = variant ?? (data.role == CreatureRole.Boss ? CreatureVariant.Normal : RollVariant());
            return Creature.Build(data, hit.position, isRare, aggressive, ambush, v, GM.Player, leader);
        }

        /// <summary>A random open point between the sites, away from the ship and the player.</summary>
        private static Vector3 RandomOpenPoint()
        {
            float half = WorldBuilder.MapHalfSize - 6f;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                var p = new Vector3(Random.Range(-half, half), 0f, Random.Range(-half, half));
                if (Vector3.Distance(p, WorldBuilder.ShipCenter) < 30f) continue;
                if (Sites.At(p) != null) continue;
                return p;
            }
            return new Vector3(0f, 0f, 0f);
        }

        /// <summary>For tests and the HUD: how many creatures live at a site right now.</summary>
        public int AliveAt(SiteInfo site) => slots.Where(s => s.Site == site).Sum(s => s.Members.Count(c => c != null && !c.IsDead));
    }
}
