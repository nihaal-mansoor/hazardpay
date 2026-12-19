using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// Uses whatever is in the selected slot: knife swings, pistol shots (with spread and recoil),
    /// medkits. Also draws simple first-person models in front of the camera.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        private PlayerRefs refs;
        private InputAction attackAction;

        private Transform viewRoot;
        private GameObject knifeModel, pistolModel, medkitModel, lureModel, itemModel, handsModel;
        private Renderer itemRenderer, handsRenderer;
        private Light muzzleLight;

        private float nextAttackTime;
        private float lastShotTime = -10f;
        private int recoilIndex;
        private bool reloading;
        private float reloadEnd;
        private InventoryEntry reloadEntry;
        private float swingAnim, kickAnim, muzzleTimer;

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
            if (UIState.AnyMenuOpen || !refs.Health.IsAlive) return;

            if (reloading && Time.time >= reloadEnd) FinishReload();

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
                Keyboard kb = Keyboard.current;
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

            bool weak = hit.collider.GetComponent<WeakPoint>() != null;
            bool backstab = Vector3.Angle(creature.transform.forward, cam.forward) < 60f;
            float damage = w.damage * (weak ? w.weakPointMultiplier : 1f) * (backstab ? w.backstabMultiplier : 1f);
            bool killed = creature.TakeDamage(damage);
            Sfx.Play2D(Sfx.Hit, 0.8f);
            Hud.Hitmarker(killed, weak || backstab);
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

            // Counter-Strike-like accuracy: first shot standing still is perfect; moving or jumping spreads.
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
                    bool weak = hit.collider.GetComponent<WeakPoint>() != null;
                    bool killed = creature.TakeDamage(w.damage * (weak ? w.weakPointMultiplier : 1f));
                    Sfx.Play2D(Sfx.Hit, 0.8f);
                    Hud.Hitmarker(killed, weak);
                }
            }

            if (w.recoilPattern != null && w.recoilPattern.Length > 0)
            {
                refs.Look.AddRecoil(w.recoilPattern[Mathf.Min(recoilIndex, w.recoilPattern.Length - 1)]);
                recoilIndex++;
            }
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

        private void UseItem(InventoryEntry entry)
        {
            switch (entry.Item.kind)
            {
                case ItemKind.Medkit:
                    if (refs.Health.Current >= refs.Health.Max)
                    {
                        Hud.Toast("Already at full health.", 2f);
                        return;
                    }
                    refs.Health.Heal(50f);
                    refs.Inventory.RemoveOneFromSelected();
                    Sfx.Play2D(Sfx.Pickup);
                    Hud.Toast("+50 health", 2f);
                    break;
                case ItemKind.Lure:
                    Hud.Toast("Take the lure to the summoning site at the north end of the map, at night.", 3f);
                    break;
                case ItemKind.Ammo:
                    Hud.Toast("Rounds load into the pistol: select the pistol and press R.", 3f);
                    break;
                default:
                    Hud.Toast($"{entry.Item.displayName}: sell it at the ship's terminal for {entry.Value} cr.", 3f);
                    break;
            }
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
            lureModel.SetActive(s != null && !s.IsWeapon && s.Item.kind == ItemKind.Lure);

            bool otherItem = s != null && !s.IsWeapon && (s.Item.kind == ItemKind.Loot || s.Item.kind == ItemKind.Ammo);
            itemModel.SetActive(otherItem);
            if (otherItem) itemRenderer.sharedMaterial = WorldPalette.Instance.Get(s.Item.colour, s.Item.glows);

            handsModel.SetActive(inv.HandsFull);
            if (inv.HandsFull) handsRenderer.sharedMaterial = WorldPalette.Instance.Get(inv.Hands.Item.colour, inv.Hands.Item.glows);
        }

        private void BuildViewModels()
        {
            viewRoot = new GameObject("ViewModels").transform;
            viewRoot.SetParent(refs.Camera.transform, false);

            knifeModel = new GameObject("Knife");
            knifeModel.transform.SetParent(viewRoot, false);
            knifeModel.transform.localPosition = new Vector3(0.3f, -0.3f, 0.5f);
            Part(knifeModel.transform, new Vector3(0f, 0f, 0.12f), new Vector3(0.03f, 0.05f, 0.3f), new Color(0.8f, 0.82f, 0.85f));
            Part(knifeModel.transform, new Vector3(0f, -0.01f, -0.08f), new Vector3(0.05f, 0.06f, 0.12f), new Color(0.15f, 0.12f, 0.1f));

            pistolModel = new GameObject("Pistol");
            pistolModel.transform.SetParent(viewRoot, false);
            pistolModel.transform.localPosition = new Vector3(0.25f, -0.25f, 0.5f);
            Part(pistolModel.transform, new Vector3(0f, 0f, 0.05f), new Vector3(0.07f, 0.09f, 0.3f), new Color(0.2f, 0.21f, 0.23f));
            Part(pistolModel.transform, new Vector3(0f, -0.09f, -0.05f), new Vector3(0.06f, 0.14f, 0.08f), new Color(0.12f, 0.1f, 0.09f), new Vector3(15f, 0f, 0f));
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(pistolModel.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.01f, 0.25f);
            muzzleLight = muzzle.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.range = 8f;
            muzzleLight.intensity = 6f;
            muzzleLight.color = new Color(1f, 0.8f, 0.4f);
            muzzleLight.enabled = false;

            medkitModel = new GameObject("Medkit");
            medkitModel.transform.SetParent(viewRoot, false);
            medkitModel.transform.localPosition = new Vector3(0.25f, -0.28f, 0.5f);
            Part(medkitModel.transform, Vector3.zero, new Vector3(0.22f, 0.15f, 0.12f), new Color(0.95f, 0.95f, 0.95f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.12f, 0.04f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.04f, 0.12f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            lureModel = SingleModel("Lure", new Vector3(0.25f, -0.28f, 0.5f), new Vector3(0.14f, 0.2f, 0.14f), new Color(1f, 0.15f, 0.1f), true);
            itemModel = SingleModel("Item", new Vector3(0.25f, -0.28f, 0.5f), new Vector3(0.2f, 0.14f, 0.2f), Color.white);
            itemRenderer = itemModel.GetComponent<Renderer>();
            handsModel = SingleModel("Hands", new Vector3(0f, -0.55f, 0.85f), new Vector3(0.75f, 0.45f, 0.55f), Color.white);
            handsRenderer = handsModel.GetComponent<Renderer>();
        }

        private GameObject SingleModel(string name, Vector3 localPos, Vector3 size, Color colour, bool glow = false)
        {
            GameObject go = Part(viewRoot, localPos, size, colour, default, glow);
            go.name = name;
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

            if (muzzleTimer > 0f)
            {
                muzzleTimer -= dt;
                if (muzzleTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
            }

            float swing = Mathf.Sin(swingAnim * Mathf.PI);
            knifeModel.transform.localRotation = Quaternion.Euler(swing * 50f, -swing * 40f, 0f);
            pistolModel.transform.localRotation = Quaternion.Euler(-kickAnim * 12f, 0f, 0f);

            // Gentle bob while walking.
            PlayerMovement mv = refs.Movement;
            float bobAmount = mv.IsGrounded ? Mathf.Clamp01(mv.HorizontalSpeed / 6f) : 0f;
            float t = Time.time * 9f;
            viewRoot.localPosition = new Vector3(Mathf.Cos(t * 0.5f) * 0.01f, Mathf.Sin(t) * 0.012f, -kickAnim * 0.05f) * bobAmount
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
