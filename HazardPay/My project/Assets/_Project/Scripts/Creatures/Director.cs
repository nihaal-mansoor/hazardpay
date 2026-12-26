using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The pacing director (docs/LEVEL-DESIGN.md 3.5, docs/DESIGN-V2.md 2.5), after Left 4 Dead's: it tracks how intense
    /// things are for the player (damage taken, kills, creatures on you) and cycles Build-up -> Peak -> Relax.
    /// - By day it sends nothing (no "quiet" packs), except a Siphon when you carry loot.
    /// - At night it sends at most one hunt at a time: telegraphed 10 s ahead by a call from its direction, spawned
    ///   35+ m from its target, 40+ m from the ship and out of sight, never during Relax. It goes for the most isolated
    ///   contractor outside. 100-140 s cool-down after a hunt ends.
    /// - Relax: after a peak, the sites stop refilling for a while so you can harvest and breathe.
    /// </summary>
    public class Director : MonoBehaviour
    {
        public enum Mood { BuildUp, Peak, Relax }

        /// <summary>One hunt, for tests and the status line.</summary>
        public class HuntRecord
        {
            public float TelegraphAt = -1f, SpawnedAt = -1f, EndedAt = -1f;
            public Vector3 From;
            public float TargetDistance, ShipDistance, OtherCrewDistance;
            public bool OutOfSight;
            public int Size;
            public string Outcome = "pending";
        }

        public Mood State { get; private set; } = Mood.BuildUp;
        public float Intensity { get; private set; }
        public bool AllowRefill => State != Mood.Relax;
        public string LastEvent { get; private set; } = "-";
        public readonly List<HuntRecord> HuntLog = new List<HuntRecord>();
        public bool HuntActive => pending != null || hunt.Count > 0;
        public float NextHuntAt => nextHunt;

        private const float TelegraphSeconds = 10f;
        private const float MinTargetDistance = 35f, MinShipDistance = 40f;

        private float lastHealth = -1f, moodUntil, nextThief, nextHunt = -1f;
        private int lastKills;
        private bool wasNight;
        private HuntRecord pending, current;
        private ICreatureTarget huntTarget;
        private readonly List<Creature> hunt = new List<Creature>();
        private readonly List<Creature> stragglers = new List<Creature>();

        private static GameManager GM => GameManager.Instance;

        private void Update()
        {
            if (GM == null || !Networking.Net.IsServer || GM.State != RunState.Landed || GM.Player == null)
            {
                Intensity = 0f;
                State = Mood.BuildUp;
                lastHealth = -1f;
                if (GM != null) lastKills = GM.Kills;
                hunt.Clear();
                stragglers.Clear();
                pending = current = null;
                wasNight = false;
                nextHunt = -1f;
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

            bool night = GM.DayCycle.IsNight;
            if (night && !wasNight) nextHunt = Time.time + Random.Range(40f, 70f); // the first hunt of the night
            wasNight = night;
            HuntTick(night);

            bool inShip = GM.Ship.Contains(pos);
            if (State != Mood.BuildUp || inShip) return;

            // Carrying loot by day: a Siphon catches the scent.
            int carrying = p.Inventory.SellableValue;
            if (Features.Siphon && !night && carrying >= 50 && Time.time > nextThief &&
                !Creature.Alive.Any(c => c != null && c.Data == Content.Siphon && (c.transform.position - pos).sqrMagnitude < 1600f))
            {
                nextThief = Time.time + 120f;
                Vector3? at = FindSpot(pos, p.transform.forward);
                if (at != null && GM.Spawner.SpawnAt(Content.Siphon, at.Value) != null) LastEvent = "siphon (loot)";
            }
        }

        // =====================================================================
        // Night hunts
        // =====================================================================

        private void HuntTick(bool night)
        {
            // The hunt in progress: it's over when every member is dead or has given up.
            hunt.RemoveAll(c => c == null || c.IsDead);
            if (current != null && !hunt.Exists(c => c.IsHunter))
            {
                current.EndedAt = Time.time;
                current.Outcome = hunt.Count == 0 ? "killed" : "gave up";
                stragglers.AddRange(hunt);
                hunt.Clear();
                current = null;
                nextHunt = Time.time + Random.Range(100f, 140f);
                LastEvent = "hunt over";
            }

            // Hunters that gave up slip away once nobody's near them.
            stragglers.RemoveAll(c => c == null || c.IsDead);
            foreach (Creature c in stragglers.ToArray())
            {
                if (c.IsHunter || c.IsEngaged || NearestCrew(c.transform.position) < 45f) continue;
                stragglers.Remove(c);
                Destroy(c.gameObject);
            }

            if (pending != null)
            {
                if (!night)
                {
                    pending.Outcome = "cancelled (dawn)";
                    pending = null;
                    return;
                }
                if (Time.time < pending.TelegraphAt + TelegraphSeconds) return;
                Launch(pending);
                pending = null;
                return;
            }

            if (!night || current != null || nextHunt < 0f || Time.time < nextHunt) return;
            if (State == Mood.Relax) return; // never during the breather

            ICreatureTarget target = MostIsolated();
            if (target == null)
            {
                nextHunt = Time.time + 5f;
                return;
            }
            Vector3? from = FindHuntSpot(target, null);
            if (from == null)
            {
                nextHunt = Time.time + 10f;
                return;
            }

            huntTarget = target;
            pending = new HuntRecord { TelegraphAt = Time.time, From = from.Value, Size = 3 + Mathf.Max(0, Networking.Net.CrewCount - 1) };
            HuntLog.Add(pending);
            Telegraph(from.Value, target);
            LastEvent = "hunt telegraphed";
        }

        private void Launch(HuntRecord record)
        {
            ICreatureTarget target = huntTarget;
            if (target == null || !target.Alive || target.Transform == null || GM.Ship.Contains(target.Transform.position))
            {
                target = MostIsolated();
                if (target == null)
                {
                    record.Outcome = "cancelled (no target)";
                    nextHunt = Time.time + 20f;
                    return;
                }
            }
            // Still a good spot (the target may have walked towards it)? Otherwise one nearby, same direction if possible.
            Vector3? at = SpotOk(record.From, target, out bool hidden) ? record.From : FindHuntSpot(target, record.From);
            if (at == null)
            {
                record.Outcome = "cancelled (no spot)";
                nextHunt = Time.time + 15f;
                return;
            }
            SpotOk(at.Value, target, out hidden);

            List<Creature> made = GM.Spawner.SpawnHunt(at.Value, record.Size, target);
            if (made.Count == 0)
            {
                record.Outcome = "cancelled (spawn failed)";
                nextHunt = Time.time + 15f;
                return;
            }
            record.From = at.Value;
            record.SpawnedAt = Time.time;
            record.TargetDistance = Flat(at.Value - target.Transform.position);
            record.ShipDistance = Flat(at.Value - WorldBuilder.ShipCenter);
            record.OtherCrewDistance = NearestCrew(at.Value);
            record.OutOfSight = hidden;
            record.Outcome = "hunting";
            hunt.AddRange(made);
            current = record;
            LastEvent = $"hunt x{made.Count}";
        }

        /// <summary>The call that warns of a hunt: heard from its direction, with a subtitle (the target's machine).</summary>
        private static void Telegraph(Vector3 from, ICreatureTarget target)
        {
            // Co-op: every machine decides for itself whether its player is close enough to the target to hear it.
            if (Networking.Net.IsOnline && Networking.NetGame.Instance != null) Networking.NetGame.Instance.HuntCallRpc(from, target.Transform.position);
            else PlayHuntCall(from, target.Transform.position);
        }

        /// <summary>The hunt's warning call, if the local player is the target or within 40 m of them.</summary>
        public static void PlayHuntCall(Vector3 from, Vector3 targetPos)
        {
            var local = GM != null ? GM.Player : null;
            if (local == null || Vector3.Distance(local.transform.position, targetPos) > 40f) return;

            var go = new GameObject("HuntCall");
            go.transform.position = from + Vector3.up * 2f;
            var source = go.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 20f;
            source.maxDistance = 140f;
            source.dopplerLevel = 0f;
            source.spread = 60f;
            var muffle = go.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = 2000f;
            source.clip = Sfx.Call(1); // the clicking chatter
            source.pitch = 1.15f;
            source.volume = Settings.EffectsVolume;
            source.Play();
            Destroy(go, source.clip != null ? source.clip.length / source.pitch + 0.5f : 4f);
            UI.Subtitles.Say("[chittering, getting closer]", 5f, from);
        }

        /// <summary>The living contractor outside the ship who is furthest from any crewmate.</summary>
        private static ICreatureTarget MostIsolated()
        {
            ICreatureTarget best = null;
            float bestIsolation = -1f;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Outside(t)) continue;
                float nearest = 10000f;
                foreach (ICreatureTarget o in Targets.All)
                    if (o != t && o != null && o.Alive && o.Transform != null)
                        nearest = Mathf.Min(nearest, Flat(o.Transform.position - t.Transform.position));
                if (nearest > bestIsolation)
                {
                    bestIsolation = nearest;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>Alive, on the surface, not in the ship.</summary>
        private static bool Outside(ICreatureTarget t) =>
            t != null && t.Alive && t.Transform != null && !GM.Ship.Contains(t.Transform.position) &&
            t.Transform.position.x < WorldBuilder.InteriorOrigin.x - 20f;

        /// <summary>A spot 38-52 m from the target, preferably near a given point's bearing, meeting every rule.</summary>
        private static Vector3? FindHuntSpot(ICreatureTarget target, Vector3? near)
        {
            Vector3 centre = target.Transform.position;
            Vector3? fallback = null;
            float preferred = 0f;
            if (near != null)
            {
                Vector3 d = near.Value - centre;
                preferred = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float bearing = near != null && attempt < 20 ? preferred + Random.Range(-45f, 45f) : Random.Range(0f, 360f);
                Vector3 dir = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward;
                Vector3 p = centre + dir * Random.Range(38f, 52f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                if (!SpotOk(hit.position, target, out bool hidden)) continue;
                if (hidden) return hit.position;
                if (fallback == null && Flat(hit.position - centre) >= 45f) fallback = hit.position; // lost in the dark fog
            }
            return fallback;
        }

        /// <summary>The spawn rules: 35+ m from every contractor, 40+ m from the ship and outside its lights, reachable.</summary>
        private static bool SpotOk(Vector3 p, ICreatureTarget target, out bool hidden)
        {
            hidden = false;
            if (Regions.At(p) == 0) return false; // inside a built region only
            if (Flat(p - WorldBuilder.ShipCenter) < MinShipDistance || GM.Ship.Contains(p) || GM.InShipLight(p)) return false;
            if (NearestCrew(p) < MinTargetDistance) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(p, target.Transform.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;

            // Out of line of sight of everyone outside.
            hidden = true;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Outside(t)) continue;
                Vector3 eye = t.EyePosition;
                Vector3 at = p + Vector3.up * 0.6f;
                if (!Physics.Linecast(eye, at, out RaycastHit h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    (h.point - at).sqrMagnitude < 1f)
                {
                    hidden = false;
                    break;
                }
            }
            return true;
        }

        private static float NearestCrew(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Alive && t.Transform != null) best = Mathf.Min(best, Flat(p - t.Transform.position));
            return best;
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>A point 22-34 m from the player, preferably behind them, that can actually reach them (Siphons).</summary>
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
