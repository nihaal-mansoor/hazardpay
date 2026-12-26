using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Stalker's place in the run (docs/BUILD-PLAN.md T6): one per run, out from dusk to launch from the second day on, one
    /// contractor a night at most. Keeps what it has learned (stage, stolen gun, aim) and saves it with the run. By day it only
    /// leaves footprints. The host runs it; crewmates see a replica (NetCreature).
    /// </summary>
    public class StalkerDirector : MonoBehaviour
    {
        public static StalkerDirector Instance { get; private set; }
        /// <summary>Tests: it doesn't come out by itself.</summary>
        public static bool Suspended;

        public const float FirstHour = 18f;
        private const float UnattendedRadius = 40f, UnattendedSeconds = 60f;

        private static GameManager GM => GameManager.Instance;

        /// <summary>The one that is out right now, or null.</summary>
        public Creature Body { get; private set; }
        public StalkerMind Mind => Body != null ? Body.Stalker : null;

        // ---------- What it keeps for the run ----------
        public int Kills { get; private set; }
        /// <summary>0 Watcher, 1 Hunter, 2 Ghost, 3 Armed: one for each kill, and Armed for as long as it holds a gun.</summary>
        public int Stage => Gun != null ? 3 : GM != null ? Mathf.Clamp(GM.StalkerStage, 0, 3) : 0;
        public WeaponData Gun { get; private set; }
        public int Rounds { get; private set; }
        /// <summary>Shots fired this run: its aim improves with every one.</summary>
        public int Shots { get; private set; }

        private int warnedNight = -1, doneNight = -1, fedNight = -1;
        private static int NightKey => GM.Cycle * 100 + GM.Day;
        public bool WarningDue => warnedNight != NightKey;
        /// <summary>It got what it came for tonight.</summary>
        public bool DoneTonight => doneNight == NightKey;

        public readonly List<string> Events = new List<string>();

        private void Awake()
        {
            Instance = this;
            Suspended = false;
            StalkerMind.Eager = StalkerMind.Passive = StalkerGun.Forbidden = false;
        }

        private void OnEnable() => Noise.Made += OnNoise;
        private void OnDisable() => Noise.Made -= OnNoise;
        private void OnNoise(Vector3 at, float radius) => Mind?.Hear(at, radius);

        internal void Log(string line)
        {
            string stamped = $"{(GM != null && GM.DayCycle.Running ? GM.DayCycle.ClockText : "--:--")} {line}";
            Events.Add(stamped);
            if (Events.Count > 200) Events.RemoveAt(0);
            Debug.Log("[Stalker] " + stamped);
        }

        // =====================================================================
        // The run
        // =====================================================================

        public void ResetRun()
        {
            Kills = Rounds = Shots = 0;
            Gun = null;
            warnedNight = doneNight = fedNight = -1;
            deaths.Clear();
            Remove();
        }

        public void Capture(RunSaveData d)
        {
            d.stalkerKills = Kills;
            d.stalkerGun = Gun != null ? Gun.displayName : "";
            d.stalkerRounds = Rounds;
            d.stalkerShots = Shots;
        }

        public void Restore(RunSaveData d)
        {
            ResetRun();
            Kills = d.stalkerKills;
            Shots = d.stalkerShots;
            Rounds = d.stalkerRounds;
            Gun = string.IsNullOrEmpty(d.stalkerGun) ? null
                : Content.Items.Where(i => i.weapon != null && i.weapon.displayName == d.stalkerGun).Select(i => i.weapon).FirstOrDefault();
        }

        /// <summary>From the second day on, between dusk and launch, unless it is dead or has had its one for tonight.</summary>
        public bool ShouldBeOut =>
            GM != null && GM.State == RunState.Landed && GM.DayCycle.Running && (GM.Cycle > 1 || GM.Day >= 2) && GM.DayCycle.Hour >= FirstHour
            && !DoneTonight && !Deeds.Has(Deed.StalkerKilled);

        private float nextTick;

        private void Update()
        {
            if (GM == null || Net.IsClientOnly) return;
            if (GM.State != RunState.Landed)
            {
                if (Body != null) Remove();
                attended.Clear();
                deaths.Clear();
                trail.Clear();
                return;
            }
            WatchDeaths();
            if (Time.time < nextTick) return;
            nextTick = Time.time + 1f;
            WatchCarcasses();
            LeavePrints();
            if (Suspended) return;
            if (Body == null && ShouldBeOut) Spawn();
        }

        /// <summary>Puts it out in the dark, 45-80 m from somebody and out of everyone's sight. Null if there is nowhere to stand.</summary>
        public Creature Spawn(Vector3? where = null)
        {
            Remove();
            Vector3 at = Vector3.zero;
            if (where.HasValue)
            {
                if (!NavMesh.SamplePosition(where.Value, out NavMeshHit near, 6f, NavMesh.AllAreas)) return null;
                at = near.position;
            }
            else if (!FindSpawn(out at)) return null;
            Body = Creature.Build(Content.Stalker, at, false, false, false, CreatureVariant.Normal, null);
            Log($"out (stage {Stage}{(Gun != null ? ", armed with a " + Gun.displayName : "")})");
            return Body;
        }

        private static bool FindSpawn(out Vector3 at)
        {
            at = Vector3.zero;
            ICreatureTarget who = StalkerSight.Nearest(Vector3.zero, out _, StalkerMind.Fair);
            Vector3 centre = who != null ? who.Transform.position : GM.Ship.transform.position;
            if (!NavMesh.SamplePosition(centre, out NavMeshHit from, 12f, NavMesh.AllAreas) &&
                !NavMesh.SamplePosition(GM.Ship.transform.position + GM.Ship.transform.forward * 25f, out from, 25f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = centre + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(45f, 80f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas)) continue;
                p = hit.position;
                if (Senses.Flat(p - GM.Ship.transform.position) < 35f) continue;
                bool seen = false;
                foreach (ICreatureTarget t in Targets.All)
                    if (StalkerSight.Living(t) && (Senses.Flat(t.Transform.position - p) < 40f || StalkerSight.FlatAngle(t, p) < 65f && !StalkerSight.Aboard(t))) seen = true;
                if (seen || !NavMesh.CalculatePath(from.position, p, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                at = p;
                return true;
            }
            return false;
        }

        private void Remove()
        {
            if (pinned != null) ReleasePin();
            if (Body != null) Destroy(Body.gameObject);
            Body = null;
        }

        /// <summary>It has slipped away for the night (or a test is done with it).</summary>
        public void Gone()
        {
            Log("gone");
            Remove();
        }

        // =====================================================================
        // Pinning (the host's side; StalkerVictim is the player's)
        // =====================================================================

        private ICreatureTarget pinned;
        public ICreatureTarget Pinned => pinned;

        internal void Pin(ICreatureTarget who, float window)
        {
            pinned = who;
            who.StalkerPin(true, window);
        }

        internal void LetGo(StalkerMind by)
        {
            if (by == Mind) ReleasePin();
        }

        private void ReleasePin()
        {
            ICreatureTarget who = pinned;
            pinned = null;
            if (who == null || who is Object o && o == null) return;
            who.StalkerPin(false, 0f);
        }

        /// <summary>A pinned contractor held E on a flare. In time: it burns at their feet and the Stalker is off them.</summary>
        public bool FlareEscape(ICreatureTarget who)
        {
            if (Net.IsClientOnly || Mind == null || who == null) return false;
            Vector3 at = who.Transform.position + StalkerSight.FlatForward(who) * 0.4f + Vector3.up * 0.2f;
            if (!Mind.HasPinned(who)) return false;
            WorldItem.Spawn(Content.LitFlare, 1, 0, at); // (lit first: it runs from the flame, not just from them)
            Mind.FlareInTheFace();
            who.SpendFlare();
            Noise.Make(at, 6f);
            return true;
        }

        internal void DrivenOff()
        {
            if (!Deeds.Has(Deed.StalkerDrivenOff)) Deeds.Earn(Deed.StalkerDrivenOff);
        }

        internal void Killed(StalkerMind who)
        {
            if (who != Mind || Creature.SilentDeaths) return;
            Log("killed");
            DropGun("it is dead");
            Body = null; // the carcass belongs to the crew now
            Deeds.Earn(Deed.StalkerKilled);
        }

        // =====================================================================
        // Growing
        // =====================================================================

        /// <summary>One kill, one stage. A contractor ends its night; of the animals, only the first each night teaches it anything.</summary>
        internal void CountKill(string who, bool contractor)
        {
            if (contractor) doneNight = NightKey;
            else
            {
                if (fedNight == NightKey) { Log($"killed a {who}"); return; }
                fedNight = NightKey;
            }
            Kills++;
            GM.StalkerStage = Mathf.Min(3, GM.StalkerStage + 1);
            Log($"killed {who}: stage {GM.StalkerStage}");
        }

        /// <summary>Tests: a clean slate at this stage, tonight.</summary>
        public void SetStage(int stage)
        {
            Gun = null;
            Rounds = Shots = 0;
            Kills = stage;
            GM.StalkerStage = stage;
            warnedNight = doneNight = fedNight = -1;
        }

        // =====================================================================
        // The gun
        // =====================================================================

        internal void TakeGun(WorldItem w)
        {
            Arm(w.Item.weapon, w.Item.weapon.magazineSize);
            w.Claimed = true;
            WorldItem.All.Remove(w);
            Destroy(w.gameObject);
        }

        public void Arm(WeaponData gun, int rounds)
        {
            Gun = gun;
            // A single-shot weapon comes with what was in the quiver.
            Rounds = Mathf.Max(rounds, 6);
            Log($"picked up a {gun.displayName}, {Rounds} rounds");
        }

        /// <summary>Tests: this gun, this many rounds, this much practice.</summary>
        public void SetAim(WeaponData gun, int rounds, int shots)
        {
            Gun = gun;
            Rounds = rounds;
            Shots = shots;
        }

        internal void Fired(bool warning)
        {
            Rounds--;
            Shots++;
            if (warning) warnedNight = NightKey;
        }

        internal void DropGun(string why)
        {
            if (Gun == null) return;
            Log($"dropped the {Gun.displayName}: {why}");
            ItemData item = Content.PickupFor(Gun);
            Gun = null;
            Rounds = 0;
            if (Body != null && item != null) WorldItem.Spawn(item, 1, 0, Body.transform.position + Vector3.up * 0.6f);
        }

        private readonly List<(Vector3 at, float time)> deaths = new List<(Vector3, float)>();
        private readonly Dictionary<ICreatureTarget, bool> wasAlive = new Dictionary<ICreatureTarget, bool>();

        private void WatchDeaths()
        {
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || t is Object o && o == null || t.Transform == null) continue;
                bool alive = t.Alive;
                if (wasAlive.TryGetValue(t, out bool before) && before && !alive) deaths.Add((t.Transform.position, Time.time));
                wasAlive[t] = alive;
            }
            deaths.RemoveAll(d => Time.time - d.time > 90f);
        }

        /// <summary>A gun lying where a contractor fell in the last minute and a half, close enough to be worth the risk.</summary>
        internal WorldItem FallenGun(Vector3 from)
        {
            foreach ((Vector3 at, float _) in deaths)
            {
                if (Senses.Flat(at - from) > 45f) continue;
                WorldItem gun = StalkerGun.Nearest(at, 8f);
                if (gun == null) continue;
                StalkerSight.Nearest(gun.transform.position, out float someone);
                if (someone > 10f) return gun;
            }
            return null;
        }

        // =====================================================================
        // Carcasses nobody minds
        // =====================================================================

        private readonly Dictionary<Carcass, float> attended = new Dictionary<Carcass, float>();

        private void WatchCarcasses()
        {
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || c.Root == null) continue;
                StalkerSight.Nearest(c.transform.position, out float d);
                if (!attended.ContainsKey(c) || d < UnattendedRadius) attended[c] = Time.time;
            }
            if (attended.Count <= 60) return;
            foreach (Carcass gone in attended.Keys.Where(k => k == null).ToArray()) attended.Remove(gone);
        }

        /// <summary>Tests: this one has been lying there for a while.</summary>
        public void Neglect(Carcass c) => attended[c] = Time.time - UnattendedSeconds - 1f;

        /// <summary>At dusk and in the early night: the nearest body nobody has been near for a minute (never one aboard, towed or on the sled; a strapped one can be torn loose).</summary>
        internal Carcass Unattended(Vector3 from, float within)
        {
            if (GM.DayCycle.Hour > 22f) return null;
            Carcass best = null;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || c.Root == null || c.IsCarried || c.InHold || c.Cut || c.IsBoss || !c.HasAuthority || c.Thieves.Count > 0) continue;
                if (c.CutBy != NetCarryable.Nobody) continue;
                if (!attended.TryGetValue(c, out float last) || Time.time - last < UnattendedSeconds) continue;
                Vector3 p = c.Root.worldCenterOfMass;
                Vehicles.Buggy b = Vehicles.Buggy.Instance;
                if (b != null && (b.Bed != null && b.Bed.Holds(p) || b.Tow != null && b.Tow.Towed == c) && !c.Stowed) continue;
                if (c.Stowed && b != null && (b.HasDriver || b.Velocity.magnitude > 0.5f)) continue;
                if (Vehicles.Sled.Instance != null && Vehicles.Sled.Instance.OnDeck(c)) continue;
                float d = Senses.Flat(p - from);
                if (d >= within) continue;
                within = d;
                best = c;
            }
            return best;
        }

        // =====================================================================
        // Footprints by day
        // =====================================================================

        private readonly List<Vector3> trail = new List<Vector3>();
        private float nextPrints = -1f;
        public int PrintsLaid { get; private set; }

        private void LeavePrints()
        {
            if ((GM.Cycle == 1 && GM.Day < 2) || GM.DayCycle.Hour >= FirstHour || Deeds.Has(Deed.StalkerKilled)) return;
            ICreatureTarget who = StalkerSight.Nearest(trail.Count > 0 ? trail[trail.Count - 1] : Vector3.zero, out _, t => !StalkerSight.Aboard(t));
            if (who == null) return;
            Vector3 here = who.Transform.position;
            if (trail.Count == 0 || Senses.Flat(here - trail[trail.Count - 1]) > 4f) trail.Add(here);
            if (trail.Count > 30) trail.RemoveAt(0);
            if (nextPrints < 0f) nextPrints = Time.time + Random.Range(20f, 45f);
            if (Time.time >= nextPrints && TryPrints()) nextPrints = Time.time + Random.Range(50f, 90f);
        }

        /// <summary>Beside the way they came, where they aren't looking: they find them on the way back.</summary>
        public bool TryPrints()
        {
            for (int i = trail.Count - 3; i >= 1; i--)
            {
                Vector3 dir = trail[i + 1] - trail[i];
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) continue;
                Vector3 p = trail[i] + Vector3.Cross(Vector3.up, dir.normalized) * (Random.value < 0.5f ? -1.8f : 1.8f);
                bool ok = Senses.Flat(p - GM.Ship.transform.position) > 25f;
                foreach (ICreatureTarget t in Targets.All)
                    if (StalkerSight.Living(t) && (Senses.Flat(t.Transform.position - p) < 7f || StalkerSight.FlatAngle(t, p) < 60f)) ok = false;
                if (!ok) continue;
                float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
                int count = Random.Range(5, 9);
                if (StalkerPrints.Lay(p, yaw, count) == null) continue;
                if (Net.IsOnline) NetGame.Instance?.StalkerPrintsRpc(p, yaw, count);
                PrintsLaid++;
                return true;
            }
            return false;
        }
    }
}
