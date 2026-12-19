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
            var sb = new StringBuilder();
            sb.AppendLine($"state={GM.State} day={GM.Day}/{GM.DaysPerCycle} cycle={GM.Cycle} credits={GM.Credits} quota={GM.QuotaPaid}/{GM.Quota}");
            sb.AppendLine($"phase={GM.DayCycle.Phase} clock={GM.DayCycle.ClockText} running={GM.DayCycle.Running} launchIn={GM.DayCycle.TimeUntilLaunch:0}s");
            sb.AppendLine($"player pos={p.transform.position} hp={p.Health.Current} inShip={GM.Ship.Contains(p.transform.position)} door={(GM.Ship.DoorOpen ? "open" : "closed")}");
            sb.AppendLine($"slots=[{string.Join(", ", p.Inventory.Slots.Select(s => s == null ? "-" : s.Name + (s.Count > 1 ? " x" + s.Count : "")))}] hands={(p.Inventory.HandsFull ? p.Inventory.Hands.Name : "-")} weight={p.Inventory.TotalWeight:0.0}");
            sb.AppendLine($"creatures={Creature.Alive.Count} [{string.Join(", ", Creature.Alive.GroupBy(c => c.Data.displayName).Select(g => g.Key + " x" + g.Count()))}]");
            sb.AppendLine($"items in world={WorldItem.All.Count} kills={GM.Kills} boss={(GM.ActiveBoss != null ? "active" : GM.BossDefeated ? "dead" : "none")}");
            sb.Append($"ui: terminal={UIState.TerminalOpen} paused={UIState.Paused} overlay={UIState.OverlayOpen}");
            return sb.ToString();
        }

        public static string BeginAndLand()
        {
            if (GM == null) return "error: not in Play mode";
            GM.BeginRun();
            GM.Land();
            return Status();
        }

        /// <summary>Kills every creature with a weapon-like hit, so loot drops normally.</summary>
        public static string KillAll()
        {
            int n = 0;
            foreach (Creature c in Creature.Alive.ToArray())
            {
                if (c == null || c.IsDead) continue;
                c.TakeDamage(10000f);
                n++;
            }
            return $"killed {n}";
        }

        /// <summary>Teleports every loot item to the player and picks it up (as many as fit).</summary>
        public static string CollectLoot()
        {
            var p = GM.Player;
            int picked = 0;
            foreach (WorldItem item in WorldItem.All.ToArray())
            {
                if (item == null || GM.Ship.Contains(item.transform.position)) continue;
                p.Inventory.TryPickup(item);
                picked++;
            }
            return $"tried {picked} pickups\n" + Status();
        }

        public static string GoToShip()
        {
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            return "teleported into the ship";
        }

        public static string GoOutside()
        {
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.position = WorldBuilder.ShipCenter + new Vector3(0f, 0.1f, 14f);
            cc.enabled = true;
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

        public static string SummonBoss()
        {
            var c = GM.Spawner.SpawnBoss(GM.Pad.BossSpawnPoint.position);
            GM.ActiveBoss = c;
            return c != null ? "boss spawned at " + c.transform.position : "error: boss failed to spawn";
        }

        public static string Damage(string amount)
        {
            GM.Player.Health.TakeDamage(float.Parse(amount));
            return Status();
        }

        /// <summary>Points the player's camera at a position (for screenshots).</summary>
        public static string LookAt(string xyz)
        {
            string[] parts = xyz.Split(',');
            var target = new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
            var p = GM.Player;
            Vector3 flat = target - p.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(flat);
            return "ok";
        }

        public static string TeleportTo(string xyz)
        {
            string[] parts = xyz.Split(',');
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.position = new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
            cc.enabled = true;
            return "ok";
        }
    }
}
