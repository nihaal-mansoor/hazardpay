using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy's tow rope: one carcass or the hand sled on a 2.5 m rope from the rear hook. A <see cref="ConfigurableJoint"/> with a
    /// soft linear limit sits on the towed body (so the buggy's own physics are untouched), and a LineRenderer draws the rope.
    /// The rope snaps above 14 m/s or when the body is caught for 2 s. Fast towing nicks organs (<see cref="TowWear"/>).
    /// Host / offline only: the buggy itself is not networked yet, and the towed body keeps the host's physics (S1 pattern).
    /// Stepped from <see cref="Buggy"/>'s physics step, so tests that step by hand see it.
    /// </summary>
    public class BuggyTow
    {
        public const float RopeLength = 2.5f, SnapSpeed = 14f, StuckSeconds = 2f;
        /// <summary>Rope end on the buggy, in its own frame (behind the rear bumper).</summary>
        public static readonly Vector3 HookLocal = new Vector3(0f, 0.5f, -2.95f);

        private readonly Buggy buggy;
        private ConfigurableJoint joint;
        private LineRenderer line;
        private float stuckTime;
        private Vector3 bodyAnchorLocal;

        public Carryable Towed { get; private set; }
        /// <summary>Why the rope last let go: "released", "snapped fast", "snapped stuck", "picked up", "gone" (tests).</summary>
        public string EndReason { get; private set; } = "";
        public Vector3 HookWorld => buggy.transform.TransformPoint(HookLocal);

        public BuggyTow(Buggy owner) { buggy = owner; }

        /// <summary>Mass that drags on the buggy: the towed body (or sled and everything lying on it).</summary>
        public float Mass
        {
            get
            {
                if (Towed == null) return 0f;
                float kg = Towed.Mass;
                if (Towed is Sled sled)
                    foreach (Carcass c in Carcass.All) if (c != null && sled.OnDeck(c)) kg += c.Mass;
                return kg;
            }
        }

        /// <summary>The carcasses that suffer from rough towing: the body itself, or the ones lying on a towed sled.</summary>
        public List<Carcass> Bodies()
        {
            var list = new List<Carcass>();
            if (Towed is Carcass one) list.Add(one);
            else if (Towed is Sled sled)
                foreach (Carcass c in Carcass.All) if (c != null && sled.OnDeck(c)) list.Add(c);
            return list;
        }

        public bool CanTow(Carryable item) => Towed == null && item != null && item.Towable && item.Root != null && item.HasAuthority;

        /// <summary>Host / offline: ties the body to the hook (co-op: the network side tells the crew, NetBuggy).</summary>
        public bool Attach(Carryable item)
        {
            if (!CanTow(item)) return false;
            return Join(item);
        }

        /// <summary>A crewmate's machine: the host hooked this up. The same rope is built here; it pulls wherever the body is simulated.</summary>
        public void AttachLocal(Carryable item)
        {
            if (Towed == item && joint != null) return;
            ReleaseLocal();
            if (item != null && item.Root != null) Join(item);
        }

        /// <summary>A crewmate's machine: the host let go (no toast here, the host sends it to the riders).</summary>
        public void ReleaseLocal()
        {
            if (joint != null) { if (Buggy.ManualStepping) Object.DestroyImmediate(joint); else Object.Destroy(joint); }
            if (line != null) { if (Buggy.ManualStepping) Object.DestroyImmediate(line.gameObject); else Object.Destroy(line.gameObject); }
            joint = null;
            line = null;
            Towed = null;
            stuckTime = 0f;
        }

        private bool Join(Carryable item)
        {
            Rigidbody body = item.Root;
            body.WakeUp();
            Towed = item;
            stuckTime = 0f;
            EndReason = "";
            bodyAnchorLocal = item is Sled ? SledHandle : body.centerOfMass;

            joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = buggy.Body;
            joint.anchor = bodyAnchorLocal;
            joint.connectedAnchor = HookLocal;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.linearLimit = new SoftJointLimit { limit = RopeLength, bounciness = 0f, contactDistance = 0.02f };
            joint.linearLimitSpring = new SoftJointLimitSpring { spring = 16000f, damper = 4500f };
            joint.enableCollision = false;

            var lg = new GameObject("TowRope");
            lg.hideFlags = HideFlags.DontSave;
            line = lg.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.startWidth = line.endWidth = 0.04f;
            line.material = WorldPalette.Instance != null ? WorldPalette.Instance.Get(new Color(0.12f, 0.1f, 0.08f)) : line.material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        private static readonly Vector3 SledHandle = new Vector3(0f, 0.45f, 0.98f);

        /// <summary>Lets go (nobody towed: nothing happens). The reason is kept for tests.</summary>
        public void Release(string reason, string toast = null)
        {
            bool had = !ReferenceEquals(Towed, null) || !ReferenceEquals(line, null);
            // (tests step the physics by hand inside one frame, so the joint must go now)
            if (joint != null) { if (Buggy.ManualStepping) Object.DestroyImmediate(joint); else Object.Destroy(joint); }
            if (line != null) { if (Buggy.ManualStepping) Object.DestroyImmediate(line.gameObject); else Object.Destroy(line.gameObject); }
            joint = null;
            line = null;
            Towed = null;
            if (!had) return;
            stuckTime = 0f;
            EndReason = reason;
            if (toast != null) buggy.TellRiders(toast, 2.5f);
        }

        /// <summary>
        /// Called every physics step of the buggy. Co-op (S2): the host decides when the rope goes and does the wear; the machine that
        /// drives (it runs the physics of the buggy and the towed body) notices a snap and tells the host.
        /// </summary>
        public void Step(float dt)
        {
            bool host = buggy.IsHostSide;
            if (Towed == null) { if (!ReferenceEquals(line, null) || !ReferenceEquals(joint, null)) { if (host) Release("gone"); else ReleaseLocal(); } return; }
            if (joint == null || Towed.Root == null) { if (host) Release("gone"); else ReleaseLocal(); return; } // swept, sold or cut away
            if (host && Towed.IsCarried) { Release("picked up"); return; }

            float speed = buggy.Velocity.magnitude;
            if (buggy.HasAuthority)
            {
                if (speed > SnapSpeed)
                {
                    Snap("snapped fast", "The tow rope snapped: too fast.");
                    return;
                }

                // Caught on something: the rope is taut and the body is not following (only where the body's physics runs).
                if (Towed.HasAuthority)
                {
                    Vector3 anchorWorld = Towed.Root.transform.TransformPoint(bodyAnchorLocal);
                    bool taut = Vector3.Distance(anchorWorld, HookWorld) > RopeLength - 0.2f;
                    bool pulling = speed > 2f || buggy.Throttle > 0.3f;
                    bool caught = pulling && taut && Towed.Root.linearVelocity.magnitude < 0.3f;
                    stuckTime = caught ? stuckTime + dt : 0f;
                    if (stuckTime >= StuckSeconds)
                    {
                        Snap("snapped stuck", "The tow rope snapped: it caught on something.");
                        return;
                    }
                }
            }

            // Rough towing nicks organs (the host keeps the organs).
            if (host && speed > TowWear.FastSpeed)
                foreach (Carcass c in Bodies()) TowWear.Feed(c, speed, speed * dt);
        }

        private void Snap(string reason, string toast)
        {
            if (buggy.IsHostSide) Release(reason, toast);
            else buggy.Link.RequestSnap(reason, toast);
        }

        /// <summary>The rope's length right now (tests).</summary>
        public float CurrentLength => Towed != null && Towed.Root != null ? Vector3.Distance(Towed.Root.transform.TransformPoint(bodyAnchorLocal), HookWorld) : 0f;

        /// <summary>Draws the rope (LateUpdate).</summary>
        public void UpdateVisual()
        {
            if (line == null || Towed == null || Towed.Root == null) return;
            line.SetPosition(0, HookWorld);
            line.SetPosition(1, Towed.Root.transform.TransformPoint(bodyAnchorLocal));
        }
    }

    /// <summary>
    /// Tow wear (N4): every 50 m towed faster than 6 m/s is a 15% chance that one random Intact organ becomes Nicked.
    /// The roll is seeded from the carcass seed and the roll number, so the same body towed the same way wears the same way.
    /// </summary>
    public static class TowWear
    {
        public const float FastSpeed = 6f, MetresPerRoll = 50f, Chance = 0.15f;

        /// <summary>One seeded roll: did it nick, and where in the list of intact organs (0 to 1)?</summary>
        public static bool Roll(int seed, int index, out float pick)
        {
            bool nick = Unit(seed, index, 1) < Chance;
            pick = (float)Unit(seed, index, 2);
            return nick;
        }

        /// <summary>A well-mixed number in [0, 1) from three integers (System.Random seeded with nearby numbers gives similar first values).</summary>
        private static double Unit(int seed, int index, int salt)
        {
            unchecked
            {
                ulong x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(index + 1) * 0xD1B54A32D192ED03UL + (ulong)salt * 0x8CB92BA72F3D8DD7UL;
                x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 27; x *= 0x94D049BB133111EBUL;
                x ^= x >> 31;
                return (x >> 11) / 9007199254740992.0;
            }
        }

        /// <summary>Adds towed distance at a speed; returns how many organs got nicked. Slow towing (6 m/s or less) does nothing.</summary>
        public static int Feed(Carcass c, float speed, float metres)
        {
            if (c == null || speed <= FastSpeed || metres <= 0f) return 0;
            c.FastTowMetres += metres;
            int nicks = 0;
            while (c.FastTowMetres >= MetresPerRoll)
            {
                c.FastTowMetres -= MetresPerRoll;
                int index = c.TowRolls++;
                if (!Roll(c.Seed, index, out float pick)) continue;
                var intact = new List<OrganInstance>();
                foreach (OrganInstance o in c.Organs)
                    if (o.Condition == OrganCondition.Intact && !o.Def.IsFind) intact.Add(o);
                if (intact.Count == 0) continue;
                OrganInstance hit = intact[Mathf.Min(intact.Count - 1, (int)(pick * intact.Count))];
                Organs.SetCondition(hit, OrganCondition.Nicked);
                nicks++;
            }
            return nicks;
        }
    }

    /// <summary>
    /// The tow hook at the buggy's tail (its own small collider). While you carry or drag a body (or the sled), tap E to hook it up;
    /// tap E again, empty-handed, to let it go. With the Winch fitted and nothing on tow, hold E empty-handed to haul a body in.
    /// </summary>
    public class BuggyHook : Interactable
    {
        private Buggy buggy;

        public override string TaskName => "BuggyHook";

        private void Awake() => buggy = GetComponentInParent<Buggy>();

        private static Carryable Held(PlayerRefs player)
        {
            PlayerCarry carry = player.GetComponent<PlayerCarry>();
            return carry != null ? carry.Item : null;
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            Carryable held = Held(player);
            BuggyTow tow = buggy.Tow;
            if (tow.Towed != null)
            {
                if (held == null) return new InteractionInfo { Title = "Tow hook", Details = "Towing", Action = "E: Unhook", Allowed = true };
                return new InteractionInfo { Title = "Tow hook", Details = "Towing", Action = "", Allowed = false, Reason = "The hook is already in use." };
            }
            if (held != null && held.Towable)
            {
                bool together = PlayerCarry.LocalActive && PlayerCarry.Local.Together;
                return new InteractionInfo { Title = "Tow hook", Details = "", Action = "E: Hook up", Allowed = !together, Reason = "Let your partner put it down first." };
            }
            BuggyWinch winch = buggy.Winch;
            if (held == null && winch.Installed)
            {
                Carcass body = winch.Candidate();
                if (body == null) return new InteractionInfo { Title = "Winch", Details = "Nothing within reach.", Action = "", Allowed = false };
                string why = winch.Refusal(body);
                return new InteractionInfo { Title = "Winch", Details = body.Label, Action = "Hold E: Winch it in", HoldSeconds = BuggyWinch.HoldSeconds, Allowed = why == null, Reason = why };
            }
            return new InteractionInfo { Title = "Tow hook", Details = "Drag a body here.", Action = "", Allowed = false };
        }

        public override bool Interact(PlayerRefs player)
        {
            if (Held(player) == null && buggy.Tow.Towed == null && buggy.Winch.Installed)
            {
                Carcass body = buggy.Winch.Candidate();
                if (body == null) return false;
                if (buggy.Networked && !buggy.IsHostSide)
                {
                    if (!body.Networked || buggy.Winch.Refusal(body) != null) return false;
                    buggy.Link.RequestHaul(body.Net.NetworkObjectId);
                    return true;
                }
                if (!buggy.Winch.Begin(body, out string why)) { Hud.Toast(why, 2.5f); return false; }
                return true;
            }
            if (buggy.Networked && !buggy.IsHostSide)
            {
                // A crewmate: let go, then the host ties it on (NetBuggy waits for the release to arrive).
                Carryable mine = Held(player);
                if (buggy.Tow.Towed != null)
                {
                    if (mine != null) return false;
                    buggy.Link.RequestUnhook();
                    return true;
                }
                if (mine == null || !mine.Towable || !mine.Networked) return false;
                ulong id = mine.Net.NetworkObjectId;
                PlayerCarry.Of(player).Drop();
                buggy.Link.RequestHook(id);
                return true;
            }
            BuggyTow tow = buggy.Tow;
            Carryable held = Held(player);
            if (tow.Towed != null)
            {
                if (held != null) return false;
                tow.Release("released", "Unhooked.");
                return true;
            }
            if (held == null || !held.Towable) return false;
            PlayerCarry.Of(player).Drop();
            if (!tow.Attach(held)) return false;
            Hud.Toast("Hooked up.", 2f);
            return true;
        }
    }
}
