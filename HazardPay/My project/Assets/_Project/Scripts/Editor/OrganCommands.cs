using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for T3 (organs, cut table, ship stock, selling).
    ///   exec HazardPay.EditorTools.OrganCommands.Rolls        (odds; no play mode needed)
    ///   exec HazardPay.EditorTools.OrganCommands.Modifiers    (night / variant / big raise the Rare+ rate)
    ///   exec HazardPay.EditorTools.OrganCommands.Run all      (play mode, landed: perfect, sloppy, roadkill, sell, table)
    ///   exec HazardPay.EditorTools.OrganCommands.Report
    ///   exec HazardPay.EditorTools.OrganCommands.Shot mid|reveal   (leaves a cut on screen for a gameshot), then .Release
    /// </summary>
    public static class OrganCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly List<string> results = new List<string>();
        private static IEnumerator routine;
        private static bool running;
        private static float deadline;

        // ---------- odds (pure) ----------

        private static float[] Rates(int n, bool night, bool variant, float size)
        {
            int unc = 0, rare = 0, epic = 0, leg = 0;
            for (int i = 1; i <= n; i++)
            {
                var list = Organs.Roll("Scuttler", size, variant, night, false, false, null, i * 7919 + 13, 1f);
                if (list.Any(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Uncommon)) unc++;
                if (list.Any(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Rare)) rare++;
                if (list.Any(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Epic)) epic++;
                if (list.Any(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Legendary)) leg++;
            }
            return new[] { unc / (float)n, rare / (float)n, epic / (float)n, leg / (float)n };
        }

        public static string Rolls()
        {
            float[] r = Rates(20000, false, false, 1f);
            bool leg = r[3] >= 0.0035f && r[3] <= 0.0065f, epic = Mathf.Abs(r[2] - 0.02f) < 0.006f, rare = Mathf.Abs(r[1] - 0.08f) < 0.015f, unc = Mathf.Abs(r[0] - 0.40f) < 0.03f;
            return $"{(leg && epic && rare && unc ? "PASS" : "FAIL")} Rolls over 20000: uncommon {r[0]:P1} (40), rare {r[1]:P1} (8), epic {r[2]:P1} (2), legendary {r[3]:P2} (0.35-0.65)";
        }

        public static string Modifiers()
        {
            float[] b = Rates(20000, false, false, 1f), n = Rates(20000, true, false, 1f), v = Rates(20000, false, true, 1f), big = Rates(20000, false, false, 1.3f);
            bool ok = n[1] > b[1] * 1.25f && v[1] > b[1] * 1.6f && big[1] > b[1] * 1.25f;
            // boss: always a legendary heart; roadkill: everything burst
            var boss = Organs.Roll("Burrow Mother", 1.4f, false, false, true, false, null, 5, 1f);
            bool heart = boss.Any(o => o.Def.Rarity == Rarity.Legendary);
            var road = Organs.Roll("Scuttler", 1f, false, false, false, true, null, 9, 1f);
            bool burst = road.All(o => o.Condition == OrganCondition.Burst && o.Value == 0);
            return $"{(ok && heart && burst ? "PASS" : "FAIL")} Modifiers: rare base {b[1]:P1}, night {n[1]:P1}, variant {v[1]:P1}, big {big[1]:P1}; boss heart {heart}; roadkill all burst {burst}";
        }

        // ---------- play-mode cuts ----------

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            results.Clear();
            var all = new List<IEnumerator> { Stand() };
            bool every = which == "all";
            HuntRecords.UseSlot(HuntRecords.TestSlot); // cuts are recorded: keep the player's Field Guide out of it
            HuntRecords.Clear();
            if (every || which == "blind") all.Add(Blind());
            if (every || which == "learned") all.Add(Learned());
            if (every || which == "patterns") all.Add(Patterns());
            if (every || which == "perfect") all.Add(Cut("CutPerfect", 0f, 1f, c => c.Slips == 0 && !c.Organs.Any(o => o.Condition != OrganCondition.Intact)));
            if (every || which == "sloppy") all.Add(Cut("CutSloppy", 0.05f, -1f, c => c.Slips == 1 && c.Organs.Any(o => o.Condition != OrganCondition.Intact)));
            if (every || which == "roadkill") all.Add(Roadkill());
            if (every || which == "sell") all.Add(Sell());
            if (every || which == "table") all.Add(Table());
            if (every || which == "orbit" || which == "cinematic" || which == "cap") { if (every || which != "cap") all.Add(Orbit()); if (every || which == "cinematic") all.Add(Cinematic()); if (every || which == "cap") all.Add(Cap()); }
            routine = Chain(all);
            running = true;
            deadline = Time.realtimeSinceStartup + 240f;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return "started (OrganCommands.Report for the result)";
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? "running..." : "done");
            foreach (string r in results) sb.AppendLine(r);
            return sb.ToString();
        }

        public static string Release()
        {
            if (CutView.Current != null) UnityEngine.Object.Destroy(CutView.Current.gameObject);
            return "closed";
        }

        public static string Shot(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            results.Clear();
            routine = Chain(new List<IEnumerator> { Stand(), ShotRoutine(which) });
            running = true;
            deadline = Time.realtimeSinceStartup + 120f;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return "cut starting: wait 6-8 s, then gameshot; OrganCommands.Release when done";
        }

        private static IEnumerator ShotRoutine(string which)
        {
            Carcass c = Kill();
            if (c == null) { results.Add("FAIL no carcass"); yield break; }
            yield return null;
            CutView v = CutView.Begin(c);
            if (v == null) { results.Add("FAIL cut did not start"); yield break; }
            v.ScriptedOffset = 0.015f; v.ScriptedSide = -1f; v.SpeedScale = 3f;
            if (which == "mid") v.PauseAt = 0.55f; else v.HoldReveal = true;
        }

        private class CutResult { public List<OrganInstance> Organs; public int Slips; public bool Done; public float Progress, Length; }

        private static IEnumerator Stand()
        {
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("0,0.1,-36");
            PlaytestCommands.LookAt("0,0.1,-20");
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static Carcass Kill(Data.CreatureData data = null)
        {
            Vector3 pos = GM.Player.transform.position + Vector3.forward * 4f;
            Creature c = GM.Spawner.SpawnAt(data != null ? data : Content.Scuttler, pos, false, false, false, CreatureVariant.Normal);
            if (c == null) return null;
            c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            Carcass car = Carcass.All.LastOrDefault();
            if (car != null) { Array.Clear(car.ZoneHits, 0, car.ZoneHits.Length); car.Seed = 4242; }
            return car;
        }

        private static IEnumerator Cut(string name, float offset, float side, Func<CutResult, bool> check)
        {
            Carcass c = Kill();
            if (c == null) { results.Add($"FAIL {name}: could not make a carcass"); yield break; }
            yield return null;
            CutView v = CutView.Begin(c);
            if (v == null) { results.Add($"FAIL {name}: cut did not start"); yield break; }
            v.ScriptedOffset = offset; v.ScriptedSide = side; v.SpeedScale = 4f;
            var res = new CutResult { Organs = v.Organs };
            float start = Time.realtimeSinceStartup;
            while (v != null && Time.realtimeSinceStartup - start < 50f)
            {
                res.Slips = v.Slips; res.Done = v.Done; res.Progress = v.Progress; res.Length = v.Length;
                yield return null;
            }
            bool finished = c == null || c.Cut;
            bool ok = finished && check(res);
            results.Add($"{(ok ? "PASS" : "FAIL")}  {name}: {res.Organs.Count} organs, intact {res.Organs.Count(o => o.Condition == OrganCondition.Intact)}, nicked {res.Organs.Count(o => o.Condition == OrganCondition.Nicked)}, burst {res.Organs.Count(o => o.Condition == OrganCondition.Burst)}, tears {res.Slips}, finished {finished}, knife at {res.Progress:0.000} of {res.Length:0.000} m");
        }

        // ---------- N8: each species' cut ----------

        private static IEnumerator Blind()
        {
            HuntRecords.Clear();
            HuntRecords.NoteCut("Kiter", Clean("Kiter"));
            HuntRecords.NoteCut("Kiter", Clean("Kiter")); // two clean cuts: not yet
            Carcass c = Kill(Content.Kiter);
            if (c == null) { results.Add("FAIL Blind: no carcass"); yield break; }
            yield return null;
            CutView v = CutView.Begin(c);
            if (v == null) { results.Add("FAIL Blind: cut did not start"); yield break; }
            yield return null;
            bool ok = v.VisibleDots > 5 && v.Marks == 2 * v.Strokes;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Blind: at {HuntRecords.CleanCuts("Kiter")} clean cuts the line is there: {v.VisibleDots} beads, start/end marks {v.Marks}");
            UnityEngine.Object.Destroy(v.gameObject);
            UnityEngine.Object.Destroy(c.gameObject);
            yield return null;
        }

        private static List<OrganInstance> Clean(string species) =>
            new List<OrganInstance> { new OrganInstance { Def = Organs.For(species)[0], Size = 1f, Value = 15, Condition = OrganCondition.Intact, Pos = 0.5f } };

        private static IEnumerator Learned()
        {
            HuntRecords.Clear();
            ShipPA.Spoken.Clear();
            int real = 0;
            for (int i = 0; i < 3; i++)
            {
                yield return PerfectCut(Content.Kiter, ok => { if (ok) real++; });
                if (i < 2 && HuntRecords.CutLearned("Kiter")) { results.Add("FAIL Learned: learned too early"); yield break; }
            }
            yield return TestRun.Wait(12f); // the PA says queued lines 5 s apart, and a new run drops the ones still waiting
            // A run reset: everything a run holds goes; the Field Guide is read back from disk.
            Deeds.Reset();
            ShipStock.Clear();
            Recipes.Reset();
            HuntRecords.Load();
            int said = ShipPA.Spoken.Count(l => l.Contains("Field Guide"));
            Carcass c = Kill(Content.Kiter);
            yield return null;
            CutView v = c != null ? CutView.Begin(c) : null;
            if (v == null) { results.Add("FAIL Learned: cut did not start"); yield break; }
            yield return null;
            bool ok2 = real == 3 && HuntRecords.CleanCuts("Kiter") == 3 && v.VisibleDots > 5 && said == 1;
            results.Add($"{(ok2 ? "PASS" : "FAIL")}  Learned: {real} perfect Kiter cuts counted {HuntRecords.CleanCuts("Kiter")} clean; kept after a run reset ({v.VisibleDots} beads); Mr. Wick said it {said} time(s)");
            UnityEngine.Object.Destroy(v.gameObject);
            UnityEngine.Object.Destroy(c.gameObject);
            yield return null;
        }

        /// <summary>A scripted cut exactly on the line; true if it finished with nothing nicked.</summary>
        private static IEnumerator PerfectCut(Data.CreatureData data, Action<bool> done)
        {
            Carcass c = Kill(data);
            if (c == null) { done(false); yield break; }
            yield return null;
            CutView v = CutView.Begin(c);
            if (v == null) { done(false); yield break; }
            v.ScriptedOffset = 0f; v.SpeedScale = 4f;
            List<OrganInstance> organs = v.Organs;
            int slips = 0;
            float start = Time.realtimeSinceStartup;
            while (v != null && Time.realtimeSinceStartup - start < 40f) { slips = v.Slips; yield return null; }
            bool finished = c == null || c.Cut;
            done(finished && slips == 0 && organs.All(o => o.Condition == OrganCondition.Intact));
            if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            yield return null;
        }

        private static IEnumerator Patterns()
        {
            string[] species = { "Scuttler", "Kiter", "Chameleon", "Bull Kiter", "Rustback", "Siphon", "Pipe Lurker", "Stalker" };
            var shapes = species.Select(s => string.Join("|", Organs.PatternFor(s).Strokes.Select(l => string.Join(" ", l.Select(p => p.ToString("0.00")))))).ToList();
            bool differ = shapes.Distinct().Count() == species.Length;
            bool sized = species.All(s => Organs.PatternFor(s).Segments >= 3 && Organs.PatternFor(s).Segments <= 5);
            bool two = Organs.PatternFor("Bull Kiter").Strokes.Length == 2 && Organs.PatternFor("Kiter").Strokes.Length == 1;
            // Every new shape can be cut without harm, the two-part one included.
            string cuttable = "";
            bool all = true;
            foreach (Data.CreatureData data in new[] { Content.Chameleon, Content.BullKiter, Content.Rustback })
            {
                bool clean = false;
                yield return PerfectCut(data, ok => clean = ok);
                all &= clean;
                cuttable += $" {data.displayName} {clean};";
            }
            results.Add($"{(differ && sized && two && all ? "PASS" : "FAIL")}  Patterns: {species.Length} species all different {differ}, 3-5 segments {sized}, Bull Kiter is two cuts {two}; scripted perfect:{cuttable}");
        }

        private static IEnumerator Roadkill()
        {
            Carcass c = Kill();
            if (c == null) { results.Add("FAIL Roadkill: no carcass"); yield break; }
            c.Roadkill = true;
            bool ok = c.Organs.Count > 0 && c.Organs.All(o => o.Condition == OrganCondition.Burst && o.Value == 0);
            results.Add($"{(ok ? "PASS" : "FAIL")}  Roadkill: {c.Organs.Count} organs all burst");
        }

        private static IEnumerator Sell()
        {
            ShipStock.Clear();
            var def = Organs.For("Scuttler");
            foreach (OrganDef d in def) ShipStock.Add(new OrganInstance { Def = d, Size = 1f, Value = d.BaseValue, Condition = OrganCondition.Intact });
            int stock = ShipStock.TotalValue;
            int credits = GM.Credits;
            int carried = GM.Player.Inventory.SellableValue;
            int cargo = WorldItem.SellableInside(GM.Ship).Sum(w => w.Value);
            bool did = DepositChute.Instance != null && DepositChute.Instance.Interact(GM.Player);
            yield return null;
            int expect = stock + carried + cargo;
            bool ok = did && GM.Credits - credits == expect && ShipStock.Count == 0;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Sell: stock {stock} -> credits +{GM.Credits - credits} (expected {expect}), stock left {ShipStock.Count}");

            // whole carcass pays 30% of an average roll
            int whole = Organs.WholeCarcassValue("Scuttler", 1f, false, false, false), avg = Mathf.RoundToInt(Organs.ExpectedValue(1f, false, false));
            bool ok30 = whole > 0 && Mathf.Abs(whole - avg * 0.3f) <= 1.01f;
            results.Add($"{(ok30 ? "PASS" : "FAIL")}  Whole carcass pays {whole} (30% of {avg})");
        }

        private static IEnumerator Table()
        {
            CutTable t = CutTable.Instance;
            if (t == null) { results.Add("FAIL Table: none built"); yield break; }
            Carcass c = Kill();
            if (c == null) { results.Add("FAIL Table: no carcass"); yield break; }
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>()) rb.position += t.BodySpot + Vector3.up * 0.4f - c.transform.position;
            c.transform.position = t.BodySpot + Vector3.up * 0.4f;
            float until = Time.realtimeSinceStartup + 4f;
            while (t.Seated != c && Time.realtimeSinceStartup < until) yield return null;
            bool ok = t.Seated == c && t.Target() == c;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Table: carcass snapped on and is the cut target");
            UnityEngine.Object.Destroy(c.gameObject);
        }


        // ---------- N3: bodies kept in the hold ----------

        private static readonly List<Carcass> aboardBodies = new List<Carcass>();

        /// <summary>Puts a fresh body down on the hold floor at slot <paramref name="slot"/> of a grid, as if it had been dropped there.</summary>
        private static Carcass BodyInHold(int slot)
        {
            Bounds b = GM.Ship.Interior;
            Carcass c = Kill();
            if (c == null) return null;
            float x = b.center.x + ((slot % 4) - 1.5f) * 1.5f, z = b.center.z - 3f + (slot / 4) * 1.6f;
            float floor = Physics.Raycast(new Vector3(x, b.max.y - 0.3f, z), Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : b.min.y;
            Vector3 to = new Vector3(x, floor + 0.35f, z);
            Vector3 d = to - c.transform.position;
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>()) rb.position += d;
            c.transform.position = to;
            Physics.SyncTransforms();
            c.OnPutDown(GM.Player);
            c.ServerOnReleased(HazardPay.Networking.Net.LocalId); // the host's side of letting go (the hold rule lives there since S1)
            return c;
        }

        private static IEnumerator Orbit()
        {
            yield return Stand();
            Vector3 hold = GM.Ship.Interior.center;
            aboardBodies.Clear();
            for (int i = 0; i < 3; i++) { Carcass c = BodyInHold(i); if (c != null) aboardBodies.Add(c); else results.Add($"note: body {i} not made: player at {GM.Player.transform.position}, spawner {GM.Spawner != null}, carcasses {Carcass.All.Count}"); yield return null; }
            Carcass outside = Kill(); // 4 m ahead of where the player stood in the world... place it far outside the ship
            if (outside != null)
            {
                Vector3 to = new Vector3(0f, 0.5f, -60f);
                Vector3 d = to - outside.transform.position;
                foreach (Rigidbody rb in outside.GetComponentsInChildren<Rigidbody>()) rb.position += d;
                outside.transform.position = to;
            }
            yield return TestRun.Wait(0.1f);
            int n = aboardBodies.Count;
            GM.Player.transform.position = new Vector3(GM.Ship.Interior.center.x, GM.Ship.Interior.min.y + 1.4f, GM.Ship.Interior.center.z - 6f);
            Physics.SyncTransforms();
            GM.LaunchNow();
            ShipCinematic.Skip();
            float until = Time.realtimeSinceStartup + 5f;
            while (GM.State != RunState.Orbit && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(2f);
            bool orbit = GM.State == RunState.Orbit;
            bool kept = n == 3 && aboardBodies.All(c => c != null && c.InHold);
            bool still = aboardBodies.All(c => c != null && c.transform.position.y > GM.Ship.Interior.min.y - 0.2f);
            bool gone = outside == null || outside.gameObject == null;
            // the table and the sale work up here
            string tableNote = "";
            bool table = false, sale = false;
            CutTable t = CutTable.Instance;
            Carcass pick = aboardBodies.FirstOrDefault(c => c != null);
            if (t != null && pick != null)
            {
                Vector3 to = t.BodySpot + Vector3.up * 0.4f;
                Vector3 d = to - pick.transform.position;
                foreach (Rigidbody rb in pick.GetComponentsInChildren<Rigidbody>()) rb.position += d;
                pick.transform.position = to;
                float u2 = Time.realtimeSinceStartup + 4f;
                while (t.Seated != pick && Time.realtimeSinceStartup < u2) yield return null;
                table = t.Seated == pick && t.Target() == pick;
                tableNote = $"seated {t.Seated == pick}";
            }
            ShipStock.Clear();
            foreach (OrganDef def in Organs.For("Scuttler")) ShipStock.Add(new OrganInstance { Def = def, Size = 1f, Value = def.BaseValue, Condition = OrganCondition.Intact });
            int stock = ShipStock.TotalValue, credits = GM.Credits;
            bool did = DepositChute.Instance != null && DepositChute.Instance.Interact(GM.Player);
            yield return null;
            sale = did && stock > 0 && ShipStock.Count == 0 && GM.Credits - credits >= stock;
            bool ok = orbit && kept && still && gone && table && sale;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Orbit: state {GM.State}; {n} bodies in the hold kept {kept}, on the floor {still}; the one outside swept {gone}; cut table {table} ({tableNote}); stock sold in orbit {sale} (+{GM.Credits - credits})");
        }

        private static IEnumerator Cinematic()
        {
            if (GM.State != RunState.Orbit) { results.Add("FAIL Cinematic: not in orbit (run Orbit first)"); yield break; }
            var bodies = aboardBodies.Where(c => c != null).ToList();
            var before = bodies.Select(c => c.transform.position).ToList();
            GM.Land();
            yield return TestRun.Wait(0.4f);
            bool playing = ShipCinematic.Playing;
            float lifted = bodies.Count > 0 ? bodies.Max(c => c.transform.position.y - before[bodies.IndexOf(c)].y) : 0f;
            float until = Time.realtimeSinceStartup + 30f;
            Vector3 pMid = bodies.Count > 0 ? bodies[0].transform.position : Vector3.zero, shipMid = GM.Ship.transform.position;
            while (ShipCinematic.Playing && Time.realtimeSinceStartup < until) yield return null;
            Vector3 pEnd = bodies.Count > 0 ? bodies[0].transform.position : Vector3.zero, shipEnd = GM.Ship.transform.position;
            results.Add($"note: body0 before {before[0]} mid {pMid} end {pEnd}; ship mid {shipMid} end {shipEnd}");
            yield return TestRun.Wait(1.5f);
            float worst = 0f;
            for (int i = 0; i < bodies.Count; i++) worst = Mathf.Max(worst, bodies[i] == null ? 99f : Vector3.Distance(bodies[i].transform.position, before[i]));
            bool dynamic = bodies.All(c => c != null && ((CutTable.Instance != null && CutTable.Instance.Seated == c) || c.GetComponentsInChildren<Rigidbody>().Any(r => !r.isKinematic)));
            bool inHold = bodies.All(c => c != null && c.InHold);
            string per = string.Join("; ", bodies.Select((c, i) => c == null ? "null" : $"{Vector3.Distance(c.transform.position, before[i]):0.0} m kin={c.GetComponentsInChildren<Rigidbody>().Count(r => r.isKinematic)}/{c.GetComponentsInChildren<Rigidbody>().Length} parent={(c.transform.parent == null ? "none" : c.transform.parent.name)} hold={c.InHold} seated={(CutTable.Instance != null && CutTable.Instance.Seated == c)}"));
            bool ok = playing && lifted > 10f && worst < 0.6f && dynamic && inHold && GM.State == RunState.Landed;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Cinematic: landing playing {playing}, bodies rode {lifted:0} m up with the ship, back within {worst:0.00} m of where they lay, physics back on {dynamic}, still in the hold {inHold} [{per}]");
        }

        private static IEnumerator Cap()
        {
            yield return Stand();
            Carcass.DestroyAll();
            Vector3 hold = GM.Ship.Interior.center;
            Carcass.FullWarnedAt = -1f;
            var list = new List<Carcass>();
            for (int i = 0; i < 13; i++)
            {
                if (i == 12) Carcass.FullWarnedAt = -1f;
                Carcass c = BodyInHold(i);
                if (c != null) list.Add(c);
                yield return TestRun.Wait(0.1f);
            }
            bool warned = Carcass.FullWarnedAt > 0f;
            int inHold = Carcass.Aboard().Count;
            Carcass.DestroyAll(true);
            yield return null;
            int left = Carcass.All.Count(c => c != null);
            bool thirteenthGone = list.Count == 13 && (list[12] == null);
            bool firstKept = list.Count == 13 && list[0] != null;
            bool ok = list.Count == 13 && warned && left == Carcass.MaxAboard && thirteenthGone && firstKept;
            results.Add($"{(ok ? "PASS" : "FAIL")}  Cap: {list.Count} made, {inHold} in the hold, Mr. Wick warned on the 13th {warned}; after the sweep {left} left (max {Carcass.MaxAboard}), the 13th gone {thirteenthGone}, the first kept {firstKept}");
        }
        // ---------- plumbing (as CarryCommands) ----------

        private static IEnumerator Chain(List<IEnumerator> list)
        {
            foreach (IEnumerator test in list)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(test);
                while (stack.Count > 0)
                {
                    bool more;
                    try { more = stack.Peek().MoveNext(); }
                    catch (Exception e) { results.Add($"FAIL exception {e.GetType().Name}: {e.Message}"); Debug.LogException(e); stack.Clear(); break; }
                    if (!more) { stack.Pop(); continue; }
                    if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
                    yield return null;
                }
            }
        }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || GM == null) { Finish("aborted: Play mode ended"); return; }
            if (Time.realtimeSinceStartup > deadline) { Finish("FAIL timeout"); return; }
            try { if (!routine.MoveNext()) Finish(null); }
            catch (Exception e) { results.Add($"FAIL exception {e.GetType().Name}: {e.Message}"); Debug.LogException(e); Finish(null); }
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= Tick;
            if (note != null) results.Add(note);
            HuntRecords.UseSlot(null);
            running = false;
        }
    }
}
