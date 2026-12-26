using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Tests of the Stalker (docs/BUILD-PLAN.md T6) with scripted contractors. In Play mode, landed:
    /// <c>StalkerCommands.Run all</c> (or one name), then <c>StalkerCommands.Report</c>.
    /// <c>Show</c>: what it is doing. <c>Summon</c>: puts it behind you. <c>Pose lurk|glimpse|pin|aim</c>: in front of the camera.
    /// </summary>
    public static class StalkerCommands
    {
        private static readonly TestRun run = new TestRun("StalkerCommands") { BudgetPerTest = 200f, Cleanup = Tidy };
        private static GameManager GM => GameManager.Instance;
        private static StalkerDirector Dir => StalkerDirector.Instance;
        private static StalkerMind Mind => Dir.Mind;

        public static string Run(string which)
        {
            if (GM == null) return "error: not in Play mode";
            which = string.IsNullOrWhiteSpace(which) ? "all" : which.Trim().ToLowerInvariant();
            var all = new List<(string, Func<IEnumerator>)>
            {
                ("Day", DayTest), ("Hidden", HiddenTest), ("Break", BreakTest), ("Glimpse", GlimpseTest), ("Strike", StrikeTest), ("Kill", KillTest),
                ("Gun", GunTest), ("Tank", TankTest), ("FlareEscape", FlareEscapeTest), ("OneKill", OneKillTest), ("WarningShot", WarningShotTest),
                ("Carcass", CarcassTest), ("Prey", PreyTest), ("Heart", HeartTest), ("Save", SaveTest)
            };
            var want = all.Where(t => which == "all" || which.Split(',').Contains(t.Item1.ToLowerInvariant())).ToList();
            return want.Count == 0 ? "unknown test (" + string.Join(", ", all.Select(t => t.Item1)) + ", all)" : run.Start(want);
        }

        public static string Report() => run.Report();
        public static string Stop() { string r = run.Stop(); Tidy(); return r; }
        public static string Show() => GM == null ? "error: not in Play mode"
            : Mind != null ? Mind.Describe() + "\n" + string.Join("\n", Dir.Events.Skip(Mathf.Max(0, Dir.Events.Count - 12)))
            : $"not out (should be: {Dir.ShouldBeOut}, stage {Dir.Stage}, done tonight {Dir.DoneTonight})";

        public static string Summon()
        {
            Transform p = GM.Player.transform;
            Creature c = Dir.Spawn(p.position - p.forward * 18f);
            return c != null ? "out behind you" : "nowhere to stand";
        }

        /// <summary>For screenshots: the Stalker a few metres ahead of the player, holding a pose.</summary>
        public static string Pose(string what)
        {
            StalkerMind.Passive = true;
            StalkerDirector.Suspended = true;
            Transform p = GM.Player.transform;
            Vector3 open = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(open, 60f);
            PlaytestCommands.TeleportTo(FormattableString.Invariant($"{open.x},{open.y + 0.2f},{open.z}"));
            Creature c = Dir.Spawn(open + p.forward * (what == "pin" ? 1.6f : 4f));
            if (c == null) return "nowhere to stand";
            c.enabled = false; // the mind is off: only the look
            c.transform.rotation = Quaternion.LookRotation(-p.forward) * Quaternion.Euler(0f, what == "lurk" ? 60f : 20f, 0f);
            StalkerPhase phase = what == "pin" ? StalkerPhase.Pin : what == "aim" ? StalkerPhase.Aim : what == "glimpse" ? StalkerPhase.Glimpse : StalkerPhase.Lurk;
            c.StalkerNet = new StalkerLook { Phase = phase, Tall = what != "lurk", EyesOpen = what != "lurk", Stage = 3, GunItem = what == "aim" ? Content.IdOf(Content.PistolPickup) : -1 }.Pack();
            c.StalkerPoseForShots();
            return "posed " + what;
        }

        // ---------- The scripted contractor ----------

        private sealed class Bot : ICreatureTarget
        {
            public GameObject Go;
            public bool Dead;
            public float Pain;
            public int Hits, Pins, Flares;
            public float PinnedAt = -1f, FreedAt = -1f, DiedAt = -1f;
            public bool DropsGun;
            public Transform Transform => Go != null ? Go.transform : null;
            public bool Alive => Go != null && !Dead;
            public Vector3 EyePosition => Transform.position + Vector3.up * 1.6f;
            public bool LampOn { get; set; }
            public bool Crouching => false;
            public bool Sprinting => Speed > 6f;
            public float Speed { get; set; }
            public int LootValue => 0;
            public bool HandsFull => false;
            public bool Pinned { get; set; }
            public int MashCount => 0;
            public Collider Body => null;
            public ulong ClientId => 9998;
            public CrewTask Task { get; set; }
            public void Hurt(float damage, Vector3 impulse, float shake)
            {
                Hits++;
                Pain += damage;
                if (damage < 500f || Dead) return;
                Dead = true;
                DiedAt = Time.time;
                if (DropsGun) guns.Add(WorldItem.Spawn(Content.PistolPickup, 1, 0, Transform.position + Vector3.up * 0.5f + Transform.right));
            }
            public void Shake(float amount) { }
            public void Grabbed(bool on) { }
            public void Steal(Creature thief) { }
            public void StalkerPin(bool on, float window)
            {
                Pinned = on;
                if (on) { Pins++; PinnedAt = Time.time; }
                else FreedAt = Time.time;
            }
            public void SpendFlare() => Flares--;
            public void Face(Vector3 dir)
            {
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f) Transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        private static readonly List<Bot> bots = new List<Bot>();
        private static readonly List<WorldItem> guns = new List<WorldItem>();
        private static readonly List<Creature> made = new List<Creature>();
        private static Vector3 spot;

        private static Bot MakeBot(Vector3 at, Vector3 facing, CrewTask task = CrewTask.None)
        {
            var b = new Bot { Go = new GameObject("StalkerTestBot" + bots.Count), Task = task };
            b.Transform.position = Ground(at);
            b.Face(facing);
            Targets.Add(b);
            bots.Add(b);
            return b;
        }

        private static void RemoveBots()
        {
            foreach (Bot b in bots)
            {
                Targets.Remove(b);
                if (b.Go != null) Object.Destroy(b.Go);
            }
            bots.Clear();
        }

        private static void Tidy()
        {
            StalkerDirector.Suspended = true;
            StalkerMind.Eager = StalkerMind.Passive = StalkerGun.Forbidden = false;
            StalkerVictim.TestHold = false;
            if (Dir != null) Dir.ResetRun();
            if (GM != null)
            {
                GM.StalkerStage = 0;
                Prop("Day", 1);
                Prop("Cycle", 1);
            }
            RemoveBots();
            foreach (WorldItem w in guns) if (w != null) Object.Destroy(w.gameObject);
            guns.Clear();
            foreach (Creature c in made) if (c != null) Object.Destroy(c.gameObject);
            made.Clear();
            foreach (LitMarker m in LitMarker.All.ToArray()) if (m != null) Object.Destroy(m.gameObject);
            Time.timeScale = 1f;
        }

        private static void Prop(string name, object value) => typeof(GameManager).GetProperty(name).SetValue(GM, value);

        private static void SetHour(float hour)
        {
            GameBalance b = Content.Balance;
            float t = hour < 18f ? b.dawnSeconds + (hour - 7f) / 11f * b.daySeconds
                : hour < 20f ? b.dawnSeconds + b.daySeconds + (hour - 18f) / 2f * b.duskSeconds
                : b.dawnSeconds + b.daySeconds + b.duskSeconds + (hour - 20f) / 8f * b.nightSeconds;
            typeof(DayCycle).GetProperty("Elapsed").SetValue(GM.DayCycle, t);
        }

        private static Vector3 Ground(Vector3 p) =>
            NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas) ? hit.position : new Vector3(p.x, Land.Height(p.x, p.z), p.z);

        /// <summary>Night two, the player safe aboard, nothing else about.</summary>
        private static IEnumerator Night(float hour = 21f)
        {
            if (GM.State != RunState.Landed) throw new Exception("land first (PlaytestCommands.BeginAndLand)");
            StalkerDirector.Suspended = true;
            Tidy();
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            Prop("GodMode", true);
            Prop("Day", 2);
            Deeds.Reset();
            Dir.SetStage(0);
            if (GM.Player.Health.IsAlive) GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            SetHour(hour);
            spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 200f);
            yield return TestRun.Wait(0.4f);
        }

        private static StalkerMind Out(Vector3 at)
        {
            Creature c = Dir.Spawn(at);
            if (c == null) throw new Exception("the Stalker could not be placed at " + at);
            return c.Stalker;
        }

        private static float Flat(Vector3 a, Vector3 b) => Senses.Flat(a - b);

        // ---------- Tests ----------

        private static IEnumerator DayTest()
        {
            yield return Night(12f);
            StalkerDirector.Suspended = false;
            MakeBot(spot, Vector3.forward);
            Prop("Day", 1);
            SetHour(21f);
            yield return TestRun.Wait(2.5f);
            bool firstNight = Dir.Body == null;

            Prop("Day", 2);
            SetHour(12f);
            yield return TestRun.Wait(1f);
            Bot b = bots[0];
            int before = StalkerPrints.All.Count;
            for (int i = 0; i < 20; i++) // a walk by day: a trail for it to leave prints beside
            {
                b.Transform.position = Ground(spot + Vector3.forward * i * 4.5f);
                b.Speed = 4f;
                SetHour(12f);
                yield return TestRun.Wait(1.05f);
            }
            bool noon = Dir.Body == null;
            bool prints = StalkerPrints.All.Count > before || Dir.TryPrints();
            int n = StalkerPrints.All.Count > 0 ? StalkerPrints.All[StalkerPrints.All.Count - 1].Count : 0;

            SetHour(18.05f);
            float until = Time.time + 6f;
            while (Dir.Body == null && Time.time < until) yield return null;
            bool dusk = Dir.Body != null;
            float d = dusk ? Flat(Dir.Body.transform.position, b.Transform.position) : 0f;
            run.Pass("Day", firstNight && noon && dusk && prints && d > 40f,
                $"day 1 night absent {firstNight}, day 2 noon absent {noon}, footprints {prints} ({n} prints), out at dusk {dusk} ({d:0} m away)");
        }

        private static IEnumerator HiddenTest()
        {
            yield return Night();
            Bot a = MakeBot(spot, Vector3.forward), b = MakeBot(spot + Vector3.right * 9f, Vector3.back);
            StalkerMind m = Out(spot - Vector3.forward * 40f);
            m.Hunt(a);
            var yaw = new[] { 0f, 180f };
            var goal = new[] { 0f, 180f };
            var walk = new[] { a.Transform.position, b.Transform.position };
            var next = new float[2];
            var rate = new float[2];
            float end = Time.time + 120f;
            while (Time.time < end)
            {
                SetHour(21f);
                for (int i = 0; i < 2; i++)
                {
                    Bot x = i == 0 ? a : b;
                    if (Time.time >= next[i])
                    {
                        next[i] = Time.time + Random.Range(2f, 5f);
                        goal[i] = Random.Range(0f, 360f);
                        rate[i] = Random.Range(100f, 240f);
                        walk[i] = Ground(spot + new Vector3(i * 9f, 0f, 0f) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0f, 7f));
                    }
                    yaw[i] = Mathf.MoveTowardsAngle(yaw[i], goal[i], rate[i] * Time.deltaTime);
                    x.Transform.rotation = Quaternion.Euler(0f, yaw[i], 0f);
                    Vector3 was = x.Transform.position;
                    x.Transform.position = Vector3.MoveTowards(was, walk[i], 3.5f * Time.deltaTime);
                    x.Speed = (x.Transform.position - was).magnitude / Mathf.Max(0.001f, Time.deltaTime);
                }
                yield return null;
            }
            float seen = 100f * m.SeenTicks / Mathf.Max(1, m.Ticks), view = 100f * m.InViewTicks / Mathf.Max(1, m.Ticks);
            run.Pass("Hidden", m.Ticks > 400 && seen < 3f,
                $"seen on {m.SeenTicks} of {m.Ticks} ticks ({seen:0.0}%), anywhere in a view {view:0.0}%, {m.Breaks.Count} breaks, {m.Glimpses.Count} glimpses, now {m.Phase} at {Flat(m.Creature.transform.position, a.Transform.position):0} m");
        }

        private static IEnumerator BreakTest()
        {
            yield return Night();
            StalkerMind.Passive = true;
            Bot a = MakeBot(spot, Vector3.forward);
            var times = new List<float>();
            int trials = 0, missed = 0, looksBack = 0;
            string bad = "";
            for (int i = 0; i < 10; i++)
            {
                SetHour(21f);
                a.Transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                float r = Random.Range(12f, 24f);
                Vector3 at = a.Transform.position + Quaternion.Euler(0f, i * 37f + Random.Range(140f, 220f), 0f) * Vector3.forward * r;
                if (Mind == null) Out(at); else Mind.Place(at);
                StalkerMind m = Mind;
                m.Hunt(a);
                yield return TestRun.Wait(0.4f);
                int before = m.Breaks.Count;
                float yaw = a.Transform.eulerAngles.y, until = Time.time + 2.5f;
                float to = Quaternion.LookRotation(m.Creature.transform.position - a.Transform.position).eulerAngles.y;
                while (Time.time < until) // a quick look over the shoulder, right at where it was
                {
                    yaw = Mathf.MoveTowardsAngle(yaw, to, 300f * Time.deltaTime);
                    a.Transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    yield return null;
                }
                trials++;
                if (m.Breaks.Count == before) { missed++; continue; } // it had slipped away before they came round
                float settle = Time.time + 1f; // one that began just now gets to finish
                while (m.Breaks[m.Breaks.Count - 1].OutOfViewAfter < 0f && Time.time < settle) yield return null;
                for (int j = before; j < m.Breaks.Count; j++)
                {
                    StalkerMind.BreakRecord b = m.Breaks[j];
                    times.Add(b.OutOfViewAfter);
                    if (b.OutOfViewAfter >= 0f && b.OutOfViewAfter <= 0.6f) continue;
                    looksBack++;
                    bad += $"; look {i}, break {j - before + 1} of {m.Breaks.Count - before} at {b.At - (until - 2.5f):0.00} s from {r:0} m: {b.OutOfViewAfter:0.00} s, now {m.Phase}";
                }
            }
            float worst = times.Count > 0 ? times.Max() : -1f;
            run.Pass("Break", looksBack == 0 && times.Count >= 3,
                $"{trials} looks back: {times.Count} breaks, out of view after {(times.Count > 0 ? times.Average() : 0f):0.00} s on average, {worst:0.00} s at worst; already gone {missed} times{bad}");
        }

        private static IEnumerator GlimpseTest()
        {
            yield return Night();
            Bot a = MakeBot(spot, Vector3.forward);
            StalkerMind m = Out(spot - Vector3.forward * 22f);
            m.Hunt(a);
            Time.timeScale = 2f;
            float end = Time.time + 290f, turnAt = Time.time + 20f;
            while (Time.time < end && m.Glimpses.Count < 5)
            {
                SetHour(21f);
                if (Time.time > turnAt) // they look around a little now and then
                {
                    turnAt = Time.time + 25f;
                    a.Transform.Rotate(0f, Random.Range(-25f, 25f), 0f);
                }
                yield return null;
            }
            var g = m.Glimpses;
            var gaps = new List<float>();
            for (int i = 1; i < g.Count; i++) gaps.Add(g[i].At - g[i - 1].At);
            bool angles = g.All(x => x.MinAngle > 25f && x.Angle > 49f && x.Angle < 76f);
            bool band = gaps.All(x => x >= 39f && x <= 92f);
            bool time = g.All(x => x.Shown >= 0.29f && x.Shown <= 0.95f);
            run.Pass("Glimpse", g.Count >= 4 && angles && band && time,
                $"{g.Count} glimpses, gaps {string.Join("/", gaps.Select(x => x.ToString("0")))} s, at {string.Join("/", g.Select(x => x.Angle.ToString("0")))} degrees, shown {string.Join("/", g.Select(x => x.Shown.ToString("0.0")))} s, never within {(g.Count > 0 ? g.Min(x => x.MinAngle) : 0f):0} degrees, seen ticks {m.SeenTicks}");
        }

        private static IEnumerator UntilPinned(Bot b, float seconds)
        {
            int pins = b.Pins;
            float until = Time.time + seconds;
            while (b.Pins == pins && Time.time < until) { SetHour(21f); yield return null; }
        }

        private static IEnumerator StrikeTest()
        {
            yield return Night();
            Bot a = MakeBot(spot, Vector3.forward);
            Bot b = MakeBot(spot + new Vector3(30f, 0f, 30f), Vector3.right); // far off, looking elsewhere
            StalkerMind m = Out(spot - Vector3.forward * 20f);
            m.Hunt(a);
            StalkerMind.Eager = true;
            yield return UntilPinned(a, 8f);
            bool freeHands = a.Pins == 0; // stage 0 leaves them alone while their hands are free
            a.Task = CrewTask.Carrying;
            a.Speed = 2f;
            yield return UntilPinned(a, 30f);
            bool pinned = a.Pinned && a.Pins == 1;
            yield return TestRun.Wait(1f);
            // The partner runs up and throws a flare at them.
            if (pinned) WorldItem.Spawn(Content.LitFlare, 1, 0, a.Transform.position + Vector3.right * 4f + Vector3.up * 0.3f);
            float thrown = Time.time, until = Time.time + 2f;
            while (a.Pinned && Time.time < until) yield return null;
            float freed = Time.time - thrown;
            yield return TestRun.Wait(1.5f);
            float low = m.LieLowLeft, away = Flat(m.Creature.transform.position, a.Transform.position);
            bool flare = !a.Pinned && a.Alive && freed < 1f && away > 7f && low > 50f;
            foreach (LitMarker l in LitMarker.All.ToArray()) Object.Destroy(l.gameObject);

            // Shots into it do it too.
            yield return Again(m, a);
            bool second = a.Pinned;
            m.Creature.TakeHit(new HitInfo { Damage = 18f, WeakMultiplier = 1f, Collider = m.Creature.GetComponent<BoxCollider>(), Point = m.Creature.transform.position + Vector3.up * 1.2f, Direction = Vector3.left });
            yield return null;
            bool one = a.Pinned;
            m.Creature.TakeHit(new HitInfo { Damage = 18f, WeakMultiplier = 1f, Collider = m.Creature.GetComponent<BoxCollider>(), Point = m.Creature.transform.position + Vector3.up * 1.2f, Direction = Vector3.left });
            yield return TestRun.Wait(0.2f);
            bool shots = second && one && !a.Pinned;

            // So does a flashlight held on it for a second.
            yield return Again(m, a);
            bool third = a.Pinned;
            b.Transform.position = Ground(a.Transform.position + a.Transform.right * 14f);
            b.Face(m.Creature.transform.position - b.Transform.position);
            b.LampOn = true;
            float lit = Time.time;
            while (a.Pinned && Time.time < lit + 2.5f) yield return null;
            float lampTook = Time.time - lit;
            bool lamp = third && !a.Pinned && a.Alive && lampTook > 0.8f && lampTook < 1.8f;
            run.Pass("Strike", freeHands && pinned && flare && shots && lamp && Deeds.Has(Deed.StalkerDrivenOff),
                $"hands free: left alone {freeHands}; carrying: pinned {pinned}; flare 4 m away freed them in {freed:0.0} s ({flare}, it is {away:0} m off, lying low {low:0} s); 36 damage {shots}; a flashlight for {lampTook:0.0} s {lamp}; deed {Deeds.Has(Deed.StalkerDrivenOff)}");
        }

        /// <summary>Puts it behind them again and lets it strike.</summary>
        private static IEnumerator Again(StalkerMind m, Bot a)
        {
            foreach (Bot b in bots) b.LampOn = false;
            yield return TestRun.Wait(0.3f);
            m.Place(a.Transform.position - a.Transform.forward * 14f);
            m.Hunt(a);
            yield return UntilPinned(a, 12f);
        }

        private static IEnumerator KillTest()
        {
            yield return Night();
            StalkerMind.Eager = true;
            Bot a = MakeBot(spot, Vector3.forward, CrewTask.Refuelling);
            StalkerMind m = Out(spot - Vector3.forward * 16f);
            m.Hunt(a);
            int stage = Dir.Stage;
            yield return UntilPinned(a, 20f);
            bool pinned = a.Pins == 1;
            float until = Time.time + 8f;
            while (a.Alive && Time.time < until) yield return null;
            float took = a.DiedAt - a.PinnedAt;
            yield return TestRun.Wait(0.3f);
            bool rose = Dir.Stage == stage + 1 && Dir.Kills == 1;
            until = Time.time + 30f;
            while (Dir.Body != null && Time.time < until) yield return null;
            run.Pass("Kill", pinned && a.Dead && rose && Dir.Body == null && took > 3.9f && took < 4.6f && !a.Pinned,
                $"pinned {pinned}, no rescue: dead after {took:0.0} s, stage {stage} -> {Dir.Stage}, slipped away {Dir.Body == null}");
        }

        private static IEnumerator GunTest()
        {
            yield return Night();
            StalkerMind.Eager = true;
            Bot a = MakeBot(spot, Vector3.forward, CrewTask.Carrying);
            a.DropsGun = true;
            StalkerMind m = Out(spot - Vector3.forward * 16f);
            m.Hunt(a);
            yield return UntilPinned(a, 20f);
            float until = Time.time + 25f;
            while (Dir.Gun == null && Time.time < until) yield return null;
            bool took = Dir.Gun == Content.Pistol && Dir.Stage == 3;
            until = Time.time + 30f;
            while (Dir.Body != null && Time.time < until) yield return null;

            // The next night it hunts with it.
            Prop("Day", 3);
            SetHour(21f);
            RemoveBots();
            Bot b = MakeBot(spot, Vector3.forward);
            m = Out(spot - Vector3.forward * 24f);
            m.Hunt(b);
            float t0 = Time.time;
            while (Dir.Shots < 1 && Time.time < t0 + 25f) { SetHour(21f); yield return null; }
            bool shoots = Dir.Shots > 0;
            StalkerMind.Eager = false;
            StalkerMind.Passive = true;
            float c0 = StalkerGun.HitChance(0), c1 = StalkerGun.HitChance(1), c5 = StalkerGun.HitChance(5), c20 = StalkerGun.HitChance(20);
            // Its aim, measured: 150 shots before it had practice, 150 after plenty.
            int early = 0, late = 0;
            m.Creature.StalkerWarp(Ground(spot - Vector3.forward * 24f));
            for (int i = 0; i < 150; i++) { Dir.SetAim(Content.Pistol, 12, 1); if (StalkerGun.Fire(m.Creature, b)) early++; if (i % 10 == 0) yield return null; }
            for (int i = 0; i < 150; i++) { Dir.SetAim(Content.Pistol, 12, 12); if (StalkerGun.Fire(m.Creature, b)) late++; if (i % 10 == 0) yield return null; }
            bool aim = early < 50 && late > 80 && late < 130 && Mathf.Approximately(c20, 0.7f);

            // Light: it drops the gun and is gone.
            Vector3 at = m.Creature.transform.position;
            WorldItem.Spawn(Content.LitFlare, 1, 0, at + Vector3.right * 3f + Vector3.up * 0.3f);
            yield return TestRun.Wait(1.5f);
            WorldItem fallen = StalkerGun.Nearest(at, 6f);
            bool dropped = Dir.Gun == null && fallen != null && fallen.Item == Content.PistolPickup;
            float away = Flat(m.Creature.transform.position, at);
            if (fallen != null) guns.Add(fallen);
            run.Pass("Gun", took && shoots && aim && dropped && away > 15f,
                $"took the dead one's pistol {took}; shot the next night {shoots}; chance {c0:0%}, {c1:0%}, {c5:0%} after 0, 1, 5 shots; hits {early}/150 early, {late}/150 practised; lit: dropped it {dropped}, {away:0} m away, stage {Dir.Stage}");
        }

        private static IEnumerator TankTest()
        {
            yield return Night();
            StalkerMind.Passive = true;
            Bot a = MakeBot(spot, Vector3.forward);
            StalkerMind m = Out(spot + Vector3.forward * 30f);
            m.Hunt(a);
            Creature c = m.Creature;
            var box = c.GetComponent<BoxCollider>();
            for (int i = 0; i < 20; i++) // 2,000 damage in the body from 30 m
                c.TakeHit(new HitInfo { Damage = 100f, WeakMultiplier = 1f, Collider = box, Point = c.transform.position + Vector3.up * 0.6f, Direction = (c.transform.position - a.Transform.position).normalized });
            float after = c.Health;
            yield return TestRun.Wait(0.1f);
            bool ran = m.Phase == StalkerPhase.Break || m.Phase == StalkerPhase.LieLow;
            // Fifty damage up close, and in the head from afar: in full.
            float h = c.Health;
            Vector3 body = c.transform.position + Vector3.up * 0.6f;
            Bot near = MakeBot(c.transform.position + Vector3.right * 3f, Vector3.left);
            c.TakeHit(new HitInfo { Damage = 50f, WeakMultiplier = 1f, Collider = box, Point = body, Direction = (body - near.EyePosition).normalized });
            float close = h - c.Health;
            Targets.Remove(near);
            bots.Remove(near);
            Object.Destroy(near.Go);
            yield return TestRun.Wait(6f);
            float h1 = c.Health, t1 = Time.time;
            yield return TestRun.Wait(8f);
            float rate = (c.Health - h1) / (Time.time - t1) / 3000f * 100f;
            run.Pass("Tank", !c.IsDead && Mathf.Abs(after - 2000f) < 5f && ran && Mathf.Abs(close - 50f) < 0.5f && rate > 1.6f && rate < 2.2f,
                $"2,000 damage from 30 m leaves {after:0} of 3000, it ran {ran}; 50 damage from 3 m took {close:0}; mends {rate:0.0}% a second in hiding");
        }

        private static IEnumerator FlareEscapeTest()
        {
            yield return Night();
            StalkerMind.Eager = true;
            // The real player, out there with a flare in a quick slot, at every stage.
            PlayerRefs p = GM.Player;
            Prop("GodMode", false);
            var lines = new List<string>();
            bool ok = true;
            for (int stage = 0; stage <= 3; stage++)
            {
                SetHour(21f);
                p.RespawnAt(GM.Ship.SpawnPoint);
                p.Inventory.LoseCarriedItems();
                p.Inventory.TryAddHotbarItem(Content.Flares, 2);
                PlaytestCommands.TeleportTo(FormattableString.Invariant($"{spot.x},{spot.y + 0.2f},{spot.z}"));
                yield return TestRun.Wait(0.6f);
                Dir.SetStage(stage);
                StalkerMind m = Out(p.transform.position - p.transform.forward * 14f);
                m.Hunt(p);
                yield return TestRun.Wait(0.3f);
                m.Strike();
                float until = Time.time + 8f;
                while (!StalkerVictim.Active && Time.time < until) yield return null;
                bool pinned = StalkerVictim.Active && p.Movement.Pinned && StalkerVictim.HasFlare;
                float at = Time.time;
                yield return TestRun.Wait(StalkerMind.WindowFor(stage) - 1.2f); // they fumble for it, but not too long
                StalkerVictim.TestHold = true;
                until = Time.time + 2f;
                while (StalkerVictim.Active && Time.time < until) yield return null;
                float took = Time.time - at;
                StalkerVictim.TestHold = false;
                yield return TestRun.Wait(1f);
                int left = p.Inventory.CountItem(Content.Flares);
                bool free = !p.Movement.Pinned && p.Health.IsAlive && left == 1 && LitMarker.All.Any(l => l.IsFlare);
                float low = m.Phase == StalkerPhase.LieLow ? m.LieLowLeft : 60f;
                ok &= pinned && free && low > 50f;
                lines.Add($"stage {stage} ({StalkerMind.WindowFor(stage):0.0} s): free after {took:0.0} s {pinned && free} (pinned {pinned}, alive {p.Health.IsAlive}, flares left {left}, burning {LitMarker.All.Count(l => l.IsFlare)}), lies low {low:0} s");
                foreach (LitMarker l in LitMarker.All.ToArray()) Object.Destroy(l.gameObject);
                Dir.Gone();
            }
            // Without one: no way out (scripted contractors, every stage).
            for (int stage = 0; stage <= 3; stage++)
            {
                SetHour(21f);
                p.RespawnAt(GM.Ship.SpawnPoint);
                Dir.SetStage(stage);
                RemoveBots();
                Bot b = MakeBot(spot, Vector3.forward, CrewTask.Carrying);
                StalkerMind m = Out(spot - Vector3.forward * 12f);
                m.Hunt(b);
                yield return UntilPinned(b, 15f);
                float until = Time.time + 7f;
                while (b.Alive && Time.time < until) yield return null;
                float took = b.DiedAt - b.PinnedAt, window = StalkerMind.WindowFor(stage);
                ok &= b.Dead && took >= window && took < window + 0.5f;
                lines.Add($"no flare, stage {stage}: dead after {took:0.0} s");
                Dir.Gone();
            }
            // And the real player without one: the normal death, bag spilled.
            RemoveBots();
            p.RespawnAt(GM.Ship.SpawnPoint);
            p.Inventory.LoseCarriedItems();
            PlaytestCommands.TeleportTo(FormattableString.Invariant($"{spot.x},{spot.y + 0.2f},{spot.z}"));
            yield return TestRun.Wait(0.6f);
            Dir.SetStage(1);
            StalkerMind last = Out(p.transform.position - p.transform.forward * 14f);
            last.Hunt(p);
            last.Strike();
            float end = Time.time + 14f;
            while (!GM.PlayerDeadThisDay && Time.time < end) yield return null;
            yield return TestRun.Wait(0.5f);
            bool died = GM.PlayerDeadThisDay && !StalkerVictim.Active;
            ok &= died && Dir.Kills == 2;
            lines.Add($"the player without a flare: dead {died}, stage {Dir.Stage}");
            GM.ReviveLocal(true);
            yield return TestRun.Wait(0.3f);
            run.Pass("FlareEscape", ok, string.Join("; ", lines));
        }

        private static IEnumerator OneKillTest()
        {
            yield return Night();
            StalkerMind.Eager = true;
            Bot a = MakeBot(spot, Vector3.forward, CrewTask.Carrying);
            Bot b = MakeBot(spot + new Vector3(-35f, 0f, 20f), Vector3.left, CrewTask.Carrying);
            Out(spot - Vector3.forward * 14f).Hunt(a);
            StalkerDirector.Suspended = false;
            yield return UntilPinned(a, 20f);
            float until = Time.time + 8f;
            while (a.Alive && Time.time < until) yield return null;
            until = Time.time + 30f;
            while (Dir.Body != null && Time.time < until) yield return null;
            bool left = Dir.Body == null && a.Dead;
            bool stayedAway = true;
            until = Time.time + 8f;
            while (Time.time < until) { SetHour(22f); if (Dir.Body != null) stayedAway = false; yield return null; }
            bool other = b.Alive && b.Pins == 0;
            Prop("Day", 3);
            SetHour(17.5f);
            yield return TestRun.Wait(2f);
            bool notByDay = Dir.Body == null;
            SetHour(18.1f);
            until = Time.time + 6f;
            while (Dir.Body == null && Time.time < until) yield return null;
            bool back = Dir.Body != null && Dir.Stage == 1;
            run.Pass("OneKill", left && stayedAway && other && notByDay && back,
                $"killed one and left {left}, stayed away the rest of the night {stayedAway} (the other one is fine {other}), back the next dusk {back} at stage {Dir.Stage}");
        }

        private static IEnumerator WarningShotTest()
        {
            yield return Night();
            StalkerMind.Passive = true;
            Bot a = MakeBot(spot, Vector3.forward);
            StalkerMind m = Out(spot - Vector3.forward * 24f);
            m.Hunt(a);
            int hits = 0, second = 0;
            float near = 99f, far = 0f;
            for (int night = 0; night < 20; night++)
            {
                Prop("Day", 2 + night);
                SetHour(21f);
                m.Creature.StalkerWarp(Ground(spot + Quaternion.Euler(0f, night * 18f, 0f) * Vector3.back * Random.Range(16f, 38f)));
                Dir.SetAim(Content.Pistol, 12, 30); // as good as it gets
                if (StalkerGun.Fire(m.Creature, a)) hits++;
                near = Mathf.Min(near, StalkerGun.LastMiss);
                far = Mathf.Max(far, StalkerGun.LastMiss);
                yield return null;
                if (StalkerGun.Fire(m.Creature, a)) second++;
                yield return null;
            }
            run.Pass("WarningShot", hits == 0 && second > 5 && near >= 0.95f && far <= 2.05f,
                $"20 nights: the first shot hit {hits} times and landed {near:0.0}-{far:0.0} m from them; the second hit {second} times");
        }

        private static IEnumerator CarcassTest()
        {
            yield return Night(19f);
            MakeBot(spot + Vector3.left * 60f, Vector3.left);
            Creature prey = GM.Spawner.SpawnAt(Content.Kiter, spot, false, rare: false, variant: CreatureVariant.Normal);
            Creature.SilentDeaths = true;
            prey.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = prey.transform.position + Vector3.up, Direction = Vector3.forward });
            Creature.SilentDeaths = false;
            var body = prey.GetComponent<Carcass>();
            yield return TestRun.Wait(1.5f);
            StalkerMind m = Out(spot + Vector3.right * 25f);
            yield return TestRun.Wait(3f);
            bool waits = body != null && m.Phase != StalkerPhase.Carcass; // somebody was here a moment ago
            Dir.Neglect(body);
            Vector3 from = body.transform.position;
            float moved = 0f, until = Time.time + 90f;
            while (body != null && Time.time < until)
            {
                SetHour(19f);
                moved = Mathf.Max(moved, Flat(body.transform.position, from));
                yield return null;
            }
            run.Pass("Carcass", waits && body == null && moved > 8f && m.BodiesTaken == 1, $"left it alone at first {waits}, then dragged it {moved:0} m and ate it {body == null}");
        }

        private static IEnumerator PreyTest()
        {
            yield return Night();
            StalkerMind.Passive = true;
            Creature animal = GM.Spawner.SpawnAt(Content.Scuttler, spot, false, rare: false, variant: CreatureVariant.Normal);
            Creature two = GM.Spawner.SpawnAt(Content.Scuttler, spot + Vector3.right * 6f, false, rare: false, variant: CreatureVariant.Normal);
            made.Add(animal);
            made.Add(two);
            StalkerMind m = Out(spot + Vector3.right * 28f);
            int kills = GM.Kills;
            yield return TestRun.Wait(0.5f);
            float until = Time.time + 25f, ask = 0f;
            while (Dir.Kills == 0 && Time.time < until)
            {
                // It won't go for one that a contractor can see right now: ask again.
                if (m.Phase != StalkerPhase.Prey && Time.time >= ask) { ask = Time.time + 0.5f; m.HuntAnimal(60f); }
                yield return null;
            }
            bool grew = Dir.Stage == 1 && !Dir.DoneTonight && GM.Kills == kills;
            m.HuntAnimal(60f);
            yield return TestRun.Wait(8f);
            run.Pass("Prey", grew && Dir.Stage == 1 && (animal.IsDead || two.IsDead), $"killed an animal: stage {Dir.Stage}, its night goes on {!Dir.DoneTonight}, no credit to the crew {GM.Kills == kills}; a second one the same night teaches it nothing {Dir.Stage == 1}");
        }

        private static IEnumerator HeartTest()
        {
            yield return Night();
            StalkerMind.Passive = true;
            Dir.SetAim(Content.Pistol, 12, 3);
            StalkerMind m = Out(spot);
            Creature c = m.Creature;
            c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.6f, Direction = Vector3.forward });
            yield return TestRun.Wait(0.5f);
            var body = c.GetComponent<Carcass>();
            made.Add(c);
            string organs = body != null ? string.Join(", ", body.Organs.Select(o => $"{o.Def.DisplayName} ({o.Def.Rarity})")) : "-";
            bool heart = body != null && body.Organs.Any(o => o.Def.DisplayName == "Stalker heart" && o.Def.Rarity == Rarity.Legendary);
            bool deed = Deeds.Has(Deed.StalkerKilled), gunBack = Dir.Gun == null && StalkerGun.Nearest(spot, 8f) != null;
            StalkerDirector.Suspended = false;
            yield return TestRun.Wait(2.5f);
            bool forGood = Dir.Body == null;
            WorldItem g = StalkerGun.Nearest(spot, 8f);
            if (g != null) guns.Add(g);
            run.Pass("Heart", heart && deed && gunBack && forGood && body.IsBoss, $"carcass {(body != null ? body.Mass : 0f):0} kg with {organs}; deed {deed}; it dropped the gun {gunBack}; gone for the run {forGood}");
        }

        private static IEnumerator SaveTest()
        {
            yield return Night();
            Dir.SetStage(2);
            Dir.SetAim(Content.Pistol, 7, 5);
            RunSaveData d = GM.CaptureSave(false);
            RunSaveData back = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(d));
            Dir.ResetRun();
            GM.StalkerStage = 0;
            bool cleared = Dir.Stage == 0 && Dir.Gun == null;
            GM.StalkerStage = back.stalkerStage;
            Dir.Restore(back);
            run.Pass("Save", cleared && Dir.Stage == 3 && GM.StalkerStage == 2 && Dir.Gun == Content.Pistol && Dir.Rounds == 7 && Dir.Shots == 5 && Dir.Kills == 2,
                $"stage {GM.StalkerStage}, {(Dir.Gun != null ? Dir.Gun.displayName : "no gun")} with {Dir.Rounds} rounds, {Dir.Shots} shots of practice, {Dir.Kills} kills; a new run starts clean {cleared}");
        }
    }
}
