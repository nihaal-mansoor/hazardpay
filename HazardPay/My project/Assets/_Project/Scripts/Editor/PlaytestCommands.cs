using System.Globalization;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Commands Claude uses through the ClaudeBridge to drive the game in Play mode and check
    /// that the loop works (exec HazardPay.EditorTools.PlaytestCommands.Status, etc.).
    /// </summary>
    public static class PlaytestCommands
    {
        private static GameManager GM => GameManager.Instance;

        public static string Status()
        {
            if (GM == null) return "error: not in Play mode (no GameManager)";
            var p = GM.Player;
            var inv = p.Inventory;
            var sb = new StringBuilder();
            sb.AppendLine($"director={(GM.Director != null ? GM.Director.State + " intensity=" + GM.Director.Intensity.ToString("0.00") + " last=" + GM.Director.LastEvent : "-")} condition={Conditions.Current} forecast={Conditions.Forecast}");
            sb.AppendLine($"state={GM.State} day={GM.Day}/{GM.DaysPerCycle} cycle={GM.Cycle} credits={GM.Credits} quota={GM.Quota}");
            sb.AppendLine($"phase={GM.DayCycle.Phase} clock={GM.DayCycle.ClockText} running={GM.DayCycle.Running} launchIn={GM.DayCycle.TimeUntilLaunch:0}s");
            sb.AppendLine($"player pos={p.transform.position} hp={p.Health.Current:0} inShip={GM.Ship.Contains(p.transform.position)} pinned={p.Movement.Pinned}");
            sb.AppendLine($"hotbar=[{string.Join(", ", inv.Hotbar.Select(s => s == null ? "-" : s.Name + (s.Count > 1 ? " x" + s.Count : "")))}] selected={inv.SelectedIndex} hands={(inv.HandsFull ? inv.Hands.Name : "-")}");
            sb.AppendLine($"bag={inv.Bag.Name} {inv.UsedSlots}/{inv.Bag.Slots} slots [{string.Join(", ", inv.BagItems.Select(e => e.Name + (e.Count > 1 ? " x" + e.Count : "") + $"({e.Size})"))}]");
            sb.AppendLine($"load={inv.TotalWeight:0.0}/{inv.Bag.ComfortableWeight:0}kg ratio={inv.LoadRatio:0.00} speed={inv.SpeedMultiplier:0.00} sprint={p.Movement.CanSprint}");
            sb.AppendLine($"creatures={Creature.Alive.Count} [{string.Join(", ", Creature.Alive.GroupBy(c => c.Data.displayName + (c.Variant != CreatureVariant.Normal ? "/" + c.Variant : "")).Select(g => g.Key + " x" + g.Count()))}]");
            sb.AppendLine($"corpses={Corpse.All.Count} carcasses={Carcass.All.Count} items={WorldItem.All.Count} kills={GM.Kills} boss={(GM.ActiveBoss != null ? "active" : GM.BossDefeated ? "dead" : "none")}");
            sb.Append($"target={(p.Interactor.Target != null ? p.Interactor.Info.Title + " | " + p.Interactor.Info.Action + (p.Interactor.Info.Allowed ? "" : " | BLOCKED: " + p.Interactor.Info.Reason) : "-")}");
            return sb.ToString();
        }

        public static string BeginRun()
        {
            if (GM == null) return "error: not in Play mode";
            GM.BeginRun();
            return Status();
        }

        public static string BeginAndLand()
        {
            if (GM == null) return "error: not in Play mode";
            GM.BeginRun();
            GM.Land();
            ShipCinematic.Skip(); // tests carry straight on (use LandWithCinematic to watch it)
            return Status();
        }

        /// <summary>Begins a run and lands, letting the landing cinematic play (for gameshots of it).</summary>
        public static string LandWithCinematic()
        {
            if (GM == null) return "error: not in Play mode";
            GM.BeginRun();
            GM.Land();
            return "landing cinematic playing=" + ShipCinematic.Playing;
        }

        /// <summary>Launches now (the launch cinematic plays).</summary>
        public static string LaunchWithCinematic()
        {
            GM.LaunchNow();
            return "launch cinematic playing=" + ShipCinematic.Playing;
        }

        /// <summary>Kills every creature with body hits, leaving carcasses.</summary>
        public static string KillAll()
        {
            int n = 0;
            foreach (Creature c in Creature.Alive.ToArray())
            {
                if (c == null || c.IsDead) continue;
                c.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = c.transform.position, Direction = Vector3.forward });
                n++;
            }
            return $"killed {n}, carcasses now {Carcass.All.Count}";
        }

        /// <summary>Harvests every carcass and picks up every loose item outside the ship (skipping hold times).</summary>
        public static string CollectLoot()
        {
            var p = GM.Player;
            int corpses = 0, items = 0;
            foreach (Corpse c in Corpse.All.ToArray())
            {
                if (c == null) continue;
                c.Interact(p);
                corpses++;
            }
            foreach (WorldItem item in WorldItem.All.ToArray())
            {
                if (item == null || GM.Ship.Contains(item.transform.position)) continue;
                item.Interact(p); // the real path (in co-op: a request to the host)
                items++;
            }
            return $"harvest attempts {corpses}, pickup attempts {items}\n" + Status();
        }

        /// <summary>Spawns a creature right in front of the player and reports what the interaction system targets.</summary>
        public static string SpawnAndKillInFront(string creature)
        {
            var p = GM.Player;
            var data = creature == "rustback" ? Content.Rustback : creature == "lurker" ? Content.PipeLurker : Content.Scuttler;
            Vector3 pos = p.transform.position + p.transform.forward * 2.5f;
            Creature c = GM.Spawner.SpawnAt(data, pos, false, false, false, CreatureVariant.Normal);
            if (c == null) return "error: could not spawn there";
            c.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = c.transform.position, Direction = Vector3.forward });
            return "spawned and killed " + data.displayName + " at " + c.transform.position;
        }

        /// <summary>Explains what the interaction system sees around the player and why it accepts or rejects each thing.</summary>
        public static string DebugInteract()
        {
            var p = GM.Player;
            Transform cam = p.Camera.transform;
            var sb = new StringBuilder();
            sb.AppendLine($"cam={cam.position} fwd={cam.forward} interactorEnabled={p.Interactor.enabled} cursorNeeded={UIState.CursorNeeded} interactables={Interactable.All.Count}");
            Collider[] hits = Physics.OverlapSphere(cam.position, 3.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            sb.AppendLine($"overlap colliders={hits.Length}");
            foreach (Collider col in hits)
            {
                Interactable it = col.GetComponentInParent<Interactable>();
                if (it == null) continue;
                Vector3 toCentre = col.bounds.center - cam.position;
                float along = Mathf.Clamp(Vector3.Dot(toCentre, cam.forward), 0f, 3.5f);
                Vector3 closest = col.ClosestPoint(cam.position + cam.forward * along);
                Vector3 toPoint = closest - cam.position;
                float dist = toPoint.magnitude;
                float angle = Vector3.Angle(cam.forward, toPoint);
                string los = "clear";
                if (dist > 0.1f && Physics.Raycast(cam.position, toPoint / dist, out RaycastHit hit, dist - 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    los = hit.collider.GetComponentInParent<Interactable>() == it ? "self" : "BLOCKED by " + hit.collider.name;
                sb.AppendLine($"  {it.name} ({col.GetType().Name} on {col.name}) dist={dist:0.00} angle={angle:0} los={los}");
            }
            return sb.ToString();
        }

        /// <summary>Aims at the nearest carcass, optionally offset sideways by some metres (to test the cone).</summary>
        public static string LookAtNearestCorpse(string sidewaysMetres)
        {
            var p = GM.Player;
            Carcass nearest = Carcass.All.Where(c => c != null)
                .OrderBy(c => Vector3.Distance(c.transform.position, p.transform.position)).FirstOrDefault();
            if (nearest == null) return "error: no corpses";
            float side = string.IsNullOrEmpty(sidewaysMetres) ? 0f : float.Parse(sidewaysMetres, CultureInfo.InvariantCulture);
            Vector3 target = nearest.transform.position + Vector3.up * 0.3f + p.transform.right * side;
            return LookAt($"{target.x.ToString(CultureInfo.InvariantCulture)},{target.y.ToString(CultureInfo.InvariantCulture)},{target.z.ToString(CultureInfo.InvariantCulture)}")
                   + $", corpse at {Vector3.Distance(nearest.transform.position, p.transform.position):0.0} m";
        }

        /// <summary>Every live creature within 30 m: state, health, distance.</summary>
        public static string Creatures()
        {
            var p = GM.Player;
            var sb = new StringBuilder();
            foreach (Creature c in Creature.Alive.Where(c => c != null)
                         .OrderBy(c => Vector3.Distance(c.transform.position, p.transform.position)))
            {
                float d = Vector3.Distance(c.transform.position, p.transform.position);
                if (d > 30f) break;
                sb.AppendLine($"  {c.name}: {c.StateName} hp={c.Health:0} dist={d:0.0}");
            }
            return sb.Length > 0 ? sb.ToString() : "no creatures within 30 m";
        }

        /// <summary>Spawns a Rustback ahead and hits its armour plate, body and (closed) weak point; reports each zone.</summary>
        public static string HitZoneTest()
        {
            var p = GM.Player;
            Creature c = GM.Spawner.SpawnAt(Content.Rustback, p.transform.position + p.transform.forward * 6f, false, false, false, CreatureVariant.Normal);
            if (c == null) return "error: spawn failed";
            var sb = new StringBuilder();
            Collider armor = c.GetComponentsInChildren<ArmorPlate>()[0].GetComponent<Collider>();
            Collider weak = c.GetComponentInChildren<WeakPoint>().GetComponent<Collider>();
            Collider bodyCol = c.GetComponent<Collider>();
            foreach (var (label, col) in new[] { ("armour", armor), ("body", bodyCol), ("weak (closed)", weak) })
            {
                float before = c.Health;
                HitResult r = c.TakeHit(new HitInfo { Damage = 10f, WeakMultiplier = 2.5f, Collider = col, Point = col.bounds.center, Direction = p.transform.forward });
                sb.AppendLine($"  {label}: zone={r.Zone} damage={before - c.Health:0.0} staggered={r.Staggered}");
            }
            sb.AppendLine($"  weak point open={c.GetComponentInChildren<WeakPoint>().Exposed} state={c.StateName}");
            return sb.ToString();
        }

        /// <summary>Spawns a creature a few metres ahead: "scuttler", "rustback", "lurker" (in ambush), or "pack".</summary>
        public static string SpawnAhead(string what)
        {
            var p = GM.Player;
            Vector3 pos = p.transform.position + p.transform.forward * (what == "rustback" ? 9f : 4f);
            Creature c = what switch
            {
                "rustback" => GM.Spawner.SpawnAt(Content.Rustback, pos, true, false, false, CreatureVariant.Normal),
                "lurker" => GM.Spawner.SpawnAt(Content.PipeLurker, pos, false, true, false, CreatureVariant.Normal),
                _ => GM.Spawner.SpawnAt(Content.Scuttler, pos, true, false, false, CreatureVariant.Normal),
            };
            return c != null ? $"spawned {c.name} at {Vector3.Distance(c.transform.position, p.transform.position):0.0} m, state {c.StateName}" : "error: spawn failed";
        }

        /// <summary>Spawns a calm creature ("rustback" or "scuttler") and drops the player onto its back. Check with OnTopResult.</summary>
        public static string DropOnto(string what)
        {
            var p = GM.Player;
            Vector3 pos = p.transform.position + p.transform.forward * 6f;
            Creature c = GM.Spawner.SpawnAt(what == "rustback" ? Content.Rustback : Content.Scuttler, pos, false, false, false, CreatureVariant.Normal);
            if (c == null) return "error: spawn failed";
            Physics.SyncTransforms();
            Bounds b = c.Solid != null ? c.Solid.bounds : new Bounds(c.transform.position, Vector3.one);
            Vector3 drop = new Vector3(b.center.x, b.max.y + 0.6f, b.center.z);
            TeleportTo($"{drop.x.ToString(CultureInfo.InvariantCulture)},{drop.y.ToString(CultureInfo.InvariantCulture)},{drop.z.ToString(CultureInfo.InvariantCulture)}");
            onTop = c;
            return $"dropped onto {c.name}: back at {b.max.y:0.00} m";
        }

        private static Creature onTop;

        public static string OnTopResult()
        {
            var p = GM.Player;
            if (onTop == null) return "error: no test creature";
            Bounds b = onTop.Solid != null ? onTop.Solid.bounds : new Bounds(onTop.transform.position, Vector3.one);
            Vector3 d = p.transform.position - onTop.transform.position;
            d.y = 0f;
            return $"player feet y={p.transform.position.y:0.00}, creature back {b.max.y:0.00}, horizontal offset {d.magnitude:0.00} m, " +
                   $"creature moved {onTop.FrameDelta.magnitude / Mathf.Max(Time.deltaTime, 0.001f):0.0} m/s, grounded={p.Movement.IsGrounded}";
        }

        /// <summary>
        /// Walks the player's real CharacterController from many random points in random directions and
        /// reports where it gets stopped, classified as: wall (blocked at chest height, normal),
        /// low (blocked at knee height only: a ledge too tall to step), or snag (nothing ahead at knee or
        /// chest height, yet it can't move: wedges, overhangs, gaps). Lists the objects involved.
        /// </summary>
        public static string StuckScan(string samples)
        {
            // "N" scans the planet; "N interior" scans inside Rendering Plant 3.
            string[] args = (samples ?? "").Split(' ');
            int count = string.IsNullOrEmpty(args[0]) ? 400 : int.Parse(args[0]);
            bool interior = args.Length > 1 && args[1] == "interior";
            var p = GM.Player;
            var cc = p.GetComponent<CharacterController>();
            var mv = p.Movement;
            Vector3 original = p.transform.position;
            mv.enabled = false;

            var rng = new System.Random(7);
            var snagCulprits = new System.Collections.Generic.Dictionary<string, int>();
            var lowCulprits = new System.Collections.Generic.Dictionary<string, int>();
            var snagSpots = new System.Collections.Generic.List<string>();
            int walls = 0, lows = 0, snags = 0, clean = 0;
            int layers = Physics.DefaultRaycastLayers;

            for (int i = 0; i < count; i++)
            {
                float half = interior ? 22f : WorldBuilder.MapHalfSize - 6f;
                var guess = new Vector3((float)(rng.NextDouble() * 2 - 1) * half, 0f, (float)(rng.NextDouble() * 2 - 1) * half);
                if (interior) guess += WorldBuilder.InteriorSite.Centre;
                if (!UnityEngine.AI.NavMesh.SamplePosition(guess, out UnityEngine.AI.NavMeshHit nav, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (GM.Ship.Contains(nav.position)) continue;
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                cc.enabled = false;
                p.transform.position = nav.position + Vector3.up * 0.05f;
                cc.enabled = true;

                float vy = 0f;
                string outcome = "clean";
                for (int step = 0; step < 80; step++)
                {
                    const float dt = 0.02f;
                    Vector3 before = p.transform.position;
                    vy = cc.isGrounded && vy < 0f ? -2f : vy - 20f * dt;
                    cc.Move((dir * 6f + Vector3.up * vy) * dt);
                    Vector3 moved = p.transform.position - before;
                    moved.y = 0f;
                    if (moved.magnitude > 0.03f) continue;

                    Vector3 at = p.transform.position;
                    // As wide as the player's body, so brushing a corner counts as a wall, not a snag.
                    bool chest = Physics.SphereCast(at + Vector3.up * 1.3f, 0.3f, dir, out _, 0.8f, layers, QueryTriggerInteraction.Ignore);
                    bool knee = Physics.SphereCast(at + Vector3.up * 0.45f, 0.3f, dir, out _, 0.8f, layers, QueryTriggerInteraction.Ignore);
                    if (chest) { outcome = "wall"; break; }

                    Collider[] near = Physics.OverlapCapsule(at + Vector3.up * 0.35f, at + Vector3.up * 1.45f, 0.5f, layers, QueryTriggerInteraction.Ignore);
                    var names = near.Select(c => c.transform.parent != null && c.transform.parent.name.StartsWith("Pile") ? "ScrapPile" : c.name)
                        .Where(n => n != "Ground").Distinct().ToList();
                    string key = names.Count > 0 ? string.Join("+", names) : "(nothing nearby)";
                    var bucket = knee ? lowCulprits : snagCulprits;
                    bucket[key] = bucket.TryGetValue(key, out int c0) ? c0 + 1 : 1;
                    if (!knee && snagSpots.Count < 8) snagSpots.Add($"({at.x:0.0}, {at.y:0.0}, {at.z:0.0}) {key}");
                    outcome = knee ? "low" : "snag";
                    break;
                }

                switch (outcome)
                {
                    case "wall": walls++; break;
                    case "low": lows++; break;
                    case "snag": snags++; break;
                    default: clean++; break;
                }
            }

            cc.enabled = false;
            p.transform.position = original;
            cc.enabled = true;
            mv.enabled = true;
            mv.ResetVelocity();

            var sb = new StringBuilder();
            sb.AppendLine($"walks: clean={clean} wall={walls} low-ledge={lows} SNAG={snags}");
            sb.AppendLine("snag culprits: " + string.Join(", ", snagCulprits.OrderByDescending(k => k.Value).Take(10).Select(k => $"{k.Key} x{k.Value}")));
            sb.AppendLine("low-ledge culprits: " + string.Join(", ", lowCulprits.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key} x{k.Value}")));
            sb.AppendLine("sample snag spots:");
            foreach (string s in snagSpots) sb.AppendLine("  " + s);
            return sb.ToString();
        }

        /// <summary>
        /// Uses a ship station the way the player would (checks what E would do, then does it):
        /// "chute", "lever", "starmap", or "buy:Pistol" / "buy:Medkit" / "buy:Bag"...
        /// </summary>
        public static string UseStation(string which)
        {
            var p = GM.Player;
            if (which.StartsWith("buy:"))
            {
                var kind = (ShopKind)System.Enum.Parse(typeof(ShopKind), which.Substring(4), true);
                bool bought = Shop.TryBuy(kind, GM, p.Inventory, out string message);
                return $"{(bought ? "bought" : "refused")}: {message}\n" + Status();
            }

            Interactable target = which switch
            {
                "chute" => Object.FindAnyObjectByType<DepositChute>(),
                "lever" => Object.FindAnyObjectByType<LaunchLever>(),
                "starmap" => Object.FindAnyObjectByType<StarMap>(),
                "terminal" => Object.FindAnyObjectByType<Terminal>(),
                "clock" => Object.FindAnyObjectByType<ShiftClock>(),
                "plant" => GameObject.Find("PlantDoor")?.GetComponent<PlantDoor>(),
                "exit" => GameObject.Find("ExitDoor")?.GetComponent<PlantDoor>(),
                _ => null
            };
            if (target == null) return "error: no such station: " + which;

            InteractionInfo info = target.Describe(p);
            string before = $"[{info.Title}] {info.Details} | {(info.Allowed ? info.Action : "BLOCKED: " + info.Reason)} (hold {info.HoldSeconds:0.0}s)";
            if (!info.Allowed) return before;
            bool ok = target.Interact(p);
            return before + $"\n -> {(ok ? "done" : "failed")}\n" + Status();
        }

        public static string InputSummary() => InputTracker.Summary();

        /// <summary>0 = toon + outlines, 1 = plain low-poly, 2 = toon without outlines.</summary>
        public static string SetArtStyle(string index)
        {
            ArtStyle.Set(int.Parse(index));
            return "style " + ArtStyle.Current;
        }

        /// <summary>"40 fixed" or "40 legacy": starts the jump test (runs over many frames). Read with JumpTestReport.</summary>
        public static string StartJumpTest(string args)
        {
            string[] parts = (args ?? "40 fixed").Split(' ');
            int trials = int.Parse(parts[0]);
            bool capped = parts.Length < 2 || parts[1] != "legacy";
            var tester = GM.Player.GetComponent<HazardPay.DevTools.JumpTester>();
            if (tester == null) tester = GM.Player.gameObject.AddComponent<HazardPay.DevTools.JumpTester>();
            tester.Begin(trials, capped);
            return "started";
        }

        public static string JumpTestReport() =>
            (HazardPay.DevTools.JumpTester.Running ? "[still running] " : "") + HazardPay.DevTools.JumpTester.Report;

        public static string GoToShip()
        {
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            return "teleported into the ship";
        }

        public static string GoOutside()
        {
            TeleportTo("0,0.1,-36");
            return "teleported outside the door";
        }

        public static string SellAll()
        {
            // The real Intake Chute (in co-op the host sells and the scrip arrives with the mirror).
            var chute = Object.FindAnyObjectByType<DepositChute>();
            bool ok = chute != null && chute.Interact(GM.Player);
            return (ok ? "chute used\n" : "chute refused\n") + Status();
        }

        public static string SkipPhase()
        {
            GM.DayCycle.SkipPhase();
            return Status();
        }

        public static string Credits(string amount)
        {
            GM.AddEarnings(int.Parse(amount));
            return Status();
        }

        public static string UpgradeBag(string tier)
        {
            GM.Player.Inventory.UpgradeBag(int.Parse(tier));
            return Status();
        }

        public static string SummonBoss()
        {
            var c = GM.Spawner.SpawnBoss(GM.Pad.BossSpawnPoint.position);
            GM.ActiveBoss = c;
            return c != null ? "boss spawned at " + c.transform.position : "error: boss failed to spawn";
        }

        public static string Damage(string amount)
        {
            GM.Player.Health.TakeDamage(float.Parse(amount, CultureInfo.InvariantCulture));
            return Status();
        }

        /// <summary>Turns the player (and camera pitch) to look at a point: "x,y,z".</summary>
        public static string LookAt(string xyz)
        {
            Vector3 target = Parse(xyz);
            var p = GM.Player;
            Vector3 flat = target - p.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(flat);
            Vector3 fromCam = target - p.Camera.transform.position;
            float pitch = -Mathf.Atan2(fromCam.y, new Vector2(fromCam.x, fromCam.z).magnitude) * Mathf.Rad2Deg;
            p.Look.SetPitch(pitch);
            return $"looking at {target} (pitch {pitch:0})";
        }

        /// <summary>
        /// Spawns a frozen creature facing the player for screenshots: "scuttler", "rustback", "lurker", "boss",
        /// optionally ":gilded", ":armored", ":frenzied", ":leader", and ":walk" to let it move instead of freezing.
        /// </summary>
        public static string Showcase(string spec)
        {
            string[] parts = spec.Split(':');
            var p = GM.Player;
            (CreatureData data, float dist) = parts[0] switch
            {
                "rustback" => (Content.Rustback, 6f),
                "lurker" => (Content.PipeLurker, 3.8f),
                "boss" => (Content.BurrowMother, 12f),
                "siphon" => (Content.Siphon, 3f),
                _ => (Content.Scuttler, 3f),
            };
            bool Has(string s) => System.Array.IndexOf(parts, s) > 0;
            CreatureVariant variant = Has("armored") ? CreatureVariant.Armored : Has("frenzied") ? CreatureVariant.Frenzied : CreatureVariant.Normal;
            Vector3 pos = p.transform.position + p.transform.forward * dist;
            if (UnityEngine.AI.NavMesh.SamplePosition(pos, out UnityEngine.AI.NavMeshHit hit, 5f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;
            Creature c = Creature.Build(data, pos, Has("gilded"), false, false, variant, p, Has("leader"));
            Vector3 face = p.transform.position - c.transform.position;
            face.y = 0f;
            c.transform.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(0f, 30f, 0f);
            if (!Has("walk"))
            {
                c.enabled = false;
                c.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            }
            return $"showcase {c.name} at {Vector3.Distance(c.transform.position, p.transform.position):0.0} m";
        }

        /// <summary>Forces every creature's rig into a pose: idle, move, tell, attack, stagger, grab, hidden, dead.</summary>
        public static string RigPose(string pose)
        {
            var parsed = (HazardPay.Creatures.RigPose)System.Enum.Parse(typeof(HazardPay.Creatures.RigPose), pose, true);
            int n = 0;
            foreach (var rig in Object.FindObjectsByType<CreatureRig>())
            {
                var c = rig.GetComponent<Creature>();
                if (c != null) c.enabled = false;
                rig.Pose = parsed;
                if (parsed == HazardPay.Creatures.RigPose.Tell && rig.Body != null) rig.Body.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                n++;
            }
            return $"posed {n} rigs: {parsed}";
        }

        /// <summary>Swings the knife now, optionally in slow motion (arg = time scale, e.g. 0.05); "1" restores normal time.</summary>
        public static string SwingNow(string scale)
        {
            Time.timeScale = string.IsNullOrEmpty(scale) ? 1f : float.Parse(scale, CultureInfo.InvariantCulture);
            if (Time.timeScale < 1f || scale == "swing") GM.Player.GetComponent<HazardPay.Player.WeaponController>().DebugSwing();
            return $"timeScale={Time.timeScale}";
        }

        /// <summary>Live-tunes the knife hold: "px py pz  rx ry rz  hx hy hz" (guard position, guard rotation, hand rotation on the knife).</summary>
        public static string KnifeTune(string args)
        {
            string[] p = args.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
            var pos = new Vector3(F(0), F(1), F(2)); var rot = new Vector3(F(3), F(4), F(5)); var hand = new Vector3(F(6), F(7), F(8));
            HazardPay.Player.WeaponController.DebugTuneStatic(pos, rot, hand);
            if (GM != null && GM.Player != null) GM.Player.GetComponent<HazardPay.Player.WeaponController>().DebugTune(pos, rot, hand);
            return "ok";
        }

        /// <summary>Freezes the knife at a moment of its swing (seconds, e.g. 0.04 wind-up, 0.13 strike); "off" releases it.</summary>
        public static string FreezeSwing(string seconds)
        {
            var w = GM.Player.GetComponent<HazardPay.Player.WeaponController>();
            w.DebugFreezeSwing = seconds == "off" ? -1f : float.Parse(seconds, CultureInfo.InvariantCulture);
            return "ok";
        }

        /// <summary>Every site, its distance from the ship and how many creatures live there right now.</summary>
        public static string SiteList()
        {
            var sb = new StringBuilder();
            foreach (SiteInfo s in Sites.All)
                sb.AppendLine($"{s.Name,-20} {(s.Hidden ? "(field)" : $"{Vector3.Distance(s.Centre, WorldBuilder.ShipCenter),5:0} m")}  alive={GM.Spawner.AliveAt(s)}");
            sb.AppendLine($"total alive={Creature.Alive.Count}");
            return sb.ToString();
        }

        /// <summary>Teleports to the edge of a site (by name, e.g. "yard", "quarry", "pipe", "wreck", "plant", "rib", "crater"), facing in.</summary>
        public static string GoToSite(string name)
        {
            SiteInfo s = Sites.All.FirstOrDefault(x => !x.Hidden && x.Name.ToLower().Contains(name.ToLower()));
            if (s == null) return "error: no site " + name;
            Vector3 fromShip = (WorldBuilder.ShipCenter - s.Centre);
            fromShip.y = 0f;
            Vector3 at = s.Centre + fromShip.normalized * (s.Radius + 4f) + Vector3.up * 0.1f;
            TeleportTo($"{at.x.ToString(CultureInfo.InvariantCulture)},{at.y.ToString(CultureInfo.InvariantCulture)},{at.z.ToString(CultureInfo.InvariantCulture)}");
            LookAt($"{s.Centre.x.ToString(CultureInfo.InvariantCulture)},2,{s.Centre.z.ToString(CultureInfo.InvariantCulture)}");
            return $"at {s.Name}";
        }

        /// <summary>Puts loot in the bag (for testing the Siphon): "carapace", "coil", "blackbox".</summary>
        public static string GiveLoot(string what)
        {
            var item = what switch
            {
                "coil" => Content.CopperCoil, "blackbox" => Content.BlackBox, "shell" => Content.RustbackShell, "battery" => Content.BatteryPack,
                "gland" => Content.LurkerGland, "brick" => Content.TallowBrick, _ => Content.Carapace
            };
            GM.Player.Inventory.TryAddToBag(item, 1, item.sellValue, out string reason);
            return reason ?? Status();
        }

        /// <summary>Opens (or closes) the bag screen: "open" / "close".</summary>
        public static string Bag(string state)
        {
            UIState.BagOpen = state != "close";
            return "bag " + (UIState.BagOpen ? "open" : "closed");
        }

        /// <summary>Upgrades the bag to a tier (0-2) and repacks it.</summary>
        public static string BagTier(string tier)
        {
            bool ok = GM.Player.Inventory.UpgradeBag(int.Parse(tier));
            return ok ? Status() : "error: can't upgrade to that tier";
        }

        /// <summary>Re-issue the dead local player now (skips the wait): the R key's effect.</summary>
        public static string Respawn()
        {
            typeof(GameManager).GetProperty("DiedAt").SetValue(GM, -99f);
            GM.RequestRespawn();
            return Status();
        }

        /// <summary>Teleports into the first interior room of a type (Lobby, Storage, Office, VatHall, Conveyor, Pipes, Nest), looking across it.</summary>
        public static string GoToRoom(string type)
        {
            foreach (Transform t in Object.FindObjectsByType<Transform>())
            {
                if (!t.name.StartsWith("Room_") || !t.name.EndsWith("_" + type)) continue;
                Vector3 p = t.position + new Vector3(-4.5f, 0.1f, -4.5f);
                TeleportTo($"{p.x.ToString(CultureInfo.InvariantCulture)},{p.y.ToString(CultureInfo.InvariantCulture)},{p.z.ToString(CultureInfo.InvariantCulture)}");
                LookAt($"{(t.position.x + 2f).ToString(CultureInfo.InvariantCulture)},1.2,{(t.position.z + 2f).ToString(CultureInfo.InvariantCulture)}");
                return "in " + t.name;
            }
            return "error: no room " + type;
        }

        /// <summary>Helmet lamp on/off: "on" or "off".</summary>
        public static string Lamp(string state)
        {
            GM.Player.Flashlight.SetOn(state != "off");
            return "lamp " + (GM.Player.Flashlight.IsOn ? "on" : "off");
        }

        /// <summary>Uses whatever the interaction cone has picked (like tapping/holding E to completion).</summary>
        public static string UseTarget()
        {
            Interactable it = GM.Player.Interactor.Target;
            if (it == null) return "error: nothing targeted";
            bool ok = it.Interact(GM.Player);
            return $"{it.name} ({it.GetType().Name}): {ok}";
        }

        /// <summary>Looks at the nearest object of a component type (SlidingDoor, Valve, Locker, Note, BreakerSwitch, SteamVent), from 2.2 m away.</summary>
        public static string FaceNearest(string type)
        {
            var p = GM.Player;
            Transform best = null;
            float bestD = float.MaxValue;
            foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>())
            {
                if (m.GetType().Name != type) continue;
                float d = Vector3.Distance(m.transform.position, p.transform.position);
                if (d < bestD) { bestD = d; best = m.transform; }
            }
            if (best == null) return "error: none";
            // Stand in front of it: along its facing (+Z) for things on walls, else beside it.
            Vector3 front = best.forward;
            front.y = 0f;
            if (type == "Note") front = -p.transform.forward;
            if (type == "SlidingDoor") front = best.forward;
            Vector3 stand = best.position + front.normalized * 2.2f;
            stand.y = best.root.position.y + 0.1f;
            TeleportTo($"{stand.x.ToString(CultureInfo.InvariantCulture)},{stand.y.ToString(CultureInfo.InvariantCulture)},{stand.z.ToString(CultureInfo.InvariantCulture)}");
            Vector3 look = best.position + (type == "SlidingDoor" ? Vector3.up * 1.4f : Vector3.zero);
            Physics.SyncTransforms();
            return LookAt($"{look.x.ToString(CultureInfo.InvariantCulture)},{look.y.ToString(CultureInfo.InvariantCulture)},{look.z.ToString(CultureInfo.InvariantCulture)}") + $" ({bestD:0} m away before)";
        }

        /// <summary>Sets the forecast for the next landing: clear, duststorm, calm, eclipse (test).</summary>
        public static string Forecast(string which)
        {
            var c = (DayCondition)System.Enum.Parse(typeof(DayCondition), which, true);
            typeof(Conditions).GetProperty("Forecast").SetValue(null, c);
            return "forecast=" + c;
        }

        /// <summary>Selects a hotbar slot (1-4), like pressing the number key.</summary>
        public static string SelectSlot(string slot)
        {
            GM.Player.Inventory.Select(int.Parse(slot) - 1);
            return Status();
        }

        /// <summary>Position of the first object with this name, e.g. "ShipWreck".</summary>
        public static string Find(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? $"{go.transform.position.x:0.0},{go.transform.position.y:0.0},{go.transform.position.z:0.0}" : "error: not found";
        }

        /// <summary>Removes every creature and carcass (for clean screenshots).</summary>
        public static string ClearCreatures()
        {
            int n = 0;
            foreach (var rig in Object.FindObjectsByType<CreatureRig>())
            {
                Object.Destroy(rig.gameObject);
                n++;
            }
            return $"removed {n}";
        }

        /// <summary>
        /// Opens a screen for screenshots (gameshot): bag[:map|files|menu|examine|move], pause, options[:category[:rows]]
        /// (alias settings), calibration, store[:all] (every deed done), store-page:n, report, loading, gameover, victory, menu[:play|join], none.
        /// </summary>
        public static string ShowScreen(string which)
        {
            UIState.TerminalOpen = false;
            UIState.BagOpen = false;
            var hud = HazardPay.UI.Hud.Instance;
            var ui = HazardPay.UI.UiRoot.Instance;
            hud.ShowSettings = false;
            if (UIState.Paused) hud.TogglePause();
            string[] parts = (which ?? "none").Split(':');
            string arg = parts.Length > 1 ? parts[1] : "";
            switch (parts[0])
            {
                case "bag":
                    UIState.BagOpen = true;
                    ui.Inventory.Test(arg);
                    break;
                case "pause": hud.TogglePause(); break;
                case "settings":
                case "options":
                    hud.ShowSettings = true;
                    ui.Options.Test(arg, parts.Length > 2);
                    break;
                case "calibration": HazardPay.UI.OptionsScreen.OpenCalibration(false); break;
                case "store-page":
                    UIState.TerminalOpen = true;
                    ui.Store.Test(int.Parse(arg));
                    break;
                case "store":
                    if (arg == "all") Deeds.SetForTest(-1);
                    HazardPay.UI.TerminalUI.Instance.Open();
                    HazardPay.UI.Hud.Toast("Bought. (test line)", 20f);
                    break;
                case "report": HazardPay.UI.DaySummary.Test(); break;
                case "benefits": HazardPay.UI.BenefitsScreen.Test(arg); break;
                case "loading": ui.Loading.Test(30f); break;
                case "menu": ui.MainMenu.Test(arg); break;
                case "gameover":
                case "victory":
                    typeof(GameManager).GetProperty("State").SetValue(GM, parts[0] == "gameover" ? RunState.GameOver : RunState.Victory);
                    typeof(GameManager).GetProperty("GameOverReason").SetValue(GM, $"Quota missed: you had {GM.Credits} of {GM.Quota} credits on pay day.");
                    UIState.OverlayOpen = true;
                    break;
                case "none":
                    ui.Loading.Test(0f);
                    HazardPay.UI.DaySummary.Dismiss();
                    break;
            }
            return "ok: " + which;
        }

        public static string TeleportTo(string xyz)
        {
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.position = Parse(xyz);
            cc.enabled = true;
            return "ok";
        }

        private static Vector3 Parse(string xyz)
        {
            string[] parts = xyz.Split(',');
            return new Vector3(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture),
                float.Parse(parts[2], CultureInfo.InvariantCulture));
        }

        // ---------- Co-op tests (docs/COOP.md) ----------

        /// <summary>Hosts on this PC (port 7777). A build started with -join-local can then join.</summary>
        public static string CoopHostLocal()
        {
            if (GM == null) return "error: not in Play mode";
            Networking.NetSession.Instance.HostLocal();
            return CoopStatus();
        }

        /// <summary>Joins a host on this PC (a build started with -host-local).</summary>
        public static string CoopJoinLocal(string ip)
        {
            if (GM == null) return "error: not in Play mode";
            Networking.NetSession.Instance.JoinLocal(string.IsNullOrEmpty(ip) ? "127.0.0.1" : ip);
            return CoopStatus();
        }

        /// <summary>Hosts online through Unity Relay (the crew code shows up in CoopStatus once it's ready).</summary>
        public static string CoopHostOnline()
        {
            if (GM == null) return "error: not in Play mode";
            Networking.NetSession.Instance.HostOnline();
            return CoopStatus();
        }

        public static string CoopJoinOnline(string code)
        {
            if (GM == null) return "error: not in Play mode";
            Networking.NetSession.Instance.JoinOnline(code);
            return CoopStatus();
        }

        public static string CoopStatus()
        {
            var s = Networking.NetSession.Instance;
            if (s == null) return "error: no session";
            var sb = new StringBuilder();
            sb.AppendLine($"session={s.State} code={s.JoinCode} local={s.IsLocal} error={s.Error}");
            sb.AppendLine($"online={Networking.Net.IsOnline} server={Networking.Net.IsServer} localId={Networking.Net.LocalId} crew={Networking.Net.CrewCount} lootScale={Networking.Net.LootScale} netGame={(Networking.NetGame.Instance != null)}");
            foreach (var p in Networking.NetPlayer.All)
                if (p != null) sb.AppendLine($"  {p.DisplayName} owner={p.IsOwner} pos={p.transform.position} alive={p.IsAlive.Value} loot={p.Loot.Value}");
            sb.Append($"creatures={Creature.Alive.Count} (replicas {Creature.Alive.Count(c => c != null && c.IsReplica)}) items={WorldItem.All.Count} corpses={Corpse.All.Count} carcasses={Carcass.All.Count} targets={Targets.All.Count}");
            return sb.ToString();
        }

        public static string CoopLeave()
        {
            Networking.NetSession.Instance?.Leave();
            return "ok";
        }

        /// <summary>
        /// Looks for visible overlaps: every Blender model's mesh box (oriented, in its own space) against every other
        /// model and every solid code-built prop. Ground contact and fence joints are expected and skipped.
        /// </summary>
        public static string OverlapScan()
        {
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (GameObject m in WorldPalette.Instance.models) if (m != null) names.Add(m.name);
            var items = new System.Collections.Generic.List<(Transform t, Bounds local, bool model)>();
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null || mf.GetComponentInParent<Creatures.Creature>() != null) continue;
                Transform t = mf.transform;
                bool model = names.Contains(t.name);
                if (!model && t.GetComponentInParent<Collider>() == null) continue;           // decoration only
                if (t.name == "Ground" || (t.parent != null && t.parent.name == "Terrain")) continue;
                if (mf.GetComponentInParent<Player.PlayerRefs>() != null) continue;
                items.Add((t, mf.sharedMesh.bounds, model));
            }

            bool Overlap((Transform t, Bounds local, bool model) a, (Transform t, Bounds local, bool model) b, out Vector3 depth)
            {
                // Upright objects: separating axes in the ground plane (each box's x and z) plus height.
                Vector3[] Corners((Transform t, Bounds local, bool model) o)
                {
                    Vector3 c = o.local.center, e = o.local.extents;
                    var pts = new Vector3[8];
                    for (int i = 0; i < 8; i++)
                        pts[i] = o.t.TransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    return pts;
                }
                Vector3[] pa = Corners(a), pb = Corners(b);
                depth = Vector3.zero;
                float minDepth = float.MaxValue;
                foreach (Vector3 axis in new[] { a.t.right, a.t.forward, b.t.right, b.t.forward, Vector3.up })
                {
                    Vector3 ax = axis.normalized;
                    float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                    foreach (Vector3 p in pa) { float d = Vector3.Dot(p, ax); a0 = Mathf.Min(a0, d); a1 = Mathf.Max(a1, d); }
                    foreach (Vector3 p in pb) { float d = Vector3.Dot(p, ax); b0 = Mathf.Min(b0, d); b1 = Mathf.Max(b1, d); }
                    float overlap = Mathf.Min(a1, b1) - Mathf.Max(a0, b0);
                    if (overlap < 0.03f) return false;
                    minDepth = Mathf.Min(minDepth, overlap);
                }
                depth = Vector3.one * minDepth;
                return true;
            }

            var sb = new StringBuilder();
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].model) continue;
                for (int j = 0; j < items.Count; j++)
                {
                    if (j == i || (items[j].model && j < i)) continue;
                    var a = items[i];
                    var b = items[j];
                    if (b.t.IsChildOf(a.t) || a.t.IsChildOf(b.t)) continue;
                    if (a.t.name.StartsWith("fence") && b.t.name.StartsWith("fence")) continue; // panels join at posts
                    if (!Overlap(a, b, out Vector3 depth)) continue;
                    n++;
                    if (n <= 30) sb.AppendLine($"  {a.t.name} @ {a.t.position} overlaps {b.t.name} ({b.t.parent?.name}) by {depth.x:0.00} m");
                }
            }
            return $"model overlaps (oriented boxes): {n}\n" + sb;
        }

        /// <summary>Drops a number of items at one spot in front of the player (they should spread out, not stack).</summary>
        public static string DropPile(string count)
        {
            int n = int.TryParse(count, out int c) ? c : 12;
            Transform p = GM.Player.transform;
            Vector3 at = p.position + p.forward * 2.5f + Vector3.up * 0.8f;
            for (int i = 0; i < n; i++) WorldItem.Spawn(i % 2 == 0 ? Content.Carapace : Content.CopperCoil, 1, 10, at);
            return $"dropped {n} at {at}";
        }

        /// <summary>
        /// Z-fighting anywhere in the level: triangles of two different objects in the same plane, facing the same way,
        /// overlapping by more than a few millimetres. (Blender models are checked when they're built; their meshes
        /// aren't readable here.) Lists each pair of objects once, with where it happens.
        /// </summary>
        public static string ZFightScan()
        {
            var tris = new System.Collections.Generic.List<(int owner, Vector3 a, Vector3 b, Vector3 c, Vector3 n, float d)>();
            var owners = new System.Collections.Generic.List<Renderer>();
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                Mesh mesh = mf.sharedMesh;
                var r = mf.GetComponent<MeshRenderer>();
                if (mesh == null || r == null || !r.enabled || !mesh.isReadable) continue;
                if (mf.GetComponentInParent<Creatures.Creature>() != null || mf.GetComponentInParent<Player.PlayerRefs>() != null) continue;
                int owner = owners.Count;
                owners.Add(r);
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    if (cross.sqrMagnitude < 1e-8f) continue;
                    if (cross.y < 0f && Mathf.Abs(cross.normalized.y) > 0.7f && Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < 0.06f) continue; // undersides on the ground: never seen
                    Vector3 n = cross.normalized;
                    tris.Add((owner, a, b, c, n, Vector3.Dot(n, a)));
                }
            }

            var buckets = new System.Collections.Generic.Dictionary<(int, int, int, int), System.Collections.Generic.List<int>>();
            (int, int, int, int) Key(Vector3 n, float d, int shift) =>
                (Mathf.RoundToInt(n.x * 100f), Mathf.RoundToInt(n.y * 100f), Mathf.RoundToInt(n.z * 100f), Mathf.FloorToInt(d / 0.003f) + shift);
            for (int i = 0; i < tris.Count; i++)
            {
                var k = Key(tris[i].n, tris[i].d, 0);
                if (!buckets.TryGetValue(k, out var list)) buckets[k] = list = new System.Collections.Generic.List<int>();
                list.Add(i);
            }

            // Does triangle j cover the centre of triangle i (same plane, opposite facing)?
            bool Covers(int j, int i)
            {
                var A = tris[j];
                Vector3 p = (tris[i].a + tris[i].b + tris[i].c) / 3f;
                if (Mathf.Abs(Vector3.Dot(A.n, p) - A.d) > 0.004f) return false;
                Vector3 e0 = A.b - A.a, e1 = A.c - A.a, e2 = p - A.a;
                float d00 = Vector3.Dot(e0, e0), d01 = Vector3.Dot(e0, e1), d11 = Vector3.Dot(e1, e1), d20 = Vector3.Dot(e2, e0), d21 = Vector3.Dot(e2, e1);
                float den = d00 * d11 - d01 * d01;
                if (Mathf.Abs(den) < 1e-12f) return false;
                float v = (d11 * d20 - d01 * d21) / den, w2 = (d00 * d21 - d01 * d20) / den;
                return v >= -0.001f && w2 >= -0.001f && v + w2 <= 1.001f;
            }

            bool Overlap(int i, int j)
            {
                var A = tris[i];
                var B = tris[j];
                if (Mathf.Abs(A.d - B.d) > 0.003f) return false;
                Vector3 u = Vector3.Cross(A.n, Mathf.Abs(A.n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(A.n, u);
                Vector2[] pa = { new Vector2(Vector3.Dot(A.a, u), Vector3.Dot(A.a, w)), new Vector2(Vector3.Dot(A.b, u), Vector3.Dot(A.b, w)), new Vector2(Vector3.Dot(A.c, u), Vector3.Dot(A.c, w)) };
                Vector2[] pb = { new Vector2(Vector3.Dot(B.a, u), Vector3.Dot(B.a, w)), new Vector2(Vector3.Dot(B.b, u), Vector3.Dot(B.b, w)), new Vector2(Vector3.Dot(B.c, u), Vector3.Dot(B.c, w)) };
                foreach (Vector2[] poly in new[] { pa, pb })
                    for (int e = 0; e < 3; e++)
                    {
                        Vector2 edge = poly[(e + 1) % 3] - poly[e];
                        Vector2 axis = new Vector2(-edge.y, edge.x).normalized;
                        float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                        foreach (Vector2 p in pa) { float x = Vector2.Dot(p, axis); a0 = Mathf.Min(a0, x); a1 = Mathf.Max(a1, x); }
                        foreach (Vector2 p in pb) { float x = Vector2.Dot(p, axis); b0 = Mathf.Min(b0, x); b1 = Mathf.Max(b1, x); }
                        if (Mathf.Min(a1, b1) - Mathf.Max(a0, b0) < 0.005f) return false;
                    }
                return true;
            }

            // A face pressed flat against another object's face (wall tops under a ceiling, a plate on a wall) can't be
            // seen: mark those hidden so only flicker a player could actually see is reported.
            var hidden = new bool[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                Vector3 nn = -tris[i].n;
                for (int s = -1; s <= 1 && !hidden[i]; s++)
                {
                    if (!buckets.TryGetValue(Key(nn, -tris[i].d, s), out var opposite)) continue;
                    foreach (int j in opposite)
                        if (tris[j].owner != tris[i].owner && Covers(j, i)) { hidden[i] = true; break; }
                }
            }

            var pairs = new System.Collections.Generic.Dictionary<(int, int), Vector3>();
            var normals = new System.Collections.Generic.Dictionary<(int, int), Vector3>();
            foreach (var kv in buckets)
            {
                var near = new System.Collections.Generic.List<int>(kv.Value);
                if (buckets.TryGetValue((kv.Key.Item1, kv.Key.Item2, kv.Key.Item3, kv.Key.Item4 + 1), out var next)) near.AddRange(next);
                for (int x = 0; x < kv.Value.Count; x++)
                    for (int y = 0; y < near.Count; y++)
                    {
                        int i = kv.Value[x], j = near[y];
                        if (j <= i && y < kv.Value.Count) continue;
                        if (tris[i].owner == tris[j].owner || hidden[i] || hidden[j]) continue;
                        var key = (Mathf.Min(tris[i].owner, tris[j].owner), Mathf.Max(tris[i].owner, tris[j].owner));
                        if (pairs.ContainsKey(key)) continue;
                        if (Overlap(i, j)) { pairs[key] = (tris[i].a + tris[i].b + tris[i].c) / 3f; normals[key] = tris[i].n; }
                    }
            }

            string Path(Renderer r) => (r.transform.parent != null ? r.transform.parent.name + "/" : "") + r.name;
            var sb = new StringBuilder();
            sb.AppendLine($"z-fighting object pairs: {pairs.Count} (triangles checked: {tris.Count})");
            int shown = 0;
            foreach (var kv in pairs)
            {
                if (shown++ >= 60) break;
                sb.AppendLine($"  {Path(owners[kv.Key.Item1])} {owners[kv.Key.Item1].bounds.size:F2}  x  {Path(owners[kv.Key.Item2])} {owners[kv.Key.Item2].bounds.size:F2}  at {kv.Value:F2} facing {normals[kv.Key]:F1}");
            }
            return sb.ToString();
        }

        /// <summary>World text that doesn't fit its plate, sheet or screen (and text with no recorded box).</summary>
        public static string TextScan()
        {
            var sb = new StringBuilder();
            int bad = 0, unboxed = 0, total = 0;
            foreach (TextMesh tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            {
                total++;
                var box = tm.GetComponent<TextBox>();
                if (box == null)
                {
                    unboxed++;
                    sb.AppendLine($"  no box: {tm.transform.parent?.name}/{tm.name} \"{tm.text.Replace("\n", " | ")}\"");
                    continue;
                }
                Vector2 size = box.RenderedSize; // as actually rendered
                if (size.x > box.Width * 1.02f || size.y > box.Height * 1.02f)
                {
                    bad++;
                    sb.AppendLine($"  overflows: {tm.transform.parent?.name}/{tm.name} renders {size.x:0.00} x {size.y:0.00} in a {box.Width:0.00} x {box.Height:0.00} box");
                }
            }
            return $"world texts: {total}, overflowing: {bad}, without a box: {unboxed}\n" + sb;
        }

        /// <summary>Aggro radius check: three calm creatures close together, one gets hit, what do the others do?</summary>
        public static string AggroTest()
        {
            Transform p = GM.Player.transform;
            Vector3 at = p.position + p.forward * 12f;
            var made = new System.Collections.Generic.List<Creature>();
            for (int i = 0; i < 3; i++)
            {
                Creature c = GM.Spawner.SpawnAt(Content.Scuttler, at + new Vector3(i * 2.5f, 0f, 0f), aggressive: false, rare: false,
                    variant: CreatureVariant.Normal);
                if (c != null) made.Add(c);
            }
            Creature far = GM.Spawner.SpawnAt(Content.Scuttler, at + new Vector3(0f, 0f, 30f), aggressive: false, rare: false, variant: CreatureVariant.Normal);
            var sb = new StringBuilder();
            sb.AppendLine("before: " + string.Join(", ", made.Select(c => c.StateName)) + (far != null ? " | far: " + far.StateName : ""));
            if (made.Count > 0)
                made[0].TakeHit(new HitInfo { Damage = 5f, WeakMultiplier = 1f, Point = made[0].transform.position, Direction = p.forward, Melee = true });
            sb.AppendLine("after:  " + string.Join(", ", made.Select(c => c.StateName)) + (far != null ? " | far (30 m): " + far.StateName : ""));
            return sb.ToString();
        }

        /// <summary>Puts a weapon on the hotbar ("pistol") and selects it: for first-person screenshots.</summary>
        public static string GiveWeapon(string which)
        {
            var inv = GM.Player.Inventory;
            if (which == "pistol") inv.TryAddWeapon(Content.Pistol);
            else if (which == "medkit") inv.TryAddHotbarItem(Content.Medkit, 1);
            else if (which == "flashlight") { inv.TryAddHotbarItem(Content.Flashlight, 1); GM.Player.Flashlight.SetOn(true); }
            else if (which == "carry") inv.TryCarryInHands(Content.BossTrophy, 100, out _);
            return Status();
        }

        /// <summary>Tuning hook for the first-person arms: "ViewModels/Knife/fparm_r px py pz ex ey ez" (path under the camera) sets that
        /// object's local position and euler angles; with just the path it prints them.</summary>
        public static string SetLocal(string args)
        {
            string[] a = args.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            Transform t = GM.Player.Camera.transform.Find(a[0]);
            if (t == null) return "not found: " + a[0];
            if (a.Length >= 7)
            {
                var f = System.Globalization.CultureInfo.InvariantCulture;
                t.localPosition = new Vector3(float.Parse(a[1], f), float.Parse(a[2], f), float.Parse(a[3], f));
                t.localEulerAngles = new Vector3(float.Parse(a[4], f), float.Parse(a[5], f), float.Parse(a[6], f));
            }
            return $"{a[0]}: pos {t.localPosition} euler {t.localEulerAngles}";
        }
    }
}
