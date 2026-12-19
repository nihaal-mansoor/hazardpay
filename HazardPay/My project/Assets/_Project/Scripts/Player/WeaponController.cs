using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// Uses the selected hotbar slot: knife swings, pistol shots (with spread and recoil), medkits.
    /// V kicks. Hits report their zone (armour, body, weak point) for sounds and hitmarkers.
    /// Gunshots are loud: creatures within 40 m hear them. The knife is silent.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        private const float KickCooldown = 0.9f;
        private const float KickStamina = 15f;
        private const float KickDamage = 8f;

        private PlayerRefs refs;
        private InputAction attackAction;

        private Transform viewRoot;
        private GameObject knifeModel, pistolModel, medkitModel, handsModel, footModel;
        private Renderer handsRenderer;
        private Light muzzleLight;

        private float nextAttackTime, nextKickTime, nextHealTime;
        private float lastShotTime = -10f;
        private int recoilIndex;
        private bool reloading;
        private float reloadEnd;
        private InventoryEntry reloadEntry;
        private float swingAnim, kickAnim, footAnim, muzzleTimer;

        public bool IsReloading => reloading;

        private void Awake()
        {
            refs = GetComponent<PlayerRefs>();
            attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
        }

        private void Start()
        {
            BuildViewModels();
            OnSelectionChanged();
        }

        private void Update()
        {
            AnimateViewModels();
            if (UIState.CursorNeeded || !refs.Health.IsAlive) return;

            if (reloading && Time.time >= reloadEnd) FinishReload();

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) Kick();
            if (kb != null && kb.qKey.wasPressedThisFrame) QuickHeal();

            if (refs.Movement.Pinned || refs.Interactor.IsBusy) return;

            PlayerInventory inv = refs.Inventory;
            if (inv.HandsFull)
            {
                if (attackAction.WasPressedThisFrame()) Hud.Toast("Your hands are full. Drop it with G to fight.", 2f);
                return;
            }

            InventoryEntry selected = inv.Selected;
            if (selected == null) return;

            if (selected.IsWeapon)
            {
                WeaponData w = selected.Weapon;
                if (!w.isMelee && kb != null && kb.rKey.wasPressedThisFrame) StartReload(selected);

                bool trigger = w.automatic ? attackAction.IsPressed() : attackAction.WasPressedThisFrame();
                if (trigger && Time.time >= nextAttackTime && !reloading)
                {
                    if (w.isMelee) Swing(w);
                    else Fire(selected);
                }
                if (Time.time - lastShotTime > w.recoilResetSeconds) recoilIndex = 0;
            }
            else if (attackAction.WasPressedThisFrame())
            {
                UseItem(selected);
            }
        }

        // ---------- Attacks ----------

        private void Swing(WeaponData w)
        {
            nextAttackTime = Time.time + w.SecondsPerShot;
            swingAnim = 1f;
            Sfx.Play2D(Sfx.Swing, 0.7f);

            Transform cam = refs.Camera.transform;
            if (!Physics.SphereCast(cam.position, 0.25f, cam.forward, out RaycastHit hit, w.range,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            Creature creature = hit.collider.GetComponentInParent<Creature>();
            if (creature == null || creature.IsDead) return;

            HitResult result = creature.TakeHit(new HitInfo
            {
                Damage = w.damage, WeakMultiplier = w.weakPointMultiplier, Collider = hit.collider,
                Point = hit.point, Direction = cam.forward, Melee = true
            });
            Feedback(result);
        }

        private void Fire(InventoryEntry entry)
        {
            WeaponData w = entry.Weapon;
            if (entry.LoadedAmmo <= 0)
            {
                Sfx.Play2D(Sfx.Empty);
                nextAttackTime = Time.time + 0.25f;
                if (refs.Inventory.CountItem(Content.PistolRounds) > 0) StartReload(entry);
                else Hud.Toast("Out of ammo. Buy pistol rounds at the terminal.", 2.5f);
                return;
            }

            entry.LoadedAmmo--;
            nextAttackTime = Time.time + w.SecondsPerShot;
            lastShotTime = Time.time;
            kickAnim = 1f;
            muzzleTimer = 0.05f;
            if (muzzleLight != null) muzzleLight.enabled = true;
            Sfx.Play2D(Sfx.Shot, 0.7f);
            Noise.Make(transform.position, Noise.Gunshot);

            // Counter-Strike-like accuracy: the first shot standing still is perfect; moving or jumping spreads.
            PlayerMovement mv = refs.Movement;
            float moveFactor = Mathf.Clamp01(mv.HorizontalSpeed / 5.5f);
            float spread = w.baseSpread + w.movingSpread * moveFactor + (mv.IsGrounded ? 0f : 6f);
            if (mv.IsCrouching) spread *= 0.6f;

            Transform cam = refs.Camera.transform;
            Vector2 offset = Random.insideUnitCircle * spread;
            Vector3 direction = cam.rotation * (Quaternion.Euler(-offset.y, offset.x, 0f) * Vector3.forward);

            if (Physics.Raycast(cam.position, direction, out RaycastHit hit, w.range,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                SpawnImpact(hit.point);
                Creature creature = hit.collider.GetComponentInParent<Creature>();
                if (creature != null && !creature.IsDead)
                {
                    HitResult result = creature.TakeHit(new HitInfo
                    {
                        Damage = w.damage, WeakMultiplier = w.weakPointMultiplier, Collider = hit.collider,
                        Point = hit.point, Direction = direction, Melee = false
                    });
                    Feedback(result);
                }
            }

            if (w.recoilPattern != null && w.recoilPattern.Length > 0)
            {
                refs.Look.AddRecoil(w.recoilPattern[Mathf.Min(recoilIndex, w.recoilPattern.Length - 1)]);
                recoilIndex++;
            }
        }

        private void Kick()
        {
            if (Time.time < nextKickTime) return;
            if (!refs.Movement.TrySpendStamina(KickStamina))
            {
                Hud.Toast("Too tired to kick.", 1.2f);
                return;
            }
            nextKickTime = Time.time + KickCooldown;
            footAnim = 1f;
            Sfx.Play2D(Sfx.Swing, 0.6f);
            Noise.Make(transform.position, Noise.Kick);

            // A pinned player always kicks the creature holding them.
            Creature target = Creature.Grabbing;
            Transform cam = refs.Camera.transform;
            if (target == null && Physics.SphereCast(cam.position, 0.5f, cam.forward, out RaycastHit hit, 2.3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                target = hit.collider.GetComponentInParent<Creature>();

            if (target == null || target.IsDead) return;
            Vector3 dir = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            HitResult result = target.Kick(dir, KickDamage);
            Sfx.Play2D(Sfx.KickHit, 0.9f);
            refs.Look.Shake(0.15f);
            Feedback(result, false);
        }

        private static void Feedback(HitResult result, bool playZoneSound = true)
        {
            if (!result.Landed) return;
            if (playZoneSound)
            {
                switch (result.Zone)
                {
                    case HitZone.Armor: Sfx.Play2D(Sfx.Armor, 0.8f); break;
                    case HitZone.Weak: Sfx.Play2D(Sfx.Weak, 0.9f); break;
                    case HitZone.Immune: Sfx.Play2D(Sfx.Armor, 0.5f); break;
                    default: Sfx.Play2D(Sfx.Hit, 0.8f); break;
                }
            }
            Hud.Hitmarker(result);
        }

        private void StartReload(InventoryEntry entry)
        {
            if (reloading || entry.LoadedAmmo >= entry.Weapon.magazineSize) return;
            if (refs.Inventory.CountItem(Content.PistolRounds) == 0)
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast("No pistol rounds. Buy them at the terminal.", 2.5f);
                return;
            }
            reloading = true;
            reloadEntry = entry;
            reloadEnd = Time.time + entry.Weapon.reloadSeconds;
            Sfx.Play2D(Sfx.Reload);
        }

        private void FinishReload()
        {
            reloading = false;
            if (reloadEntry == null) return;
            int needed = reloadEntry.Weapon.magazineSize - reloadEntry.LoadedAmmo;
            reloadEntry.LoadedAmmo += refs.Inventory.TakeAmmo(Content.PistolRounds, needed);
            reloadEntry = null;
        }

        /// <summary>Q: use a medkit from anywhere (bag or hotbar), one key, no slot switching.</summary>
        private void QuickHeal()
        {
            if (Time.time < nextHealTime) return;
            if (refs.Health.Current >= refs.Health.Max)
            {
                Hud.Toast("Already at full health.", 1.5f);
                return;
            }
            if (!refs.Inventory.RemoveItem(Content.Medkit, 1))
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast($"No patch kits. Buy them at {Names.Store} (the ship's terminal).", 2f);
                return;
            }
            nextHealTime = Time.time + 1f;
            refs.Health.Heal(50f);
            Sfx.Play2D(Sfx.Pickup);
            Hud.Toast($"+50 health  ({refs.Inventory.CountItem(Content.Medkit)} medkits left)", 2f);
            InputTracker.BeginTask();
            InputTracker.CompleteTask("Heal");
        }

        private void UseItem(InventoryEntry entry)
        {
            if (entry.Item.kind != ItemKind.Medkit) return;
            if (refs.Health.Current >= refs.Health.Max)
            {
                Hud.Toast("Already at full health.", 2f);
                return;
            }
            refs.Health.Heal(50f);
            refs.Inventory.RemoveOneFromSelected();
            Sfx.Play2D(Sfx.Pickup);
            Hud.Toast("+50 health", 2f);
        }

        // ---------- HUD text ----------

        public string StatusText
        {
            get
            {
                PlayerInventory inv = refs.Inventory;
                if (inv.HandsFull) return $"Carrying {inv.Hands.Item.displayName}  (G to drop)";
                InventoryEntry s = inv.Selected;
                if (s == null) return "Empty hands";
                if (s.IsWeapon)
                {
                    if (s.Weapon.isMelee) return s.Weapon.displayName;
                    string reload = reloading ? "   RELOADING" : "";
                    return $"{s.Weapon.displayName}   {s.LoadedAmmo} / {inv.CountItem(Content.PistolRounds)}{reload}";
                }
                return s.Count > 1 ? $"{s.Item.displayName} x{s.Count}" : s.Item.displayName;
            }
        }

        // ---------- First-person models ----------

        public void OnSelectionChanged()
        {
            reloading = false;
            reloadEntry = null;
            recoilIndex = 0;
            if (viewRoot == null) return;

            PlayerInventory inv = refs.Inventory;
            InventoryEntry s = inv.HandsFull ? null : inv.Selected;

            knifeModel.SetActive(s != null && s.Weapon == Content.Knife);
            pistolModel.SetActive(s != null && s.Weapon == Content.Pistol);
            medkitModel.SetActive(s != null && !s.IsWeapon && s.Item.kind == ItemKind.Medkit);
            handsModel.SetActive(inv.HandsFull);
            if (inv.HandsFull) handsRenderer.sharedMaterial = WorldPalette.Instance.Get(inv.Hands.Item.colour, inv.Hands.Item.glows);
        }

        private void BuildViewModels()
        {
            viewRoot = new GameObject("ViewModels").transform;
            viewRoot.SetParent(refs.Camera.transform, false);

            // Severance: a broad flensing knife with a rubber grip and a Tallow & Sons orange band, in a gloved hand.
            Color steel = new Color(0.78f, 0.8f, 0.83f), grip = new Color(0.13f, 0.12f, 0.12f);
            knifeModel = Group("Knife", new Vector3(0.2f, -0.17f, 0.4f));
            Transform k = knifeModel.transform;
            PropKit.Piece(k, LowPoly.Limb(4, 0.25f), new Vector3(0f, 0.01f, 0.06f), new Vector3(0.012f, 0.24f, 0.06f), steel, new Vector3(90f, 0f, 0f));
            PropKit.Piece(k, LowPoly.Limb(4, 0.3f), new Vector3(0f, 0.035f, 0.06f), new Vector3(0.016f, 0.22f, 0.012f), steel * 0.6f, new Vector3(88f, 0f, 0f)); // spine
            PropKit.Block(k, new Vector3(0f, 0.008f, 0.056f), new Vector3(0.028f, 0.05f, 0.008f), grip); // guard
            PropKit.Piece(k, LowPoly.Prism(6), new Vector3(0f, 0f, -0.01f), new Vector3(0.034f, 0.13f, 0.038f), grip, new Vector3(90f, 0f, 0f));
            PropKit.Piece(k, LowPoly.Prism(6), new Vector3(0f, 0f, -0.06f), new Vector3(0.037f, 0.02f, 0.041f), PropKit.CompanyOrange, new Vector3(90f, 0f, 0f));
            Hand(k, new Vector3(0f, -0.005f, -0.01f));

            // Notary: a chunky .38 sidearm with an orange stripe on the slide.
            Color gun = new Color(0.2f, 0.21f, 0.23f);
            pistolModel = Group("Pistol", new Vector3(0.17f, -0.15f, 0.42f));
            Transform pt = pistolModel.transform;
            PropKit.Block(pt, new Vector3(0f, 0.012f, 0.05f), new Vector3(0.05f, 0.05f, 0.22f), gun);                         // slide
            PropKit.Block(pt, new Vector3(0f, -0.022f, 0.04f), new Vector3(0.046f, 0.03f, 0.18f), gun * 0.7f);                 // frame
            PropKit.Block(pt, new Vector3(0.0255f, 0.018f, 0.05f), new Vector3(0.002f, 0.012f, 0.16f), PropKit.CompanyOrange); // stripe
            PropKit.Piece(pt, LowPoly.Prism(8), new Vector3(0f, 0.012f, 0.165f), new Vector3(0.024f, 0.02f, 0.024f), gun * 0.5f, new Vector3(90f, 0f, 0f)); // muzzle
            PropKit.Block(pt, new Vector3(0f, 0.042f, 0.14f), new Vector3(0.008f, 0.012f, 0.01f), gun * 0.5f);                 // front sight
            PropKit.Block(pt, new Vector3(0f, 0.042f, -0.045f), new Vector3(0.03f, 0.012f, 0.012f), gun * 0.5f);               // rear sight
            PropKit.Block(pt, new Vector3(0f, -0.08f, -0.035f), new Vector3(0.042f, 0.12f, 0.055f), grip, new Vector3(15f, 0f, 0f)); // grip
            PropKit.Block(pt, new Vector3(0f, -0.05f, 0.02f), new Vector3(0.008f, 0.03f, 0.04f), gun * 0.6f);                 // trigger guard
            Hand(pt, new Vector3(0f, -0.075f, -0.035f));
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(pistolModel.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.01f, 0.25f);
            muzzleLight = muzzle.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.range = 8f;
            muzzleLight.intensity = 6f;
            muzzleLight.color = new Color(1f, 0.8f, 0.4f);
            muzzleLight.enabled = false;

            medkitModel = Group("Medkit", new Vector3(0.25f, -0.28f, 0.5f));
            Part(medkitModel.transform, Vector3.zero, new Vector3(0.22f, 0.15f, 0.12f), new Color(0.95f, 0.95f, 0.95f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.12f, 0.04f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.04f, 0.12f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            Part(medkitModel.transform, new Vector3(0f, 0.065f, 0f), new Vector3(0.23f, 0.025f, 0.125f), PropKit.CompanyOrange);
            Hand(medkitModel.transform, new Vector3(0.06f, -0.08f, -0.02f));

            handsModel = Part(viewRoot, new Vector3(0f, -0.55f, 0.85f), new Vector3(0.75f, 0.45f, 0.55f), Color.white);
            handsModel.name = "Hands";
            handsRenderer = handsModel.GetComponent<Renderer>();

            footModel = Part(viewRoot, new Vector3(0.1f, -1.1f, 0.4f), new Vector3(0.16f, 0.12f, 0.4f), new Color(0.25f, 0.22f, 0.2f));
            footModel.name = "Boot";
            footModel.SetActive(false);

            // View models never cast shadows into the world.
            foreach (Renderer r in viewRoot.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A gloved hand gripping at <paramref name="at"/>, with the suit sleeve and an orange cuff behind it.</summary>
        private static void Hand(Transform parent, Vector3 at)
        {
            PropKit.Piece(parent, LowPoly.Blob(7, 4), at, new Vector3(0.075f, 0.075f, 0.09f), CrewModel.Rig);
            PropKit.Piece(parent, LowPoly.Blob(6, 3), at + new Vector3(-0.035f, 0.015f, 0.02f), new Vector3(0.03f, 0.03f, 0.05f), CrewModel.Rig * 0.8f); // thumb
            PropKit.Piece(parent, LowPoly.Limb(6, 0.9f), at + new Vector3(0.01f, -0.03f, -0.06f), new Vector3(0.075f, 0.07f, 0.075f), PropKit.CompanyOrange,
                new Vector3(-100f, 0f, 0f)); // cuff
            PropKit.Piece(parent, LowPoly.Limb(6, 0.85f), at + new Vector3(0.02f, -0.06f, -0.38f), new Vector3(0.095f, 0.34f, 0.095f), CrewModel.Suit,
                new Vector3(82f, 0f, 0f)); // sleeve
        }

        private GameObject Group(string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(viewRoot, false);
            go.transform.localPosition = localPos;
            return go;
        }

        private static GameObject Part(Transform parent, Vector3 localPos, Vector3 size, Color colour,
            Vector3 euler = default, bool glow = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = WorldPalette.Instance.Get(colour, glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void AnimateViewModels()
        {
            if (viewRoot == null) return;
            float dt = Time.deltaTime;
            swingAnim = Mathf.MoveTowards(swingAnim, 0f, dt * 4f);
            kickAnim = Mathf.MoveTowards(kickAnim, 0f, dt * 10f);
            footAnim = Mathf.MoveTowards(footAnim, 0f, dt * 4f);

            if (muzzleTimer > 0f)
            {
                muzzleTimer -= dt;
                if (muzzleTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
            }

            float swing = Mathf.Sin(swingAnim * Mathf.PI);
            knifeModel.transform.localRotation = Quaternion.Euler(swing * 50f, -swing * 40f, 0f);
            pistolModel.transform.localRotation = Quaternion.Euler(-kickAnim * 12f, 0f, 0f);

            // The boot swings up into view when kicking.
            footModel.SetActive(footAnim > 0f);
            float k = Mathf.Sin(footAnim * Mathf.PI);
            footModel.transform.localPosition = new Vector3(0.1f, -1.1f + k * 0.75f, 0.4f + k * 0.35f);

            PlayerMovement mv = refs.Movement;
            float bob = mv.IsGrounded ? Mathf.Clamp01(mv.HorizontalSpeed / 6f) : 0f;
            float t = Time.time * 9f;
            viewRoot.localPosition = new Vector3(Mathf.Cos(t * 0.5f) * 0.01f, Mathf.Sin(t) * 0.012f, 0f) * bob
                                     + new Vector3(0f, 0f, -kickAnim * 0.04f);
        }

        private static void SpawnImpact(Vector3 point)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(puff.GetComponent<Collider>());
            puff.transform.position = point;
            puff.transform.localScale = Vector3.one * 0.12f;
            puff.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(new Color(1f, 0.85f, 0.4f), true);
            Destroy(puff, 0.08f);
        }
    }
}
