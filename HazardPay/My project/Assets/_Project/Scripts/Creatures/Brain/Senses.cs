using System;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>What one creature senses of one target right now: each sense 0..1 (before the species' weights).</summary>
    public struct SenseReading
    {
        public float Sight, Hearing, Smell, Vibration;
        /// <summary>Weighted sum (the species' weights applied): how fast the meter fills, before the gain.</summary>
        public float Total;

        public bool Any => Total > 0.001f;

        public string Main
        {
            get
            {
                float m = Mathf.Max(Mathf.Max(Sight, Hearing), Mathf.Max(Smell, Vibration));
                if (m <= 0.001f) return "-";
                return m == Sight ? "sight" : m == Hearing ? "hearing" : m == Smell ? "smell" : "vibration";
            }
        }

        public override string ToString() => $"see {Sight:0.00} hear {Hearing:0.00} smell {Smell:0.00} feel {Vibration:0.00} = {Total:0.00}";
    }

    /// <summary>
    /// The four senses (docs/BUILD-PLAN.md T5.2). Pure functions of the creature, its profile and the target, so tests and
    /// the debug command can call them directly.
    /// - Sight: a cone (FOV per species), range x light (day 1, dusk 0.6, night 0.35; x1.6 if the target's lamp points at
    ///   it), crouching x0.6, standing still x0.5, sprinting x1.4; needs line of sight to the head or chest.
    /// - Hearing: footsteps (crouch-walk 1.5 m, walk 6 m, sprint 14 m) and Noise events; a wall in between halves it.
    /// - Smell: the target's scent plume blows downwind: an ellipse 2.5x the range along the wind and 0.6x across.
    ///   Carrying a carcass doubles it; standing in water halves it (hook: <see cref="InWater"/>).
    /// - Vibration: the target's ground speed (crouch-walking makes almost none), and a driven buggy (3x the range).
    /// </summary>
    public static class Senses
    {
        public const float DayLight = 1f, DawnLight = 0.8f, DuskLight = 0.6f, NightLight = 0.35f;
        public const float LampToward = 1.6f, CrouchSight = 0.6f, StillSight = 0.5f, SprintSight = 1.4f;
        public const float PlumeAlong = 2.5f, PlumeAcross = 0.6f, PlumeUpwind = 0.3f;
        public const float StepCrouch = 1.5f, StepWalk = 6f, StepSprint = 14f;
        /// <summary>Quiet Boots: how far steps still carry, walking (or crouching) and sprinting.</summary>
        public const float QuietWalk = 0.25f, QuietSprint = 0.5f;
        public const float WallMuffle = 0.5f;

        /// <summary>Is this target standing in water (today: Bloomfen's mud)? Halves its smell.</summary>
        public static Func<ICreatureTarget, bool> InWater = t => t.Transform != null && Core.Mud.Under(t.Transform.position);
        /// <summary>Is this target carrying a lure (T9)? It smells strongest of all.</summary>
        public static Func<ICreatureTarget, bool> CarriesScent = World.LureSac.CarriedBy;

        private static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>The light level outdoors now (1 by day, 0.35 at night).</summary>
        public static float LightLevel
        {
            get
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.DayCycle == null) return DayLight;
                if (gm.DayCycle.IsNight) return NightLight;
                switch (gm.DayCycle.Phase)
                {
                    case DayPhase.Dawn: return DawnLight;
                    case DayPhase.Dusk: return DuskLight;
                    default: return DayLight;
                }
            }
        }

        /// <summary>Reads every sense of <paramref name="t"/> by creature <paramref name="c"/>.</summary>
        public static SenseReading Read(Creature c, SenseProfile p, ICreatureTarget t)
        {
            var r = new SenseReading();
            if (c == null || t == null || !t.Alive || t.Transform == null) return r;
            Vector3 me = c.transform.position;
            Vector3 them = t.Transform.position;
            float d = Flat(them - me);
            bool? clear = null;

            // ---- Sight ----
            float range = SightRange(c, p, t);
            if (d < range && p.Sight > 0f)
            {
                Vector3 to = them - me;
                to.y = 0f;
                bool inCone = to.sqrMagnitude < 0.01f || Vector3.Angle(c.transform.forward, to) <= p.Fov * 0.5f;
                if (inCone)
                {
                    clear = LineOfSight(c, t);
                    if (clear.Value) r.Sight = Mathf.Clamp01((range - d) / (range * 0.5f));
                }
            }

            // ---- Hearing (footsteps; Noise events come through Brain.Hear) ----
            float steps = StepRadius(t) * p.HearingRange;
            if (steps > 0f && d < steps && p.Hearing > 0f)
            {
                if (clear == null) clear = LineOfSight(c, t);
                r.Hearing = Mathf.Clamp01(1f - d / steps) * (clear.Value ? 1f : WallMuffle);
            }

            // ---- Smell (the target is the source; its plume has to reach the creature) ----
            if (p.Smell > 0f) r.Smell = SmellStrength(them, me, SmellRange(p, t));

            // ---- Vibration ----
            if (p.Vibration > 0f)
            {
                float v = GroundShake(t);
                float vr = p.VibrationRange * Mathf.Clamp01(v / 6.5f) * StepCarry(t);
                if (vr > 0.1f && d < vr) r.Vibration = Mathf.Clamp01(1f - d / vr);
            }

            r.Total = r.Sight * p.Sight + r.Hearing * p.Hearing + r.Smell * p.Smell + r.Vibration * p.Vibration;
            return r;
        }

        /// <summary>How far this creature can see this target now (m).</summary>
        public static float SightRange(Creature c, SenseProfile p, ICreatureTarget t)
        {
            float range = p.SightRange * LightLevel * Conditions.SightMultiplier;
            if (t.LampOn && LampPointsAt(t, c.transform.position + Vector3.up * 0.5f)) range *= LampToward;
            if (t.Sprinting) range *= SprintSight;
            else
            {
                if (t.Crouching) range *= CrouchSight;
                if (t.Speed < 0.3f) range *= StillSight;
            }
            return range;
        }

        /// <summary>How far this target's footsteps carry (m): 0 standing still.</summary>
        public static float StepRadius(ICreatureTarget t)
        {
            if (t.Speed < 0.3f) return 0f;
            float carry = StepCarry(t);
            if (t.Sprinting) return StepSprint * carry;
            if (t.Crouching) return StepCrouch * carry;
            return StepWalk * Mathf.Clamp(t.Speed / 4f, 0.5f, 1.2f) * carry;
        }

        /// <summary>How much of the way this target's steps carry, heard or felt: all of it, or far less in Quiet Boots.
        /// (Overloaded and muddy steps are Noise events: they stay loud.)</summary>
        public static float StepCarry(ICreatureTarget t) => !t.QuietSteps ? 1f : t.Sprinting ? QuietSprint : QuietWalk;

        /// <summary>Ground speed felt through the ground (crouch-walking is almost silent).</summary>
        public static float GroundShake(ICreatureTarget t)
        {
            float v = t.Speed;
            if (t.Crouching) v *= 0.1f;
            else if (t.Sprinting) v *= 1.3f;
            return v;
        }

        /// <summary>This species' smell range for this target: x3 carrying a lure, x2 carrying a carcass, x0.5 standing in water.</summary>
        public static float SmellRange(SenseProfile p, ICreatureTarget t)
        {
            float r = p.SmellRange;
            if (CarriesScent(t)) r *= World.LureSac.SmellTimes;
            else if (CarriesCarcass(t)) r *= 2f;
            if (InWater(t)) r *= 0.5f;
            return r;
        }

        /// <summary>
        /// 0..1: how strongly a receiver at <paramref name="receiver"/> smells a source at <paramref name="source"/>. The plume
        /// is an ellipse stretched downwind of the source (2.5x the range along the wind, 0.6x across, 0.3x upwind).
        /// </summary>
        public static float SmellStrength(Vector3 source, Vector3 receiver, float range) => PlumeStrength(receiver, source, range);

        private static float PlumeStrength(Vector3 receiver, Vector3 source, float range)
        {
            if (range <= 0f) return 0f;
            Vector3 v = receiver - source;
            v.y = 0f;
            Vector3 w = Wind.Dir;
            float along = Vector3.Dot(v, w);
            float across = (v - w * along).magnitude;
            float a = range * (along >= 0f ? PlumeAlong : PlumeUpwind);
            float b = range * PlumeAcross;
            float e = (along / a) * (along / a) + (across / b) * (across / b);
            return Mathf.Clamp01((1f - e) * 1.5f);
        }

        /// <summary>Is the target carrying or dragging a carcass (the local player only; a crewmate's carry is synced in T12)?</summary>
        public static bool CarriesCarcass(ICreatureTarget t)
        {
            if (!(t is PlayerRefs p)) return false;
            PlayerCarry carry = p.GetComponent<PlayerCarry>();
            return carry != null && carry.Item is Carcass;
        }

        /// <summary>Is the target's lamp beam pointing at this spot (within 25 degrees)?</summary>
        public static bool LampPointsAt(ICreatureTarget t, Vector3 spot)
        {
            Vector3 beam = t is PlayerRefs p && p.Camera != null ? p.Camera.transform.forward : t.Transform.forward;
            return Vector3.Angle(beam, spot - t.EyePosition) < 25f;
        }

        /// <summary>A clear line from the creature's eyes to the target's head or chest.</summary>
        public static bool LineOfSight(Creature c, ICreatureTarget t)
        {
            Vector3 eye = c.transform.position + Vector3.up * Mathf.Max(0.5f, c.Data.bodySize.y * 0.8f);
            return Clear(c, eye, t.EyePosition, t) || Clear(c, eye, t.Transform.position + Vector3.up * 1.0f, t);
        }

        /// <summary>Nothing solid between a creature and a point (its own colliders and the target's don't count).</summary>
        public static bool Clear(Creature c, Vector3 from, Vector3 to, ICreatureTarget t = null)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(from, dir / len, hits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform h = hits[i].collider.transform;
                if (h.IsChildOf(c.transform)) continue;
                if (t != null && t.Transform != null && h.IsChildOf(t.Transform)) continue;
                if (hits[i].collider.GetComponentInParent<PlayerRefs>() != null) continue;
                if (hits[i].collider.GetComponentInParent<Creature>() != null) continue; // other creatures don't hide you
                return false;
            }
            return true;
        }

        public static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
