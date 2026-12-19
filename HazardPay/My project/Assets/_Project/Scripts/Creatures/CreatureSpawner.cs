using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Keeps the planet populated. Calm Scuttlers near the ship by day, tougher Rustbacks further out,
    /// aggressive packs (with a crested leader) and Pipe Lurkers at night. Armoured and frenzied variants
    /// become more common as the days go on.
    /// </summary>
    public class CreatureSpawner : MonoBehaviour
    {
        public readonly List<Vector3> LurkerSpots = new List<Vector3>();
        private float nextSpawn;

        private static GameManager GM => GameManager.Instance;

        /// <summary>1 on the first day of the run, then +1 per day survived.</summary>
        private static int DayIndex => (GM.Cycle - 1) * GM.DaysPerCycle + GM.Day;

        public void BeginDay()
        {
            DespawnAll();
            for (int i = 0; i < 5; i++) SpawnAt(Content.Scuttler, RandomPoint(22f));
            SpawnPack(false);
            for (int i = 0; i < 3; i++) SpawnAt(Content.Rustback, RandomPoint(50f));
            nextSpawn = Time.time + 6f;
        }

        public void EndDay() => DespawnAll();

        public void OnNightStarted()
        {
            for (int i = 0; i < 5; i++) SpawnLurker();
            SpawnPack(true);
        }

        private void DespawnAll()
        {
            foreach (Creature c in Creature.Alive.ToArray())
                if (c != null) Destroy(c.gameObject);
        }

        private void Update()
        {
            if (GM == null || GM.State != RunState.Landed || Time.time < nextSpawn) return;
            bool night = GM.DayCycle.IsNight;
            nextSpawn = Time.time + (night ? 5f : 8f);

            int alive = Creature.Alive.Count(c => c != null && !c.IsBoss);
            if (alive >= (night ? 18 : 12)) return;

            float roll = Random.value;
            if (night)
            {
                if (roll < 0.5f) SpawnPack(true);
                else if (roll < 0.75f) SpawnAt(Content.Rustback, RandomPoint(45f));
                else SpawnLurker();
            }
            else
            {
                if (roll < 0.55f) SpawnAt(Content.Scuttler, RandomPoint(22f));
                else if (roll < 0.75f) SpawnPack(false);
                else SpawnAt(Content.Rustback, RandomPoint(50f));
            }
        }

        private CreatureVariant RollVariant()
        {
            float chance = Mathf.Min(0.4f, 0.07f * (DayIndex - 1));
            if (Random.value >= chance) return CreatureVariant.Normal;
            return Random.value < 0.5f ? CreatureVariant.Armored : CreatureVariant.Frenzied;
        }

        /// <summary>3 Scuttlers with a leader. Night packs hunt you; day packs only fight if provoked.</summary>
        private void SpawnPack(bool aggressive)
        {
            Vector3? centre = RandomPoint(30f);
            if (centre == null) return;

            var pack = new CreaturePack();
            for (int i = 0; i < 3; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3f;
                Creature c = SpawnAt(Content.Scuttler, centre.Value + new Vector3(o.x, 0f, o.y), aggressive, leader: i == 0);
                if (c == null) continue;
                c.Pack = pack;
                pack.Members.Add(c);
                if (i == 0) pack.Leader = c;
            }
        }

        private void SpawnLurker()
        {
            if (LurkerSpots.Count == 0) return;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 spot = LurkerSpots[Random.Range(0, LurkerSpots.Count)];
                if (GM.Player != null && Vector3.Distance(spot, GM.Player.transform.position) < 15f) continue;
                if (Creature.Alive.Any(c => c != null && c.Data == Content.PipeLurker && Vector3.Distance(c.transform.position, spot) < 4f)) continue;
                SpawnAt(Content.PipeLurker, spot, ambush: true);
                return;
            }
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

        /// <summary>A random point on the map, at least minFromShip metres from the ship and away from the player.</summary>
        private Vector3? RandomPoint(float minFromShip)
        {
            float half = WorldBuilder.MapHalfSize - 4f;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = new Vector3(Random.Range(-half, half), 0f, Random.Range(-half, half));
                if (Vector3.Distance(p, WorldBuilder.ShipCenter) < minFromShip) continue;
                if (GM.Player != null && Vector3.Distance(p, GM.Player.transform.position) < 18f) continue;
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                if (GM.Ship.Contains(hit.position)) continue;
                return hit.position;
            }
            return null;
        }
    }
}
