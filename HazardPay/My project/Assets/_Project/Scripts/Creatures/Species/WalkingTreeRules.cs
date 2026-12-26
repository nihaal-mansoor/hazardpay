using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// How the Walking Tree moves and fights. It has no path: it steps over the forest on its own legs. The host picks every
    /// footfall and sends it (<see cref="OnCast"/>); each machine then lifts that leg, marks the spot and brings it down, so
    /// everybody sees the same foot come down at the same time.
    /// </summary>
    public class WalkingTreeRules : SpeciesRules
    {
        // Modes.
        private const int Asleep = 0, Rising = 1, Up = 2, Down = 3;
        // Casts (plus the leg's number for the first four).
        private const int CastStep = 0, CastStamp = 10, CastQuickStamp = 20, CastKneel = 30, CastSweep = 40, CastCap = 41, CastBreak = 50;

        public const float StandingBodyDamage = 0.35f;
        private const float FallenBodyDamage = 1f, StandingKneeDamage = 0.3f, KneelingKneeDamage = 0.75f;

        private const float RiseSeconds = 2.8f, LiftSpeed = 3.2f, FallSpeed = 6f;
        private const float LiftPerBrokenLeg = 1.5f, KneelDip = 1.6f, FallenLift = 0.3f;
        private const float WalkSpeed = 2.4f, FarSpeed = 4.2f, FarDistance = 45f, EnragedPace = 1.3f, BrokenPace = 0.88f, TurnSpeed = 18f;
        private const float StepSeconds = 1.25f, StampSeconds = 1.3f, QuickStampSeconds = 1f, StepFrom = 1.3f; // every footfall is marked for at least a second
        private const float RoamRadius = 146f, KeepOff = 4.5f;

        private const float FootRadius = 2.3f, StampRadius = 3f, StepDamageShare = 0.6f, StampReach = 14f, FootReach = 9.5f;
        private const float KneelSeconds = 3.4f, ReelSeconds = 3.5f;
        private const float SweepRadius = 7f, UnderRadius = 5f, SweepTell = 1.25f, SweepSeconds = 0.6f, SweepDamage = 20f;
        private const float CapFrom = 13f, CapTo = 55f, CapFlight = 1.8f, CapRadius = 2.4f, CapDamage = 10f, CloudRadius = 3.6f, CloudSeconds = 9f;
        private const float BuggyDent = 0.12f, BodyGap = 0.4f;

        private static readonly Color Warning = new Color(1f, 0.55f, 0.2f), CloudColour = new Color(0.95f, 0.85f, 0.42f);

        private class LegState
        {
            public WalkingTreeShape.Leg View;
            public Collider[] Hits;
            public Vector3 Foot, From, To;
            public float Start, Seconds, Kneel, KneelUntil, Sag;
            public bool Stepping, Stamp, Quick, PassesBuggy;
            public GameObject Ring;
        }

        private class FallingCap
        {
            public Transform Shape;
            public GameObject Ring;
            public Vector3 From, To;
            public float Start;
        }

        private readonly LegState[] legs = new LegState[WalkingTreeShape.Legs];
        private readonly List<FallingCap> caps = new List<FallingCap>();
        private readonly List<Transform> roots = new List<Transform>();
        private Transform crown;
        private float k = 1f, shownLift, sweepAt = -99f, nextIgnore, sunk;
        private bool built;
        private GameObject sweepRing;

        private static GameManager GM => GameManager.Instance;
        private WeakPoint Knee(int i) => i < WeakPoints.Count ? WeakPoints[i] : null;
        private bool Broken(int i) { WeakPoint w = Knee(i); return w == null || w.Destroyed; }
        private int BrokenLegs { get { int n = 0; for (int i = 0; i < legs.Length; i++) if (Broken(i)) n++; return n; } }

        // =====================================================================
        // Every machine
        // =====================================================================

        public override void OnBuilt()
        {
            k = Owner.SizeScale;
            crown = new GameObject("Crown").transform;
            crown.SetParent(transform, false);
            WalkingTreeShape.BuildCrown(crown, k);
            Material trunk = WorldBuilder.CanopyTrunkMat;
            for (int i = 0; i < 9; i++) // the roots that hang from the cap
            {
                float a = i * 40f * Mathf.Deg2Rad, r = i % 2 == 0 ? 4.4f : 3.1f;
                Transform joint = new GameObject("Root").transform;
                joint.SetParent(crown, false);
                joint.localPosition = new Vector3(Mathf.Cos(a) * r, 0.6f, Mathf.Sin(a) * r) * k;
                Transform shape = WalkingTreeShape.Part(joint, "Tendril", LowPoly.Limb(5, 0.3f), new Vector3(0.3f * k, 1f, 0.3f * k), trunk);
                shape.localRotation = Quaternion.Euler(180f, 0f, 0f);
                roots.Add(joint);
            }
            for (int i = 0; i < legs.Length; i++)
            {
                var leg = legs[i] = new LegState { View = WalkingTreeShape.BuildLeg(transform, k) };
                leg.Hits = new List<Collider>(leg.View.AddColliders()).ToArray();
                leg.Foot = Ground(transform.TransformPoint(WalkingTreeShape.Foot(i) * k));
                WeakPoint knee = Knee(i);
                if (knee == null) continue;
                knee.transform.SetParent(leg.View.Knee, false);
                knee.transform.localPosition = Vector3.zero;
            }
            built = true;
            KeepPlayerOut();
            if (IsHost)
            {
                Owner.Agent.enabled = false; // it steps over things instead of walking round them
                transform.rotation = Quaternion.LookRotation(Vector3.forward); // as it stood asleep
                for (int i = 0; i < legs.Length; i++) legs[i].Foot = Ground(transform.position + WalkingTreeShape.Foot(i) * k);
                if (!Creature.SilentDeaths) Owner.Lift = WalkingTreeShape.AsleepLift * k;
                Noise.Made += Heard;
            }
            shownLift = Owner.Lift;
            if (!Creature.SilentDeaths && CanopyForest.Instance != null) CanopyForest.Instance.Wake(transform.position);
            Draw(0f);
        }

        private void OnDestroy()
        {
            Noise.Made -= Heard;
            ClearWarnings();
        }

        private static Vector3 Ground(Vector3 p) => new Vector3(p.x, Land.Height(p.x, p.z), p.z);

        public override void Look(float dt)
        {
            if (!built) return;
            shownLift = Mathf.Lerp(shownLift, Owner.Lift, 1f - Mathf.Exp(-dt * 8f));
            if (Owner.Leaving) sunk = Mathf.Min(sunk + dt * 1.1f, 24f * k); // it goes back into the ground
            for (int i = 0; i < legs.Length; i++) StepTick(i, legs[i], dt);
            Owner.BodyDamage = Mode == Down ? FallenBodyDamage : StandingBodyDamage;
            if (WeakPoints.Count > legs.Length && WeakPoints[legs.Length] != null) WeakPoints[legs.Length].SetExposed(Mode == Down);
            Draw(dt);
            CapTick();
            PushPlayer();
            if (Time.time >= nextIgnore) KeepPlayerOut();
            if (CanopyForest.Instance != null && Mode != Down && !Owner.Leaving) CanopyForest.Instance.MakeWay(transform.position, 7f * k);
        }

        private void Draw(float dt)
        {
            Vector3 middle = transform.position;
            float sway = Mathf.Sin(Time.time * 0.7f) * 1.4f, tip = 0f;
            // Down: the cap rolls back off the seed, so the way to it is open.
            float open = Mode == Down ? Mathf.Clamp01(ModeTime / 1.6f) : 0f;
            Vector3 lean = Vector3.zero;
            for (int i = 0; i < legs.Length; i++)
            {
                float down = Mathf.Max(legs[i].Kneel, legs[i].Sag * 0.6f);
                lean += (legs[i].Foot - middle) * down;
            }
            lean.y = 0f;
            tip = Mathf.Min(11f, lean.magnitude * 1.3f);
            Quaternion tilt = lean.sqrMagnitude > 0.01f ? Quaternion.AngleAxis(tip * (1f - open), Vector3.Cross(Vector3.up, lean.normalized)) : Quaternion.identity;
            crown.position = middle + Vector3.up * (shownLift - sunk + open * 3f * k) - transform.forward * (open * 2.5f * k);
            crown.rotation = tilt * transform.rotation * Quaternion.Euler(-24f * open + sway * 0.5f, 0f, sway);

            for (int i = 0; i < legs.Length; i++)
            {
                LegState leg = legs[i];
                leg.Kneel = Mathf.MoveTowards(leg.Kneel, Time.time < leg.KneelUntil && !Broken(i) ? 1f : 0f, dt * 2.2f);
                leg.Sag = Mathf.MoveTowards(leg.Sag, Broken(i) ? 1f : 0f, dt * 1.6f);
                Vector3 hip = crown.TransformPoint(WalkingTreeShape.Hip(i) * k), foot = leg.Foot + Vector3.down * sunk;
                Vector3 out_ = hip - middle;
                out_.y = 0f;
                out_ = out_.sqrMagnitude > 0.01f ? out_.normalized : transform.forward;
                Vector3 knee = Bend(foot, hip, (out_ + Vector3.up * 0.25f).normalized);
                Vector3 span = hip - foot;
                span.y = 0f;
                Vector3 kneeling = foot + span * 0.35f + Vector3.up * 1.5f * k;
                Vector3 sagging = foot + span * 0.5f + out_ * 2.4f * k + Vector3.up * Mathf.Min(1.1f * k, (hip.y - foot.y) * 0.4f);
                knee = Vector3.Lerp(Vector3.Lerp(knee, kneeling, leg.Kneel), sagging, leg.Sag);
                leg.View.Place(foot, knee, hip);
            }

            // The hanging roots: idle, then lit and drawn up, then swung out flat.
            float since = Time.time - sweepAt;
            bool telling = since < SweepTell, swinging = !telling && since < SweepTell + SweepSeconds;
            float length = Mathf.Clamp(shownLift - 1.1f * k, 0.6f, 9f * k), spread = telling ? -14f : swinging ? 52f : 0f;
            Material look = telling || swinging ? WorldBuilder.CanopyGillMat : WorldBuilder.CanopyTrunkMat;
            for (int i = 0; i < roots.Count; i++)
            {
                Transform r = roots[i];
                Vector3 away = r.localPosition;
                away.y = 0f;
                float idle = Mathf.Sin(Time.time * 0.9f + i * 1.7f) * 5f;
                float spin = swinging ? (since - SweepTell) / SweepSeconds * 300f : 0f;
                Quaternion want = Quaternion.Euler(0f, spin, 0f) * Quaternion.AngleAxis(-(spread + idle), Vector3.Cross(Vector3.up, away.normalized));
                r.localRotation = Quaternion.Slerp(r.localRotation, want, dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * (swinging ? 14f : 5f)));
                Transform shape = r.GetChild(0);
                float grown = length * (swinging ? 0.95f : 1f) * (i % 2 == 0 ? 1f : 0.82f);
                shape.localScale = new Vector3(shape.localScale.x, Mathf.MoveTowards(shape.localScale.y, grown, dt <= 0f ? 99f : dt * 9f), shape.localScale.z);
                var skin = shape.GetComponent<MeshRenderer>();
                if (skin.sharedMaterial != look) skin.sharedMaterial = look;
            }
            if (sweepRing != null && since > SweepTell + 0.1f) Destroy(sweepRing);
        }

        /// <summary>Where the knee goes when both halves keep their length.</summary>
        private Vector3 Bend(Vector3 foot, Vector3 hip, Vector3 towards)
        {
            float half = WalkingTreeShape.SegmentLength * k;
            Vector3 span = hip - foot;
            float d = Mathf.Min(span.magnitude, half * 2f);
            Vector3 side = Vector3.ProjectOnPlane(towards, span.normalized);
            float reach = Mathf.Sqrt(Mathf.Max(0f, half * half - d * d * 0.25f));
            return foot + span * 0.5f + (side.sqrMagnitude > 0.001f ? side.normalized : Vector3.zero) * Mathf.Min(reach, 4.5f * k);
        }

        public override void OnCast(int what, Vector3 at)
        {
            if (!built) return;
            if (what >= CastStep && what < CastStep + 4) BeginStep(legs[what - CastStep], at, StepSeconds, false, false);
            else if (what >= CastStamp && what < CastStamp + 4) BeginStep(legs[what - CastStamp], at, StampSeconds, true, false);
            else if (what >= CastQuickStamp && what < CastQuickStamp + 4) BeginStep(legs[what - CastQuickStamp], at, QuickStampSeconds, true, true);
            else if (what >= CastKneel && what < CastKneel + 4) legs[what - CastKneel].KneelUntil = Time.time + KneelSeconds;
            else if (what >= CastBreak && what < CastBreak + 4)
            {
                Vector3 knee = legs[what - CastBreak].View.Knee.position;
                Particles.Burst(Puff.Goo, knee, Vector3.up, 26, new Color(1f, 0.72f, 0.35f), 1.3f);
                Particles.Burst(Puff.Dust, legs[what - CastBreak].Foot, Vector3.up, 16, null, 1.4f);
                Sfx.PlayAtLocal(Sfx.Tremor, knee, 1f);
            }
            else if (what == CastSweep)
            {
                sweepAt = Time.time;
                if (sweepRing != null) Destroy(sweepRing);
                sweepRing = Fx.GroundRing(Ground(at), SweepRadius * k, Warning);
                Sfx.PlayAtLocal(Sfx.Hiss, at + Vector3.up * 2f, 1f);
                Sfx.PlayAtLocal(Sfx.Charge, at + Vector3.up * 2f, 0.7f);
            }
            else if (what == CastCap) DropCap(at);
        }

        private void BeginStep(LegState leg, Vector3 to, float seconds, bool stamp, bool quick)
        {
            if (leg.Ring != null) Destroy(leg.Ring);
            leg.From = leg.Foot;
            leg.To = Ground(to);
            leg.Start = Time.time;
            leg.Seconds = seconds;
            leg.Stepping = true;
            leg.Stamp = stamp;
            leg.Quick = quick;
            leg.KneelUntil = 0f;
            leg.Ring = Fx.GroundRing(leg.To, (stamp ? StampRadius : FootRadius) * k, stamp ? Warning : new Color(0.75f, 0.6f, 0.95f));
            Sfx.PlayAtLocal(stamp ? Sfx.Charge : Sfx.HeavyStep, leg.To + Vector3.up * 2f, stamp ? 1f : 0.7f);
            LetBuggyPass(leg, true);
        }

        /// <summary>Up, across, a moment above the mark, and down.</summary>
        private void StepTick(int i, LegState leg, float dt)
        {
            if (!leg.Stepping)
            {
                Buggy buggy = Buggy.Instance;
                if (leg.PassesBuggy && (buggy == null || buggy.DistanceToBody(leg.Foot + Vector3.up) > 1.8f * k)) LetBuggyPass(leg, false);
                return;
            }
            float t = Mathf.Clamp01((Time.time - leg.Start) / leg.Seconds);
            float across = Mathf.SmoothStep(0f, 1f, t / 0.75f);
            float height = (leg.Stamp ? 5f : 3f) * k * (t < 0.85f ? Mathf.SmoothStep(0f, 1f, t / 0.45f) : 1f - Mathf.Pow((t - 0.85f) / 0.15f, 2f));
            leg.Foot = Vector3.Lerp(leg.From, leg.To, across) + Vector3.up * height;
            if (t < 1f) return;

            leg.Stepping = false;
            leg.Foot = leg.To;
            if (leg.Ring != null) Destroy(leg.Ring);
            Particles.Burst(Puff.Dust, leg.To + Vector3.up * 0.2f, Vector3.up, leg.Stamp ? 26 : 14, null, leg.Stamp ? 1.8f : 1.2f);
            Sfx.PlayAtLocal(Sfx.KickHit, leg.To + Vector3.up, leg.Stamp ? 1f : 0.7f);
            if (leg.Stamp) Sfx.PlayAtLocal(Sfx.Tremor, leg.To + Vector3.up, 0.8f);
            if (IsHost) Landed(i, leg);
        }

        private void DropCap(Vector3 at)
        {
            var shape = new GameObject("FallingCap").transform;
            WalkingTreeShape.Part(shape, "Top", LowPoly.Dome(9, 3), new Vector3(1.7f, 1.3f, 1.7f), WorldBuilder.CanopyCapMat);
            Transform under = WalkingTreeShape.Part(shape, "Glow", LowPoly.Limb(9, 0.3f), new Vector3(1.5f, 0.5f, 1.5f), WorldBuilder.CanopyGlow(CloudColour));
            under.localPosition = Vector3.up * 0.06f;
            under.localRotation = Quaternion.Euler(180f, 0f, 0f);
            Vector3 from = crown.position + Vector3.up * 2f + Quaternion.Euler(0f, Mathf.Repeat(at.x * 37f, 360f), 0f) * Vector3.forward * 5f * k;
            shape.position = from;
            caps.Add(new FallingCap { Shape = shape, From = from, To = Ground(at), Start = Time.time, Ring = Fx.GroundRing(Ground(at), CapRadius, CloudColour) });
            Sfx.PlayAtLocal(Sfx.Swing, from, 1f);
        }

        private void CapTick()
        {
            for (int i = caps.Count - 1; i >= 0; i--)
            {
                FallingCap c = caps[i];
                float t = Mathf.Clamp01((Time.time - c.Start) / CapFlight);
                c.Shape.position = Vector3.Lerp(c.From, c.To, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 5f;
                c.Shape.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 6f) * 14f, Time.time * 160f, 0f);
                if (t < 1f) continue;
                caps.RemoveAt(i);
                Destroy(c.Shape.gameObject);
                if (c.Ring != null) Destroy(c.Ring);
                Particles.Burst(Puff.Goo, c.To + Vector3.up * 0.4f, Vector3.up, 16, CloudColour, 1.2f);
                Sfx.PlayAtLocal(Sfx.Weak, c.To, 1f);
                Spores.AddCloud(c.To, CloudRadius, CloudSeconds);
                if (IsHost) Owner.RulesBlast(c.To, CapRadius, CapDamage, 3f, 2f, 0.25f);
            }
        }

        private void ClearWarnings()
        {
            foreach (LegState leg in legs) if (leg != null && leg.Ring != null) Destroy(leg.Ring);
            foreach (FallingCap c in caps)
            {
                if (c.Shape != null) Destroy(c.Shape.gameObject);
                if (c.Ring != null) Destroy(c.Ring);
            }
            caps.Clear();
            if (sweepRing != null) Destroy(sweepRing);
        }

        // ---------- solid legs that never trap anybody ----------

        /// <summary>The player's own body never collides with the legs (a moving trunk would crush it): <see cref="PushPlayer"/> does that softly.</summary>
        private void KeepPlayerOut()
        {
            nextIgnore = Time.time + 2f; // forgotten whenever the player's collider was switched off (respawn, buggy seat)
            Collider body = GM != null && GM.Player != null ? GM.Player.Body : null;
            if (body == null) return;
            foreach (LegState leg in legs)
                foreach (Collider c in leg.Hits) Physics.IgnoreCollision(c, body, true);
        }

        private void PushPlayer()
        {
            if (GM == null || GM.Player == null || !GM.Player.Alive || Buggy.LocalSeated) return;
            if (!(GM.Player.Body is CharacterController body) || !body.enabled) return;
            Vector3 p = body.bounds.center;
            foreach (LegState leg in legs)
            {
                Vector3 knee = leg.View.Knee.position, foot = leg.Foot;
                if (sunk > 2f || Mathf.Min(foot.y, knee.y) > p.y + 1.2f) continue; // in the air
                Vector3 near = OnSegment(foot, knee, p), away = p - near;
                if (Mathf.Abs(away.y) > 1.6f) continue;
                away.y = 0f;
                float need = WalkingTreeShape.LegRadius * k + BodyGap, d = away.magnitude;
                if (d >= need) continue;
                if (d < 0.05f) away = GM.Player.transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.0001f) away = Vector3.right;
                body.Move(away.normalized * Mathf.Min(need - d, 0.35f));
            }
        }

        private static Vector3 OnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
        }

        /// <summary>A leg in motion goes through the buggy instead of flinging it; planted, it is a wall again.</summary>
        private static void LetBuggyPass(LegState leg, bool pass)
        {
            leg.PassesBuggy = pass;
            if (Buggy.Instance == null) return;
            foreach (Collider part in Buggy.Instance.GetComponentsInChildren<Collider>())
                foreach (Collider c in leg.Hits) if (c.enabled && part.enabled) Physics.IgnoreCollision(c, part, pass);
        }

        // =====================================================================
        // The host decides
        // =====================================================================

        private float busyUntil, nextStamp, nextSweep, nextCap, nextFocus, sweepHits = -1f, shotAt = -99f;
        private Vector3 focus, focusBefore, focusPace, shotFrom, velocity;
        private bool hasFocus, focusIsFlare;
        private ICreatureTarget focusOn;
        private int kneeling = -1;

        private void Heard(Vector3 at, float radius)
        {
            if (radius < Noise.Gunshot * 0.9f || Buggy.Instance != null && Vector3.Distance(at, Buggy.Instance.transform.position) < 1f) return;
            shotAt = Time.time;
            shotFrom = at;
        }

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Owner.Staggered) return false;
            if (Mode == Asleep) Mode = Rising;
            if (Mode == Rising)
            {
                Owner.Lift = Mathf.Lerp(WalkingTreeShape.AsleepLift, WalkingTreeShape.StandLift, Mathf.SmoothStep(0f, 1f, ModeTime / RiseSeconds)) * k;
                if (ModeTime < RiseSeconds) return true;
                nextStamp = Time.time + 2f;
                nextSweep = Time.time + 4f;
                nextCap = Time.time + 8f;
                Mode = Up;
            }
            int broken = BrokenLegs;
            if (broken >= legs.Length && Mode != Down)
            {
                Mode = Down;
                nextSweep = Time.time + 5f;
            }
            Focus(dt);
            Sweeping();
            if (Mode == Down) { FallenTick(dt); return true; }

            bool kneels = kneeling >= 0 && Time.time < legs[kneeling].KneelUntil && !Broken(kneeling);
            float lift = (WalkingTreeShape.StandLift - broken * LiftPerBrokenLeg - (kneels ? KneelDip : 0f)) * k;
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, lift, LiftSpeed * dt);
            velocity = Vector3.zero;
            if (Time.time < busyUntil) return true;
            if (hasFocus && Attack()) return true;
            Walk(dt, broken);
            return true;
        }

        /// <summary>What is brightest and hottest from here: lamps, shots, a running engine, and above all a burning flare.</summary>
        private void Focus(float dt)
        {
            if (focusOn != null && focusOn.Alive && focusOn.Transform != null)
            {
                focus = focusOn.Transform.position;
                focusPace = Vector3.Lerp(focusPace, (focus - focusBefore) / Mathf.Max(0.001f, dt), 1f - Mathf.Exp(-dt * 5f));
                focusBefore = focus;
            }
            if (Time.time < nextFocus) return;
            nextFocus = Time.time + 0.5f;
            float best = -99f;
            ICreatureTarget who = null;
            hasFocus = false;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null || GM.Ship.Contains(t.Transform.position) || Regions.At(t.Transform.position) != 5) continue;
                float heat = Heat(t);
                if (t == focusOn) heat += 0.5f; // it doesn't swap back and forth
                if (heat > best) { best = heat; who = t; hasFocus = true; }
            }
            LitMarker flare = null;
            foreach (LitMarker m in LitMarker.All)
            {
                if (m == null || !m.IsFlare || Flat(m.transform.position) > 50f) continue;
                float heat = 4.5f - Flat(m.transform.position) / 25f;
                if (heat > best) { best = heat; flare = m; hasFocus = true; }
            }
            focusIsFlare = flare != null;
            if (focusIsFlare)
            {
                focusOn = null;
                focus = flare.transform.position;
                focusPace = Vector3.zero;
            }
            else if (who != focusOn)
            {
                focusOn = who;
                focusPace = Vector3.zero;
                if (who != null) focus = focusBefore = who.Transform.position;
            }
        }

        private float Heat(ICreatureTarget t)
        {
            Vector3 p = t.Transform.position;
            float heat = 1f - Flat(p) / 25f;
            if (t.LampOn) heat += 1.5f;
            if (t.Crouching) heat -= 0.4f;
            if (Time.time - shotAt < 5f && (shotFrom - p).magnitude < 5f) heat += 2f;
            Buggy buggy = Buggy.Instance;
            if (buggy != null && buggy.EngineRunning && (buggy.transform.position - p).sqrMagnitude < 12f) heat += 2f;
            return heat;
        }

        private float Flat(Vector3 p)
        {
            p -= transform.position;
            p.y = 0f;
            return p.magnitude;
        }

        /// <summary>True: it started something and stands still for it.</summary>
        private bool Attack()
        {
            float haste = Owner.Enraged ? 0.7f : 1f;
            if (Time.time >= nextSweep && SomebodyUnder())
            {
                nextSweep = Time.time + Random.Range(7f, 11f) * haste;
                BeginSweep();
                return true;
            }
            float d = Flat(focus);
            if (Time.time >= nextStamp && d < StampReach * k && !AnyStepping())
            {
                int leg = LegFor(focus);
                if (leg >= 0)
                {
                    nextStamp = Time.time + StampSeconds + Random.Range(2.4f, 3.8f) * haste;
                    busyUntil = Time.time + StampSeconds + 0.1f;
                    Cast(CastStamp + leg, StampSpot(leg));
                    return true;
                }
            }
            if (Time.time >= nextCap && d > CapFrom && d < CapTo && !focusIsFlare)
            {
                nextCap = Time.time + Random.Range(5f, 8f) * haste;
                Vector3 spread = Random.insideUnitSphere * 1.5f;
                Cast(CastCap, Ground(focus + focusPace * (CapFlight * 0.6f) + new Vector3(spread.x, 0f, spread.z)));
                if (Owner.Enraged) Cast(CastCap, Ground(focus + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 5f));
            }
            return false;
        }

        private bool AnyStepping()
        {
            foreach (LegState leg in legs) if (leg.Stepping) return true;
            return false;
        }

        /// <summary>The sound leg whose hip is nearest to the spot (-1: none).</summary>
        private int LegFor(Vector3 at)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < legs.Length; i++)
            {
                if (Broken(i)) continue;
                Vector3 d = transform.TransformPoint(WalkingTreeShape.Foot(i) * k) - at;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; }
            }
            return best;
        }

        /// <summary>Where the target will be if it keeps going, as far as the leg reaches and beside the mushrooms.</summary>
        private Vector3 StampSpot(int leg)
        {
            Vector3 at = focus + Vector3.ClampMagnitude(focusPace, 5f) * 0.5f;
            Vector3 hip = transform.TransformPoint(WalkingTreeShape.Hip(leg) * k), way = at - hip;
            way.y = 0f;
            at = hip + Vector3.ClampMagnitude(way, FootReach * k);
            return Footing(at);
        }

        private static Vector3 Footing(Vector3 at) => CanopyForest.Instance != null ? CanopyForest.Instance.BesideTrunks(at, 1.5f) : Ground(at);

        /// <summary>A foot came down.</summary>
        private void Landed(int i, LegState leg)
        {
            float radius = (leg.Stamp ? StampRadius : FootRadius) * k;
            float damage = Owner.Data.attackDamage * (leg.Stamp ? 1f : StepDamageShare);
            int hits = Owner.IsDead ? 0 : Owner.RulesBlast(leg.To, radius, damage, 9f, 4f, 0.6f);
            Buggy buggy = Buggy.Instance;
            if (buggy != null && buggy.DistanceToBody(leg.To) < radius * 0.6f) buggy.Damage(BuggyDent);
            if (!leg.Stamp || Mode != Up || Broken(i)) return;
            if (hits > 0) return;
            if (Owner.Enraged && !leg.Quick && hasFocus && Flat(focus) < StampReach * k)
            {
                Cast(CastQuickStamp + i, StampSpot(i));
                busyUntil = Time.time + QuickStampSeconds + 0.1f;
                return;
            }
            // Nothing under the foot: the leg gives and the knee is in reach.
            kneeling = i;
            busyUntil = Time.time + KneelSeconds;
            nextStamp = Mathf.Max(nextStamp, busyUntil + 1f);
            Cast(CastKneel + i, leg.To);
        }

        private bool SomebodyUnder()
        {
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Alive && t.Transform != null && Flat(t.Transform.position) < UnderRadius * k) return true;
            return false;
        }

        private void BeginSweep()
        {
            busyUntil = Time.time + SweepTell + SweepSeconds;
            sweepHits = Time.time + SweepTell + 0.1f;
            Cast(CastSweep, transform.position);
        }

        /// <summary>The roots swing out flat: whoever ducks or stands clear is missed.</summary>
        private void Sweeping()
        {
            if (sweepHits < 0f || Time.time < sweepHits) return;
            sweepHits = -1f;
            Sfx.PlayAt(Sfx.Swing, transform.position + Vector3.up * 1.5f, 1f);
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || t.Crouching || Flat(t.Transform.position) > SweepRadius * k) continue;
                Vector3 away = t.Transform.position - transform.position;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                Owner.RulesHit(t, SweepDamage, away * 9f + Vector3.up * 3f);
            }
        }

        private void Walk(float dt, int broken)
        {
            Region region = Regions.Get(5);
            Vector3 goal = hasFocus ? focus : CanopyMap.World(CanopyMap.Arena);
            Vector3 way = goal - transform.position;
            way.y = 0f;
            float far = way.magnitude;
            if (far > KeepOff * k)
            {
                bool alone = far > FarDistance && Owner.NearestContractor(FarDistance * 0.7f) == null;
                float speed = (alone ? FarSpeed : WalkSpeed) * (Owner.Enraged ? EnragedPace : 1f) * Mathf.Pow(BrokenPace, broken);
                velocity = way / far * speed;
                Vector3 next = transform.position + velocity * dt, off = next - CanopyMap.World(region.Centre);
                off.y = 0f;
                if (off.magnitude > RoamRadius) next = CanopyMap.World(region.Centre) + off.normalized * RoamRadius;
                next.y = Mathf.MoveTowards(transform.position.y, Land.Height(next.x, next.z), dt * 1.5f);
                transform.position = next;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), TurnSpeed * dt);
            }

            // Two legs at a time, crosswise: the pair that has fallen behind most takes the next step.
            if (AnyStepping()) return;
            float a = Mathf.Max(Behind(0), Behind(3)), b = Mathf.Max(Behind(1), Behind(2));
            if (Mathf.Max(a, b) < StepFrom * k) return;
            foreach (int i in a >= b ? new[] { 0, 3 } : new[] { 1, 2 })
                if (Behind(i) > 0.5f * k) Cast(CastStep + i, Footing(RestSpot(i) + velocity * (StepSeconds * 1.4f)));
        }

        private Vector3 RestSpot(int i) => transform.TransformPoint(WalkingTreeShape.Foot(i) * k);

        private float Behind(int i)
        {
            Vector3 d = RestSpot(i) + velocity * (StepSeconds * 0.7f) - legs[i].Foot;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>All four legs are gone: it lies there, lashes out with its roots and sheds caps.</summary>
        private void FallenTick(float dt)
        {
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, FallenLift * k, FallSpeed * dt);
            if (Time.time < busyUntil) return;
            if (Time.time >= nextSweep && SomebodyUnder())
            {
                nextSweep = Time.time + Random.Range(5f, 7f);
                BeginSweep();
            }
            else if (Time.time >= nextCap && hasFocus && !focusIsFlare)
            {
                nextCap = Time.time + Random.Range(6f, 9f);
                Cast(CastCap, Ground(focus));
            }
        }

        // ---------- hurt ----------

        public override float DamageFactor(HitInfo hit, HitZone zone)
        {
            if (zone != HitZone.Weak || hit.Collider == null) return 1f;
            for (int i = 0; i < legs.Length; i++)
                if (Knee(i) != null && hit.Collider.gameObject == Knee(i).gameObject)
                    return Time.time < legs[i].KneelUntil ? KneelingKneeDamage : StandingKneeDamage;
            return 1f;
        }

        public override void OnWeakPointGone(WeakPoint w, int left)
        {
            int leg = WeakPoints.IndexOf(w);
            if (leg < 0 || leg >= legs.Length) return;
            busyUntil = Time.time + ReelSeconds;
            nextStamp = Mathf.Max(nextStamp, busyUntil + 0.5f);
            Cast(CastBreak + leg, legs[leg].Foot);
            foreach (ICreatureTarget t in Targets.All.ToArray())
                if (t != null && t.Alive && t.Transform != null && Flat(t.Transform.position) < 25f) t.Shake(0.5f);
            Creature.RulesAnnounce(left > 0 ? "A leg gives way! It sinks lower." : "It's down! Go for the glowing heart under the cap!", 4f);
        }

        // ---------- dead ----------

        public override void OnDied()
        {
            ClearWarnings();
            foreach (LegState leg in legs)
            {
                if (leg == null) continue;
                foreach (Collider c in leg.Hits) if (c != null) DestroyImmediate(c.gameObject);
            }
            if (!built) return;
            built = false;
            if (Creature.SilentDeaths)
            {
                foreach (LegState leg in legs) DestroyImmediate(leg.View.Root.gameObject);
                DestroyImmediate(crown.gameObject);
                return;
            }
            var remains = new GameObject("WalkingTreeRemains").AddComponent<WalkingTreeRemains>();
            remains.transform.SetPositionAndRotation(transform.position, transform.rotation);
            crown.SetParent(remains.transform, true);
            remains.Crown = crown;
            foreach (LegState leg in legs)
            {
                leg.View.Root.SetParent(remains.transform, true);
                remains.Legs.Add((leg.View, leg.View.Foot.position, leg.View.Knee.position, crown.TransformPoint(WalkingTreeShape.Hip(remains.Legs.Count) * k)));
            }
            Sfx.PlayAtLocal(Sfx.Tremor, transform.position, 1f);
        }
    }

    /// <summary>What is left of it besides the body: the cap slides off behind, the trunks fall outwards, and all of it sinks into the ground.</summary>
    public class WalkingTreeRemains : MonoBehaviour
    {
        private const float FallSeconds = 1.9f, LieSeconds = 16f, SinkSeconds = 9f, SinkDepth = 13f;

        internal Transform Crown;
        internal readonly List<(WalkingTreeShape.Leg leg, Vector3 foot, Vector3 knee, Vector3 hip)> Legs = new List<(WalkingTreeShape.Leg, Vector3, Vector3, Vector3)>();
        private Vector3 crownFrom;
        private Quaternion crownTurn;
        private float born;
        private bool thud;

        private void Start()
        {
            born = Time.time;
            crownFrom = Crown.position;
            crownTurn = Crown.rotation;
        }

        private void Update()
        {
            float age = Time.time - born, t = Mathf.Clamp01(age / FallSeconds), fall = t * t;
            float sink = Mathf.Clamp01((age - FallSeconds - LieSeconds) / SinkSeconds) * SinkDepth;
            Vector3 down = Vector3.down * sink, middle = transform.position;
            // Behind the body and tipped away from it, so the way to the body stays open.
            Crown.position = Vector3.Lerp(crownFrom, middle - transform.forward * 11f + Vector3.down * 1.2f, fall) + down;
            Crown.rotation = Quaternion.Slerp(crownTurn, transform.rotation * Quaternion.Euler(-28f, 0f, 6f), fall);
            foreach ((WalkingTreeShape.Leg leg, Vector3 foot, Vector3 knee, Vector3 hip) in Legs)
            {
                Vector3 away = foot - middle;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : transform.right;
                leg.Place(foot + down, Vector3.Lerp(knee, foot + away * 7f + Vector3.up * 0.5f, fall) + down, Vector3.Lerp(hip, foot + away * 14f + Vector3.up * 0.4f, fall) + down);
            }
            if (t >= 1f && !thud)
            {
                thud = true;
                Sfx.PlayAtLocal(Sfx.Tremor, Crown.position, 1f);
                Particles.Burst(Puff.Dust, Crown.position + Vector3.up, Vector3.up, 40, null, 2.2f);
            }
            if (sink >= SinkDepth) Destroy(gameObject);
        }
    }
}
