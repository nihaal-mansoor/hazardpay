using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A dead creature as a physical body (replaces <see cref="Corpse"/> for creatures; there is no harvesting and no inventory).
    /// The creature's own object becomes a dynamic rigid body, with up to four limb/neck/tail segments as joint-linked
    /// rigid bodies (ragdoll-lite). You pick it up (hold E), drag it, throw it, and drop it into the Intake Chute to sell it.
    /// Co-op (S1): the body is the creature's own network object (NetCreature + <see cref="Networking.NetCarryable"/>). The host
    /// owns it at rest; a carrier's machine owns it while carrying; every other copy is kinematic and follows the network transform.
    /// The host keeps the things that decide value (zone hits, burst chances, the seed) and rolls the organs.
    /// </summary>
    public partial class Carcass : Carryable
    {
        public static new readonly List<Carcass> All = new List<Carcass>();
        public const int MaxInWorld = 40;
        public const int Torso = 0, Head = 1, Limbs = 2;

        public string SpeciesId { get; private set; }
        public float Size { get; private set; } = 1f;
        public bool IsBoss { get; private set; }
        public bool IsRare { get; private set; }
        public bool Roadkill { get; set; }
        public bool KilledAtNight { get; private set; }
        /// <summary>What its organs are multiplied by: the region it fell in, night pay, the weather and its bulk. Fixed at the moment of death.</summary>
        public float Pay { get; private set; } = 1f;
        /// <summary>How many hits landed on the torso, head and limbs (index with Torso / Head / Limbs).</summary>
        public int[] ZoneHits { get; private set; } = new int[3];
        /// <summary>The organ-burst chance recorded for each hit, per zone (null = the default for every hit).</summary>
        public List<float>[] BurstChances { get; set; }
        /// <summary>Crossbow bolts stuck in the body. The first player to pick it up or cut it takes them (<see cref="ReturnBolts"/>).</summary>
        public int Bolts { get; set; }

        /// <summary>Hands the stuck bolts to this player (bag, else the ground at their feet). Safe to call twice.</summary>
        public int ReturnBolts(PlayerRefs player)
        {
            int n = Bolts;
            if (n <= 0 || player == null) return 0;
            Bolts = 0;
            GiveBolts(player, n);
            return n;
        }

        /// <summary>The local player gets <paramref name="n"/> bolts back (a crewmate's machine, on the host's word).</summary>
        public static void GiveBolts(PlayerRefs player, int n)
        {
            if (n <= 0 || player == null) return;
            if (!player.Inventory.TryAddToBag(Content.Bolts, n, 0, out _))
                WorldItem.Spawn(Content.Bolts, n, 0, player.transform.position + player.transform.forward * 0.8f + Vector3.up * 0.8f);
            Sfx.Play2D(Sfx.Pickup, 0.6f);
            Hud.Toast(n == 1 ? "Got your bolt back." : $"Got your {n} bolts back.", 2f);
        }

        /// <summary>Host: the bolts stuck in it go to whoever first picks it up or cuts it (their own machine adds them).</summary>
        public int ServerReturnBolts(ulong clientId)
        {
            int n = Bolts;
            if (n <= 0) return 0;
            if (!Networking.Net.IsOnline || clientId == Networking.Net.LocalId) return ReturnBolts(GameManager.Instance != null ? GameManager.Instance.Player : null);
            Bolts = 0;
            Networking.NetGame g = Networking.NetGame.Instance;
            if (g != null) g.BoltsBackRpc(n, g.RpcTarget.Single(clientId, Unity.Netcode.RpcTargetUse.Temp));
            return n;
        }

        /// <summary>Seed for the organ roll (host only: the host rolls and sends the organs, S1).</summary>
        public int Seed { get; set; }
        /// <summary>Metres towed faster than 6 m/s since the last wear roll, and the rolls made so far (N4 tow wear; host only).</summary>
        public float FastTowMetres { get; set; }
        public int TowRolls { get; set; }
        /// <summary>Set once a cut has opened it, so it can only be cut once.</summary>
        public bool Cut { get; set; }
        /// <summary>Host: the client cutting it right now (nobody else may cut or lift it).</summary>
        public ulong CutBy { get; set; } = Networking.NetCarryable.Nobody;
        public float CutStartedAt { get; set; }

        private System.Collections.Generic.List<OrganInstance> organs;
        /// <summary>The organs inside (rolled on first look from the seed, shots and roadkill already applied). A crewmate's copy gets the host's list.</summary>
        public System.Collections.Generic.List<OrganInstance> Organs => organs ?? (organs = Core.Organs.Roll(SpeciesId, Size, IsRare, KilledAtNight, IsBoss, Roadkill, ZoneHits, Seed, Pay, BurstChances));

        /// <summary>A crewmate's machine: the host's roll for this body (before a cut).</summary>
        public void SetOrgans(System.Collections.Generic.List<OrganInstance> rolled) => organs = rolled;
        /// <summary>What it pays thrown whole into the chute: 30% of an average roll, less what scavengers have eaten.</summary>
        public int ChuteValue => Mathf.RoundToInt(Core.Organs.WholeCarcassValue(SpeciesId, Size, KilledAtNight, IsRare, IsBoss, Pay) * (1f - EatenFraction));

        // ---------- scavengers (T5 part b) ----------

        /// <summary>Organ slots scavengers have eaten (one per 20 s of feeding). The organ is gone from the cut.</summary>
        public int ScavengedSlots { get; private set; }
        private int slotsAtStart = -1;
        /// <summary>Creatures at the body right now: tugging, dragging or eating (host only).</summary>
        public readonly List<Creature> Thieves = new List<Creature>();
        /// <summary>How close the thieves are to tearing it out of a carrier's hands (0 to 1).</summary>
        public float TugProgress { get; set; }
        /// <summary>Creatures pulling at a carried body: it slows the carrier (co-op: the host counts, the carrier's machine reads it).</summary>
        public int Tuggers
        {
            get => Networking.Net.IsClientOnly && Networked ? Net.Tug.Value : tuggers;
            set
            {
                tuggers = value;
                if (Networked && Networking.Net.IsServer && Net.Tug.Value != value) Net.Tug.Value = value;
            }
        }
        private int tuggers;

        /// <summary>Walking-speed factor on whoever carries it while thieves pull at it (Carryable.CarrySlow).</summary>
        public override float CarrySlow => Tuggers > 0 ? Mathf.Max(0.35f, 1f - 0.22f * Tuggers) : 1f;

        /// <summary>The share of its organs that scavengers have eaten (0 to 1).</summary>
        public float EatenFraction
        {
            get
            {
                if (slotsAtStart <= 0) return 0f;
                return Mathf.Clamp01((float)ScavengedSlots / slotsAtStart);
            }
        }

        /// <summary>Everything inside has been eaten.</summary>
        public bool Consumed => slotsAtStart > 0 && ScavengedSlots >= slotsAtStart;

        /// <summary>A scavenger eats one organ slot (host only). Returns false when nothing is left or the body is being cut.</summary>
        public bool Scavenge(System.Random rng)
        {
            if (Cut || CutBy != Networking.NetCarryable.Nobody || Consumed) return false;
            List<OrganInstance> list = Organs;
            if (slotsAtStart < 0) slotsAtStart = Mathf.Max(1, list.Count);
            if (list.Count > 0) list.RemoveAt(rng.Next(list.Count));
            ScavengedSlots++;
            return true;
        }

        /// <summary>Thieves won the tug: whoever carries it here loses their grip.</summary>
        public void TearFromHands()
        {
            foreach (PlayerRefs p in Carriers.ToArray())
                if (p != null) PlayerCarry.Of(p).Drop();
            if (Networked && Net.AnyCarrier) // a crewmate's hands: the host takes it back, their machine notices and lets go
            {
                Tell(Net.Lead.Value, TornLine);
                Tell(Net.Helper.Value, TornLine);
                Net.ServerTear();
            }
            Tuggers = 0;
            TugProgress = 0f;
        }

        public const string TornLine = "It tore the body out of your hands.";

        private static void Tell(ulong clientId, string line)
        {
            Networking.NetGame g = Networking.NetGame.Instance;
            if (g != null && clientId != Networking.NetCarryable.Nobody && clientId != Networking.Net.LocalId)
                g.TellRpc(line, 3f, g.RpcTarget.Single(clientId, Unity.Netcode.RpcTargetUse.Temp));
        }

        /// <summary>Host: everyone carrying it feels the thieves pull.</summary>
        public void ShakeCarriers(float amount)
        {
            foreach (PlayerRefs p in Carriers) if (p != null) p.Shake(amount);
            if (!Networked) return;
            foreach (ulong id in new[] { Net.Lead.Value, Net.Helper.Value })
                if (id != Networking.NetCarryable.Nobody && id != Networking.Net.LocalId) Networking.NetPlayer.For(id)?.Shake(amount);
        }

        /// <summary>A crewmate's copy takes the size the host worked out (a pack leader is bigger).</summary>
        public void MatchSize(float size)
        {
            if (size <= 0f || Mathf.Approximately(size, Size)) return;
            Mass *= size / Size;
            Size = size;
            if (Root != null) Root.mass = Mass;
        }
        /// <summary>What it sells for (fixed at the moment of death: night kills are worth more).</summary>
        public int Value { get; private set; }
        public ItemData Loot { get; private set; }
        public int LootCount { get; private set; }
        /// <summary>This machine runs the body's physics (offline, the host at rest, or the carrier's machine).</summary>
        public bool Physical => HasAuthority;
        public bool HasLoot => Value > 0 && !IsBoss;

        private readonly List<Rigidbody> limbs = new List<Rigidbody>();
        private float madeAt;
        private bool sold;
        private float longest = 1f;

        public override bool Towable => true;
        public override string Label => $"{(IsRare ? "Gilded " : "")}{SpeciesId} carcass";
        public override float HoldRadius => longest * 0.5f;

        /// <summary>Mass in kilograms by size class (small 35, medium 120, large 380, boss 900), times the creature's Size.</summary>
        public static float ClassMass(CreatureRole role)
        {
            switch (role)
            {
                case CreatureRole.Boss:
                case CreatureRole.Stalker: return 900f;
                case CreatureRole.Grazer: return 120f;
                case CreatureRole.Tank:
                case CreatureRole.Giant: return 380f;
                case CreatureRole.Ranged:
                case CreatureRole.Ambusher:
                case CreatureRole.Camouflage:
                case CreatureRole.Caller: return 120f;
                default: return 35f;
            }
        }

        /// <summary>Large bodies are worth more: they are far harder to bring home.</summary>
        public const float LargeBodyPay = 1.8f;

        public static float PayFor(Vector3 at, CreatureRole role, bool night)
        {
            GameManager gm = GameManager.Instance;
            float bulk = role == CreatureRole.Tank || role == CreatureRole.Giant ? LargeBodyPay : 1f;
            return Regions.ValueTierAt(at) * (gm != null ? gm.KillValueMultiplier(night) : 1f) * Conditions.LootMultiplier * bulk;
        }

        /// <summary>
        /// Turns a creature's object into a carcass. <paramref name="physical"/> is false for a crewmate's copy of the host's creature
        /// (it stays kinematic). <paramref name="pushDirection"/> is the world direction of the killing blow.
        /// </summary>
        public static Carcass Make(GameObject root, CreatureData data, CreatureRig rig, string displayName, bool isBoss, bool isRare,
            float size, ItemData loot, int count, int value, int[] zoneHits, bool night, bool physical, Vector3 pushDirection)
        {
            var c = root.AddComponent<Carcass>();
            c.SpeciesId = data.displayName;
            c.Size = Mathf.Clamp(size, 0.7f, 1.4f);
            c.IsBoss = isBoss;
            c.IsRare = isRare;
            c.Loot = loot;
            c.LootCount = count;
            c.Value = value;
            c.KilledAtNight = night;
            SpeciesKit kit = SpeciesKits.For(data);
            c.Pay = PayFor(root.transform.position, data.role, night) * (kit != null && kit.Large ? LargeBodyPay : 1f);
            c.ZoneHits = zoneHits != null ? (int[])zoneHits.Clone() : new int[3];
            c.Mass = (kit != null ? kit.MassKg : ClassMass(data.role)) * c.Size;
            c.madeAt = Time.time;
            c.Seed = Random.Range(1, int.MaxValue);
            c.Net?.SyncFullRotation(); // a body tumbles: every machine syncs all three axes from now on
            c.Build(rig, data.bodySize, pushDirection, physical);
            c.Root = root.GetComponent<Rigidbody>();
            if (Networking.Net.IsServer) Enforce();
            return c;
        }

        private void Build(CreatureRig rig, Vector3 bodySize, Vector3 push, bool physical)
        {
            longest = Mathf.Max(bodySize.x, bodySize.y, bodySize.z);
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            Root = rb;

            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false; // (the Creature component requires it, so it stays but off)

            // Only the hit box stays a collider (the capsule, armour plates and weak points were for shots and walking).
            var hitbox = GetComponent<BoxCollider>();
            foreach (Collider col in GetComponentsInChildren<Collider>(true))
                if (col != hitbox) col.enabled = false;
            if (hitbox != null) { hitbox.enabled = true; FitToTrunk(hitbox); }

            rb.mass = Mass;
            rb.useGravity = true;
            rb.isKinematic = !physical;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.8f;
            rb.solverIterations = 12;
            rb.solverVelocityIterations = 4;
            rb.sleepThreshold = stilted ? TippingSleep : LyingSleep;
            rb.maxDepenetrationVelocity = 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Never collide with the player's capsule (carrying one must not launch you).
            PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            Collider playerBody = player != null ? player.Body : null;
            if (playerBody != null && hitbox != null) Physics.IgnoreCollision(hitbox, playerBody, true);

            // Every machine builds the same limbs; a copy that doesn't run the physics keeps them kinematic (a carrier's machine wakes them).
            BuildLimbs(rig, hitbox, playerBody);
            if (!physical) SetPhysicsAuthority(false);
            else
            {
                Vector3 flat = new Vector3(push.x, 0f, push.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    // It topples away from the killing blow.
                    flat.Normalize();
                    rb.linearVelocity = flat * 1.2f;
                    rb.angularVelocity = Vector3.Cross(Vector3.up, flat) * 3.2f;
                }
            }
        }

        // ---------- saving (Core/RunSave) ----------

        /// <summary>The state a save keeps for a body: how it died and what is inside it.</summary>
        public SavedBody ToSaved()
        {
            return new SavedBody
            {
                species = SpeciesId, rare = IsRare, boss = IsBoss, night = KilledAtNight, roadkill = Roadkill,
                eatenSlots = ScavengedSlots, startSlots = Mathf.Max(0, slotsAtStart),
                size = Size, mass = Mass, value = Value, pay = Pay, seed = Seed, bolts = Bolts, towRolls = TowRolls, fastTowMetres = FastTowMetres,
                zoneHits = (int[])ZoneHits.Clone(),
                organs = Core.Organs.Encode(Organs)
            };
        }

        /// <summary>
        /// Loading a save: this freshly killed stand-in becomes the saved body (same seed, same organs and their condition).
        /// <paramref name="order"/> keeps the hold's put-down order (the first bodies are the ones kept at the next launch).
        /// </summary>
        public void RestoreFrom(SavedBody s, int order)
        {
            Size = s.size;
            Mass = s.mass;
            if (Root != null) Root.mass = Mass;
            IsRare = s.rare;
            KilledAtNight = s.night;
            Roadkill = s.roadkill;
            Value = s.value;
            Pay = s.pay;
            Seed = s.seed;
            Bolts = s.bolts;
            TowRolls = s.towRolls;
            FastTowMetres = s.fastTowMetres;
            if (s.zoneHits != null) for (int i = 0; i < ZoneHits.Length && i < s.zoneHits.Length; i++) ZoneHits[i] = s.zoneHits[i];
            organs = Core.Organs.Decode(s.organs);
            ScavengedSlots = s.eatenSlots;
            slotsAtStart = s.startSlots > 0 ? s.startSlots : -1;
            madeAt = Time.time + order * 0.01f;
        }

        // ---------- ragdoll-lite ----------

        private bool stilted;

        private const float LyingSleep = 0.2f, TippingSleep = 0.005f, Look = 0.2f;
        private const int MostTopples = 6;
        private bool lies;
        private float nextLook, propped;
        private int topples;

        /// <summary>
        /// A body may fall asleep early, or it trembles for ever. But one on long legs tips over slowly, and asleep halfway it looks as
        /// if it still stood: until its trunk is down it only rests when it is really still. And if nothing but its own legs and neck
        /// holds it up then, they give way.
        /// </summary>
        private void FixedUpdate()
        {
            if (!stilted || Time.time < nextLook || Root == null) return;
            nextLook = Time.time + Look;
            if (Root.isKinematic || IsCarried) { topples = 0; propped = 0f; Rest(false); return; }
            if (lies && Root.IsSleeping()) return;
            bool down = TrunkRests(out Vector3 middle);
            Rest(down);
            propped = down || Root.linearVelocity.sqrMagnitude > 0.04f ? 0f : propped + Look;
            if (propped < 0.35f || topples >= MostTopples) return;
            propped = 0f;
            topples++;
            Vector3 feet = Vector3.zero;
            int n = 0;
            foreach (Rigidbody limb in limbs) if (limb != null) { feet += limb.worldCenterOfMass; n++; }
            Vector3 lean = n > 0 ? middle - feet / n : Vector3.zero;
            lean.y = 0f;
            if (lean.sqrMagnitude < 0.01f) lean = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            lean.Normalize();
            Root.AddForce(lean * 1.2f, ForceMode.VelocityChange);
            Root.AddTorque(Vector3.Cross(Vector3.up, lean) * 2f, ForceMode.VelocityChange);
        }

        private void Rest(bool down)
        {
            if (down == lies) return;
            lies = down;
            Root.sleepThreshold = down ? LyingSleep : TippingSleep;
            foreach (Rigidbody limb in limbs) if (limb != null) limb.sleepThreshold = Root.sleepThreshold;
        }

        /// <summary>The trunk itself lies on or against something that isn't part of this body.</summary>
        private bool TrunkRests(out Vector3 middle)
        {
            middle = transform.position;
            if (!TryGetComponent(out BoxCollider torso)) return true;
            middle = transform.TransformPoint(torso.center);
            Vector3 half = Vector3.Scale(torso.size, transform.lossyScale) * 0.5f + Vector3.one * 0.06f;
            int n = Physics.OverlapBoxNonAlloc(middle, half, touching, transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!touching[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        /// <summary>
        /// An animal on long legs is mostly air inside its hit box: dead, it would stand on that box and jam against everything. Its
        /// collider becomes the trunk alone, so it drops, lies down and fits through a door.
        /// </summary>
        private void FitToTrunk(BoxCollider box)
        {
            Renderer trunk = Trunk;
            if (trunk == null || IsBoss) return;
            Bounds local = trunk.localBounds;
            Bounds b = default;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(trunk.transform.TransformPoint(corner));
                if (i == 0) b = new Bounds(p, Vector3.zero); else b.Encapsulate(p);
            }
            if (b.min.y < longest * 0.3f) return; // carried low: its box already is its body
            stilted = true;
            box.center = b.center;
            box.size = b.size * 0.9f;
        }

        private void BuildLimbs(CreatureRig rig, Collider hitbox, Collider playerBody)
        {
            if (rig == null) return;
            var picks = new List<Transform>();
            if (rig.Head != null) picks.Add(rig.Head);
            foreach (CreatureRig.Leg leg in rig.Legs)
            {
                if (picks.Count >= (stilted ? 5 : 4)) break; // on long legs a leg left out would stay stiff and prop the body up
                if (leg.Upper != null) picks.Add(leg.Upper);
            }
            if (picks.Count < 4 && rig.Chain.Count > 0 && rig.Chain[0] != null) picks.Add(rig.Chain[0]);
            foreach (CreatureRig.Arm arm in rig.Arms)
            {
                if (picks.Count >= 4) break;
                if (arm.Shoulder != null) picks.Add(arm.Shoulder);
            }
            if (picks.Count == 0) return;

            rig.Pose = RigPose.Dead;
            rig.enabled = false; // the physics moves the pieces now

            // Keep each leg in one piece (lower and foot hang from the upper segment).
            foreach (CreatureRig.Leg leg in rig.Legs)
            {
                if (leg.Upper == null || !picks.Contains(leg.Upper)) continue;
                if (leg.Lower != null && !leg.Lower.IsChildOf(leg.Upper)) leg.Lower.SetParent(leg.Upper, true);
                if (leg.Foot != null && leg.Foot.parent != leg.Lower && leg.Lower != null) leg.Foot.SetParent(leg.Lower, true);
            }

            Rigidbody rootBody = Root;
            var colliders = new List<Collider>();
            if (hitbox != null) colliders.Add(hitbox);

            foreach (Transform segment in picks)
            {
                if (segment == null || segment.GetComponent<Rigidbody>() != null) continue;
                Renderer[] parts = segment.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0) continue;

                Bounds world = parts[0].bounds;
                foreach (Renderer r in parts) world.Encapsulate(r.bounds);
                Vector3 centre = segment.InverseTransformPoint(world.center);
                Vector3 local = LocalSize(segment, world);
                int axis = local.x >= local.y && local.x >= local.z ? 0 : local.y >= local.z ? 1 : 2;
                float radius = Mathf.Max(0.04f, (axis == 0 ? Mathf.Min(local.y, local.z) : axis == 1 ? Mathf.Min(local.x, local.z) : Mathf.Min(local.x, local.y)) * 0.4f);

                var cap = segment.gameObject.AddComponent<CapsuleCollider>();
                cap.direction = axis;
                cap.center = centre;
                cap.radius = radius;
                cap.height = Mathf.Max(radius * 2f, local[axis]);

                var rb = segment.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(3f, Mass * 0.06f);
                rb.linearDamping = 1.5f;
                rb.sleepThreshold = stilted ? TippingSleep : LyingSleep;
                rb.angularDamping = 6f;
                rb.maxAngularVelocity = 4f;
                rb.maxDepenetrationVelocity = 1.5f;
                rb.solverIterations = 12;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                Join(segment, rootBody, stilted);
                if (playerBody != null) Physics.IgnoreCollision(cap, playerBody, true);
                foreach (Collider other in colliders) Physics.IgnoreCollision(cap, other, true);
                colliders.Add(cap);
                limbs.Add(rb);
                jointRest.Add(Quaternion.Inverse(rootBody.transform.rotation) * segment.rotation);
            }
        }

        /// <summary>How each limb lay against the torso when its joint was made: the middle of what the joint allows.</summary>
        private readonly List<Quaternion> jointRest = new List<Quaternion>();

        private static void Join(Transform segment, Rigidbody torso, bool limp)
        {
            var joint = segment.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = torso;
            joint.enablePreprocessing = false;
            joint.enableProjection = true;
            joint.anchor = Vector3.zero;
            joint.swingAxis = Vector3.up;
            float bend = limp ? LimpBend : 40f; // long legs fold under a falling body instead of holding it up
            joint.lowTwistLimit = new SoftJointLimit { limit = -bend };
            joint.highTwistLimit = new SoftJointLimit { limit = bend };
            joint.swing1Limit = new SoftJointLimit { limit = bend };
            joint.swing2Limit = new SoftJointLimit { limit = bend };
        }

        /// <summary>How far the most bent limb is from its joint's rest pose, in degrees.</summary>
        public float WorstBend
        {
            get
            {
                float worst = 0f;
                for (int i = 0; i < limbs.Count; i++) if (limbs[i] != null) worst = Mathf.Max(worst, Bend(i));
                return worst;
            }
        }

        /// <summary>At 85 degrees one dead Kiter in twenty came to rest on its own four legs, as if it stood.</summary>
        private const float LimpBend = 140f;

        private float MaxBend => stilted ? LimpBend : 60f;

        /// <summary>
        /// Each machine makes the joints from the pose its own copy died in, so a limb posed by another machine can lie outside what
        /// they allow here. Waking up like that snaps the limb back and throws the body: such a joint is made again as the limb lies.
        /// </summary>
        private void RefitJoints()
        {
            bool synced = false;
            for (int i = 0; i < limbs.Count; i++)
            {
                if (limbs[i] == null || Bend(i) <= MaxBend) continue;
                if (!synced) { Physics.SyncTransforms(); synced = true; }
                if (limbs[i].TryGetComponent(out CharacterJoint old)) DestroyImmediate(old);
                Join(limbs[i].transform, Root, stilted);
                jointRest[i] = Quaternion.Inverse(transform.rotation) * limbs[i].transform.rotation;
            }
        }

        private float Bend(int i) => Quaternion.Angle(jointRest[i], Quaternion.Inverse(transform.rotation) * limbs[i].transform.rotation);

        // ---------- a limb pushed through something thin ----------

        private const float SlipSeconds = 1.5f;
        private static readonly Collider[] touching = new Collider[24];
        private float slipUntil;
        /// <summary>How often a stuck drag made the legs slip (tests).</summary>
        public int Unhooks { get; private set; }
        private bool slipping;

        /// <summary>
        /// A dragged body's weight can press a leg through a thin plate (the cargo ramp), where it pins the whole body. The legs then
        /// touch nothing until they are clear, or for a moment at most, and the torso gives a little, so it can't stay wedged
        /// between two posts.
        /// </summary>
        public override void Unhook()
        {
            Unhooks++;
            slipUntil = Time.time + SlipSeconds;
            if (!slipping) StartCoroutine(Slip());
        }

        private System.Collections.IEnumerator Slip()
        {
            slipping = true;
            LayerMask nothing = ~0;
            var soft = new List<CapsuleCollider>();
            foreach (Rigidbody limb in limbs)
                if (limb != null && limb.TryGetComponent(out CapsuleCollider cap)) { cap.excludeLayers = nothing; soft.Add(cap); }
            var torso = GetComponent<BoxCollider>();
            Vector3 full = torso != null ? torso.size : Vector3.one;
            if (torso != null) torso.size = full * 0.72f;
            var step = new WaitForSeconds(0.2f);
            while (soft.Count > 0 || Time.time < slipUntil)
            {
                yield return step;
                for (int i = soft.Count - 1; i >= 0; i--)
                {
                    if (soft[i] != null && Time.time < slipUntil && Inside(soft[i])) continue;
                    if (soft[i] != null) soft[i].excludeLayers = 0;
                    soft.RemoveAt(i);
                }
            }
            if (torso != null) torso.size = full;
            slipping = false;
        }

        /// <summary>The limb is still in something other than the ground (which is a mesh, not a box).</summary>
        private bool Inside(Collider limb)
        {
            Bounds b = limb.bounds;
            int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, touching, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider other = touching[i];
                if (other is MeshCollider || other.transform.IsChildOf(transform)) continue;
                if (Physics.ComputePenetration(limb, limb.transform.position, limb.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out float depth) && depth > 0.01f) return true;
            }
            return false;
        }

        /// <summary>Each limb's local position and rotation (co-op: the limbs are not part of the network transform).</summary>
        public override string CapturePose()
        {
            if (limbs.Count == 0) return "";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            foreach (Rigidbody rb in limbs)
            {
                if (rb != null)
                {
                    Vector3 p = rb.transform.localPosition;
                    Quaternion q = rb.transform.localRotation;
                    sb.Append(p.x.ToString("R", inv)).Append(',').Append(p.y.ToString("R", inv)).Append(',').Append(p.z.ToString("R", inv)).Append(',')
                      .Append(q.x.ToString("R", inv)).Append(',').Append(q.y.ToString("R", inv)).Append(',').Append(q.z.ToString("R", inv)).Append(',').Append(q.w.ToString("R", inv));
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        /// <summary>The same pose in fewer characters (the 8-per-second stream while a body is carried or tumbling).</summary>
        public override string CapturePoseLite()
        {
            if (limbs.Count == 0) return "";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            foreach (Rigidbody rb in limbs)
            {
                if (rb != null)
                {
                    Vector3 p = rb.transform.localPosition;
                    Quaternion q = rb.transform.localRotation;
                    sb.Append(p.x.ToString("0.###", inv)).Append(',').Append(p.y.ToString("0.###", inv)).Append(',').Append(p.z.ToString("0.###", inv)).Append(',')
                      .Append(q.x.ToString("0.####", inv)).Append(',').Append(q.y.ToString("0.####", inv)).Append(',').Append(q.z.ToString("0.####", inv)).Append(',').Append(q.w.ToString("0.####", inv));
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        public override void ApplyPose(string pose)
        {
            if (!ParsePose(pose)) return;
            poseTarget = false;
            for (int i = 0; i < limbs.Count && i < poseOk.Length; i++)
            {
                if (limbs[i] == null || !poseOk[i]) continue;
                limbs[i].transform.localPosition = poseP[i];
                limbs[i].transform.localRotation = poseR[i];
            }
            Physics.SyncTransforms();
        }

        /// <summary>A streamed pose: the limbs ease towards it (a copy that doesn't run the physics, S2).</summary>
        public override void ApplyPoseSmooth(string pose)
        {
            if (HasAuthority && Root != null && !Root.isKinematic) return; // our own simulation wins
            if (ParsePose(pose)) poseTarget = true;
        }

        private Vector3[] poseP = new Vector3[0];
        private Quaternion[] poseR = new Quaternion[0];
        private bool[] poseOk = new bool[0];
        private bool poseTarget;

        /// <summary>True while streamed limb poses are being eased in (tests).</summary>
        public bool PoseStreaming => poseTarget;

        private bool ParsePose(string pose)
        {
            if (string.IsNullOrEmpty(pose) || limbs.Count == 0) return false;
            if (poseP.Length != limbs.Count) { poseP = new Vector3[limbs.Count]; poseR = new Quaternion[limbs.Count]; poseOk = new bool[limbs.Count]; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string[] parts = pose.Split(';');
            var v = new float[7];
            bool any = false;
            for (int i = 0; i < limbs.Count; i++)
            {
                poseOk[i] = false;
                if (i >= parts.Length) continue;
                string[] f = parts[i].Split(',');
                if (f.Length != 7) continue;
                bool ok = true;
                for (int k = 0; k < 7 && ok; k++) ok = float.TryParse(f[k], System.Globalization.NumberStyles.Float, inv, out v[k]);
                if (!ok) continue;
                poseP[i] = new Vector3(v[0], v[1], v[2]);
                var q = new Quaternion(v[3], v[4], v[5], v[6]);
                float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                poseR[i] = m > 1e-4f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
                poseOk[i] = true;
                any = true;
            }
            return any;
        }

        public override void SetPhysicsAuthority(bool on)
        {
            if (on)
            {
                poseTarget = false;
                if (Networked && Root != null && Root.isKinematic) RefitJoints();
            }
            base.SetPhysicsAuthority(on);
            if (on && !Stowed && looseCentreOfMass.HasValue)
            {
                Root.centerOfMass = looseCentreOfMass.Value;
                looseCentreOfMass = null;
            }
        }

        // ---------- the boss carcass coming aboard (M4.3 hook) ----------

        /// <summary>
        /// A region boss's carcass is inside the ship's hold (host or solo; once per body). M4.3 grants the licence and the deed
        /// from here. A save that restores a body in the hold raises it again, so the handler must not count twice.
        /// </summary>
        public static event System.Action<Carcass> BossBroughtAboard;
        public bool BroughtAboard { get; private set; }

        private void Update()
        {
            // IsBoss also marks the Stalker (its heart roll), which is nobody's region boss.
            if (BroughtAboard || !IsBoss || Networking.Net.IsClientOnly || SpeciesId == Content.Stalker.displayName || !InHold) return;
            BroughtAboard = true;
            BossBroughtAboard?.Invoke(this);
        }

        private void LateUpdate()
        {
            if (!poseTarget) return;
            if (Root != null && !Root.isKinematic) { poseTarget = false; return; }
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            for (int i = 0; i < limbs.Count && i < poseOk.Length; i++)
            {
                if (limbs[i] == null || !poseOk[i]) continue;
                Transform t = limbs[i].transform;
                t.localPosition = Vector3.Lerp(t.localPosition, poseP[i], k);
                t.localRotation = Quaternion.Slerp(t.localRotation, poseR[i], k);
            }
        }

        private static Vector3 LocalSize(Transform t, Bounds world)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = t.InverseTransformPoint(corner);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            return max - min;
        }

        // ---------- carrying hooks ----------

        public override InteractionInfo Describe(PlayerRefs player)
        {
            if (OnTable) return CutTable.Instance.Describe(player);
            InteractionInfo info = base.Describe(player);
            if (Stowed && info.Allowed)
            {
                info.Action = "Hold E: Take out";
                if (Vehicles.Buggy.Instance != null) info.Hint = Vehicles.BuggySeat.TapHint(Vehicles.Buggy.Instance, player);
            }
            info.Details = Stowed ? "Strapped down" : CanJoinLift ? "Take the other end" : DragOnly ? "Too heavy to lift alone" : (HasLoot ? "Worth more cut open" : "");
            return info;
        }

        // ---------- host side (S1) ----------

        public override bool ServerMayCarry(ulong clientId) => !Cut && CutBy == Networking.NetCarryable.Nobody;

        public override void ServerOnPickedUp(ulong clientId)
        {
            Unstow();
            ServerReturnBolts(clientId);
        }

        public override void ServerOnReleased(ulong clientId)
        {
            base.ServerOnReleased(clientId);
            if (!InHold) return;
            enteredHoldAt = Time.time;
            List<Carcass> aboard = Aboard();
            if (aboard.IndexOf(this) >= MaxAboard)
            {
                FullWarnedAt = Time.time;
                const string full = "Mr. Wick: Hold's full. This one won't make the trip.";
                if (!Networking.Net.IsOnline || clientId == Networking.Net.LocalId) Hud.Toast(full, 4f);
                else if (Networking.NetGame.Instance != null) Networking.NetGame.Instance.TellRpc(full, 4f, Networking.NetGame.Instance.RpcTarget.Single(clientId, Unity.Netcode.RpcTargetUse.Temp));
            }
        }

        /// <summary>A body lying on a sled stays with whoever pulls the sled (their machine moves both).</summary>
        public override bool ServerRidesWith(ulong owner)
        {
            if (base.ServerRidesWith(owner)) return true; // on the buggy's tow rope
            Vehicles.Sled sled = Vehicles.Sled.Instance;
            return sled != null && sled.Networked && sled.Net.OwnerClientId == owner && sled.OnDeck(this);
        }

        // ---------- world bookkeeping ----------

        protected override void OnEnable()
        {
            base.OnEnable();
            All.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            All.Remove(this);
        }

        // ---------- Kept aboard (N3): bodies in the hold ride the launch and can be cut in orbit ----------

        /// <summary>At most this many bodies stay in the hold overnight; the rest go out with the day-end sweep.</summary>
        public const int MaxAboard = 12;
        private float enteredHoldAt;
        /// <summary>When Mr. Wick last said the hold is full (tests read it).</summary>
        public static float FullWarnedAt = -1f;

        public override Vector3 Centre => TryGetComponent(out BoxCollider torso) ? transform.TransformPoint(torso.center) : transform.position;

        /// <summary>Lying aboard, by where the body itself is.</summary>
        public bool InHold { get { GameManager gm = GameManager.Instance; return gm != null && gm.Ship != null && gm.Ship.Contains(Centre); } }

        /// <summary>The bodies inside the hold, in the order they were put there (the first <see cref="MaxAboard"/> are kept at launch).</summary>
        public static List<Carcass> Aboard()
        {
            var list = new List<Carcass>();
            foreach (Carcass c in All) if (c != null && c.InHold) list.Add(c);
            list.Sort((a, b) => (a.enteredHoldAt > 0f ? a.enteredHoldAt : a.madeAt).CompareTo(b.enteredHoldAt > 0f ? b.enteredHoldAt : b.madeAt));
            return list;
        }

        /// <summary>A crewmate's machine: the host said the hold is full when this one was put down.</summary>
        public static void NoteFullWarning() => FullWarnedAt = Time.time;

        /// <summary>At most 40 carcasses exist: the oldest ones that nobody is carrying or watching (far from every contractor) go first. A boss is never swept away.</summary>
        private static void Enforce()
        {
            if (All.Count <= MaxInWorld) return;
            var candidates = new List<Carcass>(All);
            candidates.Sort((a, b) => a.madeAt.CompareTo(b.madeAt));
            foreach (Carcass c in candidates)
            {
                if (All.Count <= MaxInWorld) break;
                if (c == null || c.IsCarried || c.InHold || c.IsBoss) continue; // bodies in the hold are kept for the night
                bool near = false;
                foreach (ICreatureTarget t in Targets.All)
                    if (t != null && t.Transform != null && Vector3.Distance(t.Transform.position, c.transform.position) < 30f) { near = true; break; }
                if (near) continue;
                Destroy(c.gameObject);
                All.Remove(c);
            }
        }

        /// <summary>Removes every carcass; with <paramref name="keepAboard"/> the first <see cref="MaxAboard"/> bodies inside the hold stay (the day-end sweep).</summary>
        public static void DestroyAll(bool keepAboard = false)
        {
            var keep = new HashSet<Carcass>();
            if (keepAboard) foreach (Carcass c in Aboard().GetRange(0, Mathf.Min(MaxAboard, Aboard().Count))) keep.Add(c);
            foreach (Carcass c in All.ToArray())
            {
                if (c == null) continue;
                foreach (PlayerRefs p in c.Carriers.ToArray())
                    if (p != null) PlayerCarry.Of(p).Drop();
                if (keep.Contains(c)) continue;
                Destroy(c.gameObject);
                All.Remove(c);
            }
        }

        /// <summary>Host or solo, on pay day: the company takes the body for what it is worth whole. Returns the pay.</summary>
        public int TakeWhole()
        {
            if (sold || !Physical || Cut) return 0;
            sold = true;
            int pay = ChuteValue;
            foreach (PlayerRefs p in Carriers.ToArray())
                if (p != null) PlayerCarry.Of(p).Drop();
            All.Remove(this);
            Destroy(gameObject);
            return pay;
        }

        /// <summary>Sold at the chute (host or solo only). Pays the creature's loot value into the quota.</summary>
        /// <param name="handedIn">Put in on purpose (E at the chute), so there is no wait for it to come to rest.</param>
        public bool Sell(bool handedIn = false)
        {
            if (sold || !Physical || Stowed || IsCarried || Cut || CutBy != Networking.NetCarryable.Nobody || !handedIn && Time.time - ReleasedAt < 0.25f) return false;
            sold = true; // (several colliders can fire in the same physics step)
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            int pay = ChuteValue;
            if (pay > 0) gm.AddEarnings(pay);
            Sfx.Play2D(Sfx.Sell);
            string line = $"Sold for <color=#F2EB78>{Names.Scrip(pay)}</color>.  Credits {gm.Credits} / quota {gm.Quota}";
            Hud.Toast(line, 3f);
            if (Networking.Net.IsOnline) Networking.NetGame.Instance?.AnnounceRpc(line, 3f); // the crew sees the sale too
            All.Remove(this);
            Destroy(gameObject);
            return true;
        }
    }

    /// <summary>
    /// A trigger volume in front of the Intake Chute's hatch: a carcass dropped or thrown in is sold. Its middle has to be in there:
    /// a body put down in the hold with a leg in front of the hatch, or a big one dragged past, is not a sale.
    /// </summary>
    public class CarcassIntake : MonoBehaviour
    {
        private void OnTriggerStay(Collider other) => Take(other);
        private void OnTriggerEnter(Collider other) => Take(other);

        private const float Margin = 0.3f, BigMargin = 1.1f;
        private Collider volume;

        private void Take(Collider other)
        {
            if (Networking.Net.IsClientOnly) return;
            Carcass c = other.GetComponentInParent<Carcass>();
            if (c == null || c.Root == null) return;
            if (volume == null) volume = GetComponent<Collider>();
            Vector3 middle = c.Root.worldCenterOfMass;
            Vector3 gap = middle - volume.ClosestPoint(middle);
            gap.y = 0f;
            if (gap.magnitude <= (c.DragOnly ? BigMargin : Margin)) c.Sell();
        }
    }
}
