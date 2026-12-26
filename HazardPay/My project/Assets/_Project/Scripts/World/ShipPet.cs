using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>E that does one thing on a quick tap and another when held (the Interactable's own Interact is the hold).</summary>
    public interface IQuickTap
    {
        bool Tap(PlayerRefs player);
    }

    /// <summary>
    /// The ship's pet: the user's crocheted doll (tools/blender/pet/pet.py). It lives inside the ship only: wanders the cabin,
    /// follows and faces the nearest crewmate, naps in its basket while the ship is in orbit and at night (its pom-pom is a
    /// nightlight), and can be petted (tap E) or carried (hold E; G puts it down). Carrying it off the ship makes it wriggle free.
    /// The host runs it; clients get its state ten times a second (NetGame.PetStateRpc) and request actions (PetRequestRpc).
    /// Never solid: the only collider is a trigger the interactor looks for through Interactable.ExtraColliders.
    /// The model's parts are authored in Blender axes (x right, y forward, z up, front = -y); <see cref="U"/> and <see cref="Rb"/> convert.
    /// </summary>
    public class ShipPet : Interactable, IQuickTap
    {
        public static ShipPet Instance { get; private set; }

        public const ulong NoCarrier = ulong.MaxValue;
        private const float BodyH = 0.21f;
        private const float CarryScale = 0.5f;

        // Ship-local spots on the cabin deck it wanders between (clear of the stations; PetCommands.Spots checks them).
        private static readonly Vector3[] Spots =
        {
            new Vector3(0.3f, 0f, -0.6f), new Vector3(2.6f, 0f, -0.4f), new Vector3(-1.9f, 0f, 0.1f), new Vector3(-1.6f, 0f, 2.6f),
            new Vector3(1.8f, 0f, 2.4f), new Vector3(0.2f, 0f, 4.0f), new Vector3(2.4f, 0f, 3.5f), new Vector3(-1.9f, 0f, 3.5f), new Vector3(0.2f, 0f, 6.4f)
        };

        public Vector3 BasketLocal { get; private set; }
        public float BasketYaw { get; private set; }
        public bool Napping { get; private set; }
        public ulong Carrier { get; private set; } = NoCarrier;
        public bool CarriedByMe => Carrier != NoCarrier && Carrier == Net.LocalId;
        /// <summary>The ship-local position (x, z used; y is the deck).</summary>
        public Vector3 Local => transform.localPosition;

        private Transform model, body, eyes, eyesClosed, blush, antenna, pom, armL, armR, legL, legR;
        private Renderer pomRenderer;
        private Material pomMaterial;
        private Light pomLight;
        private SphereCollider pick;
        private Ship ship;

        // brain (host / offline)
        private bool hasTarget, followMood;
        private Vector3 target;
        private float waitUntil, moodUntil, nextSend, stuckSince;
        private Vector3 carriedLast;
        // mirror (clients)
        private Vector3 netLocal;
        private float netYaw;
        // look
        private float yaw;
        private float happyTimer, happyDuration, phase, blinkAt, blinkUntil, lag, sleepBlend, carryBlend;
        private Vector3 lastLocal, velLocal;
        private float speed;
        private float t;

        // ---------------------------------------------------------------------------------------------------------
        // Building
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>Blender (x, y, z) to Unity (x, z, y).</summary>
        private static Vector3 U(float bx, float by, float bz) => new Vector3(bx, bz, by);

        /// <summary>A Blender XYZ euler (degrees) as a Unity rotation: the axes swap, so the angles flip.</summary>
        private static Quaternion Rb(float rx, float ry, float rz) =>
            Quaternion.AngleAxis(-rz, Vector3.up) * Quaternion.AngleAxis(-ry, Vector3.forward) * Quaternion.AngleAxis(-rx, Vector3.right);

        public static ShipPet Build(Transform shipRoot, Vector3 basketLocal, float basketYaw)
        {
            if (!Models.Has("pet_body")) return null;
            Models.Spawn("pet_basket", shipRoot, basketLocal, basketYaw, false);

            var go = new GameObject("ShipPet");
            go.transform.SetParent(shipRoot, false);
            go.transform.localPosition = basketLocal;
            var pet = go.AddComponent<ShipPet>();
            pet.BasketLocal = basketLocal;
            pet.BasketYaw = basketYaw;
            pet.ship = shipRoot.GetComponent<Ship>();
            pet.BuildParts();
            pet.Napping = true;
            pet.yaw = basketYaw;
            go.transform.localRotation = Quaternion.Euler(0f, basketYaw, 0f);
            pet.lastLocal = pet.netLocal = go.transform.localPosition;
            pet.netYaw = basketYaw;
            return pet;
        }

        private void BuildParts()
        {
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            model.localRotation = Quaternion.Euler(0f, 180f, 0f); // the doll faces Blender -y = Unity -z; our forward is +z

            body = Models.Attach("pet_body", model, new Vector3(0f, BodyH, 0f), Vector3.zero);
            eyes = Models.Attach("pet_eyes", body, Vector3.zero, Vector3.zero);
            eyesClosed = Models.Attach("pet_eyes_closed", body, Vector3.zero, Vector3.zero);
            blush = Models.Attach("pet_blush", body, Vector3.zero, Vector3.zero);
            antenna = Models.Attach("pet_antenna", body, U(0f, 0.012f, 0.15f), Vector3.zero);
            pom = Models.Attach("pet_pom", antenna, U(0f, -0.004f, 0.122f), Vector3.zero);
            armL = Models.Attach("pet_arm_l", body, U(0.185f, 0f, 0.085f), Vector3.zero);
            armR = Models.Attach("pet_arm_r", body, U(-0.185f, 0f, 0.085f), Vector3.zero);
            legL = Models.Attach("pet_leg_l", body, U(0.125f, -0.03f, -0.115f), Vector3.zero);
            legR = Models.Attach("pet_leg_r", body, U(-0.125f, -0.03f, -0.115f), Vector3.zero);
            eyesClosed.gameObject.SetActive(false);

            // The pom-pom gets its own material so it can glow at night (the shared vertex-colour toon material has no per-object glow).
            pomRenderer = pom.GetComponentInChildren<Renderer>();
            pomMaterial = new Material(Models.VertexMaterial) { name = "HP_PetPom" };
            pomRenderer.sharedMaterial = pomMaterial;

            var lightGo = new GameObject("PomLight");
            lightGo.transform.SetParent(pom, false);
            pomLight = lightGo.AddComponent<Light>();
            pomLight.type = LightType.Point;
            pomLight.color = new Color(0.78f, 0.9f, 0.3f);
            pomLight.range = 2.4f;
            pomLight.intensity = 0f;
            pomLight.shadows = LightShadows.None;

            pick = gameObject.AddComponent<SphereCollider>();
            pick.isTrigger = true;
            pick.center = new Vector3(0f, 0.27f, 0f);
            pick.radius = 0.32f;
            ExtraColliders.Add(pick);
            RefreshHighlightCache();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Instance = this;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            if (pick != null) ExtraColliders.Remove(pick);
            if (pomMaterial != null) Destroy(pomMaterial);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Interaction
        // ---------------------------------------------------------------------------------------------------------

        public static string Title => char.ToUpper(Names.Pet[0]) + Names.Pet.Substring(1);

        public override string TaskName => "PetThePet";

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = Title,
            Details = Napping ? "Fast asleep" : "",
            Action = "Hold E: Pick up",
            Hint = $"Tap {Keys.Label(GameKey.Interact)}: Pet",
            Allowed = true,
            HoldSeconds = 0.7f
        };

        /// <summary>Hold E: pick it up.</summary>
        public override bool Interact(PlayerRefs player)
        {
            Request(1);
            return true;
        }

        /// <summary>Tap E: pet it.</summary>
        public bool Tap(PlayerRefs player)
        {
            Request(0);
            return true;
        }

        /// <summary>The local player carrying it presses E or G: put it down in front of them.</summary>
        public void PutDownByMe() { if (CarriedByMe) Request(2); }

        private void Request(int action)
        {
            if (Net.IsOnline && NetGame.Instance != null && !Net.IsServer) NetGame.Instance.PetRequestRpc(action);
            else HandleRequest(action, Net.LocalId);
        }

        /// <summary>Host / offline: 0 = pet, 1 = pick up, 2 = put down.</summary>
        public void HandleRequest(int action, ulong sender)
        {
            if (action == 0)
            {
                if (Carrier != NoCarrier) return;
                if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.PetReactRpc(0);
                else ReactLocal(0);
            }
            else if (action == 1)
            {
                if (Carrier != NoCarrier) return;
                Carrier = sender;
                Napping = false;
                hasTarget = false;
                if (pick != null) pick.enabled = false;
                if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.PetReactRpc(2); else ReactLocal(2);
                SendState(true);
            }
            else if (action == 2 && Carrier == sender)
            {
                PutDownAt(CarrierFront(sender));
            }
        }

        /// <summary>0 = petted, 1 = wriggled free, 2 = picked up (everyone: the wiggle and the squeak).</summary>
        public void ReactLocal(int kind)
        {
            happyDuration = kind == 2 ? 0.7f : 1.4f;
            happyTimer = happyDuration;
            Napping = false;
            Sfx.PlayAtLocal(Sfx.Squeak, transform.position + Vector3.up * 0.3f, kind == 2 ? 0.45f : 0.7f);
            if (kind == 1 && CarriedByMe && !Net.IsServer) Hud.Toast($"{Title} wriggled free and hopped back aboard.", 3f);
            if (kind == 1) Carrier = NoCarrier;
            if (pick != null) pick.enabled = Carrier == NoCarrier;
        }

        /// <summary>Client: the host's state.</summary>
        public void ReceiveState(Vector3 local, float yawDeg, bool nap, ulong carrier)
        {
            netLocal = local;
            netYaw = yawDeg;
            Napping = nap;
            Carrier = carrier;
            if (pick != null) pick.enabled = carrier == NoCarrier;
        }

        private void SendState(bool force)
        {
            if (!Net.IsOnline || NetGame.Instance == null || !Net.IsServer) return;
            if (!force && Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 0.1f;
            NetGame.Instance.PetStateRpc(transform.localPosition, yaw, Napping, Carrier);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Brain (host, or offline)
        // ---------------------------------------------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (ship == null) ship = GameManager.Instance != null ? GameManager.Instance.Ship : null;

            if (Net.IsServer) Think(dt);
            else Mirror(dt);

            // Put it down: E (the one interaction key; PlayerInteractor routes it here while carrying) or G.
            if (CarriedByMe && Keys.Down(GameKey.Drop)) Request(2);

            Vector3 now = transform.localPosition;
            float measured = dt > 0f ? new Vector2(now.x - lastLocal.x, now.z - lastLocal.z).magnitude / dt : 0f;
            speed = Mathf.Lerp(speed, Carrier != NoCarrier ? 0f : Mathf.Min(measured, 2f), 1f - Mathf.Exp(-10f * dt));
            velLocal = (now - lastLocal) / Mathf.Max(dt, 0.0001f);
            lastLocal = now;

            Animate(dt);
            SendState(false);
        }

        private Transform PlayerTransform(ulong id)
        {
            if (!Net.IsOnline || id == Net.LocalId) return GameManager.Instance != null && GameManager.Instance.Player != null ? GameManager.Instance.Player.transform : null;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.OwnerClientId == id) return p.transform;
            return null;
        }

        private bool PlayerAlive(ulong id)
        {
            if (!Net.IsOnline || id == Net.LocalId) return GameManager.Instance?.Player != null && GameManager.Instance.Player.Alive;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.OwnerClientId == id) return p.IsAlive.Value;
            return false;
        }

        /// <summary>Ship-local positions of the living crewmates aboard.</summary>
        private bool NearestAboard(out Vector3 local, out float distance)
        {
            local = Vector3.zero;
            distance = float.MaxValue;
            Transform root = transform.parent;
            if (root == null || ship == null) return false;
            float bestD = float.MaxValue;
            Vector3 bestL = Vector3.zero;
            void Consider(Transform tr, bool alive)
            {
                if (tr == null || !alive || !ship.Contains(tr.position)) return;
                Vector3 l = root.InverseTransformPoint(tr.position);
                float d = Vector2.Distance(new Vector2(l.x, l.z), new Vector2(transform.localPosition.x, transform.localPosition.z));
                if (d < bestD) { bestD = d; bestL = l; }
            }
            if (Net.IsOnline)
                foreach (NetPlayer p in NetPlayer.All)
                    if (p != null) Consider(p.transform, p.IsAlive.Value);
            if (GameManager.Instance?.Player != null) Consider(GameManager.Instance.Player.transform, GameManager.Instance.Player.Alive);
            distance = bestD;
            local = bestL;
            return bestD < float.MaxValue;
        }

        private void Think(float dt)
        {
            GameManager gm = GameManager.Instance;
            if (Carrier != NoCarrier) { TickCarried(); return; }
            bool rest = gm == null || gm.State != RunState.Landed || (gm.DayCycle != null && gm.DayCycle.IsNight);
            bool have = NearestAboard(out Vector3 player, out float distance);

            if (rest)
            {
                if (Flat(BasketLocal - transform.localPosition).sqrMagnitude < 0.012f)
                {
                    if (!Napping) { Napping = true; hasTarget = false; }
                    SetPose(BasketLocal, Mathf.MoveTowardsAngle(yaw, BasketYaw, 120f * dt));
                    return;
                }
                Napping = false;
                Walk(BasketLocal, 0.7f, dt, true);
                return;
            }

            Napping = false;
            if (Time.time > moodUntil)
            {
                followMood = !followMood && have;
                moodUntil = Time.time + Random.Range(6f, 12f);
                hasTarget = false;
            }

            if (followMood && have)
            {
                Vector3 here = transform.localPosition;
                if (distance > 2.0f)
                {
                    Vector3 dir = Flat(player - here).normalized;
                    Walk(player - dir * 1.2f, 0.95f, dt, false);
                }
                else TurnTo(player, dt);
                return;
            }

            if (!hasTarget)
            {
                if (Time.time < waitUntil)
                {
                    if (have && distance < 4f) TurnTo(player, dt); // idle, looking at you
                    return;
                }
                Vector3 pick = Spots[Random.Range(0, Spots.Length)];
                if (Flat(pick - transform.localPosition).sqrMagnitude < 1f) return;
                target = pick;
                hasTarget = true;
                stuckSince = Time.time;
            }
            if (Walk(target, 0.55f, dt, false) || Time.time - stuckSince > 14f)
            {
                hasTarget = false;
                waitUntil = Time.time + Random.Range(2f, 5f);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void SetPose(Vector3 local, float yawDeg)
        {
            yaw = yawDeg;
            transform.localPosition = new Vector3(local.x, local.y, local.z);
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void TurnTo(Vector3 localPoint, float dt)
        {
            Vector3 d = Flat(localPoint - transform.localPosition);
            if (d.sqrMagnitude < 0.01f) return;
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            SetPose(transform.localPosition, Mathf.MoveTowardsAngle(yaw, want, 260f * dt));
        }

        /// <summary>Waddles toward a ship-local point. True when it has arrived (or gave up: blocked).</summary>
        private bool Walk(Vector3 goal, float pace, float dt, bool ignoreBlock)
        {
            Vector3 here = transform.localPosition;
            Vector3 d = Flat(goal - here);
            float dist = d.magnitude;
            if (dist < 0.1f) return true;
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float newYaw = Mathf.MoveTowardsAngle(yaw, want, 300f * dt);
            if (Mathf.Abs(Mathf.DeltaAngle(newYaw, want)) > 45f) { SetPose(here, newYaw); return false; } // turn on the spot first
            Vector3 next = here + d / dist * Mathf.Min(dist, pace * dt);
            Transform root = transform.parent;
            Vector3 w = root.TransformPoint(next);
            // The deck under it, and nothing solid or crewmate in the way.
            if (Physics.Raycast(w + Vector3.up * 0.6f, Vector3.down, out RaycastHit floor, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                next.y = root.InverseTransformPoint(floor.point).y;
            if (!ignoreBlock && Physics.CheckSphere(w + Vector3.up * 0.32f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (NearestAboard(out Vector3 p, out float pd) && pd < 0.55f && Vector2.Distance(new Vector2(next.x, next.z), new Vector2(p.x, p.z)) < pd) { SetPose(here, newYaw); return false; }
            SetPose(next, newYaw);
            return false;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Carrying
        // ---------------------------------------------------------------------------------------------------------

        private Vector3 CarrierFront(ulong id)
        {
            Transform p = PlayerTransform(id);
            Transform root = transform.parent;
            if (p == null || root == null) return BasketLocal;
            Vector3 local = root.InverseTransformPoint(p.position + p.forward * 0.7f);
            local.y = BasketLocal.y;
            return local;
        }

        private void TickCarried()
        {
            Transform p = PlayerTransform(Carrier);
            if (p == null || !PlayerAlive(Carrier)) { WriggleFree(carriedLast); return; }
            Transform root = transform.parent;
            if (ship != null && ship.Contains(p.position)) carriedLast = root.InverseTransformPoint(p.position);
            else { WriggleFree(carriedLast); return; }
            // Where the others see it: in the carrier's arms.
            Vector3 world = p.position + p.forward * 0.45f + Vector3.up * 0.75f;
            Vector3 local = root.InverseTransformPoint(world);
            float face = Mathf.Atan2(-p.forward.x, -p.forward.z) * Mathf.Rad2Deg;
            transform.localPosition = new Vector3(local.x, local.y - BodyH * CarryScale, local.z);
            transform.rotation = Quaternion.Euler(0f, face, 0f);
            yaw = transform.localEulerAngles.y;
        }

        /// <summary>Carried past the ramp (or its carrier died): it hops back to the cabin deck where they last were aboard.</summary>
        private void WriggleFree(Vector3 lastAboard)
        {
            Vector3 best = Spots[0];
            float bd = float.MaxValue;
            foreach (Vector3 s in Spots)
            {
                float d = Flat(s - lastAboard).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            if (lastAboard == Vector3.zero) best = BasketLocal;
            ulong was = Carrier;
            Carrier = NoCarrier;
            PlaceOnDeck(best);
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.PetReactRpc(1);
            else ReactLocal(1);
            if (was == Net.LocalId && Net.IsServer) Hud.Toast($"{Title} wriggled free and hopped back aboard.", 3f);
            SendState(true);
        }

        private void PutDownAt(Vector3 local)
        {
            Carrier = NoCarrier;
            PlaceOnDeck(local);
            if (pick != null) pick.enabled = true;
            moodUntil = Time.time + 4f;
            followMood = true;
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.PetReactRpc(0); else ReactLocal(0);
            SendState(true);
        }

        private void PlaceOnDeck(Vector3 local)
        {
            Transform root = transform.parent;
            Vector3 w = root.TransformPoint(local);
            if (Physics.Raycast(w + Vector3.up * 1f, Vector3.down, out RaycastHit floor, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                local = root.InverseTransformPoint(floor.point);
            SetPose(local, yaw);
            hasTarget = false;
            waitUntil = Time.time + 2f;
            transform.localScale = Vector3.one;
            if (pick != null) pick.enabled = true;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Clients
        // ---------------------------------------------------------------------------------------------------------

        private void Mirror(float dt)
        {
            if (CarriedByMe) return; // LateUpdate puts it in front of the camera
            float k = 1f - Mathf.Exp(-12f * dt);
            Vector3 p = Vector3.Lerp(transform.localPosition, netLocal, k);
            if ((netLocal - transform.localPosition).sqrMagnitude > 9f) p = netLocal;
            yaw = Mathf.LerpAngle(yaw, netYaw, k);
            transform.localPosition = p;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void LateUpdate()
        {
            carryBlend = Mathf.MoveTowards(carryBlend, Carrier != NoCarrier ? 1f : 0f, Time.deltaTime * 4f);
            float s = Mathf.Lerp(1f, CarryScale, carryBlend);
            if (!CarriedByMe)
            {
                // Others carrying it: the same shrunk size.
                transform.localScale = Vector3.one * s;
                return;
            }
            PlayerRefs me = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (me == null || me.Camera == null) return;
            Transform cam = me.Camera.transform;
            float bob = Mathf.Sin(t * 2.2f) * 0.006f;
            // Held low-left in front of you, its face tilted up toward the camera (held below eye level, a yaw-only turn
            // showed the top of its head and its low-set eyes pointed at the floor).
            Vector3 centre = cam.position + cam.forward * 0.55f - cam.right * 0.27f - cam.up * (0.30f - bob);
            transform.localScale = Vector3.one * s;
            Vector3 toCam = cam.position - centre;
            if (toCam.sqrMagnitude < 0.0001f) toCam = -cam.forward;
            Quaternion look = Quaternion.LookRotation(toCam.normalized, cam.up) * Quaternion.Euler(-12f, 18f, 0f); // face up toward you, turned a touch toward the room
            transform.rotation = look;
            transform.position = centre - Vector3.up * (BodyH * s);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Look
        // ---------------------------------------------------------------------------------------------------------

        private void Animate(float dt)
        {
            if (body == null) return;
            float walk = Mathf.Clamp01(speed / 0.5f);
            bool carried = Carrier != NoCarrier;
            phase += speed * dt * 9f;
            happyTimer = Mathf.Max(0f, happyTimer - dt);
            float happy = happyDuration > 0f ? Mathf.Clamp01(happyTimer / happyDuration) : 0f;
            float happyWave = happy > 0f ? Mathf.Sin((1f - happy) * Mathf.PI * 0.5f + 0.5f * Mathf.PI) : 0f; // eases out
            sleepBlend = Mathf.MoveTowards(sleepBlend, Napping && !carried && happy <= 0f ? 1f : 0f, dt * 1.6f);

            // antenna lags behind the way it is going
            float fwd = Mathf.Clamp(Vector3.Dot(velLocal, transform.localRotation * Vector3.forward), -1.5f, 1.5f);
            lag = Mathf.Lerp(lag, fwd, 1f - Mathf.Exp(-6f * dt));

            // body
            float bounce = Mathf.Abs(Mathf.Sin(phase)) * 0.026f * walk + Mathf.Abs(Mathf.Sin(t * 13f)) * 0.07f * happy;
            float breathe = 1f + Mathf.Sin(t * (sleepBlend > 0.5f ? 1.3f : 2.2f)) * (sleepBlend > 0.5f ? 0.025f : 0.012f);
            Vector3 scaleB = Vector3.Lerp(new Vector3(1f, 1f, 1f) * breathe, new Vector3(1.06f, 0.80f, 1.04f) * breathe, sleepBlend); // Unity xyz (z = Blender y)
            float bodyY = BodyH + bounce - 0.045f * sleepBlend;
            body.localPosition = new Vector3(0f, bodyY + 0.08f * sleepBlend, 0f); // the cushion lifts it
            body.localScale = scaleB;
            float roll = Mathf.Sin(phase) * 5f * walk + Mathf.Sin(t * 15f) * 8f * happy + (carried ? Mathf.Sin(t * 2.4f) * 3f : 0f);
            float lean = 4f * walk;
            float twist = Mathf.Sin(t * 11f) * 10f * happy;
            body.localRotation = Smooth(body.localRotation, Rb(lean, roll, twist), dt, 14f);

            // legs
            float swing = Mathf.Sin(phase) * 28f * walk;
            float kick = Mathf.Sin(t * 16f) * 18f * happy;
            legL.localRotation = Smooth(legL.localRotation, Rb(swing + kick, Mathf.Lerp(-22f * happy, -70f, sleepBlend), 0f), dt, 16f);
            legR.localRotation = Smooth(legR.localRotation, Rb(-swing - kick, Mathf.Lerp(22f * happy, 70f, sleepBlend), 0f), dt, 16f);

            // arms: idle sway, trailing while it waddles, up and waving when happy, drooped when asleep, little hug when carried
            float swayL = Mathf.Sin(t * 1.7f) * 5f, swayR = Mathf.Sin(t * 1.7f + 2f) * 5f;
            float armBaseL = Mathf.Lerp(-6f, -20f, carried ? 1f : 0f), armBaseR = Mathf.Lerp(6f, 20f, carried ? 1f : 0f);
            float yl = Mathf.Lerp(armBaseL + swayL, 38f, happy);
            float yr = Mathf.Lerp(armBaseR + swayR, -38f, happy);
            yl = Mathf.Lerp(yl, 82f, sleepBlend);
            yr = Mathf.Lerp(yr, -82f, sleepBlend);
            float wiggle = Mathf.Sin(t * 18f) * 10f * happy;
            armL.localRotation = Smooth(armL.localRotation, Rb(-Mathf.Sin(phase + 1f) * 9f * walk - 12f * happy + wiggle, yl, 0f), dt, 12f);
            armR.localRotation = Smooth(armR.localRotation, Rb(Mathf.Sin(phase + 1f) * 9f * walk - 12f * happy - wiggle, yr, 0f), dt, 12f);

            // antenna
            float ax = -lag * 16f + Mathf.Sin(t * 1.3f) * 3f + 10f * happy + 38f * sleepBlend;
            float az = Mathf.Sin(t * 14f) * 14f * happy;
            antenna.localRotation = Smooth(antenna.localRotation, Rb(ax, Mathf.Sin(t * 0.9f) * 3f, az), dt, 8f);

            // eyes: closed asleep, a quick blink now and then
            if (Time.time > blinkAt) { blinkUntil = Time.time + 0.13f; blinkAt = Time.time + Random.Range(2.5f, 6f); }
            bool closed = sleepBlend > 0.6f || Time.time < blinkUntil;
            if (eyesClosed.gameObject.activeSelf != closed) { eyesClosed.gameObject.SetActive(closed); eyes.gameObject.SetActive(!closed); }

            // nightlight: a faint glow always, brighter while it sleeps or at night
            GameManager gm = GameManager.Instance;
            float night = (gm != null && gm.DayCycle != null && gm.DayCycle.IsNight) ? 1f : 0f;
            float glow = Mathf.Max(night, sleepBlend);
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 1.6f);
            float level = (0.10f + 0.40f * glow) * pulse;
            if (pomMaterial != null) pomMaterial.SetColor("_EmissionColor", new Color(0.62f, 0.8f, 0.18f) * level);
            if (pomLight != null) pomLight.intensity = (0.05f + 0.55f * glow) * pulse;
        }

        private static Quaternion Smooth(Quaternion from, Quaternion to, float dt, float rate) => Quaternion.Slerp(from, to, 1f - Mathf.Exp(-rate * dt));
    }
}
