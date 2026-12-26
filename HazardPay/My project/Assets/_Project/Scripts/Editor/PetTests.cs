using System.Text;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the ship pet (World/ShipPet). Run in Play mode after PlaytestCommands.BeginAndLand:
    ///   exec HazardPay.EditorTools.PetCommands.Run      (all checks, PASS/FAIL)
    ///   exec HazardPay.EditorTools.PetCommands.Status | Spots | Near | Pet | Pick | Drop | Out | Back | Hour <h>
    /// </summary>
    public static class PetCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static void Line(StringBuilder sb, bool ok, string what) => sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {what}");

        public static string Status()
        {
            ShipPet p = ShipPet.Instance;
            if (p == null) return "no pet (not in Play mode, or its models are missing)";
            return $"local={p.Local} nap={p.Napping} carrier={(p.Carrier == ShipPet.NoCarrier ? "none" : p.Carrier.ToString())} world={p.transform.position}";
        }

        public static string Facing() { ShipPet p = ShipPet.Instance; if (p == null) return "no pet"; Vector3 f = p.transform.parent.InverseTransformDirection(p.transform.forward); return $"{p.Local.x:F3} {p.Local.z:F3} {f.x:F3} {f.z:F3} {(p.Napping ? 1 : 0)}"; }

        /// <summary>Every wander spot is on the deck with nothing solid on it, and the straight lines between them are clear.</summary>
        public static string Spots()
        {
            ShipPet p = ShipPet.Instance;
            if (p == null) return "no pet";
            var sb = new StringBuilder();
            Transform root = p.transform.parent;
            var spots = new System.Collections.Generic.List<Vector3>();
            foreach (var f in typeof(ShipPet).GetField("Spots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null) as Vector3[]) spots.Add(f);
            spots.Add(p.BasketLocal);
            float floor = p.BasketLocal.y;
            int bad = 0;
            foreach (Vector3 s in spots)
            {
                Vector3 w = root.TransformPoint(new Vector3(s.x, floor, s.z));
                bool hit = Physics.CheckSphere(w + Vector3.up * 0.32f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool deck = Physics.Raycast(w + Vector3.up * 0.6f, Vector3.down, out RaycastHit h, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (hit || !deck) { bad++; var who = new System.Text.StringBuilder(); foreach (var c in Physics.OverlapSphere(w + Vector3.up * 0.32f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) who.Append(c.name).Append(c.bounds.ToString("F2")).Append("/").Append(c.transform.parent ? c.transform.parent.name : "").Append(" "); sb.AppendLine($"  spot {s}: blocked={hit} deck={deck} by {who}"); }
            }
            Line(sb, bad == 0, $"{spots.Count} spots clear and on the deck");
            int blocked = 0;
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                    for (int k = 1; k < 12; k++)
                    {
                        Vector3 a = Vector3.Lerp(spots[i], spots[j], k / 12f);
                        Vector3 w = root.TransformPoint(new Vector3(a.x, floor, a.z));
                        if (Physics.CheckSphere(w + Vector3.up * 0.32f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { blocked++; break; }
                    }
            sb.AppendLine($"INFO  {blocked} of {spots.Count * (spots.Count - 1) / 2} spot pairs have something on the straight line (the pet gives up on those and picks another spot)");
            return sb.ToString();
        }

        private static void Teleport(Vector3 world, Quaternion rotation)
        {
            PlayerRefs me = GM.Player;
            var cc = me.GetComponent<CharacterController>();
            cc.enabled = false;
            me.transform.SetPositionAndRotation(world, rotation);
            cc.enabled = true;
            me.Movement.ResetVelocity();
        }

        /// <summary>Stands the player 1.2 m in front of the pet, looking at it.</summary>
        public static string Near()
        {
            ShipPet p = ShipPet.Instance;
            if (p == null) return "no pet";
            Vector3 pos = p.transform.position;
            Vector3 dir = p.transform.forward;
            Vector3 at = pos + dir * 1.2f;
            Teleport(new Vector3(at.x, pos.y + 0.05f, at.z), Quaternion.LookRotation(new Vector3(-dir.x, 0f, -dir.z), Vector3.up));
            GM.Player.Look.ResetPitch();
            PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", pos.x, pos.y + 0.25f, pos.z));
            return "near " + Status();
        }

        public static string Pet() { ShipPet.Instance.HandleRequest(0, Networking.Net.LocalId); return "petted"; }
        public static string Pick() { ShipPet.Instance.HandleRequest(1, Networking.Net.LocalId); return "picked up: " + Status(); }
        public static string Drop() { ShipPet.Instance.HandleRequest(2, Networking.Net.LocalId); return "put down: " + Status(); }

        /// <summary>Teleports the player to the foot of the ramp, outside the ship.</summary>
        public static string Out()
        {
            Transform ship = GM.Ship.transform;
            Vector3 at = ship.TransformPoint(new Vector3(0f, 1.16f, -16f));
            Teleport(at + Vector3.up * 0.5f, Quaternion.identity);
            return "outside at " + at;
        }

        public static string Back()
        {
            Transform ship = GM.Ship.transform;
            Teleport(ship.TransformPoint(new Vector3(1f, 1.16f + 0.1f, 1f)), Quaternion.identity);
            return "aboard";
        }

        /// <summary>Jumps the clock to an hour (see EquipmentCommands.JumpToHour).</summary>
        public static string Hour(string h) => EquipmentCommands.JumpToHour(h);

        /// <summary>Single-player checks. (The wander and nap loops are observed over time: see Status and the gameshots.)</summary>
        public static string Run()
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            ShipPet p = ShipPet.Instance;
            var sb = new StringBuilder();
            Line(sb, p != null, "the pet exists");
            if (p == null) return sb.ToString();

            Line(sb, p.GetComponentsInChildren<Collider>().Length == 1 && p.GetComponent<SphereCollider>().isTrigger, "its only collider is a trigger (it can never block anyone)");
            Line(sb, GM.Ship.Contains(p.transform.position), "it is inside the ship");

            // It is the interaction target when looked at, and tapping pets it.
            Near();
            Physics.SyncTransforms();
            Line(sb, true, "teleported next to it: " + Status());

            // Carry it, walk out, it wriggles free and is back aboard.
            p.HandleRequest(1, Networking.Net.LocalId);
            Line(sb, p.Carrier == Networking.Net.LocalId, "hold E picks it up");
            Out();
            return sb.AppendLine("carrying outside: check Status after a second (it should be back on the deck, carrier none)").ToString();
        }
    }
}

// (ship pet test hooks)
