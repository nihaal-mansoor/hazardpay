using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// One contractor in co-op (docs/COOP.md). Your own player stays fully local (movement, aim, inventory);
    /// this object follows it and tells everyone else what they need: where you are, how you're moving, whether
    /// your lamp is on, how much loot you carry. On other machines it is drawn as a contractor in a hazard suit.
    /// On the host it is also something creatures can hunt: their bites, pins and thefts are sent to your machine.
    /// </summary>
    public class NetPlayer : NetworkBehaviour, ICreatureTarget
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();

        private static NetworkVariable<T> Owned<T>(T value) =>
            new NetworkVariable<T>(value, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public readonly NetworkVariable<bool> IsAlive = Owned(true);
        public readonly NetworkVariable<bool> Lamp = Owned(false);
        public readonly NetworkVariable<bool> Crouch = Owned(false);
        public readonly NetworkVariable<bool> Sprint = Owned(false);
        public readonly NetworkVariable<bool> Hands = Owned(false);
        public readonly NetworkVariable<bool> PinnedVar = Owned(false);
        public readonly NetworkVariable<float> MoveSpeed = Owned(0f);
        public readonly NetworkVariable<float> Pitch = Owned(0f);
        public readonly NetworkVariable<int> Loot = Owned(0);
        public readonly NetworkVariable<int> Mash = Owned(0);
        /// <summary>What's in hand, so others see it: 0 nothing, 1 knife, 2 pistol, 3 patch kit, 4 something big (both hands),
        /// 5 animal call, 6 SMG, 7 bear trap, 8 sniper rifle, 9 assault rifle.</summary>
        public readonly NetworkVariable<int> Held = Owned(0);
        /// <summary>Bought gear they wear (WornGear bits): seen on the suit, and the host's creatures go by the Quiet Boots.</summary>
        public readonly NetworkVariable<int> WornVar = Owned(0);
        /// <summary>Health (0-100) and load (0-1.5), for the crew panel.</summary>
        public readonly NetworkVariable<byte> HealthPct = Owned((byte)100);
        public readonly NetworkVariable<byte> LoadPct = Owned((byte)0);

        /// <summary>Where they look (camera forward, 10 times a second) and what keeps them busy (CrewTask): the Stalker lives off both.</summary>
        public readonly NetworkVariable<Vector3> View = Owned(Vector3.forward);
        public readonly NetworkVariable<byte> TaskVar = Owned((byte)0);
        private float nextView;

        // ---------- Pings and quick-chat (UI/Pings, UI/QuickChat) ----------

        /// <summary>The local player pinged something: everyone (including us) gets it.</summary>
        public static void LocalPing(Vector3 at, int kind)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.IsOwner && p.IsSpawned) p.PingRpc(at, kind);
        }

        [Rpc(SendTo.Everyone)]
        private void PingRpc(Vector3 at, int kind) => Pings.Add(at, (PingKind)kind, DisplayName, OwnerClientId, Suits[Slot]);

        /// <summary>The local player said something from the quick-chat wheel.</summary>
        public static void LocalChat(int line)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.IsOwner && p.IsSpawned) p.ChatRpc(line);
        }

        [Rpc(SendTo.Everyone)]
        private void ChatRpc(int line) => QuickChat.Receive(line, DisplayName, OwnerClientId, transform, Suits[Slot]);

        /// <summary>This crewmate's suit colour (UI accents).</summary>
        public Color SuitColour => Suits[Slot];

        /// <summary>Host-decided: who is carrying this contractor's body (NoCarrier = nobody), and where it lies.</summary>
        public readonly NetworkVariable<ulong> CarriedBy = new NetworkVariable<ulong>(NoCarrier);
        public readonly NetworkVariable<Vector3> BodyAt = new NetworkVariable<Vector3>(Vector3.zero);
        public const ulong NoCarrier = ulong.MaxValue;
        /// <summary>Host-decided: this body was fed to the Intake Chute (World/DepositChute). It disappears and they get back up shortly.</summary>
        public readonly NetworkVariable<bool> Rendered = new NetworkVariable<bool>(false);

        /// <summary>Suit colours, one per crew slot.</summary>
        private static readonly Color[] Suits =
        {
            CrewModel.Suit,
            CrewModel.SlotSuits[1],
            CrewModel.SlotSuits[2],
            CrewModel.SlotSuits[3]
        };

        /// <summary>The drawn contractor (null for your own player, or while they're down).</summary>
        public Transform AvatarRoot => avatar != null ? avatar.transform : null;

        public int Slot => (int)(OwnerClientId % 4);
        public string DisplayName => "Contractor " + (Slot + 1);

        private PlayerRefs local;
        private CrewModel avatar;
        private int shownWear;
        private Light lamp;
        private Vector3 lastPosition;
        private float smoothSpeed;
        private GameObject beam;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsServer)
                IsAlive.OnValueChanged += (was, now) =>
                {
                    // The body stays where they fell; nobody is carrying it yet.
                    CarriedBy.Value = NoCarrier;
                    Rendered.Value = false;
                    if (!now) BodyAt.Value = transform.position;
                };
            if (IsOwner)
            {
                if (!IsServer) CrewGear.ClientReset(); // say hello to this host (CrewGear)
                // Crewmates don't all stand on the same spot when they come aboard.
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Player != null && gm.Ship != null && gm.Ship.Contains(gm.Player.transform.position)) gm.OffsetSpawn();
                return;
            }
            BuildAvatar();
            if (IsServer) Targets.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            Targets.Remove(this);
            if (body != null) Destroy(body.gameObject);
        }

        private void BuildAvatar()
        {
            avatar = CrewModel.Build(transform, Vector3.zero, 0f, CrewModel.Pose.Standing, Suits[Slot], Slot);
            shownWear = 0; // a new suit starts bare
            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(avatar.Head, false);
            lampGo.transform.localPosition = new Vector3(0f, 0.31f, 0.23f); // the brass lamp on the helmet crown
            lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.range = 22f;
            lamp.spotAngle = 55f;
            lamp.intensity = 6f;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            lamp.enabled = false;
            beam = Particles.Beam(lampGo.transform, 9f, 30f, lamp.color, 0.14f); // the beam you can see cutting the dust
            beam.SetActive(false);
            lastPosition = transform.position;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                Follow();
                if (!IsServer) CrewGear.ClientTick(this);
            }
            else Animate(Time.deltaTime);
            UpdateBody();
            if (IsServer) ServerBodyTick();
        }

        // ---------- Owner: mirror the local player ----------

        private void Follow()
        {
            if (local == null) local = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (local == null) return;

            transform.SetPositionAndRotation(local.transform.position, Quaternion.Euler(0f, local.transform.eulerAngles.y, 0f));
            Set(IsAlive, local.Health.IsAlive);
            Set(Lamp, local.Flashlight.IsOn);
            Set(Crouch, local.Movement.IsCrouching);
            Set(Sprint, local.Movement.IsSprinting);
            Set(Hands, local.Inventory.HandsFull);
            Set(PinnedVar, local.Movement.Pinned);
            Set(MoveSpeed, Mathf.Round(local.Movement.HorizontalSpeed * 4f) / 4f);
            float pitch = local.Camera != null ? Mathf.DeltaAngle(0f, local.Camera.transform.localEulerAngles.x) : 0f;
            Set(Pitch, Mathf.Round(pitch / 3f) * 3f);
            if (Time.time >= nextView)
            {
                nextView = Time.time + 0.1f;
                Set(View, local.ViewForward);
                Set(TaskVar, (byte)local.Task);
            }
            Set(Loot, local.Inventory.SellableValue);
            Set(Mash, local.MashCount);
            PlayerInventory inv = local.Inventory;
            int held = inv.HandsFull ? 4
                : inv.Selected == null ? 0
                : inv.Selected.Weapon == Content.Knife ? 1
                : inv.Selected.Weapon == Content.Pistol ? 2
                : inv.Selected.Weapon == Content.Smg ? 6
                : inv.Selected.Weapon == Content.Sniper ? 8
                : inv.Selected.Weapon == Content.Rifle ? 9
                : inv.Selected.Item != null && inv.Selected.Item.kind == ItemKind.Medkit ? 3
                : inv.Selected.Item != null && inv.Selected.Item.kind == ItemKind.Call ? 5
                : inv.Selected.Item != null && inv.Selected.Item.kind == ItemKind.Trap ? 7 : 0;
            if (!inv.HandsFull && inv.Selected != null && WeaponController.Suppresses(inv.Selected.Weapon)) held |= SuppressedBit;
            Set(Held, held);
            Set(WornVar, (int)GameManager.Instance.Worn);
            Set(HealthPct, (byte)Mathf.Clamp(Mathf.RoundToInt(local.Health.Current / local.Health.Max * 100f), 0, 100));
            Set(LoadPct, (byte)Mathf.Clamp(Mathf.RoundToInt(inv.LoadRatio * 100f), 0, 250));
        }

        /// <summary>Added to <see cref="Held"/> when the gun in hand carries a suppressor.</summary>
        public const int SuppressedBit = 16;

        private static void Set<T>(NetworkVariable<T> variable, T value)
        {
            if (!EqualityComparer<T>.Default.Equals(variable.Value, value)) variable.Value = value;
        }

        // ---------- Everyone else: draw the contractor ----------

        private void Animate(float dt)
        {
            if (!IsAlive.Value) return; // the body is a ragdoll now (UpdateBody)
            if (avatar == null)
            {
                BuildAvatar(); // back on their feet
                lastPosition = transform.position;
            }
            lamp.enabled = Lamp.Value;
            if (shownWear != WornVar.Value)
            {
                shownWear = WornVar.Value;
                CrewWear.Apply(avatar, (WornGear)shownWear);
            }

            Vector3 moved = transform.position - lastPosition;
            lastPosition = transform.position;
            moved.y = 0f;
            float measured = moved.magnitude / Mathf.Max(dt, 0.0001f);
            smoothSpeed = Mathf.Lerp(smoothSpeed, Mathf.Min(measured, 9f), dt * 8f);
            Vehicles.Buggy.Seat seat = SeatInBuggy(out Vehicles.Buggy buggy);
            if (seat != null && !seat.Gunner) avatar.Seated(seat.Driver, buggy.SteerAngle, Pitch.Value);
            else
            {
                avatar.Walk(seat != null ? 0f : smoothSpeed, dt, Crouch.Value, Sprint.Value, Hands.Value, Pitch.Value, PinnedVar.Value);
                AnimateArms();
            }
            if (beam != null) beam.SetActive(lamp.enabled);
        }

        // ---------- In the buggy (S2) ----------

        /// <summary>The buggy seat this crewmate holds (the host's seat list), or null.</summary>
        public Vehicles.Buggy.Seat SeatInBuggy(out Vehicles.Buggy buggy)
        {
            buggy = Vehicles.Buggy.Instance;
            if (buggy == null || !buggy.Networked) return null;
            int i = buggy.Link.SeatOf(OwnerClientId);
            return i >= 0 && i < buggy.Seats.Count ? buggy.Seats[i] : null;
        }

        private bool placedInSeat;

        /// <summary>
        /// A seated crewmate's avatar sits in the seat of our copy of the buggy (their own position comes over the network on its own
        /// schedule, which would make them shake against the buggy). After the network transforms are applied (PreLateUpdate).
        /// </summary>
        private void LateUpdate()
        {
            if (!IsSpawned || IsOwner || avatar == null) return;
            Vehicles.Buggy.Seat seat = IsAlive.Value ? SeatInBuggy(out Vehicles.Buggy buggy) : null;
            Transform a = avatar.transform;
            if (seat == null)
            {
                if (placedInSeat) { placedInSeat = false; a.localPosition = Vector3.zero; a.localRotation = Quaternion.identity; }
                return;
            }
            placedInSeat = true;
            Transform p = seat.Point;
            Transform car = p.parent != null ? p.parent : p;
            if (seat.Gunner)
            {
                // Standing in the bed: feet on the bed, facing where they look.
                Vector3 up = car.up;
                Vector3 look = Vector3.ProjectOnPlane(transform.forward, up);
                a.SetPositionAndRotation(p.position, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : car.forward, up));
            }
            else a.SetPositionAndRotation(p.position - car.up * CrewModel.HipHeight, car.rotation);
        }

        /// <summary>Where this crewmate's avatar is drawn (tests).</summary>
        public Vector3 AvatarPosition => avatar != null ? avatar.transform.position : transform.position;

        // ---------- What crewmates see you do with your hands ----------

        private GameObject knifeProp, pistolProp, kitProp;
        private GameObject callProp;
        private GameObject smgProp, trapProp, pistolQuiet, smgQuiet;
        private GameObject sniperProp, rifleProp;
        private Transform pistolMuzzle, smgMuzzle, sniperMuzzle, rifleMuzzle;
        private int attackKind;
        private float attackStart = -10f;

        /// <summary>Tests: what this machine has shown of the crewmate's hands.</summary>
        public int AttacksSeen { get; private set; }
        public int LastAttack => attackKind;
        public bool ShowsSmg => smgProp != null && smgProp.activeInHierarchy;
        public bool ShowsSuppressor => smgQuiet != null && smgQuiet.activeInHierarchy;

        /// <summary>The local player attacked (WeaponController): everyone else sees the swing or the shot.</summary>
        public static void LocalAttack(int kind)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.IsOwner && p.IsSpawned) p.AttackRpc(kind);
        }

        [Rpc(SendTo.NotOwner)]
        private void AttackRpc(int kind)
        {
            attackKind = kind;
            attackStart = Time.time;
            AttacksSeen++;
            int gun = Held.Value & ~SuppressedBit;
            Transform muzzle = gun == 6 ? smgMuzzle : gun == 8 ? sniperMuzzle : gun == 9 ? rifleMuzzle : pistolMuzzle;
            if (kind == 2 && muzzle != null)
            {
                Particles.Burst(Puff.Flash, muzzle.position, muzzle.forward, 3);
                Particles.Burst(Puff.Smoke, muzzle.position, muzzle.forward + Vector3.up * 0.3f, 3, null, 0.8f);
                Sfx.PlayAtLocal(Sfx.Shot, muzzle.position, gun == 6 ? 0.55f : gun == 8 ? 1f : 0.7f);
            }
            else if (kind == 3 && muzzle != null)
            {
                // Suppressed: no flash, a wisp of smoke from the end of the tube and a quiet cough.
                Vector3 end = muzzle.position + muzzle.forward * GunModels.SuppressorLength;
                Particles.Burst(Puff.Smoke, end, muzzle.forward + Vector3.up * 0.3f, 1, null, 0.6f);
                Sfx.PlayAtLocal(Sfx.Shot, end, 0.22f);
            }
            else if (kind == 1) Sfx.PlayAtLocal(Sfx.Swing, transform.position + Vector3.up * 1.4f, 0.5f);
        }

        /// <summary>The weapon in the right glove, the arm raised to aim, and the swing or recoil when they attack.</summary>
        private void AnimateArms()
        {
            if (knifeProp == null) BuildHeldProps();
            int held = Held.Value & ~SuppressedBit;
            bool quiet = (Held.Value & SuppressedBit) != 0;
            pistolQuiet.SetActive(quiet);
            smgQuiet.SetActive(quiet);
            smgProp.SetActive(held == 6);
            sniperProp.SetActive(held == 8);
            rifleProp.SetActive(held == 9);
            trapProp.SetActive(held == 7);
            knifeProp.SetActive(held == 1);
            pistolProp.SetActive(held == 2);
            kitProp.SetActive(held == 3);
            callProp.SetActive(held == 5);
            if (held == 4) return; // carrying something big: both arms forward (CrewModel.Walk)

            float since = Time.time - attackStart;
            float pitch = Mathf.Clamp(Pitch.Value, -60f, 60f);
            if (held == 2 || held == 6 || held >= 8)
            {
                // Aiming: right arm out along the look direction; a sharp kick on each shot.
                float kick = attackKind >= 2 ? Mathf.Clamp01(1f - since / 0.15f) * (held == 6 || held == 9 ? 0.4f : 1f) : 0f;
                avatar.ShoulderR.localRotation = Quaternion.Euler(-90f + pitch - kick * 25f, 0f, 4f);
                avatar.ElbowR.localRotation = Quaternion.Euler(-5f - kick * 15f, 0f, 0f);
                avatar.ShoulderL.localRotation = Quaternion.Euler(-75f + pitch, 0f, 28f); // supporting hand
                avatar.ElbowL.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            }
            else if (held == 1 && attackKind == 1 && since < 0.45f)
            {
                // Knife slash: wind up high and to the side, sweep across, follow through, recover.
                float t = since / 0.45f;
                float wind = Mathf.Clamp01(t / 0.2f), sweep = Mathf.Clamp01((t - 0.2f) / 0.25f), back = Mathf.Clamp01((t - 0.55f) / 0.45f);
                float raise = Mathf.Lerp(Mathf.Lerp(0f, -150f, wind), -60f, sweep);
                float across = Mathf.Lerp(Mathf.Lerp(0f, 40f, wind), -50f, sweep);
                raise = Mathf.Lerp(raise, -20f, back);
                across = Mathf.Lerp(across, 0f, back);
                avatar.ShoulderR.localRotation = Quaternion.Euler(raise, across, 10f);
                avatar.ElbowR.localRotation = Quaternion.Euler(-40f * (1f - sweep), 0f, 0f);
                avatar.Spine.localRotation *= Quaternion.Euler(0f, -across * 0.3f, 0f); // the body turns into it
            }
            else if (held == 1)
            {
                avatar.ShoulderR.localRotation = Quaternion.Euler(-25f, 0f, 8f); // knife held low, ready
                avatar.ElbowR.localRotation = Quaternion.Euler(-50f, 0f, 0f);
            }
        }

        private void BuildHeldProps()
        {
            Transform hand = avatar.ElbowR;
            Vector3 grip = new Vector3(0f, -0.34f, 0.03f);
            knifeProp = new GameObject("HeldKnife");
            knifeProp.transform.SetParent(hand, false);
            knifeProp.transform.localPosition = grip;
            if (Models.Attach("severance", knifeProp.transform, new Vector3(0f, -0.012f, 0f), Vector3.zero) == null)
            {
            PropKit.Block(knifeProp.transform, new Vector3(0f, 0f, 0.14f), new Vector3(0.012f, 0.05f, 0.24f), new Color(0.8f, 0.82f, 0.86f));
            PropKit.Block(knifeProp.transform, new Vector3(0f, 0f, -0.01f), new Vector3(0.03f, 0.04f, 0.1f), new Color(0.13f, 0.12f, 0.12f));
            }

            pistolProp = new GameObject("HeldPistol");
            pistolProp.transform.SetParent(hand, false);
            pistolProp.transform.localPosition = grip;
            pistolProp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // points along the forearm
            Color gun = new Color(0.2f, 0.21f, 0.23f);
            Transform gunModel = Models.Attach("notary", pistolProp.transform, Vector3.zero, Vector3.zero);
            if (gunModel == null)
            {
                PropKit.Block(pistolProp.transform, new Vector3(0f, 0.03f, 0.06f), new Vector3(0.045f, 0.05f, 0.2f), gun);
                PropKit.Block(pistolProp.transform, new Vector3(0f, -0.03f, 0f), new Vector3(0.04f, 0.1f, 0.05f), gun * 0.6f);
            }
            Transform muzzle = pistolMuzzle = new GameObject("Muzzle").transform;
            Transform muzzleMount = gunModel != null ? Models.FindDeep(gunModel, "Muzzle") : null;
            muzzle.SetParent(muzzleMount != null ? muzzleMount : pistolProp.transform, false);
            muzzle.localPosition = muzzleMount != null ? Vector3.zero : new Vector3(0f, 0.03f, 0.18f);

            pistolQuiet = GunModels.BuildSuppressor(pistolProp.transform, pistolProp.transform.InverseTransformPoint(muzzle.position)).gameObject;

            smgProp = new GameObject("HeldSmg");
            smgProp.transform.SetParent(hand, false);
            smgProp.transform.localPosition = grip;
            smgProp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GunModels.BuildSmg(smgProp.transform);
            smgMuzzle = new GameObject("Muzzle").transform;
            smgMuzzle.SetParent(smgProp.transform, false);
            smgMuzzle.localPosition = GunModels.SmgMuzzle;
            smgQuiet = GunModels.BuildSuppressor(smgProp.transform, GunModels.SmgMuzzle).gameObject;

            sniperProp = LongGun("HeldSniper", hand, grip, true, out sniperMuzzle);
            rifleProp = LongGun("HeldRifle", hand, grip, false, out rifleMuzzle);

            trapProp = new GameObject("HeldTrap");
            trapProp.transform.SetParent(hand, false);
            trapProp.transform.localPosition = grip + new Vector3(0f, -0.08f, 0.05f);
            Transform trap = BearTrap.BuildModel(trapProp.transform);
            trap.localScale = Vector3.one * 0.5f;
            foreach (Collider c in trapProp.GetComponentsInChildren<Collider>()) Destroy(c);

            callProp = new GameObject("HeldCall");
            callProp.transform.SetParent(hand, false);
            callProp.transform.localPosition = grip;
            callProp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ItemModels.BuildCall(callProp.transform, Vector3.zero);

            kitProp = new GameObject("HeldKit");
            kitProp.transform.SetParent(hand, false);
            kitProp.transform.localPosition = grip + new Vector3(0f, -0.04f, 0.04f);
            if (Models.Attach("item_patch_kit", kitProp.transform, Vector3.zero, new Vector3(-90f, 0f, 0f), 0.6f) == null)
            {
                PropKit.Block(kitProp.transform, Vector3.zero, new Vector3(0.18f, 0.12f, 0.1f), new Color(0.95f, 0.95f, 0.95f));
                PropKit.Block(kitProp.transform, new Vector3(0f, 0f, 0.052f), new Vector3(0.1f, 0.03f, 0.004f), new Color(0.9f, 0.1f, 0.1f));
            }
        }

        /// <summary>The Sniper Rifle or the Assault Rifle in a crewmate's hand, pointing along the forearm.</summary>
        private static GameObject LongGun(string name, Transform hand, Vector3 grip, bool sniper, out Transform muzzle)
        {
            var prop = new GameObject(name);
            prop.transform.SetParent(hand, false);
            prop.transform.localPosition = grip;
            prop.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (sniper) GunModels.BuildSniper(prop.transform);
            else GunModels.BuildRifle(prop.transform);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(prop.transform, false);
            muzzle.localPosition = sniper ? GunModels.SniperMuzzle : GunModels.RifleMuzzle;
            return prop;
        }

        // ---------- The body (every machine, including the owner's: they watch it while spectating) ----------

        private DeadBody body;

        private void UpdateBody()
        {
            bool show = !IsAlive.Value && !Rendered.Value; // a rendered body is gone
            if (show && body == null) CreateBody();
            if (!show && body != null) RemoveBody();
            if (body == null) return;

            ulong carrierId = CarriedBy.Value;
            ulong me = NetworkManager.LocalClientId;
            if (carrierId != NoCarrier)
            {
                Transform who = CarrierTransform(carrierId);
                if (who != null && body.transform.parent != who) body.AttachTo(who);
                if (carrierId == me)
                {
                    PlayerRefs p = GameManager.Instance.Player;
                    if (!p.Inventory.HandsFull) p.Inventory.TryCarryInHands(Content.CrewBody, 0, out _);
                }
            }
            else if (body.IsCarried)
            {
                body.DropAt(BodyAt.Value, Vector3.zero);
                PlayerRefs p = GameManager.Instance.Player;
                if (p.Inventory.HandsFull && p.Inventory.Hands.Item == Content.CrewBody && !CarryingAnyBody(me)) p.Inventory.ClearHands();
            }
        }

        private void CreateBody()
        {
            Vector3 push = Random.insideUnitSphere * 1.5f;
            CrewModel model;
            if (avatar != null)
            {
                model = avatar;
                avatar = null;
                if (lamp != null) lamp.enabled = false;
                if (beam != null) beam.SetActive(false);
            }
            else model = CrewModel.Build(null, BodyAt.Value != Vector3.zero ? BodyAt.Value : transform.position, transform.eulerAngles.y,
                CrewModel.Pose.Standing, Suits[Slot], Slot);
            CrewWear.Apply(model, (WornGear)WornVar.Value);
            knifeProp = pistolProp = kitProp = null; // rebuilt on the next body
            body = DeadBody.Make(model, push, DisplayName);
            body.CanBeCarried = !IsOwner;
            body.OnCarryRequest = _ => CarryRpc();
        }

        private void RemoveBody()
        {
            PlayerRefs p = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (p != null && p.Inventory.HandsFull && p.Inventory.Hands.Item == Content.CrewBody && !CarryingAnyBody(NetworkManager.LocalClientId))
                p.Inventory.ClearHands();
            Destroy(body.gameObject);
            body = null;
        }

        private static Transform CarrierTransform(ulong clientId)
        {
            if (clientId == NetworkManager.Singleton.LocalClientId) return GameManager.Instance.Player.transform;
            foreach (NetPlayer p in All)
                if (p != null && p.OwnerClientId == clientId) return p.transform;
            return null;
        }

        private static bool CarryingAnyBody(ulong clientId)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.CarriedBy.Value == clientId && !p.IsAlive.Value) return true;
            return false;
        }

        /// <summary>Local player pressed G (or died) while carrying a body: put it down here.</summary>
        public static void DropCarriedBody(Vector3 at)
        {
            if (NetworkManager.Singleton == null) return;
            ulong me = NetworkManager.Singleton.LocalClientId;
            foreach (NetPlayer p in All)
                if (p != null && p.CarriedBy.Value == me) p.DropRpc(at);
        }

        [Rpc(SendTo.Server)]
        private void CarryRpc(RpcParams rpcParams = default)
        {
            if (IsAlive.Value || Rendered.Value || CarriedBy.Value != NoCarrier) return;
            CarriedBy.Value = rpcParams.Receive.SenderClientId;
        }

        [Rpc(SendTo.Server)]
        private void DropRpc(Vector3 at, RpcParams rpcParams = default)
        {
            if (CarriedBy.Value != rpcParams.Receive.SenderClientId) return;
            BodyAt.Value = at;
            CarriedBy.Value = NoCarrier;
        }

        /// <summary>Host: a body carried aboard the ship gets back up; a carrier who goes down drops it.</summary>
        private void ServerBodyTick()
        {
            if (IsAlive.Value || CarriedBy.Value == NoCarrier) { aboardSince = -1f; return; }
            NetPlayer carrier = null;
            foreach (NetPlayer p in All)
                if (p != null && p.OwnerClientId == CarriedBy.Value) carrier = p;
            if (carrier == null || !carrier.IsAlive.Value)
            {
                BodyAt.Value = carrier != null ? carrier.transform.position : BodyAt.Value;
                CarriedBy.Value = NoCarrier;
                return;
            }
            GameManager gm = GameManager.Instance;
            bool aboard = gm.Ship != null && gm.Ship.Contains(carrier.transform.position);
            if (!aboard) { aboardSince = -1f; return; }
            // Walking aboard revives them, but the Intake Chute is aboard too: while the carrier is at the chute
            // (where "Hold E: Return company property" is offered) the revive waits, and everywhere else it follows
            // after a short grace (a walk across the deck).
            DepositChute chute = DepositChute.Instance;
            bool atChute = chute != null && Vector3.Distance(chute.transform.position, carrier.transform.position) < ChuteReach;
            if (aboardSince < 0f || atChute) aboardSince = Time.time;
            if (Time.time - aboardSince >= ReviveGrace)
            {
                aboardSince = -1f;
                CarriedBy.Value = NoCarrier;
                ReviveRpc(true);
                NetGame.Instance?.AnnounceRpc($"{DisplayName} is back on their feet aboard the ship.", 4f);
                Hud.Toast($"{DisplayName} is back on their feet aboard the ship.", 4f);
            }
        }

        /// <summary>How long a carried body stays aboard before it is revived, and how close to the chute counts as "at the chute".</summary>
        public const float ReviveGrace = 6f, ChuteReach = 4.5f;
        private float aboardSince = -1f;

        /// <summary>Host: this body was fed to the Intake Chute. It vanishes; the contractor is re-issued shortly, free, minus this run's XP.</summary>
        public void ServerRendered()
        {
            CarriedBy.Value = NoCarrier;
            Rendered.Value = true;
            RenderedOwnerRpc();
            StartCoroutine(ReissueAfterRender(GameManager.Instance.Balance.renderReviveDelay));
        }

        private System.Collections.IEnumerator ReissueAfterRender(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (this != null && IsSpawned && !IsAlive.Value && Rendered.Value) ReissueRpc();
        }

        /// <summary>Host to the rendered contractor: this run's XP stays with the company.</summary>
        [Rpc(SendTo.Owner)]
        private void RenderedOwnerRpc() => GameManager.Instance.LoseRunXp();

        /// <summary>Host to the rendered contractor: back aboard, no fee.</summary>
        [Rpc(SendTo.Owner)]
        private void ReissueRpc() => GameManager.Instance.ReviveLocal(false, "Re-issued aboard the ship. The company thanks you for your contribution.");

        /// <summary>Host to the owner: you're alive again, aboard the ship (carried back free, or re-issued for a fee).</summary>
        [Rpc(SendTo.Owner)]
        public void ReviveRpc(bool carried)
        {
            GameManager.Instance.ReviveLocal(carried);
        }

        // ---------- Gear for the host's save (S2, CrewGear) ----------

        public void SendHello(string key) => HelloRpc(key);
        public void SendGearUp(string key, string json) => GearUpRpc(key, json);
        /// <summary>Host: hand this crewmate the gear from a loaded save.</summary>
        public void SendGear(string json) => GearDownRpc(json);

        [Rpc(SendTo.Server)]
        private void HelloRpc(string key, RpcParams rpcParams = default) => CrewGear.HostHello(rpcParams.Receive.SenderClientId, key);

        [Rpc(SendTo.Server)]
        private void GearUpRpc(string key, string json, RpcParams rpcParams = default) => CrewGear.HostReceive(rpcParams.Receive.SenderClientId, key, json);

        [Rpc(SendTo.Owner)]
        private void GearDownRpc(string json) => CrewGear.ClientReceive(json);

        /// <summary>The NetPlayer for a client (host side).</summary>
        public static NetPlayer For(ulong clientId)
        {
            foreach (NetPlayer p in All)
                if (p != null && p.OwnerClientId == clientId) return p;
            return null;
        }

        /// <summary>Name tags over your crewmates (drawn by the HUD).</summary>
        public static void DrawNametags(Camera cam)
        {
            if (cam == null) return;
            foreach (NetPlayer p in All)
            {
                if (p == null || p.IsOwner || !p.IsSpawned) continue;
                Vector3 head = p.transform.position + Vector3.up * 2.15f;
                Vector3 sp = cam.WorldToScreenPoint(head);
                float distance = Vector3.Distance(cam.transform.position, head);
                if (sp.z <= 0f || distance > 80f) continue;
                float x = sp.x / UiKit.Scale, y = (Screen.height - sp.y) / UiKit.Scale;
                string label = p.IsAlive.Value ? $"{p.DisplayName}  {distance:0}m" : $"{p.DisplayName}  DOWN";
                UiKit.Shadow(new Rect(x - 150f, y - 24f, 300f, 24f), label, UiKit.SmallCenter, p.IsAlive.Value ? Suits[p.Slot] * 1.5f : UiKit.Red);
            }
        }

        // ---------- ICreatureTarget (used on the host) ----------

        public Transform Transform => transform;
        public bool Alive => IsAlive.Value;
        public Vector3 EyePosition => transform.position + Vector3.up * (Crouch.Value ? 1.05f : 1.6f);
        public bool LampOn => Lamp.Value;
        public bool Crouching => Crouch.Value;
        public bool Sprinting => Sprint.Value;
        public bool QuietSteps => ((WornGear)WornVar.Value & WornGear.QuietBoots) != 0;
        public float Speed => MoveSpeed.Value;
        public int LootValue => Loot.Value;
        public bool HandsFull => Hands.Value;
        public int MashCount => Mash.Value;
        public Collider Body => null;
        public ulong ClientId => OwnerClientId;

        public bool Pinned
        {
            get => PinnedVar.Value;
            set { } // the owner's machine decides (via Grabbed)
        }

        public void Hurt(float damage, Vector3 impulse, float shake) => HurtRpc(damage, impulse, shake);
        public void Shake(float amount) => ShakeRpc(amount);
        public void Grabbed(bool on) => GrabbedRpc(on);
        public Vector3 ViewForward => View.Value;
        public CrewTask Task => (CrewTask)TaskVar.Value;
        public void StalkerPin(bool on, float window) => StalkerPinRpc(on, window);
        public void SpendFlare() => SpendFlareRpc();
        public void Steal(Creature thief)
        {
            var obj = thief != null ? thief.GetComponent<NetworkObject>() : null;
            if (obj != null && obj.IsSpawned) StealRpc(obj.NetworkObjectId);
        }

        // ---------- Host to the owner ----------

        [Rpc(SendTo.Owner)]
        private void HurtRpc(float damage, Vector3 impulse, float shake)
        {
            if (local != null) local.Hurt(damage, impulse, shake);
        }

        [Rpc(SendTo.Owner)]
        private void ShakeRpc(float amount)
        {
            if (local != null) local.Shake(amount);
        }

        [Rpc(SendTo.Owner)]
        private void GrabbedRpc(bool on)
        {
            if (local != null) local.Grabbed(on);
        }

        [Rpc(SendTo.Owner)]
        private void StalkerPinRpc(bool on, float window)
        {
            if (local != null) local.StalkerPin(on, window);
        }

        [Rpc(SendTo.Owner)]
        private void SpendFlareRpc()
        {
            if (local != null) local.SpendFlare();
        }

        [Rpc(SendTo.Owner)]
        private void StealRpc(ulong thiefId)
        {
            if (local == null || !local.Inventory.StealOne(out ItemData item, out int value)) return;
            local.Look.Shake(0.25f);
            Hud.Toast($"A Siphon snatched your <color=#FFC640>{item.displayName}</color>! Kill it to get it back.", 4f);
            StolenRpc(thiefId, Content.IdOf(item), value);
        }

        [Rpc(SendTo.Server)]
        private void StolenRpc(ulong thiefId, int itemId, int value)
        {
            ItemData item = Content.ItemById(itemId);
            if (item == null) return;
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(thiefId, out NetworkObject obj) && obj != null &&
                obj.TryGetComponent(out Creature thief) && !thief.IsDead)
                thief.AddStolen(item, 1, value, true);
            else WorldItem.Spawn(item, 1, value, transform.position + Vector3.up); // the thief is gone: drop it
        }
    }
}
