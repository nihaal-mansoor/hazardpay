using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy's weak points (docs/BUILD-PLAN.md T4): fuel, damage, noise, creatures biting it, roadkill. The core physics is in Buggy.cs.
    /// Everything that ticks here runs from <see cref="Buggy.PhysicsStep"/> with its dt (so the tests, which step the physics by hand, see it).
    /// </summary>
    public partial class Buggy
    {
        // ---------- Tunables ----------
        /// <summary>A full tank lasts this long at full throttle (seconds).</summary>
        public const float TankSeconds = 300f;
        /// <summary>Idling burns this fraction of the full-throttle rate.</summary>
        public const float IdleBurn = 0.125f;
        public const float DamagedBelow = 0.3f;
        private const float DamageDivisor = 120000f;
        private const float HeavyCreatureKg = 300f;
        private const float StopHardAbove = 6f;
        private const float TerrainHitAbove = 9f;
        private const float CreatureBite = 0.0002f; // per kilogram, every 1.2 s: a Scuttler needs about 3 minutes to wreck it, a Chameleon 50 s, a Rustback 16 s
        private const float RamAbove = 1.5f;

        // ---------- State ----------
        public float Fuel { get; private set; } = 1f;
        public float Health { get; private set; } = 1f;
        public bool Wrecked => Health <= 0f;
        public bool OutOfFuel => Fuel <= 0f;
        public bool Stalled => stallLeft > 0f;
        /// <summary>The engine is on and turning: a driver is in (or just got out in the Glass Dunes, or a test is driving), there is fuel, it is not wrecked or stalled.</summary>
        public bool EngineRunning { get; private set; }
        /// <summary>Total damage the creatures have bitten off it (tests).</summary>
        public float BittenTotal { get; private set; }
        /// <summary>How many noises the engine has made (tests).</summary>
        public int NoisesMade { get; private set; }
        public float LastNoiseRadius { get; private set; }

        private float simTime, noiseTimer, smokeTimer, stallCheck, stallLeft, nextImpact;
        private readonly Dictionary<Creature, float> nextBite = new Dictionary<Creature, float>();
        private float biteScan;
        private bool announcedWreck, toldIdle;

        /// <summary>In the Glass Dunes the engine turns on for a while without a driver: that is the bait for what swims under the sand.
        /// Nowhere else, or it would scare every herd you get out to stalk.</summary>
        private const float IdlesOn = 45f;
        private const int BaitRegion = 4;
        private float idlesUntil = -1f;

        /// <summary>Top speed after damage (60% below 30% health).</summary>
        private float EffectiveTop => topSpeed * (Health < DamagedBelow ? 0.6f : 1f);
        /// <summary>1 while the engine pushes, 0 when it does not (no fuel, wrecked, stalled, nobody driving).</summary>
        private float EnginePower => EngineRunning ? 1f : 0f;
        /// <summary>Steering is heavy without the engine's help.</summary>
        private float SteerAuthority => (!Wrecked && !OutOfFuel) ? 1f : 0.4f;

        public bool HasDriver
        {
            get
            {
                foreach (Seat s in seats) if (s.Driver && (s.Occupant != null || (Networked && Link.SeatHolder(seats.IndexOf(s)) != Networking.NetBuggy.Nobody))) return true;
                return false;
            }
        }

        /// <summary>Sets the saved fuel and health on a newly built buggy (BuggyFleet).</summary>
        public void ApplyState(float fuel, float health)
        {
            Fuel = Mathf.Clamp01(fuel);
            Health = Mathf.Clamp01(health);
            RefreshLook();
        }

        /// <summary>Fuel, damage and repairs are the host's (S2): a crewmate's machine asks, and the new state comes back through the network.</summary>
        public void AddFuel(float amount)
        {
            if (!IsHostSide) { Link.RequestFuel(amount); return; }
            Fuel = Mathf.Clamp01(Fuel + amount);
        }

        public void Damage(float amount)
        {
            if (amount <= 0f || Wrecked) return;
            if (!IsHostSide) { Link.RequestDamage(amount); return; }
            Health = Mathf.Max(0f, Health - amount);
            if (Wrecked) OnWrecked();
        }

        public void Repair(float amount)
        {
            if (!IsHostSide) { Link.RequestRepair(amount); return; }
            bool was = Wrecked;
            Health = Mathf.Clamp01(Health + amount);
            if (was && !Wrecked) { announcedWreck = false; RefreshLook(); }
        }

        private void OnWrecked()
        {
            EngineRunning = false;
            RefreshLook();
            if (!announcedWreck && (LocalBuggy == this || Networked))
            {
                announcedWreck = true;
                TellRiders("The buggy is wrecked. A Repair Kit might fix it.", 4f);
            }
        }

        // ---------- The body darkens as it dies ----------

        private Renderer[] looks;
        private MaterialPropertyBlock block;

        private void RefreshLook()
        {
            if (looks == null) looks = GetComponentsInChildren<Renderer>();
            if (block == null) block = new MaterialPropertyBlock();
            float tint = Wrecked ? 0.32f : Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0f, 0.5f, Health));
            foreach (Renderer r in looks)
            {
                if (r == null) continue;
                Material m = r.sharedMaterial;
                if (m == null) continue;
                if (!m.HasProperty("_BaseColor")) continue;
                Color c = m.GetColor("_BaseColor");
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(c.r * tint, c.g * tint, c.b * tint, c.a));
                r.SetPropertyBlock(block);
            }
        }

        // ---------- Per physics tick ----------

        private void SystemsStep(float dt)
        {
            simTime += dt;
            Tow.Step(dt);
            LetSmallOnesThrough();
            BendPlants();
            if (!IsHostSide)
            {
                // Co-op, a crewmate's machine: the host runs the engine's books; this copy only follows (and smokes).
                EngineRunning = Link.EngineOn.Value && !Wrecked && !OutOfFuel;
                SmokeTick(dt);
                return;
            }
            bool wasRunning = EngineRunning;
            bool driven = HasDriver || scripted;
            if (stallLeft > 0f) stallLeft -= dt;
            if (driven) idlesUntil = simTime + IdlesOn;
            bool left = !driven && simTime < idlesUntil && Regions.At(transform.position) == BaitRegion;
            EngineRunning = (driven || left) && !Wrecked && !OutOfFuel && stallLeft <= 0f;
            if (left && !toldIdle)
            {
                toldIdle = true;
                Creature.RulesAnnounce("The engine idles for a while when you get out here. Things under the sand feel it.", 5f);
            }

            if (EngineRunning)
            {
                float throttle = Mathf.Abs(DriverThrottle);
                float rate = (IdleBurn + (1f - IdleBurn) * throttle) / TankSeconds * (1f + (Bed.CargoMass + Tow.Mass) / 1000f);
                Fuel = Mathf.Max(0f, Fuel - rate * dt);
                if (Fuel <= 0f)
                {
                    EngineRunning = false;
                    TellRiders("Out of fuel.", 3f);
                }

                // Engine noise: creatures hear it from 35 m idling to 60 m flat out.
                noiseTimer += dt;
                if (noiseTimer >= 0.5f)
                {
                    noiseTimer = 0f;
                    LastNoiseRadius = 35f + 25f * Mathf.Clamp01(throttle);
                    NoisesMade++;
                    Noise.Make(transform.position, LastNoiseRadius);
                }

                // Occasional stalls when badly damaged.
                if (Health < DamagedBelow)
                {
                    stallCheck += dt;
                    if (stallCheck >= 4f)
                    {
                        stallCheck = 0f;
                        if (Random.value < 0.5f)
                        {
                            stallLeft = 1.5f;
                            EngineRunning = false;
                            TellRiders("The engine stalls.", 2f);
                        }
                    }
                }
            }
            else if (wasRunning) noiseTimer = 0f;

            SmokeTick(dt);

            ShoulderAside(dt);

            // Hostile creatures nearby bite the buggy when it is closer to them than their target is.
            biteScan += dt;
            if (biteScan >= 0.3f)
            {
                biteScan = 0f;
                CreaturesBite();
            }
        }

        /// <summary>Smoke from the hood when it is hurt (every machine draws its own).</summary>
        private void SmokeTick(float dt)
        {
            if (Health >= DamagedBelow) return;
            smokeTimer += dt;
            float interval = Wrecked ? 0.45f : 0.25f;
            if (smokeTimer < interval) return;
            smokeTimer = 0f;
            Particles.Burst(Puff.Smoke, transform.TransformPoint(0f, 1.0f, 2.4f), Vector3.up, Wrecked ? 2 : 1, null, 1.2f);
        }

        /// <summary>Distance from a point to the buggy's body (chassis and bed box in its own frame).</summary>
        public float DistanceToBody(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            return (p - ClosestOnBody(p)).magnitude;
        }

        /// <summary>The spot on the buggy's body nearest to a point.</summary>
        public Vector3 ClosestPoint(Vector3 world) => transform.TransformPoint(ClosestOnBody(transform.InverseTransformPoint(world)));

        private static Vector3 ClosestOnBody(Vector3 p) => new Vector3(Mathf.Clamp(p.x, -HullSide, HullSide), Mathf.Clamp(p.y, 0f, 1.0f), Mathf.Clamp(p.z, HullTail, HullNose));

        private void CreaturesBite()
        {
            if (Wrecked) return;
            foreach (Creature c in Creature.Alive.ToArray())
            {
                if (c == null || !c.IsHostileAndFighting) continue;
                float d = DistanceToBody(c.transform.position);
                if (d > c.BodyRadius + 1.0f) continue;
                if (d > c.DistanceToTarget) continue; // a player is closer: it goes for them
                if (nextBite.TryGetValue(c, out float t) && simTime < t) continue;
                nextBite[c] = simTime + 1.2f;
                float amount = CreatureBite * c.BuggyDamageScale;
                BittenTotal += amount;
                Particles.Burst(Puff.Sparks, Vector3.Lerp(c.transform.position, transform.position, 0.3f) + Vector3.up * 0.6f, Vector3.up, 6);
                Sfx.PlayAt(Sfx.Swing, transform.position, 0.6f);
                Damage(amount);
            }
        }

        // ---------- The small ones ----------

        private readonly Dictionary<Creature, float> letThrough = new Dictionary<Creature, float>();
        private readonly Dictionary<Creature, float> nextRam = new Dictionary<Creature, float>();

        /// <summary>
        /// A living creature is a kinematic body, a wall to the physics engine: a 35 kg Scuttler stopped the buggy dead, and a flat
        /// Chameleon jacked it up until the wheels hung in the air. Only the big ones are solid; the rest is handled in ShoulderAside.
        /// </summary>
        private void LetSmallOnesThrough()
        {
            Collider[] own = null;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.BodyMass >= HeavyCreatureKg || (c.transform.position - transform.position).sqrMagnitude > 400f) continue;
                if (letThrough.TryGetValue(c, out float again) && simTime < again) continue;
                if (own == null) own = GetComponentsInChildren<Collider>();
                LetThrough(c, own);
            }
        }

        private void LetThrough(Creature c, Collider[] own)
        {
            letThrough[c] = simTime + 1f; // now and then again: Unity forgets it when a collider was switched off meanwhile
            foreach (Collider theirs in c.GetComponentsInChildren<Collider>())
                foreach (Collider mine in own) Physics.IgnoreCollision(theirs, mine, true);
        }

        /// <summary>Host or solo: one hit on a small creature, at most once a second.</summary>
        private void RamSmall(Creature c, float into, Vector3 point, Vector3 direction)
        {
            if (into <= RamAbove || nextRam.TryGetValue(c, out float ready) && simTime < ready) return;
            nextRam[c] = simTime + 1f;
            Damage(into * into * c.BodyMass / DamageDivisor);
            LastImpact = $"{c.name} at {into:0.0} m/s";
            if (HasAuthority && !rb.isKinematic) rb.linearVelocity *= mass / (mass + 2f * c.BodyMass);
            c.BuggyRam(into, null, point, direction);
        }

        /// <summary>Host or solo: a small creature in the way is hit once (hurt by the speed, and so is the hull) and pushed clear of the body.</summary>
        private void ShoulderAside(float dt)
        {
            Vector3 v = Vector3.ProjectOnPlane(Velocity, Vector3.up);
            foreach (Creature c in Creature.Alive.ToArray())
            {
                if (c == null || c.IsDead || c.Airborne || c.OverHead || c.BodyMass >= HeavyCreatureKg) continue;
                Vector3 p = c.transform.position + Vector3.up * 0.4f;
                if ((p - transform.position).sqrMagnitude > 36f) continue;
                Vector3 local = transform.InverseTransformPoint(p);
                Vector3 gap = Vector3.ProjectOnPlane(transform.TransformVector(local - ClosestOnBody(local)), Vector3.up);
                if (gap.magnitude > c.BodyRadius) continue;
                bool under = gap.sqrMagnitude < 0.0004f;
                float into = under ? v.magnitude : Mathf.Max(0f, Vector3.Dot(v, gap.normalized));
                Vector3 side = Vector3.ProjectOnPlane(transform.right * (local.x >= 0f ? 1f : -1f), Vector3.up).normalized;
                RamSmall(c, into, p, (v.normalized + side * 0.5f).normalized);
                if (c.IsDead) continue;
                Vector3 step = into > RamAbove || under
                    ? side * (3f + 0.6f * v.magnitude)
                    : gap.normalized * Mathf.Min(4f, (c.BodyRadius - gap.magnitude) * 8f);
                if (!under && v.magnitude < 1f) step += RoundTheHull(c, local, gap.normalized);
                c.Shouldered(transform.position, step * dt);
            }
        }

        /// <summary>
        /// The animals' map doesn't know the parked buggy, so their way can lead straight through it. One that is held off by the hull
        /// goes along it instead, the shorter way round, to the side nearest to where it is going (it used to push at the bumper for ever).
        /// </summary>
        private Vector3 RoundTheHull(Creature c, Vector3 local, Vector3 outward)
        {
            if (!c.WalkingTo(out Vector3 goal, out Vector3 pace)) return Vector3.zero;
            float blocked = -Vector3.Dot(pace, outward);
            if (blocked < 0.05f) return Vector3.zero;
            float way = Mathf.Repeat(HullMark(transform.InverseTransformPoint(goal)) - HullMark(local) + HullRound * 0.5f, HullRound) - HullRound * 0.5f;
            if (Mathf.Abs(way) < 0.15f) return Vector3.zero;
            return Vector3.Cross(Vector3.up, outward) * (Mathf.Sign(way) * blocked);
        }

        internal const float HullSide = 0.95f, HullTail = -2.75f, HullNose = 3.0f;
        private const float HullWidth = 2f * HullSide, HullLength = HullNose - HullTail, HullRound = 2f * (HullWidth + HullLength);

        /// <summary>How far round the hull the spot nearest to a point lies: metres, clockwise from the front left corner.</summary>
        private static float HullMark(Vector3 p)
        {
            float x = Mathf.Clamp(p.x, -HullSide, HullSide), z = Mathf.Clamp(p.z, HullTail, HullNose);
            float front = HullNose - z, back = z - HullTail, left = x + HullSide, right = HullSide - x;
            float nearest = Mathf.Min(Mathf.Min(front, back), Mathf.Min(left, right));
            if (nearest == front) return left;
            if (nearest == right) return HullWidth + front;
            return nearest == back ? HullWidth + HullLength + right : 2f * HullWidth + HullLength + back;
        }

        // ---------- Plants ----------

        /// <summary>Soft plants lean out of its way, further the closer it comes, and lie flat beside it (every machine bends its own).</summary>
        private void BendPlants()
        {
            float reach = 0.35f + 0.16f * Vector3.ProjectOnPlane(Velocity, Vector3.up).magnitude; // at speed they give way sooner
            foreach (SoftPlant plant in SoftPlant.All)
            {
                Vector3 p = plant.transform.position;
                if ((p - transform.position).sqrMagnitude > 64f) continue;
                Vector3 local = transform.InverseTransformPoint(p + Vector3.up * 0.5f);
                float gap = Vector3.ProjectOnPlane(transform.TransformVector(local - ClosestOnBody(local)), Vector3.up).magnitude - 0.38f;
                if (gap >= reach) continue;
                Vector3 aside = Vector3.ProjectOnPlane(transform.right * (local.x >= 0f ? 1f : -1f), Vector3.up).normalized;
                plant.Push(aside, 1.3f * (1f - Mathf.Max(0f, gap) / reach));
            }
        }

        // ---------- Collisions ----------

        /// <summary>The last thing that dented the hull (tests).</summary>
        public string LastImpact { get; private set; } = "";

        private void OnCollisionEnter(Collision collision)
        {
            if (!HasAuthority) return; // co-op: only the machine that drives it feels the hits (and reports them to the host)
            if (simTime < nextImpact) return;
            float rel = collision.relativeVelocity.magnitude;
            Creature creature = collision.collider.GetComponentInParent<Creature>();
            if (creature != null)
            {
                if (creature.IsDead) return;
                if (creature.BodyMass < HeavyCreatureKg)
                {
                    // Met before it was let through (it only just appeared): the same hit, and from now on it can't stop the buggy.
                    LetThrough(creature, GetComponentsInChildren<Collider>());
                    if (IsHostSide) RamSmall(creature, rel, creature.transform.position + Vector3.up * 0.4f, Vector3.ProjectOnPlane(creature.transform.position - transform.position, Vector3.up).normalized);
                    return;
                }
                if (rel < RamAbove) return;
                nextImpact = simTime + 0.15f;
                float kg = creature.BodyMass;
                if (kg > HeavyCreatureKg && rel > StopHardAbove)
                {
                    rb.linearVelocity *= 0.25f; // a wall: the big ones stop it hard
                    rb.angularVelocity *= 0.5f;
                }
                Vector3 push = Vector3.ProjectOnPlane(creature.transform.position - transform.position, Vector3.up);
                if (push.sqrMagnitude < 0.01f) push = transform.forward;
                Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : creature.transform.position;
                if (!IsHostSide)
                {
                    // A crewmate drives: their copy of the creature is a replica; the host takes the hit and the damage.
                    var obj = creature.GetComponent<Unity.Netcode.NetworkObject>();
                    if (obj != null && obj.IsSpawned) Link.RequestRam(obj.NetworkObjectId, rel, point, push.normalized);
                    return;
                }
                Damage(rel * rel * kg / DamageDivisor);
                creature.BuggyRam(rel, collision.collider, point, push.normalized);
                return;
            }

            Rigidbody other = collision.collider.attachedRigidbody;
            if (other != null && !other.isKinematic) return; // cargo and carcasses
            // How hard it runs INTO the thing counts, not how fast it slides along it: brushing a dune at speed costs nothing, a rock head-on does.
            float into = 0f;
            for (int i = 0; i < collision.contactCount; i++)
                into = Mathf.Max(into, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(i).normal)));
            if (into > TerrainHitAbove)
            {
                nextImpact = simTime + 0.25f;
                Damage(0.03f + 0.01f * (into - TerrainHitAbove));
                LastImpact = $"{collision.collider.name} at {rel:0.0} m/s, {into:0.0} into it";
            }
        }
    }

}
