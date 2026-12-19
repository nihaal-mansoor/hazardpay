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
            sb.AppendLine($"state={GM.State} day={GM.Day}/{GM.DaysPerCycle} cycle={GM.Cycle} credits={GM.Credits} quota={GM.QuotaPaid}/{GM.Quota}");
            sb.AppendLine($"phase={GM.DayCycle.Phase} clock={GM.DayCycle.ClockText} running={GM.DayCycle.Running} launchIn={GM.DayCycle.TimeUntilLaunch:0}s");
            sb.AppendLine($"player pos={p.transform.position} hp={p.Health.Current:0} inShip={GM.Ship.Contains(p.transform.position)} pinned={p.Movement.Pinned}");
            sb.AppendLine($"hotbar=[{string.Join(", ", inv.Hotbar.Select(s => s == null ? "-" : s.Name + (s.Count > 1 ? " x" + s.Count : "")))}] selected={inv.SelectedIndex} hands={(inv.HandsFull ? inv.Hands.Name : "-")}");
            sb.AppendLine($"bag={inv.Bag.Name} {inv.UsedSlots}/{inv.Bag.Slots} slots [{string.Join(", ", inv.BagItems.Select(e => e.Name + (e.Count > 1 ? " x" + e.Count : "") + $"({e.Size})"))}]");
            sb.AppendLine($"load={inv.TotalWeight:0.0}/{inv.Bag.ComfortableWeight:0}kg ratio={inv.LoadRatio:0.00} speed={inv.SpeedMultiplier:0.00} sprint={p.Movement.CanSprint}");
            sb.AppendLine($"creatures={Creature.Alive.Count} [{string.Join(", ", Creature.Alive.GroupBy(c => c.Data.displayName + (c.Variant != CreatureVariant.Normal ? "/" + c.Variant : "")).Select(g => g.Key + " x" + g.Count()))}]");
            sb.AppendLine($"corpses={Corpse.All.Count} items={WorldItem.All.Count} kills={GM.Kills} boss={(GM.ActiveBoss != null ? "active" : GM.BossDefeated ? "dead" : "none")}");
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
            return Status();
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
            return $"killed {n}, corpses now {Corpse.All.Count}";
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
                p.Inventory.TryPickup(item);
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
            Corpse nearest = Corpse.All.Where(c => c != null)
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
            int value = GM.Player.Inventory.SellCarried();
            GM.AddEarnings(value);
            return $"sold for {value}\n" + Status();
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
            var item = what switch { "coil" => Content.CopperCoil, "blackbox" => Content.BlackBox, _ => Content.Carapace };
            GM.Player.Inventory.TryAddToBag(item, 1, item.sellValue, out string reason);
            return reason ?? Status();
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

        /// <summary>Opens a screen for screenshots: bag, pause, settings[:tab], gameover, victory, none.</summary>
        public static string ShowScreen(string which)
        {
            UIState.TerminalOpen = false;
            UIState.BagOpen = false;
            var hud = HazardPay.UI.Hud.Instance;
            hud.ShowSettings = false;
            if (UIState.Paused) hud.TogglePause();
            string[] parts = which.Split(':');
            switch (parts[0])
            {
                case "bag": UIState.BagOpen = true; break;
                case "pause": hud.TogglePause(); break;
                case "settings":
                    hud.ShowSettings = true;
                    if (parts.Length > 1)
                        typeof(HazardPay.UI.Menus).GetField("tab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?
                            .SetValue(null, System.Enum.ToObject(typeof(HazardPay.UI.Menus).GetNestedType("Tab", System.Reflection.BindingFlags.NonPublic), int.Parse(parts[1])));
                    break;
                case "gameover":
                case "victory":
                    typeof(GameManager).GetProperty("State").SetValue(GM, parts[0] == "gameover" ? RunState.GameOver : RunState.Victory);
                    typeof(GameManager).GetProperty("GameOverReason").SetValue(GM, $"Quota missed: {GM.QuotaPaid} / {GM.Quota} scrip paid.");
                    UIState.OverlayOpen = true;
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
    }
}
