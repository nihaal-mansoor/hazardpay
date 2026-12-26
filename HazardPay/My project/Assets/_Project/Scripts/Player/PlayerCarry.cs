using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>
    /// Carrying and dragging one <see cref="Carryable"/> (the player has this added the first time they pick something up).
    /// Carry: the body is pulled to a hold point just ahead of and below the camera (limbs dangle and swing); hands are full
    /// (no weapon, no flashlight), you walk slower the heavier it is, and you can't sprint (or jump if it's over 60 kg).
    /// Drag: too heavy to lift, so you grab the nearest limb and walk at most 1.6 m/s while it slides behind you.
    /// Lift together (co-op, S1): a second crewmate takes the other end of a heavy body; it hangs between you and you both walk
    /// at the slower one's pace. Either of you letting go (or pulling too far apart) drops it.
    /// Tap E at the table, the buggy or the chute: it goes where it belongs (PlayerCarry.Place.cs). Tap E or G elsewhere: put it down. Hold G and let go: throw it.
    /// Co-op: picking up is a request to the host (<see cref="NetCarryable"/>); only the machine that owns the object moves it.
    /// </summary>
    public partial class PlayerCarry : MonoBehaviour
    {
        public const float DragSpeed = 1.6f;
        private const float HoldAhead = 1.05f, HoldBelow = 0.75f, HoldSide = 0.3f, MaxFollow = 18f;
        private const float ThrowHold = 0.3f;
        /// <summary>Lifting together: past this gap the pair slows down; past <see cref="LiftSlip"/> the body slips.</summary>
        public const float LiftStretch = 2.8f, LiftSlip = 4.5f;
        /// <summary>Dragging: a body this far behind has caught on something: you slow down for it and haul it upward as well.</summary>
        public const float DragLag = 2.4f;

        public static PlayerCarry Local { get; private set; }
        /// <summary>This machine's player is carrying or dragging something.</summary>
        public static bool LocalActive => Local != null && Local.Item != null;

        /// <summary>Walking speed factor while carrying (1 = normal): slower the heavier it is, 1.6 m/s while dragging.</summary>
        public static float SpeedFactor
        {
            get
            {
                if (!LocalActive) return 1f;
                float slow = Local.Item.CarrySlow; // thieves pulling at the body
                if (Local.Together) return Local.LiftFactor() * slow;
                if (Local.dragging) return Local.Item.DragSpeedFactor * slow * (Local.jams > 0 ? 0.15f : Local.lagging ? 0.4f : 1f);
                return Mathf.Max(0.45f, 1f - Local.Item.Mass / 400f) * slow;
            }
        }

        public static bool CanSprint => !LocalActive;
        public static float JumpFactor => !LocalActive ? 1f : (Local.dragging || Local.Together || Local.Item.Mass > 60f) ? 0f : 1f;

        public Carryable Item { get; private set; }
        /// <summary>Why the last carry ended (for tests).</summary>
        public string EndReason { get; private set; } = "";
        public bool Dragging => dragging && !Together;
        /// <summary>The second lifter: the other carrier's machine moves the body, this one only walks with it.</summary>
        public bool Helper { get; private set; }
        /// <summary>Two carriers: the body hangs between them.</summary>
        public bool Together => Item != null && Partner() != null;
        /// <summary>A pickup request is waiting for the host's answer.</summary>
        public Carryable Pending => pending;

        private PlayerRefs refs;
        private bool dragging, lagging;
        private Vector3 stuckAt;
        private float stuckFor, easeFrom, easeUntil;
        private int jams;
        private Rigidbody grip;
        private float gDownAt = -1f;
        private int beganFrame = -1;
        private float beganAt;
        private bool confirmed;
        private Carryable pending;
        private float pendingSince;
        private float partnerSince = -1f;

        public static PlayerCarry Of(PlayerRefs player)
        {
            var c = player.GetComponent<PlayerCarry>();
            return c != null ? c : player.gameObject.AddComponent<PlayerCarry>();
        }

        private void Awake()
        {
            refs = GetComponent<PlayerRefs>();
            Local = this;
        }

        private void OnDestroy()
        {
            if (Local == this) Local = null;
        }

        /// <summary>Starts carrying (offline at once; in co-op it asks the host first and starts on the answer).</summary>
        public bool Begin(Carryable item)
        {
            if (item == null || Item != null) return false;
            if (item.Networked)
            {
                if (pending != null && Time.time - pendingSince < 2f) return false;
                pending = item;
                pendingSince = Time.time;
                item.Net.RequestPickup(); // the host answers with Granted (straight away when we are the host)
                return true;
            }
            StartCarry(item, false);
            return true;
        }

        /// <summary>The host's answer to a pickup request.</summary>
        public void Granted(Carryable item, bool ok, bool helper)
        {
            if (pending == item) pending = null;
            if (item == null) return;
            if (!ok)
            {
                Hud.Toast("Someone is already carrying it", 2f);
                return;
            }
            if (Item != null || !refs.Health.IsAlive)
            {
                item.Net?.LocalRelease(Vector3.zero, Vector3.zero); // our hands filled meanwhile: give it straight back
                return;
            }
            StartCarry(item, helper);
        }

        private void StartCarry(Carryable item, bool helper)
        {
            Item = item;
            EndReason = "";
            Helper = helper;
            dragging = item.DragOnly;
            lagging = false;
            stuckFor = easeUntil = 0f;
            jams = 0;
            confirmed = !item.Networked;
            item.Carriers.Add(refs);
            beganFrame = Time.frameCount;
            beganAt = Time.time;
            gDownAt = -1f;
            grip = dragging ? item.Grip(transform.position) : item.Root;
            if (item.HasAuthority) Wake(item);
            item.OnPickedUp(refs);
            if (!item.Networked) item.ServerOnPickedUp(Net.LocalId);
            Refresh();
            Sfx.Play2D(Sfx.Pickup, 0.7f);
        }

        public void Drop()
        {
            Release(Vector3.zero);
        }

        public void Throw()
        {
            Carryable item = Item;
            if (item == null) return;
            if (dragging || Together) { Drop(); return; }
            Transform cam = refs.Camera.transform;
            float speed = 8f / (1f + item.Mass / 70f);
            Vector3 dir = (cam.forward + Vector3.up * 0.35f).normalized;
            Release(dir * speed);
        }

        private void Release(Vector3 velocity)
        {
            Carryable item = Item;
            if (item == null) return;
            Item = null;
            Place = CarryPlace.None;
            dragging = false;
            Helper = false;
            grip = null;
            item.Carriers.Remove(refs);
            Vector3 spin = velocity.sqrMagnitude > 0.01f ? Random.insideUnitSphere * 2f : Vector3.zero;
            if (item.HasAuthority && item.Root != null && !item.Root.isKinematic)
            {
                item.Root.linearVelocity = velocity;
                if (velocity.sqrMagnitude > 0.01f) item.Root.angularVelocity = spin;
            }
            item.OnPutDown(refs);
            if (item.Networked) item.Net.LocalRelease(velocity, spin); // the host takes it back from here
            else item.ServerOnReleased(Net.LocalId);
            Refresh();
        }

        /// <summary>The carry ended somewhere else (the other lifter let go, the host took it back, it was sold or cut): just let go here.</summary>
        private void Lost()
        {
            Carryable item = Item;
            Item = null;
            Place = CarryPlace.None;
            dragging = false;
            Helper = false;
            grip = null;
            if (item != null)
            {
                item.Carriers.Remove(refs);
                item.OnPutDown(refs);
            }
            Refresh();
        }

        private static void Wake(Carryable item)
        {
            foreach (Rigidbody rb in item.GetComponentsInChildren<Rigidbody>()) rb.WakeUp();
        }

        /// <summary>The weapon view model hides while your arms are full.</summary>
        private void Refresh()
        {
            if (refs != null && refs.Weapons != null) refs.Weapons.OnSelectionChanged();
        }

        // ---------- the other lifter ----------

        /// <summary>The other carrier's body (a crewmate, or a test stand-in), or null when carrying alone.</summary>
        public Transform Partner()
        {
            Carryable item = Item;
            if (item == null) return null;
            if (item.TestPartner != null) return item.TestPartner;
            if (!item.Networked) return null;
            ulong me = Net.LocalId;
            ulong other = item.Net.Lead.Value == me ? item.Net.Helper.Value : item.Net.Lead.Value;
            if (other == NetCarryable.Nobody || other == me) return null;
            NetPlayer p = NetPlayer.For(other);
            return p != null ? p.transform : null;
        }

        private float PartnerSpeed()
        {
            Carryable item = Item;
            if (item != null && item.TestPartner != null) return item.TestPartnerSpeed;
            if (item == null || !item.Networked) return 1f;
            ulong me = Net.LocalId;
            ulong other = item.Net.Lead.Value == me ? item.Net.Helper.Value : item.Net.Lead.Value;
            NetPlayer p = NetPlayer.For(other);
            return p != null ? PlayerInventory.SpeedForLoad(p.LoadPct.Value / 100f) : 1f;
        }

        /// <summary>Lifting together: each of you bears half the weight, and the pair walks at the slower one's pace.</summary>
        public float LiftFactor()
        {
            if (Item == null) return 1f;
            float half = Mathf.Max(0.45f, 1f - Item.Mass * 0.5f / 400f);
            float mine = refs.Inventory.SpeedMultiplier; // already applied by PlayerInventory
            float theirs = PartnerSpeed();
            float factor = half * Mathf.Min(1f, theirs / Mathf.Max(0.05f, mine));
            Transform partner = Partner();
            if (partner != null && Flat(partner.position - transform.position).magnitude > LiftStretch) factor *= 0.4f; // wait for them
            return factor;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---------- every frame ----------

        private void Update()
        {
            if (!ReferenceEquals(pending, null) && (pending == null || Time.time - pendingSince > 3f)) pending = null; // gone, or no answer: try again
            if (ReferenceEquals(Item, null)) return;
            if (Item == null || Item.Root == null) { EndReason = "destroyed"; Lost(); return; } // destroyed (sold, cut, swept)

            if (Item.Networked)
            {
                // The host's list says who carries it. Once we were on it, dropping off it means the carry ended elsewhere.
                bool listed = Item.Net.IsCarrier(Net.LocalId);
                if (listed) confirmed = true;
                else if (confirmed || Time.time - beganAt > 3f) { EndReason = "not listed"; Lost(); return; }
            }

            if (!refs.Health.IsAlive || refs.Movement.Pinned) { EndReason = "dead or pinned"; Drop(); return; }

            Place = FindPlace();
            if (Time.frameCount != beganFrame && Keys.Down(GameKey.Interact) && (Place != CarryPlace.None || !Item.WantsHeldE(refs))) { EndReason = "E"; PutDown(); return; }

            if (Keys.Down(GameKey.Drop)) gDownAt = Time.time;
            if (Keys.Up(GameKey.Drop) && gDownAt >= 0f)
            {
                bool charged = Time.time - gDownAt >= ThrowHold;
                gDownAt = -1f;
                EndReason = "G"; if (charged) Throw(); else Drop();
                return;
            }

            // (a second's grace when the other lifter joins: their avatar may still be catching up over the network)
            Transform partner = Partner();
            if (partner == null) partnerSince = -1f;
            else if (partnerSince < 0f) partnerSince = Time.time;
            if (partner != null && Time.time - partnerSince > 1f && Flat(partner.position - transform.position).magnitude > LiftSlip)
            {
                EndReason = "slipped"; Hud.Toast("It slipped: stay close to each other.", 2.5f);
                Drop();
            }
        }

        private void FixedUpdate()
        {
            if (Item == null || Item.Root == null) return;
            if (!Item.HasAuthority) return; // the host, or the other lifter's machine, moves it
            Transform cam = refs.Camera.transform;
            Rigidbody root = Item.Root;

            Transform partner = Partner();
            if (partner != null)
            {
                LiftStep(cam, root, partner);
                return;
            }

            if (dragging)
            {
                if (Item.DragStep(refs)) return; // a sled pulls itself on its rope
                // Slide it behind you: only pull when it falls further than an arm and a half back.
                Vector3 hook = grip != null ? grip.worldCenterOfMass : root.worldCenterOfMass;
                Vector3 toward = transform.position - hook;
                toward.y = 0f;
                float distance = toward.magnitude;
                lagging = distance > DragLag;
                bool ease = Time.time < easeUntil;
                if (!lagging && !ease) jams = 0;
                if (!lagging || ease || (root.position - stuckAt).magnitude > 0.12f) { stuckAt = root.position; stuckFor = 0f; }
                else stuckFor += Time.fixedDeltaTime;
                if (stuckFor > 0.35f) // pulled, and not coming along
                {
                    stuckFor = 0f;
                    jams++;
                    easeFrom = Time.time;
                    easeUntil = Time.time + 0.6f;
                    ease = true;
                    Item.Unhook();
                }
                // Jammed corner to corner: it backs off a little and turns into the pull before it is pulled on.
                float askew = distance > 1.4f ? Follow(root, toward, ease ? 3f : 1.5f) : 0f;
                if (ease && askew > 15f && Time.time - easeFrom < 1.5f) easeUntil = Mathf.Max(easeUntil, Time.time + 0.1f);
                if (distance > 1.4f)
                {
                    Vector3 v = toward.normalized * (ease ? (Time.time - easeFrom < 0.6f ? -0.8f : 0f) : Mathf.Min(2.4f, (distance - 1.4f) * 8f));
                    Rigidbody pull = grip != null ? grip : root;
                    Vector3 current = pull.linearVelocity;
                    // Caught on a lip (the foot of the ramp): hauled up toward the hands as well.
                    // No higher than the hands: a torso hauled up further wedges under the top of the hatch.
                    bool haul = lagging && !ease && root.worldCenterOfMass.y < transform.position.y + 1.2f;
                    float up = haul && transform.position.y + 0.9f > hook.y ? Mathf.Max(current.y, 0.8f) : current.y;
                    pull.linearVelocity = new Vector3(v.x, up, v.z);
                    // A limb's joint can't haul a 380 kg torso on its own: the torso slides along with the grip.
                    if (pull != root) root.linearVelocity = new Vector3(v.x, haul ? Mathf.Max(root.linearVelocity.y, up) : root.linearVelocity.y, v.z);
                }
                if (distance > (jams > 0 ? 6f : 4.5f)) { EndReason = "outran " + distance.ToString("0.0"); Drop(); } // let go if you outrun it
                return;
            }

            float ahead = Mathf.Clamp(0.45f + Item.HoldRadius * 0.9f, HoldAhead, 1.6f);
            Vector3 target = cam.position + cam.forward * ahead - Vector3.up * HoldBelow + cam.right * HoldSide;
            Vector3 follow = (target - root.worldCenterOfMass) * 14f;
            root.linearVelocity = Vector3.ClampMagnitude(follow, MaxFollow);

            // Hang nose-up (tilted) in front of you, below the line of sight.
            Quaternion want = Quaternion.Euler(0f, cam.eulerAngles.y, 0f) * Quaternion.Euler(-35f, 0f, 0f);
            Turn(root, want, 10f);
        }

        /// <summary>A dragged body swings its long side into line with the pull, so it follows through a doorway instead of wedging across it.
        /// Returns how far it still has to turn (degrees).</summary>
        private static float Follow(Rigidbody root, Vector3 toward, float most)
        {
            var box = root.GetComponent<BoxCollider>();
            if (box == null) return 0f;
            Vector3 s = Vector3.Scale(box.size, root.transform.lossyScale);
            Vector3 axis = s.x >= s.y && s.x >= s.z ? root.transform.right : s.y >= s.z ? root.transform.up : root.transform.forward;
            axis.y = 0f;
            if (axis.magnitude < 0.4f) return 0f; // standing on end
            if (Vector3.Dot(axis, toward) < 0f) axis = -axis;
            float askew = Vector3.SignedAngle(axis, toward, Vector3.up);
            float turn = Mathf.Clamp(askew * Mathf.Deg2Rad * 2f, -most, most);
            Vector3 spin = root.angularVelocity;
            root.angularVelocity = new Vector3(spin.x, turn, spin.z);
            return Mathf.Abs(askew);
        }

        /// <summary>The point between the two lifters' hands, waist high; the body lies along the line between them.</summary>
        public static Vector3 LiftPoint(Vector3 me, Vector3 them) => (me + them) * 0.5f + Vector3.up * 0.85f;

        private void LiftStep(Transform cam, Rigidbody root, Transform partner)
        {
            Vector3 target = LiftPoint(transform.position, partner.position);
            Vector3 follow = (target - root.worldCenterOfMass) * 10f;
            root.linearVelocity = Vector3.ClampMagnitude(follow, MaxFollow);
            Vector3 across = Flat(partner.position - transform.position);
            if (across.sqrMagnitude < 0.01f) across = Flat(cam.forward);
            Turn(root, Quaternion.LookRotation(across.normalized, Vector3.up), 6f);
        }

        private static void Turn(Rigidbody root, Quaternion want, float gain)
        {
            Quaternion delta = want * Quaternion.Inverse(root.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            root.angularVelocity = float.IsNaN(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad * gain);
        }
    }
}
