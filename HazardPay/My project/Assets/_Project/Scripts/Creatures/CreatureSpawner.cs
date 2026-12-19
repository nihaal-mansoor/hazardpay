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

        private const int MaxAlive = 30;
        private const float DayRefill = 25f, NightRefill = 14f;
        private const float MinPlayerDistance = 20f;

        private static GameManager GM => GameManager.Instance;

        /// <summary>1 on the first day of the run, then +1 per day survived.</summary>
        private static int DayIndex => (GM.Cycle - 1) * GM.DaysPerCycle + GM.Day;

        public void BeginDay()
        {
            DespawnAll();
            night = GM.DayCycle.IsNight; // true all day in an eclipse
            slots.Clear();
            foreach (SiteInfo site in Sites.All)
            {
                site.NextRefill = 0f;
                foreach (Resident r in site.Day) slots.Add(new Slot { Site = site, Resident = r });
                foreach (Resident r in site.Night) slots.Add(new Slot { Site = site, Resident = r, Night = true });
            }
            FillAll();
            SpawnSalvage();
            nextTick = Time.time + 2f;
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
                    WorldItem.Spawn(item, 1, item.sellValue, hit.position + Vector3.up * 0.4f);
                }
            }
        }

        public void EndDay()
        {
            DespawnAll();
            slots.Clear();
        }

        /// <summary>
        /// The shift change: calm day residents slip away (unless they're close to you, so nothing pops out of
        /// existence in front of you), and the night residents move in.
        /// </summary>
        public void OnNightStarted()
        {
            night = true;
            Vector3 player = GM.Player != null ? GM.Player.transform.position : Vector3.zero;
            foreach (Slot s in slots)
            {
                if (s.Night) continue;
                Prune(s);
                foreach (Creature c in s.Members.ToArray())
                {
                    if (Vector3.Distance(c.transform.position, player) < 35f) continue;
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
                int guard = 0;
                while (s.Members.Count < Target(s) && guard++ < 6 &&
                       Creature.Alive.Count(c => c != null && !c.IsBoss) < MaxAlive && SpawnInto(s)) { }
            }
        }

        private void Update()
        {
            if (GM == null || GM.State != RunState.Landed || Time.time < nextTick) return;
            nextTick = Time.time + 1f;
            if (Creature.Alive.Count(c => c != null && !c.IsBoss) >= MaxAlive) return;
            if (GM.Director != null && !GM.Director.AllowRefill) return; // a breather after a big fight

            foreach (Slot s in slots)
            {
                if (s.Night != night) continue;
                Prune(s);
                if (s.Members.Count >= Target(s) || Time.time < s.Site.NextRefill) continue;
                if (SpawnInto(s)) s.Site.NextRefill = Time.time + (night ? NightRefill : DayRefill);
            }
        }

        /// <summary>How many of this resident the site keeps (fewer on a calm day).</summary>
        private static int Target(Slot s) => Mathf.Max(1, Mathf.RoundToInt(s.Resident.Count * Conditions.Population));

        /// <summary>A pack of three (with a leader) at a point, for the director.</summary>
        public void SpawnPackAt(Vector3 at, bool aggressive)
        {
            var pack = new CreaturePack();
            for (int i = 0; i < 3; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3f;
                Creature c = SpawnAt(Content.Scuttler, at + new Vector3(o.x, 0f, o.y), aggressive, leader: i == 0);
                if (c == null) continue;
                c.Pack = pack;
                pack.Members.Add(c);
                if (pack.Leader == null) pack.Leader = c;
            }
        }

        private static void Prune(Slot s) => s.Members.RemoveAll(c => c == null || c.IsDead);

        /// <summary>Spawns one unit (a single, or a whole pack) for a slot. False if no good spot was free.</summary>
        private bool SpawnInto(Slot s)
        {
            Resident r = s.Resident;
            Vector3? at = r.Ambush ? AmbushPoint(s.Site) : SpawnPoint(s.Site);
            if (at == null) return false;

            if (r.Pack)
            {
                var pack = new CreaturePack();
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = Random.insideUnitCircle * 3f;
                    Creature c = SpawnAt(r.Data, at.Value + new Vector3(o.x, 0f, o.y), r.Aggressive, leader: i == 0);
                    if (c == null) continue;
                    c.Pack = pack;
                    pack.Members.Add(c);
                    if (pack.Leader == null) pack.Leader = c;
                    Settle(c, s);
                }
                return pack.Members.Count > 0;
            }

            Creature one = SpawnAt(r.Data, at.Value, r.Aggressive, ambush: r.Ambush);
            if (one == null) return false;
            Settle(one, s);
            return true;
        }

        private static void Settle(Creature c, Slot s)
        {
            s.Members.Add(c);
            if (!s.Site.Hidden && !s.Resident.Ambush) c.SetHome(s.Site.Centre, s.Site.Radius);
        }

        private Vector3? SpawnPoint(SiteInfo site)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 p;
                if (site.Hidden) p = RandomOpenPoint();
                else if (site.SpawnPoints.Count > 0 && attempt < 8)
                    p = site.SpawnPoints[Random.Range(0, site.SpawnPoints.Count)] + Flat(Random.insideUnitCircle * 2f);
                else p = site.Centre + Flat(Random.insideUnitCircle * site.Radius * 0.8f);

                if (GM.Player != null && Vector3.Distance(p, GM.Player.transform.position) < MinPlayerDistance) continue;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                if (GM.Ship.Contains(hit.position)) continue;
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
                if (GM.Player != null && Vector3.Distance(spot, GM.Player.transform.position) < 15f) continue;
                if (Creature.Alive.Any(c => c != null && Vector3.Distance(c.transform.position, spot) < 4f)) continue;
                return spot;
            }
            return null;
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

        public Creature SpawnBoss(Vector3 position) => SpawnAt(Content.BurrowMother, position, aggressive: true, rare: false, variant: CreatureVariant.Normal);

        public Creature SpawnAt(CreatureData data, Vector3? point, bool aggressive = false, bool ambush = false, bool? rare = null,
            CreatureVariant? variant = null, bool leader = false)
        {
            if (point == null) return null;
            if (!NavMesh.SamplePosition(point.Value, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return null;
            if (GM.Ship.Contains(hit.position)) return null;

            bool isRare = rare ?? (data.rareLoot != null && Random.value < data.rareVariantChance);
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
