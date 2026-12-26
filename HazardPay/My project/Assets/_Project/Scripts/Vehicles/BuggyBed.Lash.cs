using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// A small or medium body that comes to rest in the bed is bundled and strapped into a slot (a full-size dead Kiter fills the
    /// whole bed, so walls alone could never hold several): four slots, six with the Bed Rails. A large body lies loose and takes
    /// the room of three. Lifting a bundle unwraps it. The host decides; co-op copies ride through <see cref="NetCarryable"/>.
    /// </summary>
    public partial class BuggyBed
    {
        public const int PlainSlots = 4, LashSlots = 6, LargeSlots = 3;
        private const float LashSpeed = 1.5f, LashDelay = 0.5f, SpillTilt = 50f;
        private readonly Carcass[] lashed = new Carcass[LashSlots];
        private readonly Vector3[] lashedAt = new Vector3[LashSlots];
        private readonly List<Carcass> large = new List<Carcass>();

        /// <summary>Slots this bed has.</summary>
        public int Capacity => Raised ? LashSlots : PlainSlots;
        /// <summary>Slots left for bundles (host or solo).</summary>
        public int FreeSlots => Capacity - Count(lashed) - LargeSlots * large.Count;
        /// <summary>Large bodies lying in the bed with room made for them (host or solo).</summary>
        public int LargeAboard => large.Count;
        /// <summary>Large bodies turned away for lack of room (tests).</summary>
        public int Refused { get; private set; }

        private static int Count(Carcass[] slots)
        {
            int n = 0;
            foreach (Carcass c in slots) if (c != null) n++;
            return n;
        }

        /// <summary>Two across, three long, flat on the bed floor (buggy-local, bundle centres). The first four fill the tail end.</summary>
        public static Vector3 SlotPosition(int i) =>
            new Vector3(i % 2 == 0 ? -0.37f : 0.37f, Floor + Carcass.BundleSize.y / 2f + 0.01f, -1.7f + (i / 2 - 1) * 0.58f);

        private void FixedUpdate()
        {
            if (!Buggy.ManualStepping) LashStep();
        }

        private void LateUpdate() => PlaceLashed();

        // The buggy is going away (lost, a new run): whatever was strapped is set down beside it, not left stacked in one spot.
        private void OnDestroy() => Spill();

        /// <summary>Host or solo: straps down what has come to rest, lets go of what was taken, and puts the weight on the springs.</summary>
        public void LashStep()
        {
            Buggy buggy = GetComponent<Buggy>();
            if (!Networking.Net.IsClientOnly)
            {
                if (buggy.Tilt < SpillTilt)
                {
                    for (int i = 0; i < LashSlots; i++)
                    {
                        Carcass c = lashed[i];
                        if (c != null && c.Stowed && !c.IsCarried && !c.Cut && c.CutBy == NetCarryable.Nobody) continue;
                        Unlash(i);
                    }
                    AdmitLarge(buggy);
                    foreach (Carcass c in Carcass.All)
                        if (FreeSlots > 0 && CanLash(c, buggy)) Lash(c, buggy);
                }
                else
                {
                    large.Clear();
                    if (Count(lashed) > 0) Spill();
                }
            }
            PlaceLashed();
            // Bundles are kinematic, so their weight is added by hand (on whichever machine drives).
            if (!buggy.HasAuthority || buggy.Body.isKinematic) return;
            foreach (Carcass c in Carcass.All)
                if (c != null && c.Stowed && Holds(c.transform.position))
                    buggy.Body.AddForceAtPosition(Physics.gravity * c.Mass, c.transform.position);
        }

        /// <summary>Lying in the bed and settled, nobody's hands or knife on it.</summary>
        private bool Resting(Carcass c, Buggy buggy)
        {
            if (c == null || c.Root == null || !c.Physical || c.Stowed || c.IsBoss) return false;
            if (c.IsCarried || c.Cut || c.CutBy != NetCarryable.Nobody || !c.HasAuthority || c.Root.isKinematic) return false;
            if (buggy.Tow.Towed == c || Time.time - c.ReleasedAt < LashDelay && !Buggy.ManualStepping) return false;
            if (!Holds(c.Root.worldCenterOfMass)) return false;
            return (c.Root.linearVelocity - buggy.Body.GetPointVelocity(c.Root.worldCenterOfMass)).magnitude < LashSpeed;
        }

        private bool CanLash(Carcass c, Buggy buggy) => Resting(c, buggy) && !c.IsLarge && Time.time >= c.NoStrapUntil;

        /// <summary>A large body goes in only while three slots are free; otherwise it is set down behind the tail.</summary>
        private void AdmitLarge(Buggy buggy)
        {
            for (int i = large.Count - 1; i >= 0; i--)
            {
                Carcass c = large[i];
                if (c != null && c.Root != null && !c.IsCarried && !c.Cut
                    && (Holds(c.Root.worldCenterOfMass) || Holds(c.Root.worldCenterOfMass - transform.up * 0.4f))) continue;
                large.RemoveAt(i);
            }
            foreach (Carcass c in Carcass.All)
            {
                if (!c.IsLarge || large.Contains(c) || !Resting(c, buggy)) continue;
                if (FreeSlots >= LargeSlots) large.Add(c);
                else Refuse(c);
            }
        }

        private void Refuse(Carcass c)
        {
            Refused++;
            c.SetDownBeside(transform, -transform.forward);
            const string line = "No room in the bed for that one.";
            Hud.Toast(line, 3f);
            NetGame.TellCrew(line, 3f);
        }

        /// <summary>Would the bed take this body now? (The winch asks before it pulls.)</summary>
        public bool HasRoomFor(Carcass c) => c != null && FreeSlots >= (c.IsLarge ? LargeSlots : 1);

        /// <summary>The middle of the bed, in the world.</summary>
        public Vector3 Middle => transform.TransformPoint(Centre);

        /// <summary>Any machine: by what lies in the bed, is there room for this body? (The host knows for sure.)</summary>
        public bool SeemsToHaveRoomFor(Carcass c)
        {
            if (c.IsLarge || c.IsBoss) return false;
            int used = 0;
            foreach (Carcass other in Carcass.All)
                if (other != null && other != c && !other.IsCarried && (other.Stowed || other.IsLarge) && Holds(other.transform.position)) used += other.IsLarge ? LargeSlots : 1;
            return used < Capacity;
        }

        /// <summary>Any machine: the strapped body a player standing at the bed and looking into it would take out.</summary>
        public Carcass WithinReach(PlayerRefs player)
        {
            Transform cam = player.Camera.transform;
            Vector3 gap = Middle - cam.position;
            gap.y = 0f;
            if (gap.magnitude > 2.9f || Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), gap) > 50f) return null;
            Carcass best = null;
            float bestAngle = float.MaxValue;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || !c.Stowed || c.IsCarried || !Holds(c.transform.position)) continue;
                float angle = Vector3.Angle(cam.forward, c.transform.position - cam.position);
                if (angle < bestAngle) { bestAngle = angle; best = c; }
            }
            return best;
        }

        /// <summary>Host or solo: straps a body in at once, straight from someone's arms.</summary>
        public bool TryStrap(Carcass c)
        {
            Buggy buggy = GetComponent<Buggy>();
            if (c == null || c.IsLarge || c.IsBoss || c.Stowed || c.IsCarried || c.Cut || FreeSlots <= 0 || buggy.Tilt >= SpillTilt) return false;
            Lash(c, buggy);
            Sfx.Play2D(Sfx.HeavyStep, 0.6f);
            return true;
        }

        private void Lash(Carcass c, Buggy buggy)
        {
            int slot = System.Array.IndexOf(lashed, null, 0, Capacity);
            if (slot < 0) return;
            Vector3 at = SlotPosition(slot);
            // A large body already lying there: the bundle is strapped on top of it, and they don't push each other.
            foreach (Carcass big in large)
            {
                if (big == null || !big.TryGetComponent(out BoxCollider box)) continue;
                Bounds b = LocalBounds(box);
                if (Mathf.Abs(b.center.x - at.x) < b.extents.x + Carcass.BundleSize.x / 2f && Mathf.Abs(b.center.z - at.z) < b.extents.z + Carcass.BundleSize.z / 2f)
                    at.y = Mathf.Max(at.y, Mathf.Min(1.6f, b.max.y + Carcass.BundleSize.y / 2f + 0.01f));
            }
            lashed[slot] = c;
            lashedAt[slot] = at;
            c.SetStowed(true, buggy);
            foreach (Carcass big in large)
                if (big != null) c.IgnoreWhileStowed(big);
            c.transform.SetPositionAndRotation(transform.TransformPoint(at), transform.rotation);
            c.Root.position = c.transform.position;
            c.Root.rotation = c.transform.rotation;
            if (c.Networked) c.Net.ServerBeginRide(buggy.Link.NetworkObject, at, Quaternion.identity);
        }

        private Bounds LocalBounds(BoxCollider box)
        {
            var b = new Bounds(transform.InverseTransformPoint(box.transform.TransformPoint(box.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = box.center + Vector3.Scale(box.size / 2f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(transform.InverseTransformPoint(box.transform.TransformPoint(corner)));
            }
            return b;
        }

        private void Unlash(int i)
        {
            Carcass c = lashed[i];
            lashed[i] = null;
            if (c != null) c.Unstow();
        }

        /// <summary>Everything strapped comes off at once (a tipped or vanishing buggy): each is set down on its own spot beside it.</summary>
        private void Spill()
        {
            Vector3 side = transform.right.y < 0f ? transform.right : -transform.right; // the low side
            side.y = 0f;
            for (int i = 0; i < LashSlots; i++)
            {
                Carcass c = lashed[i];
                lashed[i] = null;
                if (c == null || !c.Stowed || c.Root == null) continue;
                c.Unstow();
                c.SetDownBeside(transform, side.normalized);
            }
        }

        /// <summary>
        /// Host or solo, at launch with the buggy on the pad: the ship brings its bed along, so the bodies go into the hold,
        /// side by side. Returns how many made it.
        /// </summary>
        public int UnloadIntoHold()
        {
            var bodies = new List<Carcass>();
            for (int i = 0; i < LashSlots; i++)
            {
                if (lashed[i] != null) bodies.Add(lashed[i]);
                lashed[i] = null;
            }
            Poll();
            foreach (Rigidbody rb in cargo)
                if (rb != null && rb.TryGetComponent(out Carcass c) && !bodies.Contains(c) && !c.IsCarried) bodies.Add(c);
            large.Clear();
            int moved = 0;
            foreach (Carcass c in bodies)
            {
                c.Unstow();
                if (Carcass.Aboard().Count < Carcass.MaxAboard && c.SetDownAboard()) moved++;
            }
            return moved;
        }

        private void PlaceLashed()
        {
            for (int i = 0; i < LashSlots; i++)
            {
                Carcass c = lashed[i];
                if (c == null || !c.Stowed || c.Networked) continue; // (networked ones are placed by the ride-along)
                c.transform.SetPositionAndRotation(transform.TransformPoint(lashedAt[i]), transform.rotation);
            }
        }
    }
}
