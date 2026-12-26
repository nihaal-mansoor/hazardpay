using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>What the Stalker shows of itself, packed into one number so crewmates see the same thing (NetCreature.Stalker).</summary>
    public struct StalkerLook
    {
        public StalkerPhase Phase;
        public int Stage;
        public bool Tall, EyesOpen;
        /// <summary>The stolen gun's item id, or -1.</summary>
        public int GunItem;

        public int Pack() => (int)Phase | Stage << 4 | (Tall ? 1 << 7 : 0) | (EyesOpen ? 1 << 8 : 0) | (GunItem + 1) << 9;

        public static StalkerLook Unpack(int v) => new StalkerLook
        {
            Phase = (StalkerPhase)(v & 15), Stage = v >> 4 & 7, Tall = (v & 1 << 7) != 0, EyesOpen = (v & 1 << 8) != 0, GunItem = (v >> 9) - 1
        };
    }

    /// <summary>The body side of the Stalker: moving, crouching, taking hits. What it decides is in <see cref="StalkerMind"/>.</summary>
    public partial class Creature
    {
        internal StalkerMind stalker;
        /// <summary>The Stalker's mind (host only; null for everything else).</summary>
        public StalkerMind Stalker => stalker;
        /// <summary>Written by the mind on the host, by NetCreature on a crewmate's copy.</summary>
        public int StalkerNet { get; set; }

        /// <summary>How far the body drops when it creeps on all fours (the model stands 2.6 m tall).</summary>
        private const float CreepDrop = 0.72f, CreepLean = 58f, CreepHeight = 1.35f;

        private bool StalkerTall => IsDead || StalkerLook.Unpack(StalkerNet).Tall;
        private Vector3 StalkerSink => StalkerTall ? Vector3.zero : Vector3.down * CreepDrop;
        private float StalkerPitch => StalkerTall ? 6f : CreepLean;

        /// <summary>The hit box and the solid follow the stance.</summary>
        internal void StalkerFit(bool tall)
        {
            float h = tall ? Data.bodySize.y : CreepHeight;
            if (Mathf.Abs(hitbox.size.y - h) < 0.01f) return;
            float z = tall ? Data.bodySize.z : 1.5f;
            hitbox.size = new Vector3(Data.bodySize.x, h, z);
            hitbox.center = new Vector3(0f, h * 0.5f, 0f);
            if (solid == null) return;
            solid.height = h;
            solid.center = new Vector3(0f, h * 0.5f, 0f);
        }

        /// <summary>Rounds barely hurt it from afar; up close, or in the head, they count in full.</summary>
        private float StalkerDamage(HitInfo hit, float damage)
        {
            bool head = ClassifyZone(hit.Point) == Carcass.Head;
            bool close = false;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!StalkerSight.Living(t)) continue;
                Vector3 to = hit.Point - t.EyePosition;
                if (to.magnitude <= StalkerMind.CloseRange && Vector3.Angle(to, hit.Direction) < 40f) close = true;
            }
            float dealt = damage * (head || close ? 1f : 0.5f);
            stalker.OnShot(damage, dealt);
            return dealt;
        }

        /// <summary>Screenshots: the stance at once, with the mind switched off.</summary>
        public void StalkerPoseForShots()
        {
            body.localPosition = bodyRest + StalkerSink;
            body.localRotation = Quaternion.Euler(StalkerPitch, 0f, 0f);
        }

        internal float StalkerHealth01 => Health / MaxHealth;
        internal void StalkerHeal(float amount) => Health = Mathf.Min(MaxHealth, Health + amount);
        internal float StalkerSinceHurt => Time.time - lastDamaged;
        internal void StalkerSolid(bool on) => SetPlayerCollision(on);

        private NavMeshPath stalkerPath;
        private float stalkerRepath;
        private Vector3 stalkerGoal;

        /// <summary>
        /// Moves to a point. <paramref name="burst"/>: the path is worked out this very frame and it is at full speed at once
        /// (it has a fraction of a second to be gone).
        /// </summary>
        internal void StalkerGo(Vector3 to, float speed, bool burst = false)
        {
            if (state != State.Wander) SetState(State.Wander);
            brainGrazing = false;
            if (!agent.enabled || !agent.isOnNavMesh || Trapped) return;
            agent.isStopped = false;
            agent.speed = speed;
            agent.acceleration = burst ? 400f : 60f;
            agent.angularSpeed = burst ? 2000f : 720f;
            agent.stoppingDistance = 0.1f;
            bool moved = (to - stalkerGoal).sqrMagnitude > 0.25f;
            if (!moved && Time.time < stalkerRepath) return;
            if (!moved && agent.hasPath) { stalkerRepath = Time.time + 1f; return; }
            stalkerGoal = to;
            stalkerRepath = Time.time + 0.5f;
            if (!burst)
            {
                agent.SetDestination(to);
                return;
            }
            stalkerPath ??= new NavMeshPath();
            if (agent.CalculatePath(to, stalkerPath) && stalkerPath.corners.Length > 1)
            {
                agent.SetPath(stalkerPath);
                Vector3 dir = stalkerPath.corners[1] - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) agent.velocity = dir.normalized * speed;
            }
            else agent.SetDestination(to);
        }

        /// <summary>Which way it is running (flat, normalised), or zero when it is not.</summary>
        internal Vector3 StalkerHeading
        {
            get
            {
                Vector3 v = agent.enabled ? agent.velocity : Vector3.zero;
                v.y = 0f;
                return v.sqrMagnitude > 9f ? v.normalized : Vector3.zero;
            }
        }

        internal void StalkerStop()
        {
            if (state != State.Wander) SetState(State.Wander);
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (agent.hasPath) agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.speed = 0f;
            stalkerRepath = 0f;
            stalkerGoal = Vector3.positiveInfinity;
        }

        public bool StalkerWarp(Vector3 to)
        {
            StalkerStop();
            return agent.enabled && agent.Warp(to);
        }

        /// <summary>The walking distance to a point, or -1 when there is no way there.</summary>
        internal float StalkerPathLength(Vector3 to)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return -1f;
            stalkerPath ??= new NavMeshPath();
            if (!agent.CalculatePath(to, stalkerPath) || stalkerPath.status != NavMeshPathStatus.PathComplete) return -1f;
            float length = 0f;
            Vector3[] c = stalkerPath.corners;
            for (int i = 1; i < c.Length; i++) length += Vector3.Distance(c[i - 1], c[i]);
            return length;
        }

        /// <summary>It passes through herds and never yields the way (it has places to be).</summary>
        internal void StalkerSetup()
        {
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.autoBraking = true;
        }
    }
}
