using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Rendering Plant 3 v2 tests (docs/DESIGN-V2.md 5.7), through the ClaudeBridge:
    ///   exec HazardPay.EditorTools.PlantCommands.PlantGenTest 200        (pure generator, no Play mode needed; "200 4" = crew of 4)
    ///   exec HazardPay.EditorTools.PlantCommands.BuildSeed 7             (Play mode: build that plant, stand in the lobby)
    ///   exec HazardPay.EditorTools.PlantCommands.Goto VatHall            (Play mode: stand in a room's doorway, looking in; "Tier2", "Nest", "Stairs:1"...)
    ///   exec HazardPay.EditorTools.PlantCommands.Scan 1,2,3,4,5          (Play mode: build each seed and run the level scans inside)
    /// </summary>
    public static class PlantCommands
    {
        private static GameManager GM => GameManager.Instance;

        public static string PlantGenTest(string arg)
        {
            string[] a = (arg ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            int n = a.Length > 0 ? int.Parse(a[0]) : 200;
            int crew = a.Length > 1 ? int.Parse(a[1]) : 1;
            var layouts = new List<PlantLayout>();
            var reasons = new Dictionary<string, int>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int seed = 1; seed <= n; seed++)
            {
                PlantLayout l = PlantGen.Generate(seed, crew);
                layouts.Add(l);
                foreach (string f in l.Failures.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    string k = new string(f.TakeWhile(char.IsLetter).ToArray());
                    reasons[k] = reasons.TryGetValue(k, out int c) ? c + 1 : 1;
                }
            }
            sw.Stop();
            int valid = layouts.Count(l => PlantGen.Validate(l, crew) == null);
            double t1 = 0, t2 = 0, t3 = 0, total = 0;
            foreach (PlantLayout l in layouts)
            {
                int[] v = l.TierValue();
                double sum = v[1] + v[2] + v[3];
                t1 += v[1] / sum;
                t2 += v[2] / sum;
                t3 += v[3] / sum;
                total += sum;
            }
            PlantLayout fixedLayout = PlantGen.FixedLayout(1, crew);
            var sb = new StringBuilder();
            sb.AppendLine($"PlantGenTest {n} seeds, crew {crew} ({sw.ElapsedMilliseconds} ms)");
            sb.AppendLine($"valid {valid}/{n} ({100.0 * valid / n:0}%), fallbacks {layouts.Count(l => l.Fallback)}, tries avg {layouts.Average(l => l.Attempts):0.0} max {layouts.Max(l => l.Attempts)}");
            sb.AppendLine($"critical path (s at {PlantGen.RunSpeed} m/s): min {layouts.Min(l => l.CriticalSeconds):0.0} avg {layouts.Average(l => l.CriticalSeconds):0.0} max {layouts.Max(l => l.CriticalSeconds):0.0}" +
                          $" | at sprint 7.5 m/s: avg {layouts.Average(l => l.CriticalMetres) / 7.5f:0.0}");
            sb.AppendLine($"rooms min {layouts.Min(l => l.RoomCount)} max {layouts.Max(l => l.RoomCount)} | with >= 1 loop {100.0 * layouts.Count(l => l.Loops > 0) / n:0}%");
            sb.AppendLine($"tier value split avg T1 {100 * t1 / n:0}% / T2 {100 * t2 / n:0}% / T3 {100 * t3 / n:0}% | plant value avg {total / n:0} cr");
            sb.AppendLine($"reroll reasons: {string.Join(", ", reasons.Select(kv => kv.Key + "=" + kv.Value))}");
            sb.AppendLine($"fixed fallback: {PlantGen.Validate(fixedLayout, crew) ?? "valid"}, {fixedLayout.CriticalSeconds:0.0} s, {fixedLayout.RoomCount} rooms");
            return sb.ToString();
        }

        /// <summary>One layout in full (rooms, loot, exits).</summary>
        public static string Describe(string seed) => PlantGen.Generate(int.Parse(seed), 1).Describe();

        public static string BuildSeed(string seed)
        {
            if (!Features.RenderingPlant) return "SKIPPED: the Rendering Plant is switched off (Features.RenderingPlant, docs/HUNTING.md)";
            if (GM == null) return "error: needs Play mode";
            if (GM.State != RunState.Landed) PlaytestCommands.BeginAndLand();
            int s = int.Parse(seed);
            WorldBuilder.RebuildInterior(s);
            GM.Spawner.BeginDay(); // re-fill the sites for the new rooms
            PlantDoor.Teleport(GM.Player, WorldBuilder.PlantLobbyPoint, WorldBuilder.PlantLobbyForward);
            Physics.SyncTransforms();
            PlantLayout l = WorldBuilder.PlantLayout;
            return $"built seed {s}: {l.RoomCount} rooms ({l.Rooms.Count} pieces), {l.Loops} loops, critical {l.CriticalSeconds:0.0} s, " +
                   $"fallback={l.Fallback}, navmesh unreachable rooms={WorldBuilder.PlantNavmeshFailures()}, vignette anchors={WorldBuilder.PlantVignettes.Count}, " +
                   $"items={WorldItem.All.Count(i => i != null && i.transform.position.x > 280f)}";
        }

        /// <summary>"VatHall", "Nest", "Tier2", "Stairs:1" (second stairwell): stand just inside the room's entry, looking at its middle.</summary>
        public static string Goto(string what)
        {
            if (!Features.RenderingPlant) return "SKIPPED: the Rendering Plant is switched off (Features.RenderingPlant, docs/HUNTING.md)";
            if (GM == null || WorldBuilder.PlantLayout == null) return "error: build a plant first";
            if (what == "FireExit" || what == "FireExitOutside")
            {
                Transform exitDoor = what == "FireExit"
                    ? Object.FindAnyObjectByType<FireExit>()?.transform
                    : Object.FindAnyObjectByType<FireExitOutside>()?.transform;
                if (exitDoor == null) return "error: no fire exit";
                Vector3 front = exitDoor.forward;
                Vector3 at = exitDoor.position + front * 4.5f;
                at.y = exitDoor.position.y + 0.1f;
                PlantDoor.Teleport(GM.Player, at, -front);
                return $"facing {what} at {exitDoor.position}";
            }
            string[] parts = what.Split(':');
            int index = parts.Length > 1 ? int.Parse(parts[1]) : 0;
            var rooms = WorldBuilder.PlantRooms();
            var matches = rooms.Where(r => parts[0].StartsWith("Tier") ? r.tier.ToString() == parts[0].Substring(4) && r.kind != PlantRoomKind.Corridor && r.kind != PlantRoomKind.Stairs
                : r.kind.ToString() == parts[0]).ToList();
            if (matches.Count <= index) return "error: no such room";
            var room = matches[index];
            PlantRoom pr = WorldBuilder.PlantLayout.Rooms[rooms.IndexOf(room)];
            Vector3 eye;
            if (pr.Kind == PlantRoomKind.Stairs)
            {
                Vector3 down = pr.Dir == PlantSide.North ? Vector3.forward : pr.Dir == PlantSide.South ? Vector3.back : pr.Dir == PlantSide.East ? Vector3.right : Vector3.left;
                eye = room.centre - down * 6.5f;
                PlantDoor.Teleport(GM.Player, eye + Vector3.up * 0.1f, down);
                return $"at the top of stairs {index} ({room.centre})";
            }
            PlantLink entry = WorldBuilder.PlantLayout.Links[pr.EntryLink >= 0 ? pr.EntryLink : pr.Links[0]];
            Vector3 door = new Vector3(entry.PX, 0f, entry.PZ);
            Vector3 centreGrid = new Vector3(pr.CentreX, 0f, pr.CentreZ);
            Vector3 inward = (centreGrid - door);
            inward = Mathf.Abs(inward.x) > Mathf.Abs(inward.z) ? new Vector3(Mathf.Sign(inward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(inward.z));
            eye = room.centre + (door - centreGrid) + inward * 1.0f;
            eye.y = room.centre.y + 0.1f;
            Vector3 look = room.centre - eye;
            look.y = 0f;
            PlantDoor.Teleport(GM.Player, eye, look);
            return $"in {pr.Kind} (tier {pr.Tier}) at {eye}";
        }

        /// <summary>Builds each seed and runs StuckScan (per tier), OverlapScan, ZFightScan and TextScan, counting what's inside the plant.</summary>
        public static string Scan(string seeds)
        {
            if (!Features.RenderingPlant) return "SKIPPED: the Rendering Plant is switched off (Features.RenderingPlant, docs/HUNTING.md)";
            if (GM == null) return "error: needs Play mode";
            var sb = new StringBuilder();
            foreach (string part in (seeds ?? "1,2,3,4,5").Split(new[] { ',', ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int seed = int.Parse(part.Trim());
                BuildSeed(seed.ToString());
                GM.Spawner.enabled = false; // no refills while the scans walk around
                PlaytestCommands.ClearCreatures();
                Physics.SyncTransforms();
                sb.AppendLine($"== seed {seed}: {WorldBuilder.PlantLayout.RoomCount} rooms, critical {WorldBuilder.PlantLayout.CriticalSeconds:0.0} s, navmesh unreachable {WorldBuilder.PlantNavmeshFailures()}");

                // StuckScan samples around InteriorSite.Centre: point it at each room in turn.
                SiteInfo site = WorldBuilder.InteriorSite;
                Vector3 keepCentre = site.Centre;
                int clean = 0, wall = 0, low = 0, snag = 0;
                var culprits = new List<string>();
                foreach (var room in WorldBuilder.PlantRooms())
                {
                    if (room.kind == PlantRoomKind.Corridor) continue;
                    site.Centre = room.centre + (room.kind == PlantRoomKind.Stairs ? Vector3.down * 2f : Vector3.zero);
                    string r = PlaytestCommands.StuckScan("40 interior");
                    Match m = Regex.Match(r, @"clean=(\d+) wall=(\d+) low-ledge=(\d+) SNAG=(\d+)");
                    if (!m.Success) continue;
                    clean += int.Parse(m.Groups[1].Value);
                    wall += int.Parse(m.Groups[2].Value);
                    low += int.Parse(m.Groups[3].Value);
                    int sn = int.Parse(m.Groups[4].Value);
                    snag += sn;
                    if (sn > 0 || int.Parse(m.Groups[3].Value) > 0)
                        culprits.Add($"{room.kind}: " + string.Join(" / ", r.Split('\n').Skip(1).Take(3).Select(x => x.Trim())));
                }
                site.Centre = keepCentre;
                sb.AppendLine($"  StuckScan: clean={clean} wall={wall} low-ledge={low} SNAG={snag}");
                foreach (string c in culprits.Take(6)) sb.AppendLine("    " + c);

                string overlap = PlaytestCommands.OverlapScan();
                int overlapInside = overlap.Split('\n').Count(line => Inside(line, @"@ \((-?[\d.]+),"));
                sb.AppendLine($"  OverlapScan: {overlap.Split('\n')[0].Trim()} (inside the plant: {overlapInside})");
                foreach (string line in overlap.Split('\n').Where(line => Inside(line, @"@ \((-?[\d.]+),")).Take(4)) sb.AppendLine("    " + line.Trim());

                string z = PlaytestCommands.ZFightScan();
                var zInside = z.Split('\n').Where(line => Inside(line, @" at \((-?[\d.]+),")).ToList();
                int loose = zInside.Count(x => x.Contains("Item_"));
                sb.AppendLine($"  ZFightScan: {z.Split('\n')[0].Trim()} (inside the plant: {zInside.Count}, loose loot touching: {loose})");
                foreach (string line in zInside.Where(x => !x.Contains("Item_")).Take(8)) sb.AppendLine("    " + line.Trim());

                string t = PlaytestCommands.TextScan();
                sb.AppendLine($"  TextScan: {t.Split('\n')[0].Trim()}");
                foreach (string line in t.Split('\n').Skip(1).Where(x => x.Trim().Length > 0).Take(4)) sb.AppendLine("    " + line.Trim());
            }
            GM.Spawner.enabled = true;
            PlantDoor.Teleport(GM.Player, WorldBuilder.PlantLobbyPoint, WorldBuilder.PlantLobbyForward);
            return sb.ToString();
        }

        /// <summary>Uses the fire exit the way a player would: lift the bar, go out, come back in through the yard door.</summary>
        public static string FireExitTest()
        {
            if (!Features.RenderingPlant) return "SKIPPED: the Rendering Plant is switched off (Features.RenderingPlant, docs/HUNTING.md)";
            if (GM == null) return "error: needs Play mode";
            var inside = Object.FindAnyObjectByType<FireExit>();
            var outside = Object.FindAnyObjectByType<FireExitOutside>();
            if (inside == null || outside == null) return "error: no fire exit";
            var sb = new StringBuilder();
            sb.AppendLine($"outside door before: allowed={outside.Describe(GM.Player).Allowed} ({outside.Describe(GM.Player).Reason})");
            sb.AppendLine($"inside: {inside.Describe(GM.Player).Action} hold={inside.Describe(GM.Player).HoldSeconds}");
            inside.Interact(GM.Player); // lifts the bar
            sb.AppendLine($"after lifting the bar: on={inside.On}, inside says '{inside.Describe(GM.Player).Action}', outside allowed={outside.Describe(GM.Player).Allowed}");
            inside.Interact(GM.Player);
            Vector3 p = GM.Player.transform.position;
            sb.AppendLine($"went out: player at {p} (indoors={p.x > WorldBuilder.InteriorOrigin.x - 20f}), site={Sites.At(p)?.Name}");
            outside.Interact(GM.Player);
            p = GM.Player.transform.position;
            sb.AppendLine($"came back in: player at {p} (indoors={p.x > WorldBuilder.InteriorOrigin.x - 20f})");
            return sb.ToString();
        }

        private static bool Inside(string line, string pattern)
        {
            Match m = Regex.Match(line, pattern);
            return m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && x > 280f;
        }
    }
}
