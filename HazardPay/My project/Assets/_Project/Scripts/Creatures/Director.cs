using System.Linq;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The pacing director (docs/LEVEL-DESIGN.md, 3.5), after Left 4 Dead's: it tracks how intense things are for the
    /// player (damage taken, kills, creatures on you) and cycles Build-up -> Peak -> Relax.
    /// - Build-up: sites refill as normal; if it's been quiet too long it sends something your way; carrying loot by day
    ///   draws a Siphon; the haul home at night draws a hunting pack.
    /// - Peak: the fight is on; nothing extra is sent.
    /// - Relax: after a peak, the sites stop refilling for a while so you can harvest and breathe.
    /// </summary>
    public class Director : MonoBehaviour
    {
        public enum Mood { BuildUp, Peak, Relax }

        public Mood State { get; private set; } = Mood.BuildUp;
        public float Intensity { get; private set; }
        public bool AllowRefill => State != Mood.Relax;
        public string LastEvent { get; private set; } = "-";

        private float lastHealth = -1f, moodUntil, quietSince, nextThief, nextHaul, nextPressure;
        private int lastKills;

        private static GameManager GM => GameManager.Instance;

        private void Update()
        {
            if (GM == null || GM.State != RunState.Landed || GM.Player == null)
            {
                Intensity = 0f;
                State = Mood.BuildUp;
                quietSince = Time.time;
                lastHealth = -1f;
                if (GM != null) lastKills = GM.Kills;
                return;
            }

            var p = GM.Player;
            Vector3 pos = p.transform.position;
            float dt = Time.deltaTime;

            // ---- Intensity: what's happening to the player right now ----
            float hp = p.Health.Current;
            if (lastHealth >= 0f && hp < lastHealth) Intensity += (lastHealth - hp) / 40f;
            lastHealth = hp;
            if (GM.Kills > lastKills)
            {
                Intensity += 0.12f * (GM.Kills - lastKills);
                lastKills = GM.Kills;
            }
            int engaged = Creature.Alive.Count(c => c != null && !c.IsDead && c.IsEngaged && (c.transform.position - pos).sqrMagnitude < 625f);
            Intensity += engaged * 0.05f * dt;
            Intensity = Mathf.Clamp01(Intensity - 0.045f * dt);

            switch (State)
            {
                case Mood.BuildUp:
                    if (Intensity > 0.8f)
                    {
                        State = Mood.Peak;
                        moodUntil = Time.time + 8f;
                    }
                    break;
                case Mood.Peak:
                    if (Time.time > moodUntil && (engaged == 0 || Intensity < 0.5f))
                    {
                        State = Mood.Relax;
                        moodUntil = Time.time + 30f;
                    }
                    break;
                case Mood.Relax:
                    if (Time.time > moodUntil) State = Mood.BuildUp;
                    break;
            }

            bool inShip = GM.Ship.Contains(pos);
            if (Intensity > 0.2f || inShip) quietSince = Time.time;
            if (State != Mood.BuildUp || inShip) return;

            bool night = GM.DayCycle.IsNight;
            int carrying = p.Inventory.SellableValue;

            // Quiet for too long: something comes to you (prey by day, hunters at night).
            if (Time.time - quietSince > (night ? 35f : 55f) && Time.time > nextPressure)
            {
                nextPressure = Time.time + 45f;
                if (SendPack(pos, p.transform.forward, night)) LastEvent = night ? "hunting pack (quiet)" : "pack nearby (quiet)";
            }

            // Carrying loot by day: a Siphon catches the scent.
            if (!night && carrying >= 50 && Time.time > nextThief &&
                !Creature.Alive.Any(c => c != null && c.Data == Content.Siphon && (c.transform.position - pos).sqrMagnitude < 1600f))
            {
                nextThief = Time.time + 120f;
                Vector3? at = FindSpot(pos, p.transform.forward);
                if (at != null && GM.Spawner.SpawnAt(Content.Siphon, at.Value) != null) LastEvent = "siphon (loot)";
            }

            // The haul home at night: close to the ship with loot, a pack comes for it.
            float toShip = Vector3.Distance(pos, WorldBuilder.ShipCenter);
            if (night && carrying >= 60 && toShip < 70f && toShip > 15f && Time.time > nextHaul)
            {
                nextHaul = Time.time + 100f;
                if (SendPack(pos, p.transform.forward, true)) LastEvent = "hunting pack (haul home)";
            }
        }

        private bool SendPack(Vector3 player, Vector3 facing, bool aggressive)
        {
            Vector3? at = FindSpot(player, facing);
            if (at == null) return false;
            GM.Spawner.SpawnPackAt(at.Value, aggressive);
            Sfx.PlayAt(Sfx.Roar, at.Value, 0.5f);
            return true;
        }

        /// <summary>A point 22-34 m from the player, preferably behind them, that can actually reach them.</summary>
        private static Vector3? FindSpot(Vector3 player, Vector3 facing)
        {
            var path = new NavMeshPath();
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                var dir = new Vector3(d.x, 0f, d.y);
                if (attempt < 8 && Vector3.Dot(dir, facing) > 0.3f) continue; // not right in front of you
                Vector3 p = player + dir * Random.Range(22f, 34f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                if (GM.Ship.Contains(hit.position)) continue;
                if (!NavMesh.CalculatePath(hit.position, player, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                return hit.position;
            }
            return null;
        }
    }
}
