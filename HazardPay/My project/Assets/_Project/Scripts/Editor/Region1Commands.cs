using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Region 1 creature tests (docs/BUILD-PLAN.md T10; M1.3 = the Kiter, M3.2 = the Chameleon, M4.2 = the Bull Kiter). Play mode, after PlaytestCommands.BeginAndLand.
    ///   exec HazardPay.EditorTools.Region1Commands.Run all        (Herd | Lift | Bladder | Chameleon | Boss)
    ///   exec HazardPay.EditorTools.Region1Commands.Report
    ///   exec HazardPay.EditorTools.Region1Commands.Shot herd|lookout|lift|chameleon|boss|updraft   (then gameshot; Release when done)
    /// </summary>
    public static class Region1Commands
    {
        private static GameManager GM => GameManager.Instance;
        private static IEnumerator routine;
        private static string current = "-";
        private static readonly List<string> results = new List<string>();
        private static bool running;
        private static float deadline = float.MaxValue;
        private const float TestBudgetSeconds = 150f;
        private static readonly List<Creature> made = new List<Creature>();
        private static GameObject shotRig;

        // ---------- Runner ----------

        public static string Run(string which)
        {
            if (GM == null) return "error: not in Play mode";
            which = string.IsNullOrWhiteSpace(which) ? "all" : which.Trim().ToLowerInvariant();
            var tests = new List<(string, Func<IEnumerator>)>();
            void Want(string n, Func<IEnumerator> t)
            {
                if (which == "all" || which == n.ToLowerInvariant()) tests.Add((n, t));
            }
            Want("Herd", HerdTest);
            Want("Lift", LiftTest);
            Want("Bladder", BladderTest);
            Want("Chameleon", ChameleonTest);
            Want("Boss", BossTest);
            if (tests.Count == 0) return "unknown test: " + which + " (Herd, Lift, Bladder, Chameleon, Boss, all)";
            if (running) Finish("interrupted");
            results.Clear();
            routine = Flat(Sequence(tests));
            running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return $"started {string.Join(", ", tests.Select(t => t.Item1))} (read with Region1Commands.Report)";
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? $"[running: {current}]" : "[idle]");
            foreach (string r in results) sb.AppendLine(r);
            return sb.ToString().TrimEnd();
        }

        public static string Stop()
        {
            Finish("stopped");
            return Report();
        }

        private static IEnumerator Sequence(List<(string name, Func<IEnumerator> body)> tests)
        {
            foreach ((string name, Func<IEnumerator> body) in tests)
            {
                current = name;
                deadline = Time.realtimeSinceStartup + TestBudgetSeconds;
                yield return Guard(name, body());
                Cleanup();
            }
        }

        private static IEnumerator Guard(string name, IEnumerator body)
        {
            IEnumerator flat = Flat(body);
            while (true)
            {
                bool more;
                try
                {
                    more = flat.MoveNext();
                }
                catch (Exception e)
                {
                    Add($"FAIL {name}: exception {e.GetType().Name}: {e.Message}");
                    Debug.LogException(e);
                    yield break;
                }
                if (!more) yield break;
                if (Time.realtimeSinceStartup > deadline)
                {
                    Add($"FAIL {name}: timed out after {TestBudgetSeconds:0} s");
                    yield break;
                }
                yield return null;
            }
        }

        private static IEnumerator Flat(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return null;
            }
        }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || GM == null)
            {
                Finish("aborted: Play mode ended");
                return;
            }
            try
            {
                if (!routine.MoveNext() && running) Finish(null);
            }
            catch (Exception e)
            {
                Add($"FAIL {current}: exception {e.GetType().Name}: {e.Message}");
                Debug.LogException(e);
                Finish(null);
            }
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= Tick;
            if (note != null) results.Add(note);
            running = false;
            Cleanup();
            BrainCommands.RemoveBot();
            if (GM != null)
            {
                if (GM.Spawner != null) GM.Spawner.enabled = true;
                if (GM.Director != null) GM.Director.enabled = true;
                typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            }
            Wind.ClearOverride();
            KiterBehaviour.NoAutoLift = false;
            ChameleonBehaviour.StayPut = false;
            Time.timeScale = 1f;
            current = "-";
        }

        private static void Cleanup()
        {
            foreach (Creature c in made)
                if (c != null) Object.Destroy(c.gameObject);
            made.Clear();
            Time.timeScale = 1f;
            KiterBehaviour.NoAutoLift = false;
            ChameleonBehaviour.StayPut = false;
            Wind.ClearOverride();
        }

        private static void Add(string line)
        {
            results.Add(line);
            Debug.Log("[Region1Test] " + line);
        }

        private static string Pass(bool ok) => ok ? "PASS" : "FAIL";
        private static float Dist(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        private static Vector3 Down(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------- Helpers ----------

        /// <summary>A wind bearing with at least 35 m of open navmesh both ways, so a fleeing herd has room to run either way.</summary>
        private static float RoomyAngle(Vector3 spot)
        {
            for (float a = 90f; a < 450f; a += 30f)
            {
                float r = a * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
                if (!NavMesh.Raycast(spot, spot + d * 35f, out _, NavMesh.AllAreas) && !NavMesh.Raycast(spot, spot - d * 35f, out _, NavMesh.AllAreas)) return a % 360f;
            }
            return 90f;
        }

        private static KiterHerd MakeHerd(Vector3 at, int size)
        {
            KiterHerd herd = GM.Spawner.SpawnHerd(Content.Kiter, at, size);
            foreach (Creature c in herd.Members) if (c != null) made.Add(c);
            if (herd.Members.Count < size) throw new Exception($"only {herd.Members.Count} of {size} Kiters spawned near {at}");
            return herd;
        }

        private static Vector3 Centroid(IEnumerable<Creature> cs)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Creature c in cs)
                if (c != null) { sum += c.transform.position; n++; }
            return n > 0 ? sum / n : Vector3.zero;
        }

        private static KiterBehaviour Mod(Creature c) => c.Brain.Get<KiterBehaviour>();

        private static HitInfo Poke(Creature c, Vector3 dir) => new HitInfo
        {
            Damage = 1f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.6f, Direction = dir,
            Collider = c.GetComponent<BoxCollider>()
        };

        private static void Settle(Vector3 spot)
        {
            BrainCommands.PlaceBot(spot + Vector3.left * 130f, Vector3.right); // far away and downwind of nothing
        }

        // =====================================================================
        // Herd: grazes, one lookout at a time every 10-20 s, the alarm flees downwind
        // =====================================================================

        private static IEnumerator HerdTest()
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            float angle = RoomyAngle(spot);
            Wind.Override(angle, 0.6f, true);
            Vector3 wind = Wind.Dir;
            KiterBehaviour.NoAutoLift = true;
            Settle(spot);
            KiterHerd herd = MakeHerd(spot, 7);
            Time.timeScale = 4f;

            // ---- A: grazing and the lookout, 70 s of game time ----
            float t0 = Time.time;
            var starts = new List<float>();
            var wasActive = new Dictionary<Creature, bool>();
            int maxAtOnce = 0;
            float neckMax = 0f;
            bool anyGraze = false;
            float maxSpread = 0f;
            Vector3 start = Centroid(herd.Members);
            while (Time.time - t0 < 70f)
            {
                int active = 0;
                foreach (Creature c in herd.Members)
                {
                    if (c == null || c.IsDead || c.Brain == null) continue;
                    KiterBehaviour m = Mod(c);
                    wasActive.TryGetValue(c, out bool was);
                    if (m.LookoutActive)
                    {
                        active++;
                        neckMax = Mathf.Max(neckMax, c.GetComponent<KiterBody>().LookoutNow);
                    }
                    if (m.LookoutActive && !was) starts.Add(Time.time - t0);
                    wasActive[c] = m.LookoutActive;
                    if (c.Brain.Action == BrainAction.Graze) anyGraze = true;
                }
                maxAtOnce = Mathf.Max(maxAtOnce, active);
                Vector3 mid = Centroid(herd.Members);
                foreach (Creature c in herd.Members)
                    if (c != null) maxSpread = Mathf.Max(maxSpread, Dist(c.transform.position - mid));
                yield return null;
            }
            var gaps = new List<float>();
            for (int i = 1; i < starts.Count; i++) gaps.Add(starts[i] - starts[i - 1]);
            bool gapsOk = gaps.Count >= 1 && gaps.All(g => g >= 9.5f && g <= 21f);
            bool a = starts.Count >= 3 && gapsOk && maxAtOnce == 1 && neckMax > 0.9f && anyGraze && maxSpread < 40f;
            Add($"{Pass(a)} Herd/graze: 7 Kiters in 70 s: {starts.Count} lookouts (starts at {string.Join(", ", starts.Select(s => s.ToString("0")))} s, gaps {string.Join("/", gaps.Select(g => g.ToString("0.0")))}), " +
                $"at most {maxAtOnce} at once, neck raised to {neckMax:0.00}, grazed {anyGraze}, herd spread {maxSpread:0} m, drifted {Dist(Centroid(herd.Members) - start):0} m");

            // ---- B: shot from upwind: the herd flees downwind within 1.5 s ----
            foreach (Creature c in herd.Members) if (c != null) { made.Remove(c); Object.Destroy(c.gameObject); }
            yield return null;
            Time.timeScale = 1f;
            Settle(spot);
            herd = MakeHerd(spot, 7);
            yield return BrainCommands.Wait(1.5f);
            yield return RunAlarm(herd, spot, wind, upwindShooter: true, label: "Herd/downwind (shooter upwind)", expectDownwind: true);

            // ---- C: shot from DOWNWIND: they still run away from the shooter, never toward it ----
            foreach (Creature c in herd.Members) if (c != null) { made.Remove(c); Object.Destroy(c.gameObject); }
            yield return null;
            Settle(spot);
            herd = MakeHerd(spot, 7);
            yield return BrainCommands.Wait(1.5f);
            yield return RunAlarm(herd, spot, wind, upwindShooter: false, label: "Herd/away (shooter downwind)", expectDownwind: false);
        }

        private static IEnumerator RunAlarm(KiterHerd herd, Vector3 spot, Vector3 wind, bool upwindShooter, string label, bool expectDownwind)
        {
            Vector3 mid = Centroid(herd.Members);
            Vector3 shooterAt = mid + (upwindShooter ? -wind : wind) * 18f;
            BrainCommands.PlaceBot(shooterAt, mid - shooterAt);
            BrainCommands.bot.Speed = 0f;
            Creature shot = herd.Members[0];
            Vector3 dir = (shot.transform.position - shooterAt);
            dir.y = 0f;
            dir.Normalize();
            var from = herd.Members.ToDictionary(c => c, c => c.transform.position);
            float t0 = Time.time;
            shot.TakeHit(Poke(shot, dir));
            var fledAt = new Dictionary<Creature, float>();
            var headings = new List<float>();
            var towardShooter = new List<float>();
            while (Time.time - t0 < 6f)
            {
                foreach (Creature c in herd.Members)
                {
                    if (c == null || c == shot || fledAt.ContainsKey(c) || c.Disposition != Disposition.Fleeing) continue;
                    fledAt[c] = Time.time - t0;
                    Vector3 h = Down(c.Brain.FleeHeading).normalized;
                    headings.Add(Vector3.Dot(h, wind));
                    towardShooter.Add(Vector3.Dot(h, Down(shooterAt - c.transform.position).normalized));
                }
                yield return null;
            }
            int others = herd.Members.Count - 1;
            float slowest = fledAt.Count > 0 ? fledAt.Values.Max() : 99f;
            float along = herd.Members.Where(c => c != null && c != shot).Average(c => Vector3.Dot(Down(c.transform.position - from[c]), wind));
            float awayFromShooter = herd.Members.Where(c => c != null && c != shot)
                .Average(c => Dist(c.transform.position - shooterAt) - Dist(from[c] - shooterAt));
            string states = string.Join(",", herd.Members.Where(c => c != null).Select(c => c.StateName + (c.GetComponent<UnityEngine.AI.NavMeshAgent>().hasPath ? "+path" : "-nopath")));
            bool ok = fledAt.Count == others && slowest <= 1.5f && towardShooter.All(d => d < 0.1f) && awayFromShooter > 4f &&
                      (!expectDownwind || (headings.Average() > 0.7f && along > 6f));
            Add($"{Pass(ok)} {label}: {fledAt.Count}/{others} fled, slowest {slowest:0.00} s, mean heading.wind {(headings.Count > 0 ? headings.Average() : 0f):0.00}, " +
                $"max heading toward shooter {(towardShooter.Count > 0 ? towardShooter.Max() : 0f):0.00}, moved {along:0.0} m along the wind and {awayFromShooter:0.0} m farther from the shooter in 6 s [{states}]");
        }

        // =====================================================================
        // Lift: panic floats it 3-8 m up, drifting downwind for 10-20 s, then it lands
        // =====================================================================

        private static IEnumerator LiftTest()
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            Wind.Override(RoomyAngle(spot), 0.6f, true);
            Vector3 wind = Wind.Dir;
            KiterBehaviour.NoAutoLift = false;
            Settle(spot);
            KiterHerd herd = MakeHerd(spot, 6);
            yield return BrainCommands.Wait(1.5f);
            Time.timeScale = 3f;

            // ---- A: shot at (not killed) -> lifts, floats, lands ----
            Vector3 mid = Centroid(herd.Members);
            Vector3 shooterAt = mid - wind * 18f;
            BrainCommands.PlaceBot(shooterAt, wind);
            Creature k = herd.Members[0];
            KiterBehaviour m = Mod(k);
            Vector3 origin = k.transform.position;
            float t0 = Time.time, liftedAt = -1f, landedAt = -1f, maxAlt = 0f, swellMax = 0f;
            bool onMeshAtEnd = false, agentOffAloft = true, bladderHit = false;
            k.TakeHit(Poke(k, wind));
            while (Time.time - t0 < 50f)
            {
                if (m.Airborne)
                {
                    if (liftedAt < 0f) liftedAt = Time.time - t0;
                    maxAlt = Mathf.Max(maxAlt, m.Altitude);
                    swellMax = Mathf.Max(swellMax, k.GetComponent<KiterBody>().SwellNow);
                    agentOffAloft &= !k.GetComponent<NavMeshAgent>().enabled;
                    if (!bladderHit && m.Altitude > 3f)
                    {
                        // Shooting the swollen bladder aloft is for the Bladder test; here only check it is exposed.
                        bladderHit = k.GetComponentInChildren<WeakPoint>() != null;
                    }
                }
                else if (liftedAt >= 0f)
                {
                    landedAt = Time.time - t0;
                    break;
                }
                yield return null;
            }
            float airtime = landedAt >= 0f ? landedAt - liftedAt : -1f;
            if (landedAt >= 0f)
            {
                yield return BrainCommands.Wait(0.5f);
                onMeshAtEnd = k != null && k.GetComponent<NavMeshAgent>().isOnNavMesh;
            }
            float drift = Vector3.Dot(Down(k.transform.position - origin), wind);
            bool okA = liftedAt >= 0f && liftedAt < 1.5f && maxAlt >= 3f && maxAlt <= 8.3f && airtime >= 11f && airtime <= 30f &&
                       swellMax > 0.9f && agentOffAloft && onMeshAtEnd && drift > 6f && !k.IsDead;
            Add($"{Pass(okA)} Lift/shot: lifted {liftedAt:0.00} s after the shot, max {maxAlt:0.0} m up, bladder swell {swellMax:0.00}, {airtime:0.0} s aloft, " +
                $"drifted {drift:0.0} m downwind, agent off aloft {agentOffAloft}, back on the navmesh {onMeshAtEnd}, alive {!k.IsDead}");

            // ---- B: it does not go straight back up (15 s cooldown) ----
            int liftsBefore = m.Lifts;
            k.TakeHit(Poke(k, wind));
            yield return BrainCommands.Wait(2f);
            Add($"{Pass(m.Lifts == liftsBefore)} Lift/cooldown: shot again 0.5 s after landing, lifts {liftsBefore} -> {m.Lifts}");

            // ---- C: a predator very close lifts it too (and alarms the herd) ----
            foreach (Creature c in herd.Members) if (c != null) { made.Remove(c); Object.Destroy(c.gameObject); }
            yield return null;
            BrainCommands.PlaceBot(spot + Vector3.left * 130f, Vector3.right);
            herd = MakeHerd(spot, 5);
            yield return BrainCommands.Wait(1f);
            Creature prey = herd.Members[0];
            Vector3 predAt = prey.transform.position + prey.transform.right * 7f;
            Creature pred = GM.Spawner.SpawnAt(Content.Scuttler, predAt, aggressive: true);
            if (pred != null) made.Add(pred);
            float tp = Time.time;
            bool lifted = false;
            while (Time.time - tp < 6f && !lifted)
            {
                lifted = Mod(prey).Airborne || herd.Members.Any(c => c != null && Mod(c).Airborne);
                yield return null;
            }
            Add($"{Pass(lifted)} Lift/predator: a hostile Scuttler 7 m away, a Kiter lifted {(lifted ? "yes" : "no")} within {Time.time - tp:0.0} s");
        }

        // =====================================================================
        // Bladder: a shot bladder drops it (an easy kill) and bursts the Bladder sac organ
        // =====================================================================

        private static IEnumerator BladderTest()
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            Wind.Override(90f, 0.6f, true);
            BrainCommands.PlaceBot(spot + Vector3.left * 130f, Vector3.right);
            KiterBehaviour.NoAutoLift = true;
            int killed = 0, sacs = 0, sacsBurst = 0, controlSacs = 0, controlBurst = 0, controls = 0, dropped = 0;
            const int n = 30;
            for (int i = 0; i < n; i++)
            {
                Creature c = GM.Spawner.SpawnAt(Content.Kiter, spot + new Vector3((i % 6) * 5f, 0f, (i / 6) * 5f), false);
                if (c == null) continue;
                made.Add(c);
                WeakPoint bladder = c.GetComponentsInChildren<WeakPoint>().FirstOrDefault(w => w.Bladder);
                if (bladder == null) throw new Exception("no bladder weak point on the Kiter");
                if (i % 5 == 4 && c.Brain != null) // one in five is shot while floating
                {
                    Mod(c).Lift(false);
                    yield return BrainCommands.Wait(3.5f);
                    if (!c.Airborne) throw new Exception("the Kiter did not lift for the aloft shot");
                }
                float altitude = c.transform.position.y;
                HitResult r = c.TakeHit(new HitInfo
                {
                    Damage = 1f, WeakMultiplier = 1f, Collider = bladder.GetComponent<Collider>(),
                    Point = bladder.transform.position, Direction = Vector3.forward
                });
                if (r.Killed && r.Zone == HitZone.Weak) killed++;
                if (altitude > 2f) { yield return BrainCommands.Wait(2.5f); if (!c.Airborne && c.IsDead) dropped++; }
                Carcass car = c.GetComponent<Carcass>();
                if (car != null)
                {
                    OrganInstance sac = car.Organs.FirstOrDefault(o => o.Def.DisplayName == "Bladder sac");
                    if (sac != null) { sacs++; if (sac.Condition == OrganCondition.Burst) sacsBurst++; }
                }
                yield return null;
            }
            // Control: killed by a hit to the legs: the sac stays whole.
            for (int i = 0; i < n; i++)
            {
                Creature c = GM.Spawner.SpawnAt(Content.Kiter, spot + new Vector3((i % 6) * 5f, 0f, 40f + (i / 6) * 5f), false);
                if (c == null) continue;
                made.Add(c);
                c.TakeHit(new HitInfo
                {
                    Damage = 999f, WeakMultiplier = 1f, Collider = c.GetComponent<BoxCollider>(),
                    Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward
                });
                controls++;
                Carcass car = c.GetComponent<Carcass>();
                OrganInstance sac = car != null ? car.Organs.FirstOrDefault(o => o.Def.DisplayName == "Bladder sac") : null;
                if (sac != null) { controlSacs++; if (sac.Condition == OrganCondition.Burst) controlBurst++; }
                yield return null;
            }
            bool ok = killed == n && sacs >= 4 && sacsBurst == sacs && controlBurst == 0 && controlSacs >= 4 && dropped >= 4;
            Add($"{Pass(ok)} Bladder: {killed}/{n} bladder shots killed at 1 damage, {dropped} floating ones dropped dead; the Bladder sac was on {sacs} carcasses and burst on {sacsBurst}; " +
                $"control (killed by a leg hit): sac on {controlSacs} of {controls}, burst on {controlBurst}");
        }

        // =====================================================================
        // Chameleon: blends, pounces on a passer-by, shies from a stare, is shown up by a flare, hunts Kiters
        // =====================================================================

        private static Creature MakeChameleon(Vector3 at, Vector3 facing)
        {
            Creature c = GM.Spawner.SpawnAt(Content.Chameleon, at, false, rare: false, variant: CreatureVariant.Normal);
            if (c == null || c.Brain == null) throw new Exception("no Chameleon at " + at);
            made.Add(c);
            facing.y = 0f;
            c.transform.rotation = Quaternion.LookRotation(facing);
            return c;
        }

        private static IEnumerator ChameleonTest()
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            Wind.Override(90f, 0.6f, true);
            Settle(spot);
            ChameleonBehaviour.StayPut = true;

            // ---- A: it takes the ground's colour when still ----
            Creature c = MakeChameleon(spot, Vector3.forward);
            ChameleonBody body = c.GetComponent<ChameleonBody>();
            yield return BrainCommands.Wait(4f);
            float still = body.ColourDistance;
            Add($"{Pass(still < 0.1f && body.Blend > 0.99f)} Chameleon/blend: still for 4 s, blend {body.Blend:0.00}, colour {still:0.000} off the ground (must be < 0.1)");

            // ---- B: a flare shows it up, then it leaves the light ----
            Vector3 home = c.transform.position;
            ChameleonBehaviour m = c.Brain.Get<ChameleonBehaviour>();
            var flare = new GameObject("TestFlare");
            flare.transform.position = home + Vector3.right * 6f;
            flare.AddComponent<LitMarker>().Init(Content.LitFlare);
            yield return BrainCommands.Wait(1f);
            bool revealed = body.Revealed;
            float lit = body.ColourDistance;
            float tf = Time.time;
            while (Time.time - tf < 8f && Dist(c.transform.position - flare.transform.position) < 12f) yield return null;
            float away = Dist(c.transform.position - flare.transform.position);
            Object.Destroy(flare);
            Add($"{Pass(revealed && lit > 0.2f && m.LastRelocation == "flare" && away > 11f)} Chameleon/flare: a flare 6 m off revealed it ({revealed}, colour {lit:0.00} off the ground), it moved {away:0} m away");

            // ---- C: stared at from 8 m it gives up the ambush ----
            Object.Destroy(c.gameObject);
            yield return null;
            c = MakeChameleon(spot, Vector3.forward);
            m = c.Brain.Get<ChameleonBehaviour>();
            body = c.GetComponent<ChameleonBody>();
            yield return BrainCommands.Wait(2f);
            Vector3 from = c.transform.position;
            BrainCommands.PlaceBot(from + Vector3.forward * 8f, Vector3.back);
            float ts = Time.time, moved = -1f, minBlend = 1f;
            while (Time.time - ts < 10f)
            {
                if (moved < 0f && m.Relocations > 0) moved = Time.time - ts;
                if (m.Relocations > 0) minBlend = Mathf.Min(minBlend, body.Blend);
                yield return null;
            }
            float gone = Dist(c.transform.position - from);
            Add($"{Pass(moved >= 1.8f && moved < 4f && gone > 10f && m.Strikes == 0 && minBlend < 0.8f && m.LastRelocation == "stare")} Chameleon/stare: stared at from 8 m, it gave up after {moved:0.0} s and crept {gone:0} m off " +
                $"(shimmering, blend {minBlend:0.00}), {m.Strikes} pounces");

            // ---- D: a contractor walking past, not looking, gets pounced on (after the eyes followed them) ----
            Object.Destroy(c.gameObject);
            yield return null;
            Settle(spot);
            c = MakeChameleon(spot, Vector3.forward);
            m = c.Brain.Get<ChameleonBehaviour>();
            body = c.GetComponent<ChameleonBody>();
            yield return BrainCommands.Wait(2f);
            Vector3 at = c.transform.position;
            float x = 12f, attackAt = -1f, watchedAt = -1f, dAtAttack = 0f;
            Action<Creature> onAttack = who =>
            {
                if (who != c || attackAt >= 0f) return;
                attackAt = Time.time;
                dAtAttack = Dist(BrainCommands.bot.Transform.position - c.transform.position);
            };
            Creature.AttackStarted += onAttack;
            int hitsBefore = BrainCommands.bot.Hits;
            float tw = Time.time;
            while (Time.time - tw < 14f && BrainCommands.bot.Hits == hitsBefore)
            {
                x -= 2f * Time.deltaTime;
                BrainCommands.PlaceBot(at + new Vector3(x, 0f, 2.5f), Vector3.left);
                BrainCommands.bot.Speed = 2f;
                if (watchedAt < 0f && body.Watching) watchedAt = Time.time;
                yield return null;
            }
            Creature.AttackStarted -= onAttack;
            BrainCommands.bot.Speed = 0f;
            float told = attackAt - watchedAt;
            bool hit = BrainCommands.bot.Hits > hitsBefore;
            Add($"{Pass(m.Strikes == 1 && hit && watchedAt >= 0f && told >= 1f && dAtAttack <= ChameleonBehaviour.StrikeRange + 0.2f)} Chameleon/pounce: a walker passing 2.5 m off was struck from {dAtAttack:0.0} m " +
                $"({(hit ? "hit" : "missed")}), {told:0.0} s after its eyes first swivelled to them, {m.Strikes} pounce");

            // ---- E: a Kiter beside it is taken; at night it leaves cover to hunt the herd ----
            Object.Destroy(c.gameObject);
            yield return null;
            Settle(spot);
            KiterBehaviour.NoAutoLift = true;
            c = MakeChameleon(spot, Vector3.forward);
            m = c.Brain.Get<ChameleonBehaviour>();
            yield return BrainCommands.Wait(1f);
            Creature kiter = GM.Spawner.SpawnAt(Content.Kiter, c.transform.position + Vector3.right * 3f, false, rare: false);
            made.Add(kiter);
            float tk = Time.time;
            while (Time.time - tk < 6f && !kiter.IsDead) yield return null;
            Add($"{Pass(kiter.IsDead && kiter.KilledByCreature && m.PreyStrikes >= 1)} Chameleon/prey: a Kiter 3 m away was {(kiter.IsDead ? "taken" : "left alone")} in {Time.time - tk:0.0} s");

            Object.Destroy(c.gameObject);
            foreach (Creature k in made) if (k != null) Object.Destroy(k.gameObject);
            made.Clear();
            yield return BrainCommands.Setup(night: true);
            Settle(spot);
            ChameleonBehaviour.StayPut = false;
            KiterHerd herd = MakeHerd(spot, 6);
            c = MakeChameleon(spot + Vector3.forward * 18f, Vector3.back);
            m = c.Brain.Get<ChameleonBehaviour>();
            FoodChain food = c.Brain.Get<FoodChain>();
            Time.timeScale = 3f;
            float th = Time.time;
            while (Time.time - th < 90f && food.Kills == 0 && herd.Members.All(k => k != null && !k.IsDead))
            {
                if (c.Brain.Needs != null && food.Hunts == 0) c.Brain.Needs.Hunger = 0.9f;
                yield return null;
            }
            Time.timeScale = 1f;
            int dead = herd.Members.Count(k => k == null || k.IsDead);
            Add($"{Pass(food.Hunts + m.PreyStrikes >= 1)} Chameleon/night: {food.Hunts} hunts, {m.PreyStrikes} pounces, {food.Bites} stalking bites, {dead} Kiters taken in {Time.time - th:0} s of night");
        }

        // =====================================================================
        // Boss: the lure calls the Bull Kiter; updraft, neck slam and charge; its carcass and the aboard hook (M4.2)
        // =====================================================================

        private static IEnumerator BossTest()
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            int deedsBefore = Deeds.Mask, regionsBefore = GM.RegionsUnlocked;
            Deeds.SetForTest(deedsBefore & ~(1 << (int)Deed.RegionBoss1)); // no licence yet: the lure answers
            try
            {
                yield return BossSummon(spot);
                yield return BossFight(spot);
                yield return BossCarcass(spot);
            }
            finally
            {
                Deeds.SetForTest(deedsBefore);
                GM.RegionsUnlocked = regionsBefore;
                LureSac.DestroyAll();
                GM.ActiveBoss = null;
            }
        }


        private static IEnumerator BossSummon(Vector3 spot)
        {
            BrainCommands.RemoveBot(); // the hunter must be the contractor with the lure
            var at = new GameObject("BossTestPoint");
            at.transform.position = spot;
            GM.Player.RespawnAt(at.transform);
            Object.Destroy(at);
            EquipmentCommands.JumpToHour("19");
            LureSac.DestroyAll();
            LureSac.LastSummoned = null;
            LureSac lure = LureSac.Spawn(GM.Player.transform.position + GM.Player.transform.forward * 1.2f + Vector3.up * 0.6f, 1, false);
            yield return BrainCommands.Wait(0.4f);
            bool carried = PlayerCarry.Of(GM.Player).Begin(lure);
            lure.SetHeat(1f);
            float until = Time.time + 6f;
            while (LureSac.LastSummoned == null && Time.time < until) yield return null;
            Creature boss = LureSac.LastSummoned;
            if (boss == null)
            {
                Add($"FAIL Boss/lure: nothing came (carried {carried}, region {Regions.At(GM.Player.transform.position)})");
                yield break;
            }
            made.Add(boss);
            yield return BrainCommands.Wait(0.6f);
            float top = 0f;
            foreach (Renderer r in boss.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.name != "WarningRing") top = Mathf.Max(top, r.bounds.max.y - boss.transform.position.y);
            bool ok = boss.Data == Content.BullKiter && boss.IsBoss && GM.ActiveBoss == boss && boss.Data.bodySize.y > 5f && top > 5f && top < 7.5f &&
                      boss.GetComponentsInChildren<WeakPoint>().Length == 2;
            Add($"{Pass(ok)} Boss/lure: a full Flats lure called '{boss.Data.displayName}', {top:0.0} m tall, {boss.GetComponentsInChildren<WeakPoint>().Length} bladders, active boss {GM.ActiveBoss == boss}");
            made.Remove(boss);
            Object.Destroy(boss.gameObject);
            GM.ActiveBoss = null;
            yield return null;
        }

        private static IEnumerator BossFight(Vector3 spot)
        {
            yield return BrainCommands.Setup();
            BrainCommands.ClearAround(spot, 120f);
            BrainCommands.PlaceBot(spot + Vector3.right * 6f, Vector3.left);
            BrainCommands.Bot bot = BrainCommands.bot;
            Creature boss = GM.Spawner.SpawnBoss(spot, Content.BullKiter, 1f);
            made.Add(boss);
            var body = boss.GetComponent<BullKiterBody>();

            // ---- the updraft: inflate (>= 1.0 s), ring, then everyone within 8 m is thrown ----
            float tellAt = -1f, swell = 0f, t0 = Time.time;
            bool ring = false;
            bot.LastHurtAt = -1f;
            while (Time.time - t0 < 25f)
            {
                if (boss.UpdraftTelling)
                {
                    if (tellAt < 0f) { tellAt = Time.time; bot.LastHurtAt = -1f; }
                    swell = Mathf.Max(swell, body.Swell);
                    ring |= body.Ring != null;
                }
                else if (tellAt >= 0f) break;
                yield return null;
            }
            yield return null;
            float lead = bot.LastHurtAt - tellAt;
            Vector3 push = bot.LastImpulse;
            Vector3 away = Down(bot.Transform.position - boss.transform.position).normalized;
            bool okUp = tellAt >= 0f && bot.LastHurtAt > 0f && lead >= 1f && ring && swell > 0.85f && push.y >= 7f && Vector3.Dot(Down(push).normalized, away) > 0.8f;
            Add($"{Pass(okUp)} Boss/updraft: bladders swelled to {swell:0.00}, ring {ring}, telegraphed {lead:0.00} s, knocked back {Dist(push):0.0} m/s out and {push.y:0.0} up, {bot.LastDamage:0} damage");

            // ---- out of the ring (10 m) when it lands: nothing ----
            t0 = Time.time;
            tellAt = -1f;
            int hits = 0;
            while (Time.time - t0 < 30f)
            {
                if (boss.UpdraftTelling)
                {
                    if (tellAt < 0f) tellAt = Time.time;
                    BrainCommands.NudgeBot(boss.transform.position + Vector3.right * 10.5f);
                    hits = bot.Hits;
                }
                else if (tellAt >= 0f) break;
                else BrainCommands.NudgeBot(boss.transform.position + Vector3.right * 6f);
                yield return null;
            }
            yield return null;
            Add($"{Pass(tellAt >= 0f && bot.Hits == hits)} Boss/dodge: stepping out to 10.5 m during the swell, updraft seen {tellAt >= 0f}, hits {bot.Hits - hits}");

            // ---- the sideways neck slam, up close ----
            t0 = Time.time;
            tellAt = -1f;
            float yawBack = 0f, yawThrough = 0f;
            bot.LastHurtAt = -1f;
            while (Time.time - t0 < 30f)
            {
                if (tellAt < 0f) BrainCommands.NudgeBot(boss.transform.position + boss.transform.forward * 3.5f);
                if (boss.SweepTelling)
                {
                    if (tellAt < 0f) { tellAt = Time.time; bot.LastHurtAt = -1f; }
                    yawBack = Mathf.Min(yawBack, body.NeckYaw);
                }
                else if (tellAt >= 0f)
                {
                    yawThrough = Mathf.Max(yawThrough, body.NeckYaw);
                    if (Time.time - tellAt > 1.6f) break;
                }
                yield return null;
            }
            float sideways = Mathf.Abs(Vector3.Dot(bot.LastImpulse, boss.transform.right));
            lead = bot.LastHurtAt - tellAt;
            bool okSweep = tellAt >= 0f && bot.LastHurtAt > 0f && lead >= 0.8f && sideways > 8f && yawBack < -40f && yawThrough > 40f;
            Add($"{Pass(okSweep)} Boss/neck: drawn back to {yawBack:0} deg, swung to {yawThrough:0}, telegraphed {lead:0.00} s, knocked {sideways:0.0} m/s sideways");

            // ---- the charge at whoever stands off ----
            BrainCommands.NudgeBot(boss.transform.position + boss.transform.forward * 16f);
            t0 = Time.time;
            tellAt = -1f;
            bot.LastHurtAt = -1f;
            float closest = 99f;
            while (Time.time - t0 < 30f)
            {
                if (boss.Charging)
                {
                    if (tellAt < 0f) { tellAt = Time.time; bot.LastHurtAt = -1f; }
                    closest = Mathf.Min(closest, Dist(boss.transform.position - bot.Transform.position));
                    if (bot.LastHurtAt > 0f) break;
                }
                else if (tellAt >= 0f) break;
                else BrainCommands.NudgeBot(boss.transform.position + boss.transform.forward * 16f);
                yield return null;
            }
            yield return null;
            lead = bot.LastHurtAt - tellAt;
            bool okCharge = tellAt >= 0f && bot.LastHurtAt > 0f && lead >= 1f && Dist(bot.LastImpulse) > 8f;
            Add($"{Pass(okCharge)} Boss/charge: from 16 m, charge seen {tellAt >= 0f}, hit after {lead:0.00} s, knocked {Dist(bot.LastImpulse):0.0} m/s, closest {closest:0.0} m");

            made.Remove(boss);
            Object.Destroy(boss.gameObject);
            yield return null;
        }

        private static IEnumerator BossCarcass(Vector3 spot)
        {
            yield return BrainCommands.Setup();
            BrainCommands.ClearAround(spot, 120f);
            BrainCommands.PlaceBot(spot + Vector3.left * 60f, Vector3.right);
            int reported = 0;
            Carcass reportedBody = null;
            void OnAboard(Carcass c) { reported++; reportedBody = c; }
            Carcass.BossBroughtAboard += OnAboard;
            try
            {
                Creature boss = GM.Spawner.SpawnBoss(spot, Content.BullKiter, 1f);
                made.Add(boss);
                float full = boss.Health;
                // Forty careless hits on torso and head, each sure to burst something, then the killing one.
                for (int i = 0; i < 41; i++)
                {
                    HitInfo h = Poke(boss, Vector3.forward);
                    h.Damage = i < 40 ? 4f : 100000f;
                    h.BurstChance = 1f;
                    h.Point = boss.transform.position + Vector3.up * (i % 2 == 0 ? 3f : 5.2f);
                    boss.TakeHit(h);
                }
                Carcass body = boss.GetComponent<Carcass>();
                if (body == null) { Add($"FAIL Boss/carcass: still alive at {boss.Health:0} of {full:0}"); yield break; }
                yield return BrainCommands.Wait(3f);
                OrganInstance heart = body.Organs.Find(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Legendary);
                int burst = body.Organs.Count(o => o.Condition == OrganCondition.Burst);
                bool okBody = body.IsBoss && body.Mass >= 600f && body.DragOnly && body.LiftTogether && body.Towable && heart != null &&
                              heart.Condition == OrganCondition.Intact && Mathf.Abs(heart.Value - 250f * body.Size) <= 1f && heart.Def.DisplayName == "Bull Kiter heart" && !GM.IsBossDefeated(1);
                Add($"{Pass(okBody)} Boss/carcass: {body.Label}, {body.Mass:0} kg, needs two or a drag {body.DragOnly}, heart '{heart?.Def.DisplayName}' {heart?.Condition} {heart?.Value} cr with {burst} organs burst, no licence until it is home {!GM.IsBossDefeated(1)}");

                int early = reported;
                body.transform.position = GM.Ship.SpawnPoint.position + Vector3.up * 1f;
                if (body.Root != null) { body.Root.position = body.transform.position; body.Root.linearVelocity = Vector3.zero; }
                Physics.SyncTransforms();
                yield return BrainCommands.Wait(1.5f);
                bool okHook = early == 0 && reported == 1 && reportedBody == body && body.BroughtAboard && GM.IsBossDefeated(1) && GM.LicenceForSale == 2;
                Add($"{Pass(okHook)} Boss/aboard: the licence hook fired {early} times outside and {reported} time(s) once the carcass was in the hold; licence held {GM.IsBossDefeated(1)}, region 2's licence for sale {GM.LicenceForSale == 2}");
                made.Remove(boss);
                Object.Destroy(boss.gameObject);
                yield return null;
            }
            finally
            {
                Carcass.BossBroughtAboard -= OnAboard;
            }
        }

        // =====================================================================
        // Shots: set a scene up for a gameshot
        // =====================================================================

        public static string Shot(string which)
        {
            if (GM == null) return "error: not in Play mode";
            which = string.IsNullOrWhiteSpace(which) ? "herd" : which.Trim().ToLowerInvariant();
            if (running) return "a test is running";
            routine = Flat(ShotRoutine(which));
            running = true;
            current = "Shot " + which;
            deadline = float.MaxValue;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return "setting up the shot: " + which + " (gameshot in ~6 s; Region1Commands.Release when done)";
        }

        private static IEnumerator ShotRoutine(string which)
        {
            yield return BrainCommands.Setup();
            Vector3 spot = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(spot, 120f);
            Wind.Override(90f, 0.5f, true);
            BrainCommands.PlaceBot(spot + Vector3.left * 130f, Vector3.right);
            KiterBehaviour.NoAutoLift = true;
            bool bossShot = which == "boss" || which == "updraft";
            KiterHerd herd = bossShot ? null : MakeHerd(spot, 7);
            // The player stands 26 m downwind-side (south), facing the herd, outside what they can sense.
            Vector3 at = spot + Vector3.back * 26f;
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 6f, NavMesh.AllAreas)) at = hit.position;
            if (shotRig != null) Object.Destroy(shotRig);
            shotRig = new GameObject("Region1ShotPoint");
            shotRig.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Down(spot - at)));
            GM.Player.RespawnAt(shotRig.transform);
            yield return BrainCommands.Wait(1f);
            if (bossShot)
            {
                // Side on, 13 m ahead, standing still (or half way into the updraft swell).
                Vector3 toward = Down(spot - at).normalized;
                Creature bull = GM.Spawner.SpawnBoss(at + toward * (which == "boss" ? 13f : 15f), Content.BullKiter, 1f);
                made.Add(bull);
                bull.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, toward) - toward * 0.6f);
                if (which == "boss") bull.enabled = false;
                else
                {
                    BrainCommands.PlaceBot(bull.transform.position + Vector3.right * 6f, Vector3.left);
                    float until = Time.time + 8f;
                    while (!bull.UpdraftTelling && Time.time < until) yield return null;
                    yield return BrainCommands.Wait(1f);
                    Time.timeScale = 0f;
                }
                yield return null;
                running = false;
                EditorApplication.update -= Tick;
                current = "-";
                yield break;
            }
            if (which == "chameleon")
            {
                // One lying still 7 m ahead of the camera, side on.
                ChameleonBehaviour.StayPut = true;
                Vector3 ahead = Down(spot - at).normalized;
                Creature ch = MakeChameleon(at + ahead * 11f, Vector3.Cross(Vector3.up, ahead));
                ch.enabled = true;
                yield return BrainCommands.Wait(1f);
            }
            if (which == "lookout")
            {
                Mod(herd.Members[0]).StartLookout();
                herd.NextLookout = Time.time + 999f;
            }
            else if (which == "lift")
            {
                Mod(herd.Members[0]).Lift(false);
                Mod(herd.Members[1]).Lift(false);
            }
            yield return BrainCommands.Wait(which == "lift" ? 5f : 3f);
            running = false;
            EditorApplication.update -= Tick;
            current = "-";
        }

        /// <summary>Removes the shot's creatures and puts the player back in the ship.</summary>
        public static string Release()
        {
            Finish(null);
            if (shotRig != null) Object.Destroy(shotRig);
            if (GM != null && GM.Player != null && GM.Ship != null) GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            return "released";
        }
    }
}
