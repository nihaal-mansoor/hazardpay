using System.Text;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>Bridge test hooks for the company ship: walks the player through it and checks the ramp.</summary>
    public static class ShipCommands
    {
        private static GameManager GM => GameManager.Instance;

        /// <summary>Ship-local (Blender x, y, z) to world.</summary>
        private static Vector3 W(float x, float y, float z) => GM.Ship.transform.TransformPoint(new Vector3(x, z, y));

        /// <summary>exec HazardPay.EditorTools.ShipCommands.WalkTest: walks up the lowered ramp and through the hold, cabin and bridge, and tries the closed ramp.</summary>
        public static string WalkTest()
        {
            var sb = new StringBuilder();
            Ship ship = GM.Ship;
            var cc = GM.Player.GetComponent<CharacterController>();
            ship.SnapRamp(true);
            Physics.SyncTransforms();
            // Leg 12 stops in front of the launch lever and leg 20 in front of the cutting table (both stand where the old points were).
            (float x, float y)[] legs =
            {
                (0f, -14f), (0f, -11f), (0f, -9.4f), (0f, -8f), (0f, -5f), (-0.8f, -2.6f), (0.8f, -2.6f), (0f, 1f), (0f, 4.5f), (0f, 6f), (-1.0f, 8f), (1.5f, 7.5f), (0f, 7.35f),
                (0f, 6f), (0f, 4.5f), (3.5f, 1f), (3.5f, -1.5f), (0f, -2.6f), (0f, -4f), (-3.5f, -6f), (2.15f, -5.5f), (0f, -8f), (0f, -12f)
            };
            Teleport(cc, W(0f, -16f, 0.2f));
            Vector3 vel = Vector3.zero;
            int fails = 0;
            for (int i = 0; i < legs.Length; i++)
            {
                Vector3 goalXZ = W(legs[i].x, legs[i].y, 0f);
                float bestD = float.MaxValue;
                int stall = 0;
                for (int step = 0; step < 900; step++)
                {
                    Vector3 to = goalXZ - GM.Player.transform.position;
                    to.y = 0f;
                    float d = to.magnitude;
                    if (d < 0.25f) break;
                    if (d < bestD - 0.02f) { bestD = d; stall = 0; } else stall++;
                    if (stall > 90) { fails++; sb.AppendLine($"STALL leg {i} -> ship ({legs[i].x}, {legs[i].y}) at {GM.Player.transform.position} (ship-local {ship.transform.InverseTransformPoint(GM.Player.transform.position)}), {d:0.00} m short"); break; }
                    vel.y = cc.isGrounded ? -1f : vel.y - 14f * 0.02f;
                    cc.Move((to.normalized * 4f + Vector3.up * vel.y) * 0.02f);
                }
                Vector3 l = ship.transform.InverseTransformPoint(GM.Player.transform.position);
                sb.AppendLine($"leg {i} ({legs[i].x},{legs[i].y}) -> local ({l.x:0.00}, {l.y:0.00}, {l.z:0.00}) grounded={cc.isGrounded}");
            }
            // Closed ramp: nobody gets in.
            ship.SnapRamp(false);
            Physics.SyncTransforms();
            Teleport(cc, W(0f, -16f, 0.2f));
            Vector3 g2 = W(0f, -6f, 0f);
            for (int step = 0; step < 500; step++)
            {
                Vector3 to = g2 - GM.Player.transform.position;
                to.y = 0f;
                if (to.magnitude < 0.25f) break;
                vel.y = cc.isGrounded ? -1f : vel.y - 14f * 0.02f;
                cc.Move((to.normalized * 4f + Vector3.up * vel.y) * 0.02f);
            }
            Vector3 end = ship.transform.InverseTransformPoint(GM.Player.transform.position);
            bool inside = ship.Contains(GM.Player.transform.position);
            sb.AppendLine($"closed ramp: ended at local ({end.x:0.00}, {end.y:0.00}, {end.z:0.00}) inside={inside} -> {(inside ? "FAIL" : "PASS")}");
            ship.SnapRamp(true);
            Teleport(cc, ship.SpawnPoint.position);
            sb.Insert(0, $"{(fails == 0 ? "PASS" : "FAIL")} WalkTest: {fails} stalls\n");
            return sb.ToString();
        }

        private static void Teleport(CharacterController cc, Vector3 p)
        {
            cc.enabled = false;
            GM.Player.transform.position = p;
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>exec HazardPay.EditorTools.ShipCommands.Lineup: the four co-op coveralls standing in a row in front of the player (the first is the solo colour).</summary>
        public static string Lineup()
        {
            Transform p = GM.Player.transform;
            Vector3 origin = p.position + p.forward * 3.2f - p.right * 1.6f;
            for (int i = 0; i < 4; i++)
                CrewModel.Build(null, origin + p.right * i * 1.05f, p.eulerAngles.y + 180f, CrewModel.Pose.Standing, CrewModel.SlotSuits[i], i);
            return "four contractors placed";
        }

        /// <summary>exec HazardPay.EditorTools.ShipCommands.Ramp [open|close|snapopen|snapclose]: drives the ramp for screenshots.</summary>
        public static string Ramp(string what)
        {
            Ship s = GM.Ship;
            switch (what)
            {
                case "open": s.SetDoorOpen(true); break;
                case "close": s.SetDoorOpen(false); break;
                case "snapopen": s.SnapRamp(true); break;
                default: s.SnapRamp(false); break;
            }
            return $"ramp angle {s.RampAngle:0}";
        }
    }
}
