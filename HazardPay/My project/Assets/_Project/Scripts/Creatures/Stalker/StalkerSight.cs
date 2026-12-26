using System;
using HazardPay.Core;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What the crew can see, from the Stalker's point of view: who looks where, what is in the way, and what is lit.
    /// Pure questions, no state.
    /// </summary>
    public static class StalkerSight
    {
        /// <summary>Within this of the middle of someone's view, in the open and in range: they have seen it.</summary>
        public const float SeenAngle = 25f, SeenRange = 45f;
        /// <summary>Half of a contractor's field of view.</summary>
        public const float ViewHalf = 50f;
        /// <summary>A burning flare this close hurts its eyes.</summary>
        public const float FlareRange = 8f;
        private const float TorchRange = 26f, TorchHalf = 25f, HeadlightRange = 35f, HeadlightHalf = 25f;

        public static bool Living(ICreatureTarget t) => t != null && !(t is Object o && o == null) && t.Transform != null && t.Alive;

        public static bool Aboard(ICreatureTarget t)
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.Ship != null && gm.Ship.Contains(t.Transform.position);
        }

        public static Vector3 FlatForward(ICreatureTarget t)
        {
            Vector3 f = t.ViewForward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.02f) f = t.Transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        /// <summary>How far off the middle of their view a point on the ground plan is (0 ahead, 180 behind).</summary>
        public static float FlatAngle(ICreatureTarget t, Vector3 p)
        {
            Vector3 to = p - t.Transform.position;
            to.y = 0f;
            return to.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(FlatForward(t), to);
        }

        /// <summary>The parts of it that can be seen: low when it creeps, up to the head when it stands.</summary>
        private static float Low(bool tall) => tall ? 1.1f : 0.5f;
        private static float High(bool tall) => tall ? 2.35f : 1.1f;

        /// <summary>Nothing stands between their eyes and it.</summary>
        public static bool Exposed(Creature c, ICreatureTarget t, Vector3 feet, bool tall)
        {
            Vector3 eye = t.EyePosition;
            return Senses.Clear(c, eye, feet + Vector3.up * High(tall), t) || Senses.Clear(c, eye, feet + Vector3.up * Low(tall), t);
        }

        /// <summary>It is inside this half-angle of their view, within range, with nothing in the way.</summary>
        public static bool InView(Creature c, ICreatureTarget t, Vector3 feet, bool tall, float half, float range)
        {
            Vector3 eye = t.EyePosition;
            Vector3 high = feet + Vector3.up * High(tall), low = feet + Vector3.up * Low(tall);
            if ((high - eye).sqrMagnitude > range * range) return false;
            Vector3 f = t.ViewForward;
            bool a = Vector3.Angle(f, high - eye) < half, b = Vector3.Angle(f, low - eye) < half;
            // A view is wider than it is high only on screen: looking a little up or down doesn't blind anyone.
            if (!a && !b && !(half >= ViewHalf && Mathf.Abs(f.y) < 0.5f && FlatAngle(t, feet) < half)) return false;
            return Exposed(c, t, feet, tall);
        }

        /// <summary>The first living contractor who has it in view (<paramref name="but"/> left out), or null.</summary>
        public static ICreatureTarget Viewer(Creature c, Vector3 feet, bool tall, float half, float range, ICreatureTarget but = null)
        {
            foreach (ICreatureTarget t in Targets.All)
                if (Living(t) && t != but && InView(c, t, feet, tall, half, range)) return t;
            return null;
        }

        /// <summary>The living contractor nearest to a point who isn't aboard (null: nobody is out).</summary>
        public static ICreatureTarget Nearest(Vector3 p, out float distance, Predicate<ICreatureTarget> only = null)
        {
            ICreatureTarget best = null;
            distance = float.MaxValue;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Living(t) || (only != null && !only(t))) continue;
                float d = Senses.Flat(t.Transform.position - p);
                if (d < distance) { distance = d; best = t; }
            }
            return best;
        }

        // ---------- Light ----------

        public static bool FlareLit(Vector3 p, float range = FlareRange)
        {
            foreach (LitMarker m in LitMarker.All)
                if (m != null && m.IsFlare && (m.transform.position - p).sqrMagnitude < range * range) return true;
            return false;
        }

        public static bool ShipLit(Vector3 p)
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.InShipLight(p);
        }

        /// <summary>No lamp, flare or glow stick within 10 m, and out of the ship's light.</summary>
        public static bool Dark(Vector3 p)
        {
            foreach (LitMarker m in LitMarker.All)
                if (m != null && (m.transform.position - p).sqrMagnitude < 100f) return false;
            foreach (NightLamp l in NightLamp.All)
                if (l != null && l.Light != null && l.Light.enabled && Senses.Flat(l.transform.position - p) < 10f) return false;
            return !ShipLit(p);
        }

        /// <summary>Somebody holds a flashlight beam on it, or the buggy's headlights do. The one it has pinned doesn't count.</summary>
        public static bool Beamed(Creature c, Vector3 feet, bool tall, ICreatureTarget pinned)
        {
            foreach (ICreatureTarget t in Targets.All)
                if (Living(t) && t != pinned && t.LampOn && InView(c, t, feet, tall, TorchHalf, TorchRange)) return true;
            return HeadlightOn(c, feet + Vector3.up);
        }

        private static bool HeadlightOn(Creature c, Vector3 p)
        {
            Buggy b = Buggy.Instance;
            if (b == null || !b.EngineRunning) return false;
            Vector3 from = b.transform.position + Vector3.up * 0.9f + b.transform.forward * 1.6f;
            Vector3 to = p - from;
            if (to.magnitude > HeadlightRange || Vector3.Angle(b.transform.forward, to) > HeadlightHalf) return false;
            int n = Physics.RaycastNonAlloc(from, to.normalized, hits, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform h = hits[i].collider.transform;
                if (h.IsChildOf(c.transform) || h.IsChildOf(b.transform) || h.GetComponentInParent<Creature>() != null) continue;
                if (h.GetComponentInParent<Player.PlayerRefs>() != null) continue;
                return false;
            }
            return true;
        }

        private static readonly RaycastHit[] hits = new RaycastHit[24];
    }
}
