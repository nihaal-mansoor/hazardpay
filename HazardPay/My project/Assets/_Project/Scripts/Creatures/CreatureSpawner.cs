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
    /// aggressive packs and Pipe Lurkers at night.
    /// </summary>
    public class CreatureSpawner : MonoBehaviour
    {
        public readonly List<Vector3> LurkerSpots = new List<Vector3>();
        private float nextSpawn;

        private static GameManager GM => GameManager.Instance;

        public void BeginDay()
        {
            DespawnAll();
            for (int i = 0; i < 7; i++) SpawnAt(Content.Scuttler, RandomPoint(22f));
            for (int i = 0; i < 3; i++) SpawnAt(Content.Rustback, RandomPoint(50f));
            nextSpawn = Time.time + 6f;
        }

        public void EndDay() => DespawnAll();

        public void OnNightStarted()
        {
            for (int i = 0; i < 5; i++) SpawnLurker();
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
            nextSpawn = Time.time + (night ? 4f : 7f);

            int alive = Creature.Alive.Count(c => c != null && c.Data.role != CreatureRole.Boss);
            if (alive >= (night ? 18 : 11)) return;

            float roll = Random.value;
            if (night)
            {
                if (roll < 0.55f) SpawnPack(Content.Scuttler, 3);
                else if (roll < 0.75f) SpawnAt(Content.Rustback, RandomPoint(45f));
                else SpawnLurker();
            }
            else
            {
                if (roll < 0.75f) SpawnAt(Content.Scuttler, RandomPoint(22f));
                else SpawnAt(Content.Rustback, RandomPoint(50f));
            }
        }

        private void SpawnPack(CreatureData data, int count)
        {
            Vector3? center = RandomPoint(30f);
            if (center == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 o = Random.insideUnitCircle * 3f;
                SpawnAt(data, center.Value + new Vector3(o.x, 0f, o.y), aggressive: true);
            }
        }

        private void SpawnLurker()
        {
            if (LurkerSpots.Count == 0) return;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 spot = LurkerSpots[Random.Range(0, LurkerSpots.Count)];
                if (GM.Player != null && Vector3.Distance(spot, GM.Player.transform.position) < 15f) continue;
                SpawnAt(Content.PipeLurker, spot, ambush: true);
                return;
            }
        }

        /// <summary>Spawns a creature in a ring around a point (boss minions, test key).</summary>
        public Creature SpawnNear(Vector3 center, CreatureData data, bool rare, bool aggressive, float minDistance, float maxDistance)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 p = center + new Vector3(dir.x, 0f, dir.y) * Random.Range(minDistance, maxDistance);
                if (GM.Ship.Contains(p)) continue;
                Creature c = SpawnAt(data, p, aggressive, rare: rare);
                if (c != null) return c;
            }
            return null;
        }

        public Creature SpawnBoss(Vector3 position) => SpawnAt(Content.BurrowMother, position, aggressive: true, rare: false);

        public Creature SpawnAt(CreatureData data, Vector3? point, bool aggressive = false, bool ambush = false, bool? rare = null)
        {
            if (point == null) return null;
            if (!NavMesh.SamplePosition(point.Value, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return null;
            if (GM.Ship.Contains(hit.position)) return null;

            bool isRare = rare ?? (data.rareLoot != null && Random.value < data.rareVariantChance);
            return Creature.Build(data, hit.position, isRare, aggressive, ambush, GM.Player);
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
