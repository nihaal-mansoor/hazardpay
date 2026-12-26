using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>What the creature is doing, as far as its body language is concerned.</summary>
    public enum RigPose
    {
        Idle,
        Move,
        Tell,
        Attack,
        Stagger,
        Grab,
        Hidden,
        Dead
    }

    /// <summary>
    /// Procedural animation for code-built creatures (no animation files):
    /// - legs: two-bone IK, feet stay planted and step when they fall behind, in alternating groups;
    /// - jaws and mandibles open for tells and attacks, twitch at rest;
    /// - arms (the boss's claws) dig while walking and rise for a slam;
    /// - a body chain (the Lurker's tail) follows the head like a train, with an S-wave;
    /// - the head sways and bobs.
    /// The Creature AI sets <see cref="Pose"/> and <see cref="Speed"/>; this only moves visuals.
    /// </summary>
    public class CreatureRig : MonoBehaviour
    {
        public class Leg
        {
            public Transform Hip;
            public Transform Upper, Lower, Foot;
            public float UpperLength, LowerLength;
            public Vector3 RestLocal;     // where the foot rests, in root space (on the ground)
            public Vector3 PoleLocal;     // which way the knee bends, in root space
            public int Group;
            public bool LiftsOnTell;
            public Vector3 FootWorld, From, To;
            public float StepT = 1f;
            /// <summary>The segments are finished models: never stretch them.</summary>
            public bool Modelled;
            /// <summary>Height of the ankle over the ground (the foot model hangs below it).</summary>
            public float Ankle;
            /// <summary>Set: the limb holds this point (root space) instead of walking on it (an arm that aims or grabs).</summary>
            public Vector3? Hold;
        }

        public class Jaw
        {
            public Transform Pivot;
            public Quaternion Closed, Open;
        }

        public class Arm
        {
            public Transform Shoulder;
            public Quaternion Rest;
            public float Phase;
        }

        public RigPose Pose = RigPose.Idle;
        /// <summary>Movement speed in metres per second (drives stepping and swaying).</summary>
        public float Speed;
        public Vector3 Velocity;

        public readonly List<Leg> Legs = new List<Leg>();
        public readonly List<Jaw> Jaws = new List<Jaw>();
        public readonly List<Arm> Arms = new List<Arm>();
        public readonly List<Transform> Chain = new List<Transform>();
        public Transform Head;
        public Transform Body;

        public float StepHeight = 0.15f;
        public float StepDuration = 0.18f;
        public float StepThreshold = 0.3f;
        public float ChainSpacing = 0.35f;
        public float SwayAmount = 6f;
        /// <summary>0..1: tucks the legs up under the body (the Kiter in lift-off).</summary>
        public float Fold;
        /// <summary>Its feet follow the ground, not the height it stands at (animals that live on slopes).</summary>
        public bool OnSlopes;

        private readonly List<Vector3> rail = new List<Vector3>();
        private Quaternion headRest;
        private float open, phase;
        private float deadSince = -1f;
        private int movingGroup = -1;

        public void Finish()
        {
            if (Head != null) headRest = Head.localRotation;
            foreach (Leg leg in Legs)
            {
                leg.FootWorld = transform.TransformPoint(leg.RestLocal);
                leg.StepT = 1f;
            }
            Vector3 back = -transform.forward;
            Vector3 start = Body != null ? Body.position : transform.position;
            for (int i = 0; i < Chain.Count; i++)
                Chain[i].position = start + back * ChainSpacing * (i + 1.2f);
            phase = Random.value * 10f;
        }

        // ---------- Building helpers (used by CreatureModels) ----------

        public Leg AddLeg(Transform hip, float upper, float lower, float thickness, Color colour, Vector3 restLocal,
            Vector3 poleLocal, int group, bool liftsOnTell, Mesh footMesh = null, Vector3 footScale = default)
        {
            var leg = new Leg
            {
                Hip = hip, UpperLength = upper, LowerLength = lower, RestLocal = restLocal,
                PoleLocal = poleLocal.normalized, Group = group, LiftsOnTell = liftsOnTell
            };
            leg.Upper = Segment("LegUpper", thickness, colour, 0.75f);
            leg.Lower = Segment("LegLower", thickness * 0.8f, colour, 0.35f);
            if (footMesh != null)
            {
                leg.Foot = new GameObject("Foot").transform;
                leg.Foot.SetParent(transform, false);
                World.PropKit.Piece(leg.Foot, footMesh, Vector3.zero, footScale, colour);
            }
            Legs.Add(leg);
            return leg;
        }

        /// <summary>A leg whose thigh, shin and foot get models hung on them (bones run up +y, the knee points to -z).</summary>
        public Leg AddModelLeg(Transform hip, float upper, float lower, float ankle, Vector3 restLocal, Vector3 poleLocal, int group)
        {
            Transform Bone(string name)
            {
                Transform t = new GameObject(name).transform;
                t.SetParent(transform, false);
                return t;
            }
            var leg = new Leg
            {
                Hip = hip, UpperLength = upper, LowerLength = lower, RestLocal = restLocal, PoleLocal = poleLocal.normalized, Group = group,
                Modelled = true, Ankle = ankle, Upper = Bone("LegUpper"), Lower = Bone("LegLower"), Foot = Bone("Foot")
            };
            Legs.Add(leg);
            return leg;
        }

        /// <summary>Dead on its belly: the legs lie folded along the flanks.</summary>
        public void TuckLegs()
        {
            foreach (Leg leg in Legs)
            {
                float side = Mathf.Sign(leg.RestLocal.x), end = Mathf.Sign(leg.RestLocal.z);
                leg.PoleLocal = new Vector3(side * 0.3f, -0.1f, end).normalized;
                leg.FootWorld = leg.Hip.position + transform.TransformDirection(new Vector3(side * 0.14f, -0.14f, 0f)) * (leg.UpperLength + leg.LowerLength);
                SolveLeg(leg, leg.Hip.position, leg.FootWorld);
            }
        }

        private Transform Segment(string name, float thickness, Color colour, float taper)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            World.PropKit.Piece(t, LowPoly.Limb(5, taper), Vector3.zero, new Vector3(thickness, 1f, thickness), colour);
            return t;
        }

        public void AddJaw(Transform pivot, Vector3 openEuler)
        {
            Jaws.Add(new Jaw { Pivot = pivot, Closed = pivot.localRotation, Open = pivot.localRotation * Quaternion.Euler(openEuler) });
        }

        public void AddArm(Transform shoulder, float phaseOffset)
        {
            Arms.Add(new Arm { Shoulder = shoulder, Rest = shoulder.localRotation, Phase = phaseOffset });
        }

        // ---------- Animation ----------

        private void LateUpdate() => Animate(Time.deltaTime);

        /// <summary>One step of the animation (the picture tool calls it without a running game).</summary>
        public void Animate(float dt)
        {
            if (dt <= 0f) return;
            bool dead = Pose == RigPose.Dead;
            if (dead && deadSince < 0f) deadSince = Time.time;
            if (dead && Time.time - deadSince > 2f) return; // settled: stop animating corpses

            phase += dt * (1f + Speed * 2.5f);

            float targetOpen = Pose == RigPose.Tell || Pose == RigPose.Attack || Pose == RigPose.Grab ? 1f
                : Pose == RigPose.Stagger ? 0.6f
                : dead ? 0.8f
                : 0.08f + Mathf.Max(0f, Mathf.Sin(phase * 3.1f)) * 0.12f;
            open = Mathf.MoveTowards(open, targetOpen, dt * (targetOpen > open ? 7f : 3f));
            foreach (Jaw j in Jaws) j.Pivot.localRotation = Quaternion.Slerp(j.Closed, j.Open, open);

            UpdateHead(dt, dead);
            UpdateArms(dt, dead);
            UpdateLegs(dt, dead);
            UpdateChain(dt, dead);
        }

        private void UpdateHead(float dt, bool dead)
        {
            if (Head == null) return;
            float sway = dead ? 0f : Mathf.Sin(phase * 1.3f) * SwayAmount * (0.4f + Mathf.Min(Speed, 4f) * 0.25f);
            float nod = Pose == RigPose.Tell ? -12f : dead ? 25f : Mathf.Sin(phase * 2.6f) * 3f;
            Quaternion target = headRest * Quaternion.Euler(nod, sway, 0f);
            Head.localRotation = Quaternion.RotateTowards(Head.localRotation, target, 240f * dt);
        }

        private void UpdateArms(float dt, bool dead)
        {
            foreach (Arm a in Arms)
            {
                Quaternion target;
                if (dead) target = a.Rest * Quaternion.Euler(35f, 0f, 0f);
                else if (Pose == RigPose.Tell) target = a.Rest * Quaternion.Euler(-75f, 0f, 0f);       // raised high
                else if (Pose == RigPose.Attack) target = a.Rest * Quaternion.Euler(25f, 0f, 0f);      // slammed down
                else target = a.Rest * Quaternion.Euler(Mathf.Sin(phase * 1.6f + a.Phase) * (8f + Mathf.Min(Speed, 4f) * 6f), 0f, 0f);
                float rate = Pose == RigPose.Attack ? 900f : 160f;
                a.Shoulder.localRotation = Quaternion.RotateTowards(a.Shoulder.localRotation, target, rate * dt);
            }
        }

        private void UpdateLegs(float dt, bool dead)
        {
            if (Legs.Count == 0) return;
            bool hidden = Pose == RigPose.Hidden;

            // Which group may step now: the one that isn't mid-step.
            bool anyStepping = false;
            foreach (Leg l in Legs) anyStepping |= l.StepT < 1f;
            if (!anyStepping) movingGroup = -1;

            Vector3 lead = Velocity * StepDuration * 1.6f;
            foreach (Leg leg in Legs)
            {
                Vector3 hip = leg.Hip.position;
                Vector3 target;

                if (dead)
                {
                    // Curl in: the foot tucks up under the body.
                    target = hip + leg.Hip.parent.TransformDirection(new Vector3(-Mathf.Sign(leg.RestLocal.x) * 0.3f, 0.4f, 0f)) * (leg.UpperLength + leg.LowerLength) * 0.6f;
                    leg.FootWorld = Vector3.Lerp(leg.FootWorld, target, dt * 8f);
                }
                else if (leg.Hold.HasValue)
                {
                    leg.FootWorld = Vector3.Lerp(leg.FootWorld, transform.TransformPoint(leg.Hold.Value), Mathf.Clamp01(dt * 14f));
                    leg.StepT = 1f;
                }
                else if (Pose == RigPose.Tell && leg.LiftsOnTell)
                {
                    // Raised and pawing.
                    target = hip + transform.forward * leg.UpperLength * 0.9f + Vector3.up * leg.LowerLength * 0.4f
                             + transform.up * Mathf.Sin(Time.time * 18f) * 0.04f;
                    leg.FootWorld = Vector3.Lerp(leg.FootWorld, target, dt * 12f);
                    leg.StepT = 1f;
                }
                else
                {
                    Vector3 rest = transform.TransformPoint(leg.RestLocal) + lead;
                    if (hidden) rest = transform.TransformPoint(leg.RestLocal * 0.6f) + Vector3.down * 0.5f;
                    rest.y = transform.position.y + (hidden ? -0.5f : 0f);
                    if (OnSlopes && !hidden) rest.y = Land.Height(rest.x, rest.z);

                    if (leg.StepT >= 1f)
                    {
                        float off = Vector3.Distance(Flat(leg.FootWorld), Flat(rest));
                        bool groupFree = movingGroup == -1 || movingGroup == leg.Group;
                        if (off > StepThreshold && groupFree)
                        {
                            leg.From = leg.FootWorld;
                            leg.To = rest;
                            leg.StepT = 0f;
                            movingGroup = leg.Group;
                        }
                        else if (off > StepThreshold * 3f)
                        {
                            leg.FootWorld = rest; // teleported or knocked back: snap
                        }
                    }

                    if (leg.StepT < 1f)
                    {
                        leg.StepT = Mathf.Min(1f, leg.StepT + dt / StepDuration);
                        float t = leg.StepT;
                        leg.FootWorld = Vector3.Lerp(leg.From, leg.To, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * StepHeight;
                    }
                }

                if (Fold > 0.001f && !dead)
                {
                    Vector3 tuck = hip + transform.TransformDirection(new Vector3(Mathf.Sign(leg.RestLocal.x) * 0.1f, -0.1f, Mathf.Sign(leg.RestLocal.z) * 0.12f)) * (leg.UpperLength + leg.LowerLength) * 0.9f;
                    leg.FootWorld = Vector3.Lerp(leg.FootWorld, tuck, Mathf.Clamp01(Fold * dt * 10f));
                    leg.StepT = 1f;
                }

                SolveLeg(leg, hip, leg.FootWorld);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Two-bone IK: places the knee so both segments keep their length, bending toward the pole.</summary>
        private void SolveLeg(Leg leg, Vector3 hip, Vector3 foot)
        {
            float a = leg.UpperLength, b = leg.LowerLength;
            Vector3 toFoot = foot + transform.up * leg.Ankle - hip;
            float d = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.001f);
            Vector3 dir = toFoot.sqrMagnitude > 1e-6f ? toFoot.normalized : Vector3.down;
            Vector3 pole = transform.TransformDirection(leg.PoleLocal);
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-5f) bend = Vector3.ProjectOnPlane(Vector3.up, dir);
            bend.Normalize();

            float x = (a * a - b * b + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 knee = hip + dir * x + bend * h;
            Vector3 end = hip + dir * d;

            Place(leg.Upper, hip, knee, leg.Modelled ? 1f : a, bend);
            Place(leg.Lower, knee, end, leg.Modelled ? 1f : b, bend);
            if (leg.Foot != null)
            {
                leg.Foot.position = end - transform.up * leg.Ankle;
                leg.Foot.rotation = transform.rotation;
            }
        }

        private static void Place(Transform segment, Vector3 from, Vector3 to, float length, Vector3 up)
        {
            Vector3 dir = to - from;
            if (dir.sqrMagnitude < 1e-6f) return;
            segment.position = from;
            segment.rotation = Quaternion.LookRotation(dir, up) * Quaternion.Euler(90f, 0f, 0f);
            Vector3 s = segment.localScale;
            segment.localScale = new Vector3(s.x <= 0f ? 1f : s.x, length, s.z <= 0f ? 1f : s.z);
        }

        private void UpdateChain(float dt, bool dead)
        {
            if (Chain.Count == 0 || Body == null) return;
            if (rail.Count != Chain.Count)
            {
                rail.Clear();
                foreach (Transform t in Chain) rail.Add(t.position);
            }

            // Follow the leader: each segment keeps its distance from the one in front (the "rail"),
            // then a sideways S-wave travelling down the body is added on top for display only.
            float wave = dead ? 0f : Mathf.Min(1f, Speed * 0.35f) + (Pose == RigPose.Tell ? 0.6f : 0f);
            Vector3 prev = Body.position - Body.forward * ChainSpacing * 0.6f;
            for (int i = 0; i < Chain.Count; i++)
            {
                Vector3 d = rail[i] - prev;
                d.y = 0f;
                if (d.sqrMagnitude < 1e-4f) d = -transform.forward;
                Vector3 p = prev + d.normalized * ChainSpacing;
                p.y = Mathf.Lerp(rail[i].y, Body.position.y - i * 0.03f, dt * 10f);
                rail[i] = p;

                Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                Vector3 shown = p + side * Mathf.Sin(phase * 2.2f - i * 0.9f) * 0.12f * wave * (1f + i * 0.2f);
                Vector3 look = prev - p;
                Chain[i].position = shown;
                if (look.sqrMagnitude > 1e-4f) Chain[i].rotation = Quaternion.LookRotation(look, Vector3.up);
                prev = p;
            }
        }
    }
}
