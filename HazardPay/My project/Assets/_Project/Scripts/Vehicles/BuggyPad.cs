using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy's parking pad beside the cargo ramp. The hold is too tight for it (the doorway is 4 m wide but the hold is about 6 m long,
    /// and the buggy is 5.8 m with a 20 degree ramp to climb), so the pad counts as aboard: the ship carries a buggy parked on it.
    /// Painted lines, a fuel pump with a hose. The buggy spawns here.
    /// </summary>
    public static class BuggyPad
    {
        /// <summary>Pad centre in world space (flat ground east of the ramp).</summary>
        public static readonly Vector3 Centre = new Vector3(7f, 0f, -34f);
        /// <summary>Half extents of the painted rectangle (x across, z along).</summary>
        public static readonly Vector2 Half = new Vector2(2.7f, 4.4f);
        /// <summary>World position of the fuel pump.</summary>
        public static readonly Vector3 PumpPosition = new Vector3(3.55f, 0f, -31.4f);

        /// <summary>Is a buggy (its origin, near the chassis middle) parked on the pad? Slightly generous so a tidy-ish park counts.</summary>
        public static bool Contains(Vector3 position)
        {
            Vector3 d = position - Centre;
            return Mathf.Abs(d.x) <= Half.x + 0.6f && Mathf.Abs(d.z) <= Half.y + 0.6f && position.y < Land.Height(position.x, position.z) + 4f;
        }

        /// <summary>The buggy is parked as soon as any part of it stands on the paint.</summary>
        public static bool Contains(Buggy buggy)
        {
            if (buggy == null) return false;
            if (Contains(buggy.transform.position)) return true;
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = 0; iz <= 4; iz++)
                {
                    Vector3 p = buggy.transform.TransformPoint(new Vector3(ix * Buggy.HullSide, 0f, Mathf.Lerp(Buggy.HullTail, Buggy.HullNose, iz / 4f)));
                    if (Mathf.Abs(p.x - Centre.x) <= Half.x && Mathf.Abs(p.z - Centre.z) <= Half.y) return Contains(new Vector3(Centre.x, buggy.transform.position.y, Centre.z));
                }
            return false;
        }

        private static readonly Color Paint = new Color(0.9f, 0.72f, 0.12f);
        private static readonly Color Pump = new Color(0.784f, 0.588f, 0.18f);

        /// <summary>Builds the painted pad and the pump (flush, upright boxes, nothing overlapping).</summary>
        public static void Build(Transform parent)
        {
            float y = Land.Height(Centre.x, Centre.z) + 0.05f;
            using var surface = PropKit.Use(Surface.Painted);
            Transform pad = new GameObject("BuggyPad").transform;
            pad.SetParent(parent, false);
            pad.position = new Vector3(Centre.x, y, Centre.z);

            const float t = 0.14f;      // line width
            float hx = Half.x, hz = Half.y;
            // End bars full width; side bars run between them (they meet end-on, never overlap).
            PropKit.Block(pad, new Vector3(0f, 0f, hz - t * 0.5f), new Vector3(hx * 2f, 0.02f, t), Paint);
            PropKit.Block(pad, new Vector3(0f, 0f, -hz + t * 0.5f), new Vector3(hx * 2f, 0.02f, t), Paint);
            PropKit.Block(pad, new Vector3(-hx + t * 0.5f, 0f, 0f), new Vector3(t, 0.02f, hz * 2f - t * 2f - 0.04f), Paint);
            PropKit.Block(pad, new Vector3(hx - t * 0.5f, 0f, 0f), new Vector3(t, 0.02f, hz * 2f - t * 2f - 0.04f), Paint);

            FuelPump.Build(parent, new Vector3(PumpPosition.x, Land.Height(PumpPosition.x, PumpPosition.z), PumpPosition.z), Pump);
        }
    }
}
