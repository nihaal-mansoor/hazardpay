using System.Globalization;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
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
