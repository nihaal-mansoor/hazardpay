using System;
using System.Collections;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Tests for the map shell (docs/BUILD-PLAN.md T7): land chunks, regions, gates, NavMesh, spawning, walking and driving.
    ///   exec HazardPay.EditorTools.PlaytestCommands.BeginAndLand      (first, in Play mode)
    ///   exec HazardPay.EditorTools.MapCommands.Run all                (Build Regions Gates NavMesh Streaming Spawn Walk)
    ///   exec HazardPay.EditorTools.MapCommands.Drive                  (starts the drive to the closed gate: about 40 s)
    ///   exec HazardPay.EditorTools.MapCommands.DriveReport            (its result)
    ///   exec HazardPay.EditorTools.MapCommands.Unlock 2               (test hook: unlock a region and open its gate now)
    /// </summary>
    public static class MapCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static string P(bool ok) => ok ? "PASS" : "FAIL";

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            bool all = string.IsNullOrEmpty(which) || which == "all";
            var sb = new StringBuilder();
            if (all || which == "Build") sb.AppendLine(Build());
            if (all || which == "Regions") sb.AppendLine(RegionsTest());
            if (all || which == "Gates") sb.AppendLine(Gates());
            if (all || which == "NavMesh") sb.AppendLine(Nav());
            if (all || which == "Streaming") sb.AppendLine(Streaming());
            if (all || which == "Spawn") sb.AppendLine(Spawn());
            if (all || which == "Walk") sb.AppendLine(Walk());
            if (all || which == "Bloomfen") sb.AppendLine(Bloomfen());
            if (all || which == "BloomfenGates") sb.AppendLine(BloomfenGates());
            if (all || which == "BloomfenNav") sb.AppendLine(BloomfenNav()); // last: it unlocks Region 2 and bakes it
            return sb.ToString().TrimEnd();
        }

        public static string Build()
        {
            var sb = new StringBuilder();
            float total = WorldBuilder.BuildMs / 1000f;
            sb.AppendLine($"{P(total < 6f)} world build {total:0.0} s total (target < 6): land {Land.BuildMs:0} ms ({Land.ChunkCount} chunks, {Land.Triangles} LOD1 triangles, highest {Land.MaxHeight:0.0} m), navmesh {WorldBuilder.NavBuildMs:0} ms, flora {WorldBuilder.FloraMs:0} ms ({WorldBuilder.FloraCount} instances)");
            return sb.ToString().TrimEnd();
        }

        public static string RegionsTest()
        {
            var sb = new StringBuilder();
            Vector3 ship = WorldBuilder.ShipCenter;
            (string name, Vector3 p, int want)[] samples =
            {
                ("ship", ship, 1),
                ("crater pad", WorldBuilder.PadCenter, 1),
                ("east, inside", ship + new Vector3(200f, 0f, 0f), 1),
                ("west, inside", ship + new Vector3(-200f, 0f, 0f), 1),
                ("north, inside", ship + new Vector3(0f, 0f, 190f), 1),
                ("south, inside", ship + new Vector3(0f, 0f, -190f), 1),
                ("just past the ridge", ship + new Vector3(222f, 0f, 0f), 0),
                ("Bloomfen, middle", ship + new Vector3(400f, 0f, 0f), 2),
                ("Bloomfen, north side", ship + new Vector3(400f, 0f, 150f), 2),
                ("Bloomfen, south side", ship + new Vector3(400f, 0f, -150f), 2),
                ("Bloomfen, far east", ship + new Vector3(560f, 0f, 0f), 2),
                ("past Bloomfen's ridge", ship + new Vector3(590f, 0f, 0f), 0),
                ("The Ribs (not built yet)", Regions.Get(3).Centre.x * Vector3.right + Regions.Get(3).Centre.y * Vector3.forward, 0),
                ("far north", ship + new Vector3(0f, 0f, 600f), 0),
                ("corner of the square", ship + new Vector3(200f, 0f, 200f), 0),
            };
            int bad = 0;
            foreach (var s in samples)
            {
                int got = Regions.At(s.p);
                if (got != s.want) { bad++; sb.AppendLine($"  {s.name}: got {got}, wanted {s.want}"); }
            }
            bool data = Regions.All.Length == 5 && Regions.Get(2).Name == "Bloomfen" && Mathf.Approximately(Regions.Get(5).ValueTier, 8f)
                && Regions.IsUnlocked(1) && !Regions.IsUnlocked(2) && Regions.Get(1).Built && Regions.Get(2).Built && !Regions.Get(3).Built && Mathf.Approximately(Regions.Get(2).ValueTier, 1.8f);
            float d2 = Vector2.Distance(Regions.Get(1).Centre, Regions.Get(2).Centre), d5 = Vector2.Distance(Regions.Get(1).Centre, Regions.Get(5).Centre);
            sb.Insert(0, $"{P(bad == 0)} Regions.At: {samples.Length - bad}/{samples.Length} sample points right\n");
            sb.AppendLine($"{P(data)} region data: five records, Bloomfen tier 1.8 / Canopy tier 8, Regions 1 and 2 built, Region 1 open, Region 2 locked; centres {d2:0} .. {d5:0} m from the ship");
            return sb.ToString().TrimEnd();
        }

        public static string Gates()
        {
            var sb = new StringBuilder();
            RegionGate gate = RegionGate.All.FirstOrDefault(g => g != null && g.TargetRegion == 2);
            if (gate == null) return "FAIL Gates: no gate to Region 2 was built";
            Region r1 = Regions.Get(1);
            Vector3 pass = new Vector3(r1.PassPoint.x, 1.5f, r1.PassPoint.y);
            Vector3 dir = new Vector3(r1.PassDir.x, 0f, r1.PassDir.y);
            Physics.SyncTransforms();
            bool blockedBefore = gate.Closed && Physics.Raycast(pass - dir * 8f, dir, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            sb.AppendLine($"{P(blockedBefore)} gate closed at the start: Closed={gate.Closed}, a ray along the pass hits it={blockedBefore}");

            int before = GM.RegionsUnlocked;
            Regions.Unlock(2);
            bool stillClosed = gate.Closed; // opens at the next landing, not at once
            RegionGate.RefreshAll();        // what LandLocal does
            Physics.SyncTransforms();
            bool open = !gate.Closed && !Physics.Raycast(pass - dir * 8f, dir, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            sb.AppendLine($"{P(stillClosed && open)} unlock keeps it closed until the next landing ({stillClosed}), then it is gone and the pass is clear ({open})");

            GM.RegionsUnlocked = before;    // put it back
            RegionGate.RefreshAll();
            Physics.SyncTransforms();
            sb.AppendLine($"{P(gate.Closed)} closed again for a new run");
            return sb.ToString().TrimEnd();
        }

        public static string Nav()
        {
            var sb = new StringBuilder();
            Region r = Regions.Get(1);
            Vector2 c = r.Centre;
            int ok = 0, total = 0;
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f, d = 40f + (i % 4) * 45f;
                float x = c.x + Mathf.Cos(a) * d, z = c.y + Mathf.Sin(a) * d;
                if (!Land.IsFlat(x, z, 2f)) continue; // hills are walkable too, but flat ground is the sure sample
                total++;
                if (NavMesh.SamplePosition(new Vector3(x, 0f, z), out _, 2.5f, NavMesh.AllAreas)) ok++;
            }
            Vector3 gate = new Vector3(r.PassPoint.x - r.PassDir.x * 12f, 0f, r.PassPoint.y - r.PassDir.y * 12f);
            bool track = NavMesh.SamplePosition(gate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            bool route = track && NavMesh.CalculatePath(WorldBuilder.ShipCenter + new Vector3(3f, 0f, 20f), hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            sb.AppendLine($"{P(total >= 5 && ok == total)} navmesh under {ok}/{total} flat sample points across Region 1");
            sb.AppendLine($"{P(route)} a path from the ship to the closed gate exists");
            return sb.ToString().TrimEnd();
        }

        public static string Streaming()
        {
            var sb = new StringBuilder();
            LandStreamer s = Land.Streamer;
            if (s == null) return "FAIL Streaming: no streamer";
            s.Refresh(true);
            Vector3 me = GM.Player.transform.position;
            sb.AppendLine($"{P(s.Lod0Count > 0 && s.Lod0Count < s.Chunks.Count && s.ColliderCount > 0 && s.ColliderCount <= s.Lod0Count)} {s.Lod0Count} of {s.Chunks.Count} chunks at LOD0, {s.ColliderCount} with colliders (player at {me.x:0},{me.z:0})");
            // The collider matches the height function near the player, and far chunks have none.
            var rng = new System.Random(5);
            float worst = 0f;
            int hits = 0;
            for (int i = 0; i < 20; i++)
            {
                float x = me.x + (float)(rng.NextDouble() * 2 - 1) * 60f, z = me.z + (float)(rng.NextDouble() * 2 - 1) * 60f;
                if (Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out RaycastHit h, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<LandStreamer>() != null)
                { hits++; worst = Mathf.Max(worst, Mathf.Abs(h.point.y - Land.Height(x, z))); }
            }
            sb.AppendLine($"{P(hits >= 15 && worst < 0.4f)} ground collider within 60 m of the player matches Land.Height: {hits}/20 hits, worst difference {worst:0.00} m");
            LandStreamer.Chunk faraway = s.Chunks.FirstOrDefault(c => !c.Collides && Vector3.Distance(new Vector3(c.Rect.center.x, 0f, c.Rect.center.y), me) > 200f);
            bool farHit = false;
            if (faraway != null)
            {
                Vector3 mid = new Vector3(faraway.Rect.center.x, 80f, faraway.Rect.center.y);
                farHit = Physics.Raycast(mid, Vector3.down, out RaycastHit fh, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && fh.collider.GetComponentInParent<LandStreamer>() != null;
            }
            sb.AppendLine($"{P(faraway != null && !farHit)} a chunk more than 200 m from the player has no ground collider");
            return sb.ToString().TrimEnd();
        }

        public static string Spawn()
        {
            int alive = Creature.Alive.Count(c => c != null && !c.IsDead);
            int outside = Creature.Alive.Count(c => c != null && !c.IsDead && Regions.At(c.transform.position) != 1);
            int far = Creature.Alive.Count(c => c != null && !c.IsDead && Vector3.Distance(c.transform.position, GM.Player.transform.position) > 420f);
            return $"{P(alive > 0 && alive <= 40 && outside == 0 && far == 0)} {alive} creatures alive (cap 40), {outside} outside Region 1, {far} more than 420 m from the player";
        }

        public static string Walk()
        {
            string r = PlaytestCommands.StuckScan("300");
            return "StuckScan 300 -> " + r.Replace("\n", " | ");
        }

        public static string Ahead()
        {
            Buggy b = Buggy.Instance;
            if (b == null) return "no buggy";
            var sb = new StringBuilder($"buggy {b.transform.position} fwd {b.transform.forward}");
            foreach (RaycastHit h in Physics.SphereCastAll(b.transform.position + Vector3.up * 0.8f, 0.5f, b.transform.forward, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                sb.Append($"\n  {h.distance:0.0} m: {h.collider.name} ({h.collider.transform.parent?.name})");
            return sb.ToString();
        }

        // ---------- Bloomfen (Region 2, M2.1) ----------

        /// <summary>Land, ridge, passes, ground tint, flora and the wall of Region 2.</summary>
        public static string Bloomfen()
        {
            var sb = new StringBuilder();
            Region r = Regions.Get(2);
            Vector2 c = r.Centre;

            // Basin floor: mostly flat, banks never above 1.5 m (plus the ridge only near the border).
            int flat = 0, total = 0;
            float maxBank = 0f;
            for (int i = 0; i < 400; i++)
            {
                float a = i * 2.39996f, d = Mathf.Sqrt((i + 0.5f) / 400f) * (r.CrestRadius - 25f);
                float h = Land.Height(c.x + Mathf.Cos(a) * d, c.y + Mathf.Sin(a) * d);
                total++; if (h < 0.01f) flat++;
                maxBank = Mathf.Max(maxBank, h);
            }
            float flatShare = flat / (float)total;
            sb.AppendLine($"{P(flatShare > 0.45f && maxBank <= Land.BasinBankHeight + 0.5f)} basins: {flatShare * 100f:0}% of the interior is flat floor, highest bank {maxBank:0.0} m (limit {Land.BasinBankHeight} m + roughness), water level {Land.WaterLevel} m");

            // Ridge: tall all round the crest except in the two passes.
            int walls = 0, ridgeSamples = 0, gaps = 0;
            Vector2 toRegion1 = (Regions.Get(1).Centre - c).normalized;
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                bool inPass = Vector2.Angle(dir, r.PassDir) < 9f || Vector2.Angle(dir, toRegion1) < 9f;
                float h = Land.Height(c.x + dir.x * r.CrestRadius, c.y + dir.y * r.CrestRadius);
                if (inPass) { if (h < 0.05f) gaps++; }
                else { ridgeSamples++; if (h >= 12f) walls++; }
            }
            sb.AppendLine($"{P(walls >= ridgeSamples - 2 && gaps >= 2)} ridge: {walls}/{ridgeSamples} crest samples are 12 m or more, {gaps} samples inside the two passes are flat");

            // The passes: exactly flat along their length and wide enough.
            bool flatPass = true;
            Region r1 = Regions.Get(1);
            for (int k = 0; k <= 10; k++)
            {
                float t = k / 10f;
                Vector2 north = c + r.PassDir * Mathf.Lerp(r.CrestRadius - 30f, r.CrestRadius + 40f, t);
                Vector2 west = c + toRegion1 * Mathf.Lerp(r.CrestRadius - 30f, r.CrestRadius + 40f, t);
                if (Land.Height(north.x, north.y) > 0.01f || Land.Height(west.x, west.y) > 0.01f) flatPass = false;
            }
            sb.AppendLine($"{P(flatPass)} both passes (west to The Flats, {r.PassDir} to The Ribs) are flat at y = 0 along their length");

            // The way from The Flats' pass to Bloomfen's middle is a track, and it is flat.
            var walkOk = true;
            for (int k = 0; k <= 20; k++)
            {
                Vector2 p = Vector2.Lerp(r1.PassPoint, c, k / 20f);
                if (Land.Height(p.x, p.y) > 1.6f) walkOk = false; // hills beside the track don't count: the road wanders by a few metres
            }
            bool track = WorldBuilder.RoadPaths.Count >= 4;
            sb.AppendLine($"{P(track && walkOk)} haul track: {WorldBuilder.RoadPaths.Count} road lines (main, Flats, entry, Bloomfen), the line from the first pass to the middle stays low");

            // Ground tint and the wall.
            Color flats = Regions.GroundAt(r1.Centre.x, r1.Centre.y), fen = Regions.GroundAt(c.x, c.y);
            bool tint = Vector4.Distance(flats, fen) > 0.25f;
            Rect wall = Regions.WallBounds();
            bool wallOk = wall.xMax >= c.x + r.Radius + 30f && wall.xMax <= c.x + r.Radius + 60f && wall.xMin <= r1.Centre.x - r1.Radius - 30f;
            sb.AppendLine($"{P(tint && wallOk)} ground colours differ ({flats} vs {fen}); invisible wall {wall.xMin:0}..{wall.xMax:0} (Bloomfen crest at {c.x + r.CrestRadius:0}, wall 40 m beyond)");

            // Flora: stalks, bells and reeds exist, upright colliders only, nothing on a track.
            Transform flora = null;
            foreach (Transform t in GameObject.Find("World")?.GetComponentsInChildren<Transform>(true) ?? new Transform[0])
                if (t.name == "Flora_Bloomfen") { flora = t; break; }
            int stalks = 0, bells = 0, reeds = 0, tilted = 0, onTrack = 0, tooShort = 0;
            if (flora != null)
                foreach (Transform t in flora.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "FlowerStalk") stalks++;
                    else if (t.name == "BellFlower") bells++;
                    else if (t.name == "Reed") reeds++;
                    else continue;
                    if (t.name == "Reed") continue;
                    if (Mathf.Abs(Vector3.Dot(t.up, Vector3.up)) < 0.999f) tilted++;
                    CapsuleCollider cap = t.GetComponent<CapsuleCollider>();
                    if (cap == null || cap.height < 1.1f || Mathf.Abs(t.position.y) > 0.001f) tooShort++;
                    foreach (Vector3[] road in WorldBuilder.RoadPaths)
                        foreach (Vector3 q in road)
                            if (new Vector2(q.x - t.position.x, q.z - t.position.z).sqrMagnitude < 1.2f * 1.2f) { onTrack++; goto nextPlant; }
                    nextPlant:;
                }
            sb.AppendLine($"{P(flora != null && stalks >= 40 && bells >= 60 && reeds >= 100 && tilted == 0 && tooShort == 0 && onTrack == 0)} Bloomfen flora: {stalks} flower stalks, {bells} bell flowers, {reeds} reed tufts; {tilted} tilted, {tooShort} without a flush 1.1 m+ capsule, {onTrack} on a track");
            return sb.ToString().TrimEnd();
        }

        /// <summary>The pass to The Ribs is closed, and Region 2's own gate opens on unlock like the first.</summary>
        public static string BloomfenGates()
        {
            var sb = new StringBuilder();
            RegionGate to3 = RegionGate.All.FirstOrDefault(g => g != null && g.TargetRegion == 3);
            RegionGate to2 = RegionGate.All.FirstOrDefault(g => g != null && g.TargetRegion == 2);
            if (to3 == null) return "FAIL BloomfenGates: no gate to Region 3 was built";
            Region r = Regions.Get(2);
            Vector3 pass = new Vector3(r.PassPoint.x, 1.5f, r.PassPoint.y);
            Vector3 dir = new Vector3(r.PassDir.x, 0f, r.PassDir.y);
            Physics.SyncTransforms();
            bool blocked = to3.Closed && Physics.Raycast(pass - dir * 8f, dir, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool onGround = Mathf.Abs(to3.transform.position.y - Land.Height(r.PassPoint.x, r.PassPoint.y)) < 0.05f && Land.Height(r.PassPoint.x, r.PassPoint.y) < 0.01f;
            sb.AppendLine($"{P(blocked && onGround)} the pass to The Ribs is closed (ray blocked={blocked}), the gate sits on flat ground");

            int before = GM.RegionsUnlocked;
            Regions.Unlock(2);
            RegionGate.RefreshAll();
            bool noEarly = to3.Closed; // unlocking Bloomfen does not open the next pass
            Regions.Unlock(3);
            bool stillClosed = to3.Closed;
            RegionGate.RefreshAll();
            Physics.SyncTransforms();
            bool open = !to3.Closed && !Physics.Raycast(pass - dir * 8f, dir, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            sb.AppendLine($"{P(noEarly && stillClosed && open && to2 != null && !to2.Closed)} unlocking 2 leaves the pass to 3 shut ({noEarly}); unlocking 3 opens it only at the next landing ({stillClosed} -> open {open}); the first gate is open ({to2 != null && !to2.Closed})");

            GM.RegionsUnlocked = before;
            RegionGate.RefreshAll();
            Physics.SyncTransforms();
            sb.AppendLine($"{P(to3.Closed && to2 != null && to2.Closed)} both closed again for a new run");
            return sb.ToString().TrimEnd();
        }

        /// <summary>Bloomfen's NavMesh is baked when it unlocks (not before), creatures walk on it, and the spawner fills it.</summary>
        public static string BloomfenNav()
        {
            var sb = new StringBuilder();
            Region r = Regions.Get(2);
            bool notYet = !WorldBuilder.RegionNavReady(2) && !NavMesh.SamplePosition(new Vector3(r.Centre.x, 0f, r.Centre.y), out _, 3f, NavMesh.AllAreas);
            sb.AppendLine($"{P(notYet)} before unlocking there is no NavMesh in Bloomfen");

            Regions.Unlock(2);
            RegionGate.RefreshAll();
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            WorldBuilder.BuildUnlockedNavMeshes();
            float ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            int ok = 0, n = 0;
            for (int i = 0; i < 40; i++)
            {
                float a = i * 2.39996f, d = Mathf.Sqrt((i + 0.5f) / 40f) * (r.CrestRadius - 30f);
                float x = r.Centre.x + Mathf.Cos(a) * d, z = r.Centre.y + Mathf.Sin(a) * d;
                if (!Land.IsFlat(x, z, 2f)) continue;
                n++;
                if (NavMesh.SamplePosition(new Vector3(x, 0f, z), out _, 2.5f, NavMesh.AllAreas)) ok++;
            }
            sb.AppendLine($"{P(WorldBuilder.RegionNavReady(2) && n >= 8 && ok >= n - 2)} baked on unlock in {ms:0} ms: NavMesh under {ok}/{n} flat sample points (a few lie under plants)");

            // A path across Bloomfen, from the west pass to the north pass.
            Vector2 w = r.Centre + (Regions.Get(1).Centre - r.Centre).normalized * (r.CrestRadius - 10f);
            Vector2 nn = r.PassPoint - r.PassDir * 12f;
            bool a1 = NavMesh.SamplePosition(new Vector3(w.x, 0f, w.y), out NavMeshHit h1, 4f, NavMesh.AllAreas);
            bool b1 = NavMesh.SamplePosition(new Vector3(nn.x, 0f, nn.y), out NavMeshHit h2, 4f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            bool across = a1 && b1 && NavMesh.CalculatePath(h1.position, h2.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            float len = 0f;
            if (across) for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            sb.AppendLine($"{P(across)} a walkable route west pass -> north pass across Bloomfen ({len:0} m)");

            // Joined to The Flats through the open pass?
            Region r1 = Regions.Get(1);
            Vector3 flatsSide = new Vector3(r1.PassPoint.x - r1.PassDir.x * 10f, 0f, r1.PassPoint.y - r1.PassDir.y * 10f);
            bool joined = NavMesh.SamplePosition(flatsSide, out NavMeshHit hf, 3f, NavMesh.AllAreas) && NavMesh.SamplePosition(new Vector3(r.Centre.x, 0f, r.Centre.y), out NavMeshHit hc, 6f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(hf.position, hc.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            sb.AppendLine($"{P(joined)} The Flats' mesh and Bloomfen's join through the open pass (path from 10 m inside the first pass to Bloomfen's middle)");

            // Creatures walk 50 m on it: a Scuttler placed in the middle.
            Vector3 mid = new Vector3(r.Centre.x, 0f, r.Centre.y);
            bool onMesh = NavMesh.SamplePosition(mid, out NavMeshHit hm, 20f, NavMesh.AllAreas);
            Creature cr = onMesh ? Creature.Build(Content.Scuttler, hm.position, false, false, false, CreatureVariant.Normal, GM.Player.GetComponent<ICreatureTarget>(), false) : null;
            bool walked = false; float dist = 0f;
            if (cr != null)
            {
                NavMeshAgent agent = cr.GetComponent<NavMeshAgent>();
                Vector3 far = default;
                for (int i = 0; i < 12 && !walked; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Vector3 want = hm.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 50f;
                    if (NavMesh.SamplePosition(want, out NavMeshHit hw, 3f, NavMesh.AllAreas) && agent != null && agent.isOnNavMesh
                        && NavMesh.CalculatePath(hm.position, hw.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { far = hw.position; walked = true; }
                }
                dist = walked ? Vector3.Distance(hm.position, far) : 0f;
                UnityEngine.Object.Destroy(cr.gameObject);
            }
            sb.AppendLine($"{P(cr != null && walked && dist >= 45f)} a creature stands on Bloomfen's mesh with a complete 50 m route ({dist:0} m)");

            // The spawner fills Bloomfen once a contractor is near.
            Vector3 saved = GM.Player.transform.position;
            Quaternion savedRot = GM.Player.transform.rotation;
            CharacterController cc = GM.Player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            GM.Player.transform.position = hm.position + Vector3.up * 0.2f;
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
            GM.Spawner.BeginDay();
            int inFen = Creature.Alive.Count(c => c != null && !c.IsDead && Regions.At(c.transform.position) == 2);
            int inFlats = Creature.Alive.Count(c => c != null && !c.IsDead && Regions.At(c.transform.position) == 1);
            int far2 = Creature.Alive.Count(c => c != null && !c.IsDead && Vector3.Distance(c.transform.position, GM.Player.transform.position) > 420f);
            int alive = Creature.Alive.Count(c => c != null && !c.IsDead);
            sb.AppendLine($"{P(inFen >= 4 && alive <= 40 && far2 == 0)} spawner: {inFen} residents in Bloomfen (placeholders: Scuttlers + Rustbacks), {inFlats} in The Flats, {alive} alive (cap 40), {far2} beyond 420 m");
            if (cc != null) cc.enabled = false;
            GM.Player.transform.SetPositionAndRotation(saved, savedRot);
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
            GM.Spawner.BeginDay();
            return sb.ToString().TrimEnd();
        }

        public static string Unlock(string id)
        {
            if (GM == null) return "error: not in Play mode";
            if (!int.TryParse(id, out int n) || n < 2 || n > 5) return "usage: Unlock <2..5>";
            Regions.Unlock(n);
            RegionGate.RefreshAll();
            WorldBuilder.BuildUnlockedNavMeshes();
            return $"Region {n} unlocked, gates refreshed (mask {GM.RegionsUnlocked})";
        }

        // ---------- the drive to the closed gate ----------

        private static IEnumerator driveRoutine;
        private static string driveResult = "no drive run yet";
        private static bool driving;
        private static float driveDeadline;

        public static string Drive()
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (driving) return "a drive is already running";
            VehicleCommands.Issue();
            driveResult = "running...";
            driveRoutine = DriveToGate();
            driving = true;
            driveDeadline = Time.realtimeSinceStartup + 120f;
            EditorApplication.update += DriveTick;
            return "driving to the closed gate; ask for DriveReport in about 40 s";
        }

        public static string DriveReport() => driveResult;

        /// <summary>Debug: sets the buggy's input (throttle, steer) and reports where it is; send again to read the effect.</summary>
        public static string Throttle(string arg)
        {
            Buggy b = Buggy.Instance;
            if (b == null) return "no buggy";
            string[] p = (arg ?? "1 0").Split(' ');
            b.SetInput(float.Parse(p[0]), float.Parse(p.Length > 1 ? p[1] : "0"), 0f, false);
            return $"buggy {b.transform.position} speed {b.ForwardSpeed:0.0} engine {b.EngineRunning} fuel {b.Fuel:0.00} health {b.Health:0.00}";
        }

        // ---------- frame time ----------

        private static int perfFrames;
        private static float perfStart, perfWorst, perfLast;
        private static string perfResult = "no perf run yet";
        private static bool perfRunning;

        /// <summary>Samples frame time for 5 s (the player stands where it is). Read with PerfReport. The editor is unfocused and in the Game view, so treat the numbers as a floor.</summary>
        public static string Perf()
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (perfRunning) return "already sampling";
            perfRunning = true; perfFrames = Time.frameCount; perfWorst = 0f; perfStart = perfLast = Time.realtimeSinceStartup;
            perfResult = "sampling...";
            EditorApplication.update += PerfTick;
            return "sampling 5 s; ask for PerfReport";
        }

        public static string PerfReport() => perfResult;

        private static void PerfTick()
        {
            float now = Time.realtimeSinceStartup;
            if (!EditorApplication.isPlaying) { EditorApplication.update -= PerfTick; perfRunning = false; perfResult = "aborted: Play mode ended"; return; }
            
            perfLast = now;
            if (now - perfStart < 5f) return;
            EditorApplication.update -= PerfTick;
            perfRunning = false;
            float avg = (now - perfStart) * 1000f / Mathf.Max(1, Time.frameCount - perfFrames);
            perfResult = $"{P(avg < 33.3f)} frame time over 5 s: average {avg:0.0} ms ({1000f / avg:0} fps), {Land.ChunkCount} chunks; target 60 fps (16.7 ms) on a built game";
        }

        /// <summary>Unlocks Bloomfen, then drives the buggy ship -> through the first pass -> across Bloomfen to the closed pass at its far side and back (about 3 min). Read with DriveReport.</summary>
        public static string DriveBloomfen()
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (driving) return "a drive is already running";
            Regions.Unlock(2);
            RegionGate.RefreshAll();
            VehicleCommands.Issue();
            driveResult = "running...";
            driveRoutine = DriveThroughBloomfen();
            driving = true;
            driveDeadline = Time.realtimeSinceStartup + 330f;
            EditorApplication.update += DriveTick;
            return "driving ship -> Bloomfen's far pass and back; ask for DriveReport in about 3 minutes";
        }

        private static IEnumerator DriveThroughBloomfen()
        {
            for (int i = 0; i < 30 && Buggy.Instance == null; i++) yield return null;
            Buggy b = Buggy.Instance;
            if (b == null) { driveResult = "FAIL DriveBloomfen: no buggy"; yield break; }
            b.ApplyState(1f, 1f);
            var roads = WorldBuilder.RoadPaths;
            if (roads.Count < 4) { driveResult = "FAIL DriveBloomfen: only " + roads.Count + " road lines"; yield break; }
            // The haul line: Flats track (hub -> first pass), the entry (first pass -> Bloomfen's middle), the Bloomfen track (middle -> far pass).
            var route = new System.Collections.Generic.List<Vector3>();
            for (int i = roads.Count - 3; i < roads.Count; i++) route.AddRange(roads[i]);
            Region bloom = Regions.Get(2);
            Vector3 farEnd = new Vector3(bloom.PassPoint.x, 0f, bloom.PassPoint.y);
            Vector3 home = new Vector3(route[0].x, 0f, route[0].z);

            float start = Time.realtimeSinceStartup;
            bool outStuck = false, backStuck = false, outArrived = false, backArrived = false; string stuckNote = ""; int recoveries = 0;
            float closest = float.MaxValue;
            float lastMove = start; Vector3 lastPos = b.transform.position;
            float legStart = start;
            // Out: follow the route towards its end; back: follow it reversed.
            for (int leg = 0; leg < 2; leg++)
            {
                var path = new System.Collections.Generic.List<Vector3>(route);
                if (leg == 1) path.Reverse();
                Vector3 goal = leg == 0 ? farEnd : home;
                float arrive = leg == 0 ? 24f : 28f;
                if (leg == 1)
                {
                    // Back away from the barrier, steering round, before turning for home.
                    float back = Time.realtimeSinceStartup + 3.5f;
                    while (Time.realtimeSinceStartup < back) { b.SetInput(-0.8f, 0.8f, 0f, false); yield return null; }
                    b.ClearInput();
                }
                legStart = Time.realtimeSinceStartup; lastMove = legStart; lastPos = b.transform.position;
                while (Time.realtimeSinceStartup - legStart < 130f)
                {
                    Vector3 pos = b.transform.position;
                    Vector3 flat = new Vector3(pos.x, 0f, pos.z);
                    float dist = Vector3.Distance(flat, goal);
                    if (leg == 0) closest = Mathf.Min(closest, dist);
                    if (dist < arrive) { if (leg == 0) outArrived = true; else backArrived = true; break; }
                    int nearest = 0; float best = float.MaxValue;
                    for (int i = 0; i < path.Count; i++)
                    {
                        float d = (new Vector3(path[i].x, 0f, path[i].z) - flat).sqrMagnitude;
                        if (d < best) { best = d; nearest = i; }
                    }
                    Vector3 target = path[Mathf.Min(path.Count - 1, nearest + 9)];
                    target.y = 0f;
                    Vector3 want = (target - flat).normalized;
                    float angle = Vector3.SignedAngle(b.transform.forward, want, Vector3.up);
                    float speedWant = Mathf.Abs(angle) > 25f ? 5f : 13f;
                    b.SetInput(Mathf.Clamp((speedWant - b.ForwardSpeed) * 0.6f, -1f, 1f), Mathf.Clamp(angle / 25f, -1f, 1f), 0f, false);
                    if ((pos - lastPos).magnitude > 0.5f) { lastPos = pos; lastMove = Time.realtimeSinceStartup; }
                    if (Time.realtimeSinceStartup - lastMove > 3.5f && recoveries < 4) { recoveries++; float until = Time.realtimeSinceStartup + 2.5f; while (Time.realtimeSinceStartup < until) { b.SetInput(-1f, -Mathf.Sign(angle), 0f, false); yield return null; } lastMove = Time.realtimeSinceStartup; lastPos = b.transform.position; continue; }
                    if (Time.realtimeSinceStartup - lastMove > 3.5f) { if (leg == 0) outStuck = true; else backStuck = true; stuckNote = $" stuck at {pos.x:0},{pos.z:0} up.y {b.transform.up.y:0.00} fuel {b.Fuel:0.00} want-angle {angle:0} fwd-speed {b.ForwardSpeed:0.0} near: " + string.Join(", ", Physics.OverlapSphere(pos + Vector3.up * 0.6f, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(c => c.GetComponentInParent<Buggy>() == null).Select(c => c.name + "@" + Vector3.Distance(c.ClosestPoint(pos + Vector3.up * 0.6f), pos + Vector3.up * 0.6f).ToString("0.0")).Take(8)); break; }
                    yield return null;
                }
                if (leg == 0)
                {
                    if (!outArrived) break;
                    // Push on into the closed barrier of the pass to The Ribs and check it holds.
                    float push = Time.realtimeSinceStartup + 4f;
                    while (Time.realtimeSinceStartup < push)
                    {
                        Vector3 want = (farEnd - new Vector3(b.transform.position.x, 0f, b.transform.position.z)).normalized;
                        b.SetInput(0.6f, Mathf.Clamp(Vector3.SignedAngle(b.transform.forward, want, Vector3.up) / 25f, -1f, 1f), 0f, false);
                        yield return null;
                    }
                    Vector3 e = b.transform.position;
                    float past = Vector3.Dot(new Vector3(e.x - farEnd.x, 0f, e.z - farEnd.z), new Vector3(bloom.PassDir.x, 0f, bloom.PassDir.y));
                    if (past > 0.5f) { driveResult = $"FAIL DriveBloomfen: the closed barrier at the pass to The Ribs did not hold ({past:0.0} m past)"; b.ClearInput(); driving = false; EditorApplication.update -= DriveTick; yield break; }
                }
            }
            b.ClearInput();
            bool ok = outArrived && backArrived && !outStuck && !backStuck;
            driveResult = $"{P(ok)} DriveBloomfen: ship -> Bloomfen's far pass (arrived={outArrived}, stuck={outStuck}, closest {closest:0} m) and back to the ship (arrived={backArrived}, stuck={backStuck}), {Time.realtimeSinceStartup - start:0} s, buggy health {b.Health:0.00}, fuel {b.Fuel:0.00}, {recoveries} back-away recoveries.{stuckNote}";
            driving = false;
            EditorApplication.update -= DriveTick;
        }

        private static void DriveTick()
        {
            if (!driving) return;
            if (!EditorApplication.isPlaying || GM == null) { Finish("aborted: Play mode ended"); return; }
            if (Time.realtimeSinceStartup > driveDeadline) { Finish("FAIL Drive: timeout"); return; }
            try { if (!driveRoutine.MoveNext()) Finish(null); }
            catch (Exception e) { Finish($"FAIL Drive: exception {e.GetType().Name}: {e.Message}"); Debug.LogException(e); }
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= DriveTick;
            driving = false;
            if (note != null) driveResult = note;
            Buggy.Instance?.ClearInput();
        }

        private static IEnumerator DriveToGate()
        {
            for (int i = 0; i < 30 && Buggy.Instance == null; i++) yield return null;
            Buggy b = Buggy.Instance;
            if (b == null) { driveResult = "FAIL Drive: no buggy"; yield break; }
            b.ApplyState(1f, 1f); // issued with a nearly empty tank: fill it for the test
            Region r1 = Regions.Get(1);
            Vector3 gate = new Vector3(r1.PassPoint.x, 0f, r1.PassPoint.y);
            Vector3 dir = new Vector3(r1.PassDir.x, 0f, r1.PassDir.y);
            float start = Time.realtimeSinceStartup;
            float lastMove = start;
            Vector3 lastPos = b.transform.position;
            bool arrived = false, stuck = false;
            float closest = float.MaxValue;
            while (Time.realtimeSinceStartup - start < 100f)
            {
                Vector3 pos = b.transform.position;
                Vector3 flat = new Vector3(pos.x, 0f, pos.z);
                float dist = Vector3.Distance(flat, gate);
                closest = Mathf.Min(closest, dist);
                if (dist < 22f) { arrived = true; break; }
                Vector3[] road = WorldBuilder.RoadPaths[1]; // the Flats track to the first pass
                int nearest = 0;
                for (int i = 0; i < road.Length; i++) if ((new Vector3(road[i].x, 0f, road[i].z) - flat).sqrMagnitude < (new Vector3(road[nearest].x, 0f, road[nearest].z) - flat).sqrMagnitude) nearest = i;
                Vector3 target = road[Mathf.Min(road.Length - 1, nearest + 14)]; // lead point about 20 m ahead along the road
                target.y = 0f;
                Vector3 want = (target - flat).normalized;
                float angle = Vector3.SignedAngle(b.transform.forward, want, Vector3.up);
                float steer = Mathf.Clamp(angle / 25f, -1f, 1f);
                float speedWant = Mathf.Abs(angle) > 40f ? 6f : 14f;
                b.SetInput(Mathf.Clamp((speedWant - b.ForwardSpeed) * 0.6f, -1f, 1f), steer, 0f, false);
                if ((pos - lastPos).magnitude > 0.5f) { lastPos = pos; lastMove = Time.realtimeSinceStartup; }
                if (Time.realtimeSinceStartup - lastMove > 6f) { stuck = true; break; }
                yield return null;
            }
            // Roll on into the barrier, then check it held.
            float push = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < push && arrived)
            {
                Vector3 want = (gate - new Vector3(b.transform.position.x, 0f, b.transform.position.z)).normalized;
                float angle = Vector3.SignedAngle(b.transform.forward, want, Vector3.up);
                b.SetInput(0.6f, Mathf.Clamp(angle / 25f, -1f, 1f), 0f, false);
                yield return null;
            }
            Vector3 end = b.transform.position;
            float past = Vector3.Dot(new Vector3(end.x - gate.x, 0f, end.z - gate.z), dir); // > 0 = through the gate
            b.ClearInput();
            bool ok = arrived && !stuck && past < 0.5f;
            driveResult = $"{P(ok)} Drive: ship -> closed gate in {Time.realtimeSinceStartup - start:0} s, arrived={arrived}, stuck={stuck}, closest {closest:0} m, {(past < 0f ? -past : past):0.0} m {(past < 0f ? "short of" : "past")} the gate line (the barrier must hold), buggy health {b.Health:0.00}";
            driving = false;
            EditorApplication.update -= DriveTick;
        }
    }
}
