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
    public partial class WeaponController : MonoBehaviour
    {
        private const float KickCooldown = 0.9f;
        private const float KickStamina = 15f;
        private const float KickDamage = 8f;

        private PlayerRefs refs;
        private InputAction attackAction;

        private Transform viewRoot;
        private GameObject knifeModel, pistolModel, crossbowModel, crossbowBolt, medkitModel, handsModel, footModel, callModel, trapModel;
        private GameObject carryArms;
        private Renderer handsRenderer;
        private readonly System.Collections.Generic.Dictionary<string, Transform> heldModels = new System.Collections.Generic.Dictionary<string, Transform>();
        private Light muzzleLight;
        private Transform slide, ejectPort;
        private GameObject smgModel, pistolSuppressor, smgSuppressor;
        private Light pistolFlash, smgFlash;
        private Transform pistolEject, smgEject;
        private float slideAnim, breath;

        private float nextAttackTime, nextKickTime, nextHealTime;
        private float lastShotTime = -10f;
        private int recoilIndex;
        private bool reloading;
        private float reloadEnd;
        private InventoryEntry reloadEntry;
        private float kickAnim, footAnim, muzzleTimer;

        public bool IsReloading => reloading;

        /// <summary>This contractor's suppressor is on the gun (it fits the Service Pistol and the SMG).</summary>
        public static bool Suppresses(WeaponData w)
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.Wears(WornGear.Suppressor) && (w == Content.Pistol || w == Content.Smg);
        }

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
            TickScope(Time.deltaTime);
            AnimateViewModels();
            refs.Movement.SprintBlocked = reloading && reloadEntry != null && reloadEntry.Weapon != null && reloadEntry.Weapon.projectile;
            if (UIState.CursorNeeded || !refs.Health.IsAlive) return;

            if (reloading && Time.time >= reloadEnd) FinishReload();

            Keyboard kb = Keyboard.current;
            if (Keys.Down(GameKey.Kick)) Kick();
            if (Keys.Down(GameKey.Heal)) QuickHeal();

            if (refs.Movement.Pinned || refs.Interactor.IsBusy || PlayerCarry.LocalActive) return; // carrying a body: hands are full
            if (!Vehicles.Buggy.CanUseWeapons(refs)) return; // the driver keeps both hands on the wheel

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
                if (!w.isMelee && Keys.Down(GameKey.Reload)) StartReload(selected);

                bool trigger = w.automatic ? attackAction.IsPressed() || DebugTrigger : attackAction.WasPressedThisFrame();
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

        // ---------- Knife slash: wind-up, strike, follow-through, recovery ----------
        // Timings come from WeaponData (swingWindUp / swingStrike / swingRecover). The blade pulls back and up
        // (anticipation), sweeps across the view in a curved arc with a trail, and the hit lands mid-sweep; a landed
        // hit freezes the blade for a moment (hit stop) and it bounces back, a miss carries on through to a full
        // follow-through and takes a little longer to recover. Slashes alternate right-to-left, left-to-right.

        // Guard pose (tunable live: PlaytestCommands.KnifeTune): relaxed forearm low right, blade forward and a little down.
        public static Vector3 KnifeRestPos = new Vector3(0.27f, -0.2f, 0.5f);
        public static Vector3 KnifeRestEuler = new Vector3(-2f, -34f, -12f);
        private static Quaternion KnifeRestRot => Quaternion.Euler(KnifeRestEuler);

        private float swingClock = 99f, hitStopUntil, stain;
        /// <summary>Test hook: holds the knife at this point of the swing (seconds); -1 = off.</summary>
        public float DebugFreezeSwing = -1f;
        private int swingSide = -1;
        private WeaponData pendingSwing, activeSwing;
        private bool swingHit, swingResolved;
        private Transform knifeHandR;
        private TrailRenderer[] trails;
        private Renderer[] bladeRenderers;
        private MaterialPropertyBlock stainBlock;

        private float WindUp => activeSwing != null ? activeSwing.swingWindUp : 0.13f;
        private float Strike => activeSwing != null ? activeSwing.swingStrike : 0.09f;
        private float Recover => (activeSwing != null ? activeSwing.swingRecover : 0.3f) + (swingHit ? 0f : 0.06f);

        /// <summary>Test hook: sets the knife guard pose and hand grip live. Values: pos xyz, rest euler xyz, hand euler xyz.</summary>
        public static void DebugTuneStatic(Vector3 pos, Vector3 euler, Vector3 handEuler)
        {
            KnifeRestPos = pos;
            KnifeRestEuler = euler;
            KnifeHandEuler = handEuler;
        }

        public void DebugTune(Vector3 pos, Vector3 euler, Vector3 handEuler)
        {
            KnifeRestPos = pos;
            KnifeRestEuler = euler;
            if (knifeHandR != null) knifeHandR.localRotation = Quaternion.Euler(handEuler);
        }

        /// <summary>Test hook: fires the selected gun once.</summary>
        public void DebugFire()
        {
            InventoryEntry e = refs.Inventory.Selected;
            if (e != null && e.IsWeapon && !e.Weapon.isMelee) Fire(e);
        }

        /// <summary>Test hook: holds the trigger of an automatic weapon down.</summary>
        public bool DebugTrigger;

        /// <summary>Test hook: swings the knife right now.</summary>
        public void DebugSwing()
        {
            Swing(Content.Knife);
        }

        private void Swing(WeaponData w)
        {
            nextAttackTime = Time.time + w.SecondsPerShot;
            swingClock = 0f;
            swingSide = -swingSide; // alternate: right-to-left, then left-to-right
            pendingSwing = activeSwing = w;
            swingHit = false;
            swingResolved = false;
            Networking.NetPlayer.LocalAttack(1); // crewmates see the slash
            Sfx.Play2D(Sfx.Swing, 0.7f);
        }

        /// <summary>Called when the blade is mid-sweep.</summary>
        private void ResolveSwing(WeaponData w)
        {
            Transform cam = refs.Camera.transform;
            if (!Vehicles.Buggy.WeaponCast(cam.position, cam.forward, out RaycastHit hit, w.range, 0.25f))
                return;
            if (MirageImage.Struck(hit)) return; // the blade goes through it

            Creature creature = hit.collider.GetComponentInParent<Creature>();
            if (creature == null)
            {
                // The blade bites into the world: a few sparks, a puff, a short stop.
                if (hit.distance < 1.9f)
                {
                    swingHit = true;
                    hitStopUntil = Time.time + 0.03f;
                    SpawnImpact(hit);
                    refs.Look.Punch(-0.6f);
                }
                return;
            }
            if (creature.IsDead) return;

            HitResult result = creature.TakeHit(new HitInfo
            {
                Damage = w.damage, WeakMultiplier = w.weakPointMultiplier, Collider = hit.collider,
                Point = hit.point, Direction = cam.forward, Melee = true, BurstChance = w.organBurstChance
            });
            Feedback(result);
            if (result.Landed)
            {
                swingHit = true;
                hitStopUntil = Time.time + (result.Killed ? 0.11f : 0.065f);
                refs.Look.Shake(result.Killed ? 0.4f : 0.22f);
                refs.Look.Punch(result.Killed ? -2.4f : -1.3f); // the blade bites: the view dips into the cut
                if (result.Zone != HitZone.Armor && result.Zone != HitZone.Immune && Settings.Blood) stain = Mathf.Min(1f, stain + (result.Killed ? 1f : 0.55f));
            }
        }

        private static float Ease(float e) => e * e * (3f - 2f * e);

        private void AnimateKnife(float dt)
        {
            if (DebugFreezeSwing >= 0f) swingClock = DebugFreezeSwing;
            else if (Time.time >= hitStopUntil) swingClock += dt;
            if (pendingSwing != null && swingClock >= WindUp + Strike * 0.4f)
            {
                WeaponData w = pendingSwing;
                pendingSwing = null;
                swingResolved = true;
                ResolveSwing(w);
            }

            float s = swingSide;
            // Key poses, relative to the guard: pulled back and up (and slightly out to the side), the mid-sweep
            // (lower, further forward: the arc dips), and the far end of the sweep.
            Vector3 upPos = new Vector3(0.09f * s, 0.08f, -0.09f), midPos = new Vector3(-0.04f * s, -0.045f, 0.09f);
            Vector3 endPos = new Vector3(-0.15f * s, -0.07f, 0.05f);
            Quaternion upRot = Quaternion.Euler(-30f, 22f * s, 32f * s), endRot = Quaternion.Euler(16f, -36f * s, -34f * s);
            Quaternion midRot = Quaternion.Slerp(upRot, endRot, 0.5f) * Quaternion.Euler(8f, 0f, 0f);

            Vector3 pos;
            Quaternion rot;
            float t = swingClock, wu = WindUp, st = Strike, rc = Recover;
            bool striking = false;
            if (t < wu)
            {
                float e = 1f - (1f - t / wu) * (1f - t / wu);                    // ease out: a quick pull back that slows at the top
                pos = Vector3.Lerp(Vector3.zero, upPos, e);
                rot = Quaternion.Slerp(Quaternion.identity, upRot, e);
            }
            else if (t < wu + st)
            {
                striking = true;
                float e = (t - wu) / st;
                e = e * e * (3f - 2f * e);
                e = e * (2f - e) * 0.5f + e * 0.5f;                              // fast through the middle
                // A curved arc: through the lower mid pose, not a straight line.
                Vector3 a = Vector3.Lerp(upPos, midPos, e), b = Vector3.Lerp(midPos, endPos, e);
                pos = Vector3.Lerp(a, b, e);
                rot = e < 0.5f ? Quaternion.Slerp(upRot, midRot, e * 2f) : Quaternion.Slerp(midRot, endRot, (e - 0.5f) * 2f);
            }
            else if (t < wu + st + rc)
            {
                float e = (t - wu - st) / rc;
                float settle = swingHit ? -Mathf.Sin(e * Mathf.PI) * 0.025f : 0f; // a hit kicks the blade back off the cut
                e = Ease(e);
                pos = Vector3.Lerp(endPos, Vector3.zero, e) + new Vector3(0f, 0f, settle);
                rot = Quaternion.Slerp(endRot, Quaternion.identity, e);
            }
            else
            {
                pos = Vector3.zero;
                rot = Quaternion.identity;
            }
            knifeModel.transform.localPosition = KnifeRestPos + pos;
            knifeModel.transform.localRotation = KnifeRestRot * rot;

            if (trails != null)
            {
                bool on = knifeModel.activeInHierarchy && striking && !swingHit;
                foreach (TrailRenderer tr in trails) tr.emitting = on || (striking && swingHit && swingClock < wu + st * 0.6f);
            }

            // The blade's stain: a dark red tint that fades over about half a minute.
            if (stain > 0f)
            {
                stain = Mathf.MoveTowards(stain, 0f, dt / 30f);
                ApplyStain();
            }
        }

        private void ApplyStain()
        {
            if (bladeRenderers == null) return;
            if (stainBlock == null) stainBlock = new MaterialPropertyBlock();
            Color blood = new Color(0.95f, 0.12f, 0.08f); // bright wet red: reads on the steel
            Color c = Color.Lerp(Color.white, blood, Mathf.Clamp01(stain * 1.5f) * 0.95f);
            foreach (Renderer r in bladeRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(stainBlock);
                stainBlock.SetColor("_BaseColor", c);
                r.SetPropertyBlock(stainBlock);
            }
        }

        /// <summary>Slash trails: a ribbon behind the blade tip and one along the belly edge, only while the blade sweeps.</summary>
        private void BuildTrails(Transform knife)
        {
            var list = new System.Collections.Generic.List<TrailRenderer>();
            AddTrail(knife, "TrailTip", new Vector3(0f, -0.014f, 0.335f), 0.11f, list);
            AddTrail(knife, "TrailBelly", new Vector3(0f, -0.04f, 0.19f), 0.08f, list);
            trails = list.ToArray();

            // The blade's renderers (for the blood stain); the grip and arm keep their own colours.
            var blades = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer r in knife.GetComponentsInChildren<Renderer>(true))
            {
                if (r is TrailRenderer || (knifeHandR != null && IsUnder(r.transform, knifeHandR))) continue;
                blades.Add(r); // the knife is one mesh (vertex colours): the whole thing takes the tint, the dark grip barely shows it
            }
            bladeRenderers = blades.ToArray();
        }

        private static bool IsUnder(Transform t, Transform root) => t == root || t.IsChildOf(root);

        private static void AddTrail(Transform parent, string name, Vector3 at, float width, System.Collections.Generic.List<TrailRenderer> list)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.minVertexDistance = 0.008f;
            tr.alignment = LineAlignment.View;
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.9f, 0.93f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.75f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.25f, 0.5f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.sharedMaterial = Particles.Mat(false);
            tr.emitting = false;
            list.Add(tr);
        }

        private void Fire(InventoryEntry entry)
        {
            WeaponData w = entry.Weapon;
            if (entry.LoadedAmmo <= 0)
            {
                Sfx.Play2D(Sfx.Empty);
                nextAttackTime = Time.time + 0.25f;
                if (refs.Inventory.CountItem(Content.AmmoFor(w)) > 0) StartReload(entry);
                else Hud.Toast(FightTest.On ? "Out of bolts. Pick some up, or use the knife." : w.projectile ? "Out of bolts. Pick them up, or buy more at the terminal." : "Out of ammo. Buy rounds at the terminal.", 2.5f);
                return;
            }

            entry.LoadedAmmo--;
            // Automatic fire keeps its true rate at any frame rate: the next shot is timed from when this one was due.
            nextAttackTime = (w.automatic ? Mathf.Max(nextAttackTime, Time.time - Time.deltaTime) : Time.time) + w.SecondsPerShot;
            lastShotTime = Time.time;
            bool smg = w == Content.Smg, rifle = w == Content.Rifle, sniper = w == Content.Sniper, suppressed = Suppresses(w);
            bool scoped = ThroughScope;
            kickAnim = smg ? 0.55f : rifle ? 0.65f : 1f;
            if (w.quiet)
            {
                Sfx.Play2D(Sfx.Swing, 0.5f);       // a thump and the string, no bang
                Noise.Make(transform.position, w.noiseRadius);
                refs.Look.Punch(0.7f);
            }
            else
            {
                if (muzzleLight != null) muzzleLight.enabled = false;
                muzzleLight = smg ? smgFlash : rifle ? rifleFlash : sniper ? sniperFlash : pistolFlash;
                ejectPort = smg ? smgEject : rifle ? rifleEject : sniper ? null : pistolEject; // the sniper's casing comes out with the bolt
                muzzleTimer = 0.05f;
                if (muzzleLight != null && !suppressed) muzzleLight.enabled = true;
                Sfx.Play2D(Sfx.Shot, suppressed ? 0.22f : smg ? 0.55f : sniper ? 1f : 0.7f);
                if (sniper) Sfx.Play2D(Sfx.KickHit, 0.8f); // a deep thump under the crack
                Noise.Make(transform.position, suppressed ? Content.SuppressedNoise : w.noiseRadius > 0f ? w.noiseRadius : Noise.Gunshot);
                refs.Look.Punch(smg ? 0.6f : rifle ? 0.9f : sniper ? scoped ? 1.2f : 3f : 1.9f);
                refs.Look.Shake(smg || scoped ? 0.03f : rifle ? 0.04f : sniper ? 0.16f : 0.07f);
                if (w == Content.Pistol) slideAnim = 1f;
                if (!scoped) MuzzleEffects(suppressed); // its smoke would fill the scope
                if (w.boltAction) StartBolt();
                Networking.NetPlayer.LocalAttack(suppressed ? 3 : 2); // crewmates see the shot
            }

            // Counter-Strike-like accuracy: the first shot standing still is perfect; moving or jumping spreads.
            PlayerMovement mv = refs.Movement;
            float moveFactor = Mathf.Clamp01(mv.HorizontalSpeed / 5.5f);
            float spread = (scoped ? ScopedMovingSpread * moveFactor : w.baseSpread + w.movingSpread * moveFactor) + (mv.IsGrounded ? 0f : 6f);
            if (mv.IsCrouching) spread *= 0.6f;

            Transform cam = refs.Camera.transform;
            Vector2 offset = Random.insideUnitCircle * spread;
            Vector3 direction = cam.rotation * (Quaternion.Euler(-offset.y, offset.x, 0f) * Vector3.forward);

            if (w.projectile)
            {
                // A real bolt: speed, drop, and a raycast along each frame's path (World/CrossbowBolt).
                Vector3 boltFrom = cam.position + direction * 0.4f - cam.up * 0.05f;
                World.CrossbowBolt.Launch(w, boltFrom, direction * w.projectileSpeed, refs);
                if (Networking.Net.IsOnline) Networking.NetGame.Instance?.BoltFlightRpc(boltFrom, direction * w.projectileSpeed); // crewmates see it fly
            }
            else if (HitsFarHill(w, cam.position, direction, out Vector3 hill)) LongShot.Dust(hill);
            else if (Vehicles.Buggy.WeaponCast(cam.position, direction, out RaycastHit hit, w.range))
            {
                Creature creature = hit.collider.GetComponentInParent<Creature>();
                if (creature == null && !MirageImage.Struck(hit)) SpawnImpact(hit); // creatures make their own spray (Creature.HitSpray)
                if (creature != null && !creature.IsDead)
                {
                    HitResult result = creature.TakeHit(new HitInfo
                    {
                        Damage = w.damage, WeakMultiplier = w.weakPointMultiplier, Collider = hit.collider,
                        Point = hit.point, Direction = direction, Melee = false, BurstChance = w.organBurstChance
                    });
                    Feedback(result);
                    if (result.Landed) refs.Look.Shake(result.Killed ? 0.22f : 0.08f);
                }
            }

            // Last round gone: reload on its own (if there are rounds and the setting is on), or say so.
            if (entry.LoadedAmmo == 0)
            {
                if (Settings.AutoReload && refs.Inventory.CountItem(Content.AmmoFor(w)) > 0) StartReload(entry);
                else if (refs.Inventory.CountItem(Content.AmmoFor(w)) == 0) Hud.Toast(w.projectile ? "No bolts left." : "Magazine empty, and no rounds left.", 2f);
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
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !MirageImage.Struck(hit))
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
            if (refs.Inventory.CountItem(Content.AmmoFor(entry.Weapon)) == 0)
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast(FightTest.On ? "No bolts left. Pick some up, or use the knife." : entry.Weapon.projectile ? "No bolts. Pick them up, or buy more at the terminal." : "No rounds. Buy them at the terminal.", 2.5f);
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
            reloadEntry.LoadedAmmo += refs.Inventory.TakeAmmo(Content.AmmoFor(reloadEntry.Weapon), needed);
            reloadEntry = null;
        }

        /// <summary>Q: use a medkit from anywhere (bag or hotbar), one key, no slot switching.</summary>
        public void QuickHeal()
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
            if (ToolUse.Use(refs, entry)) return; // glow sticks, flares, the tablet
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
                    return $"{s.Weapon.displayName}   {s.LoadedAmmo} / {inv.CountItem(Content.AmmoFor(s.Weapon))}{reload}";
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
            InventoryEntry s = inv.HandsFull || PlayerCarry.LocalActive || Vehicles.Buggy.LocalIsDriver ? null : inv.Selected;

            knifeModel.SetActive(s != null && s.Weapon == Content.Knife);
            pistolModel.SetActive(s != null && s.Weapon == Content.Pistol);
            crossbowModel.SetActive(s != null && s.Weapon == Content.Crossbow);
            smgModel.SetActive(s != null && s.Weapon == Content.Smg);
            sniperModel.SetActive(s != null && s.Weapon == Content.Sniper);
            rifleModel.SetActive(s != null && s.Weapon == Content.Rifle);
            medkitModel.SetActive(s != null && !s.IsWeapon && s.Item.kind == ItemKind.Medkit);
            callModel.SetActive(s != null && !s.IsWeapon && s.Item.kind == ItemKind.Call);
            trapModel.SetActive(s != null && !s.IsWeapon && s.Item.kind == ItemKind.Trap);
            handsModel.SetActive(inv.HandsFull && inv.Hands.Item.kind != ItemKind.Body); // a carried body is shown as itself (DeadBody)
            if (carryArms != null) carryArms.SetActive(handsModel.activeSelf);
            if (inv.HandsFull)
            {
                string slug = ItemModels.SlugFor(inv.Hands.Item);
                if (!heldModels.TryGetValue(slug ?? "", out Transform held))
                {
                    held = slug != null ? Models.Attach(slug, viewRoot, handsModel.transform.localPosition + new Vector3(0f, -0.2f, -0.05f), new Vector3(0f, 0f, 0f), 1f) : null;
                    heldModels[slug ?? ""] = held;
                    if (held != null)
                        foreach (Renderer r in held.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var kv in heldModels) if (kv.Value != null) kv.Value.gameObject.SetActive(kv.Value == held);
                bool hasModel = held != null;
                handsModel.GetComponent<Renderer>().enabled = !hasModel;
                handsRenderer.sharedMaterial = WorldPalette.Instance.Get(inv.Hands.Item.colour, inv.Hands.Item.glows);
            }
            else foreach (var kv in heldModels) if (kv.Value != null) kv.Value.gameObject.SetActive(false);
        }

        private void BuildViewModels()
        {
            viewRoot = new GameObject("ViewModels").transform;
            viewRoot.SetParent(refs.Camera.transform, false);

            // Combat Knife: a broad flensing knife (real blade profile: straight spine, curved belly, sharp tip),
            // rubber grip with a Tallow & Sons orange band, held in a gloved hand.
            Color steel = new Color(0.8f, 0.82f, 0.86f), grip = new Color(0.13f, 0.12f, 0.12f);
            knifeModel = Group("Knife", KnifeRestPos);
            knifeModel.transform.localRotation = KnifeRestRot;
            Transform k = knifeModel.transform;
            if (Models.Attach("severance", k, new Vector3(0f, -0.012f, 0f), Vector3.zero) == null)
            {
            Mesh blade = LowPoly.Plate("knifeBlade", new[]
            {
                new Vector2(0.065f, 0.014f), new Vector2(0.24f, 0.016f), new Vector2(0.31f, 0.002f), new Vector2(0.335f, -0.014f),
                new Vector2(0.29f, -0.032f), new Vector2(0.2f, -0.044f), new Vector2(0.11f, -0.047f), new Vector2(0.065f, -0.04f)
            });
            PropKit.Piece(k, blade, Vector3.zero, new Vector3(0.008f, 1f, 1f), steel);
            PropKit.Block(k, new Vector3(0f, 0.016f, 0.15f), new Vector3(0.011f, 0.006f, 0.17f), steel * 0.55f);   // spine
            PropKit.Block(k, new Vector3(0f, -0.012f, 0.06f), new Vector3(0.03f, 0.068f, 0.01f), grip * 1.4f);    // guard
            PropKit.Piece(k, LowPoly.Prism(8), new Vector3(0f, -0.012f, 0f), new Vector3(0.03f, 0.11f, 0.036f), grip, new Vector3(90f, 0f, 0f));
            PropKit.Piece(k, LowPoly.Prism(8), new Vector3(0f, -0.012f, -0.04f), new Vector3(0.033f, 0.016f, 0.039f), PropKit.CompanyOrange, new Vector3(90f, 0f, 0f));
            PropKit.Piece(k, LowPoly.Blob(6, 3), new Vector3(0f, -0.012f, -0.062f), new Vector3(0.036f, 0.036f, 0.03f), steel * 0.6f); // pommel
            }
            knifeHandR = Hand(k, new Vector3(0f, -0.018f, 0f), KnifeHandEuler);
            BuildTrails(k);

            // Service Pistol: a chunky .38 sidearm with an orange stripe on the slide.
            Color gun = new Color(0.2f, 0.21f, 0.23f);
            pistolModel = Group("Pistol", new Vector3(0.17f, -0.15f, 0.42f));
            Transform pt = pistolModel.transform;
            Transform gunModel = Models.Attach("notary", pt, new Vector3(0f, -0.075f, -0.035f), Vector3.zero, 1.2f); // the render is 20% smaller than the old code model
            if (gunModel != null)
            {
                slide = Models.FindDeep(gunModel, "Slide");
                ejectPort = Models.FindDeep(gunModel, "EjectPort");
            }
            else
            {
            slide = new GameObject("Slide").transform; // the slide snaps back on every shot
            slide.SetParent(pt, false);
            PropKit.Block(slide, new Vector3(0f, 0.012f, 0.05f), new Vector3(0.05f, 0.05f, 0.22f), gun);                      // slide
            PropKit.Block(slide, new Vector3(0.0255f, 0.018f, 0.05f), new Vector3(0.002f, 0.012f, 0.16f), PropKit.CompanyOrange); // stripe
            PropKit.Block(slide, new Vector3(0f, 0.042f, 0.14f), new Vector3(0.008f, 0.012f, 0.01f), gun * 0.5f);              // front sight
            PropKit.Block(slide, new Vector3(0f, 0.042f, -0.045f), new Vector3(0.03f, 0.012f, 0.012f), gun * 0.5f);            // rear sight
            ejectPort = new GameObject("EjectPort").transform;
            ejectPort.SetParent(pt, false);
            ejectPort.localPosition = new Vector3(0.03f, 0.03f, 0.06f);
            PropKit.Block(pt, new Vector3(0f, -0.022f, 0.04f), new Vector3(0.046f, 0.03f, 0.18f), gun * 0.7f);                 // frame
            PropKit.Piece(pt, LowPoly.Prism(8), new Vector3(0f, 0.012f, 0.165f), new Vector3(0.024f, 0.02f, 0.024f), gun * 0.5f, new Vector3(90f, 0f, 0f)); // muzzle
            PropKit.Block(pt, new Vector3(0f, -0.08f, -0.035f), new Vector3(0.042f, 0.12f, 0.055f), grip, new Vector3(15f, 0f, 0f)); // grip
            PropKit.Block(pt, new Vector3(0f, -0.05f, 0.02f), new Vector3(0.008f, 0.03f, 0.04f), gun * 0.6f);                 // trigger guard
            }
            if (gunModel != null && Models.Has("co_fparm_r_pistol"))
            {
                // The pistol-hold gloves are built round the pistol in its own frame: same offset and scale as the gun model.
                Vector3 gunAt = new Vector3(0f, -0.075f, -0.035f);
                Hand(pt, gunAt, Vector3.zero, false, "co_fparm_r_pistol", 1.2f);
                Hand(pt, gunAt, Vector3.zero, true, "co_fparm_l_pistol", 1.2f);
            }
            else
            {
                Hand(pt, new Vector3(0.005f, -0.07f, -0.03f), PistolHandEuler);
                Hand(pt, PistolSupportAt, PistolSupportEuler, left: true); // the other hand cups under the grip
            }
            var muzzle = new GameObject("Muzzle");
            Transform muzzleMount = gunModel != null ? Models.FindDeep(gunModel, "Muzzle") : null;
            muzzle.transform.SetParent(muzzleMount != null ? muzzleMount : pistolModel.transform, false);
            muzzle.transform.localPosition = muzzleMount != null ? new Vector3(0f, 0f, 0.02f) : new Vector3(0f, 0.01f, 0.25f);
            muzzleLight = pistolFlash = FlashLight(muzzle);
            pistolEject = ejectPort;
            pistolSuppressor = GunModels.BuildSuppressor(pt, pt.InverseTransformPoint(muzzle.transform.position)).gameObject;

            BuildSmgModel();
            BuildLongGuns();

            BuildCrossbowModel();

            medkitModel = Group("Medkit", new Vector3(0.2f, -0.23f, 0.46f));
            if (Models.Attach("item_patch_kit", medkitModel.transform, new Vector3(0f, 0f, 0.03f), new Vector3(-90f, 0f, 0f), 0.9f) == null)
            {
            Part(medkitModel.transform, Vector3.zero, new Vector3(0.22f, 0.15f, 0.12f), new Color(0.95f, 0.95f, 0.95f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.12f, 0.04f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            Part(medkitModel.transform, new Vector3(0f, 0f, -0.065f), new Vector3(0.04f, 0.12f, 0.01f), new Color(0.9f, 0.1f, 0.1f));
            Part(medkitModel.transform, new Vector3(0f, 0.065f, 0f), new Vector3(0.23f, 0.025f, 0.125f), PropKit.CompanyOrange);
            }
            Hand(medkitModel.transform, new Vector3(0.085f, -0.07f, -0.05f), MedkitHandEuler);

            callModel = Group("AnimalCall", new Vector3(0.2f, -0.2f, 0.45f));
            Core.ItemModels.BuildCall(callModel.transform, Vector3.zero);
            Hand(callModel.transform, new Vector3(0.05f, -0.08f, -0.07f), MedkitHandEuler);

            trapModel = Group("BearTrap", new Vector3(0.2f, -0.25f, 0.55f));
            Transform held3 = BearTrap.BuildModel(trapModel.transform);
            held3.localScale = Vector3.one * 0.45f;
            held3.localRotation = Quaternion.Euler(-25f, 15f, 0f);
            Hand(trapModel.transform, new Vector3(0.1f, -0.06f, -0.1f), MedkitHandEuler);

            handsModel = Part(viewRoot, new Vector3(0f, -0.55f, 0.85f), new Vector3(0.75f, 0.45f, 0.55f), Color.white);
            handsModel.name = "Hands";
            handsRenderer = handsModel.GetComponent<Renderer>();
            // Two-handed carry: both forearms reach forward to the sides of whatever you hold.
            carryArms = new GameObject("CarryArms");
            carryArms.transform.SetParent(viewRoot, false);
            Hand(carryArms.transform, new Vector3(0.38f, -0.5f, 0.62f), CarryHandEuler);
            Hand(carryArms.transform, new Vector3(-0.38f, -0.5f, 0.62f), Vector3.Scale(CarryHandEuler, new Vector3(1f, -1f, -1f)), left: true);
            carryArms.SetActive(false);

            footModel = Part(viewRoot, new Vector3(0.1f, -1.1f, 0.4f), new Vector3(0.16f, 0.12f, 0.4f), new Color(0.25f, 0.22f, 0.2f));
            footModel.name = "Boot";
            footModel.SetActive(false);

            // View models never cast shadows into the world.
            // (The helmet lamp right above them can't blow them out: Toon.shader caps each lamp's contribution.)
            foreach (Renderer r in viewRoot.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Light FlashLight(GameObject at)
        {
            var light = at.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 8f;
            light.intensity = 6f;
            light.color = new Color(1f, 0.8f, 0.4f);
            light.enabled = false;
            return light;
        }

        private static readonly Vector3 SmgRestPos = new Vector3(0.18f, -0.16f, 0.5f);

        /// <summary>SmgPlaceholderModel (Core/GunModels), one glove on the grip and one under the fore-grip.</summary>
        private void BuildSmgModel()
        {
            smgModel = Group("Smg", SmgRestPos);
            Transform t = smgModel.transform;
            GunModels.BuildSmg(t);
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(t, false);
            muzzle.transform.localPosition = GunModels.SmgMuzzle;
            smgFlash = FlashLight(muzzle);
            smgEject = new GameObject("EjectPort").transform;
            smgEject.SetParent(t, false);
            smgEject.localPosition = GunModels.SmgEject;
            smgSuppressor = GunModels.BuildSuppressor(t, GunModels.SmgMuzzle).gameObject;
            Hand(t, new Vector3(0.005f, -0.07f, -0.035f), PistolHandEuler);
            Hand(t, new Vector3(-0.015f, -0.055f, 0.16f), new Vector3(-20f, 10f, 80f), left: true);
        }

        private static readonly Vector3 CrossbowRestPos = new Vector3(0.17f, -0.15f, 0.42f);

        /// <summary>CrossbowPlaceholderModel (code-built, no Blender): walnut stock, mustard limbs, a dark string, one bolt on the rail.
        /// Held like the pistol, with the same gloves.</summary>
        private void BuildCrossbowModel()
        {
            Color walnut = new Color(0.35f, 0.23f, 0.14f), limb = new Color(0.78f, 0.59f, 0.18f), cord = new Color(0.12f, 0.11f, 0.1f), steel = new Color(0.62f, 0.64f, 0.68f);
            crossbowModel = Group("Crossbow", CrossbowRestPos);
            Transform ct = crossbowModel.transform;
            PropKit.Block(ct, new Vector3(0f, -0.015f, 0.06f), new Vector3(0.045f, 0.055f, 0.5f), walnut);                       // stock
            PropKit.Block(ct, new Vector3(0f, -0.075f, -0.06f), new Vector3(0.04f, 0.1f, 0.05f), walnut, new Vector3(15f, 0f, 0f)); // grip
            PropKit.Block(ct, new Vector3(0f, 0.028f, 0.26f), new Vector3(0.06f, 0.012f, 0.05f), steel);                        // prod mount
            PropKit.Block(ct, new Vector3(0f, 0.03f, 0.28f), new Vector3(0.5f, 0.026f, 0.03f), limb);                           // limbs
            foreach (float s in new[] { -1f, 1f })
            {
                PropKit.Block(ct, new Vector3(0.25f * s, 0.03f, 0.31f), new Vector3(0.1f, 0.024f, 0.028f), limb, new Vector3(0f, 28f * s, 0f)); // limb tips swept forward
                PropKit.Block(ct, new Vector3(0.125f * s, 0.032f, 0.18f), new Vector3(0.006f, 0.006f, 0.36f), cord, new Vector3(0f, 47f * s, 0f)); // string, drawn back
            }
            PropKit.Block(ct, new Vector3(0f, 0.034f, 0.0f), new Vector3(0.012f, 0.012f, 0.06f), steel);                         // nut
            crossbowBolt = PropKit.Block(ct, new Vector3(0f, 0.048f, 0.14f), new Vector3(0.01f, 0.01f, 0.4f), new Color(0.75f, 0.7f, 0.6f)); // the bolt on the rail
            Hand(ct, new Vector3(0.005f, -0.07f, -0.03f), PistolHandEuler);
            Hand(ct, new Vector3(-0.01f, -0.06f, 0.2f), new Vector3(-20f, 10f, 80f), left: true); // the other hand under the fore-end
        }

        // Where the first-person arms sit (tunable): fist centre relative to what it holds, and its rotation.
        public static Vector3 KnifeHandEuler = Vector3.zero;
        private static readonly Vector3 PistolHandEuler = new Vector3(-28f, 0f, -90f);
        private static readonly Vector3 PistolSupportAt = new Vector3(-0.07f, -0.115f, 0.015f);
        private static readonly Vector3 PistolSupportEuler = new Vector3(-30f, -15f, 80f);
        private static readonly Vector3 MedkitHandEuler = new Vector3(-12f, -20f, -8f);
        private static readonly Vector3 CarryHandEuler = new Vector3(-8f, -22f, 0f);

        /// <summary>The contractor's gloved forearm (Blender model fparm_r / fparm_l: olive sleeve tinted like the crew suit, orange cuff, work glove)
        /// gripping at <paramref name="at"/>. Falls back to the code-built glove when the model is missing.</summary>
        private static Transform Hand(Transform parent, Vector3 at, Vector3 euler = default, bool left = false, string model = null, float scale = 1f)
        {
            // Company arms (tools/blender/company/arms_company.py): coverall sleeve in the crew colour, cream knit cuff, leather glove.
            Transform arm = Models.Attach(model ?? (left ? "co_fparm_l" : "co_fparm_r"), parent, at, euler, scale);
            if (arm != null)
            {
                Color s = CrewModel.Suit * 1.25f;
                s.a = 1f;
                Material suit = CrewModel.SuitMaterial(s);
                foreach (Renderer r in arm.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.EndsWith("_suit")) r.sharedMaterial = suit;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                return arm;
            }
            LegacyHand(parent, at);
            return null;
        }

        private static void LegacyHand(Transform parent, Vector3 at)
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
            bool alive = refs.Health.IsAlive && !Spectator.Active; // dead: no floating knife in the spectator view
            if (viewRoot.gameObject.activeSelf != alive) viewRoot.gameObject.SetActive(alive);
            if (!alive) return;
            float dt = Time.deltaTime;
            kickAnim = Mathf.MoveTowards(kickAnim, 0f, dt * 13f);
            footAnim = Mathf.MoveTowards(footAnim, 0f, dt * 4f);

            if (muzzleTimer > 0f)
            {
                muzzleTimer -= dt;
                if (muzzleTimer <= 0f && muzzleLight != null) muzzleLight.enabled = false;
            }
            bool fitted = GameManager.Instance != null && GameManager.Instance.Wears(WornGear.Suppressor);
            pistolSuppressor.SetActive(fitted);
            smgSuppressor.SetActive(fitted);

            AnimateKnife(dt);

            // Pistol recoil: the gun snaps up and back into the hand, the slide cycles, then it settles with a small
            // overshoot. kickAnim runs 1 -> 0 over 0.1 s; the curve keeps the snap fast and the return softer.
            slideAnim = Mathf.MoveTowards(slideAnim, 0f, dt * 14f);
            float kick = kickAnim * kickAnim;
            float settle = Mathf.Sin((1f - kickAnim) * Mathf.PI) * kickAnim * 0.3f;
            pistolModel.transform.localPosition = new Vector3(0.17f, -0.15f + kick * 0.026f, 0.42f - kick * 0.075f + settle * 0.014f);
            pistolModel.transform.localRotation = Quaternion.Euler(-kick * 21f + settle * 4f, kick * 2.5f, kick * -5f);
            if (smgModel.activeSelf)
            {
                // A short, fast shove back; reloading drops the gun out of the way.
                smgModel.transform.localPosition = SmgRestPos + new Vector3(0f, kick * 0.02f - (reloading ? 0.07f : 0f), -kick * 0.09f);
                smgModel.transform.localRotation = Quaternion.Euler(-kick * 16f + (reloading ? 22f : 0f), kick * 3f, reloading ? 18f : 0f);
            }
            AnimateLongGuns(kick);
            if (crossbowModel != null && crossbowModel.activeSelf)
            {
                // The prod snaps forward and settles; the bolt is gone while the string is slack (empty or reloading).
                crossbowModel.transform.localPosition = CrossbowRestPos + new Vector3(0f, kick * 0.012f, -kick * 0.035f);
                crossbowModel.transform.localRotation = Quaternion.Euler(-kick * 6f, 0f, 0f);
                InventoryEntry cb = refs.Inventory.Selected;
                crossbowBolt.SetActive(cb != null && cb.Weapon == Content.Crossbow && cb.LoadedAmmo > 0 && !reloading);
            }
            if (slide != null)
            {
                // Empty: the slide locks back, ready for a fresh magazine.
                InventoryEntry held = refs.Inventory.Selected;
                bool lockedBack = held != null && held.IsWeapon && !held.Weapon.isMelee && held.LoadedAmmo <= 0 && !reloading && pistolModel.activeSelf;
                slide.localPosition = new Vector3(0f, 0f, lockedBack ? -0.032f : -Mathf.Sin(slideAnim * Mathf.PI) * 0.035f);
            }

            // The boot swings up into view when kicking.
            footModel.SetActive(footAnim > 0f);
            float k = Mathf.Sin(footAnim * Mathf.PI);
            footModel.transform.localPosition = new Vector3(0.1f, -1.1f + k * 0.75f, 0.4f + k * 0.35f);

            PlayerMovement mv = refs.Movement;
            float bob = mv.IsGrounded ? Mathf.Clamp01(mv.HorizontalSpeed / 6f) : 0f;
            float t = Time.time * 9f;

            // Breathing idle: a slow rise and fall with a little drift, fading out as you start to move;
            // heavier when out of breath (low stamina).
            float tired = 1f - Mathf.Clamp01(mv.Stamina / 100f);
            breath += dt * Mathf.Lerp(1.5f, 3.2f, tired);
            float idle = (1f - bob) * Mathf.Lerp(1f, 2.2f, tired);
            Vector3 breathing = new Vector3(Mathf.Sin(breath * 0.5f) * 0.0025f, Mathf.Sin(breath) * 0.004f, 0f) * idle;

            // Sway: the weapon lags a touch behind turning and walking.
            Vector3 lag = viewRoot.InverseTransformDirection(mv.Velocity) * -0.004f;
            lag.y = Mathf.Clamp(-mv.Velocity.y * 0.003f, -0.03f, 0.03f);
            swayPos = Vector3.Lerp(swayPos, Vector3.ClampMagnitude(lag, 0.025f), dt * 6f);

            viewRoot.localPosition = new Vector3(Mathf.Cos(t * 0.5f) * 0.01f, Mathf.Sin(t) * 0.012f, 0f) * bob
                                     + breathing + swayPos
                                     + new Vector3(0f, 0f, -kickAnim * 0.04f);
            viewRoot.localRotation = Quaternion.Euler(Mathf.Sin(breath) * 0.35f * idle, Mathf.Sin(breath * 0.5f) * 0.3f * idle, 0f);
        }

        private Vector3 swayPos;

        /// <summary>The shot leaves the barrel: a flash, a curl of smoke, and a brass casing flicked out to the right.</summary>
        private void MuzzleEffects(bool suppressed)
        {
            if (muzzleLight == null) return;
            Transform cam = refs.Camera.transform;
            Vector3 muzzle = muzzleLight.transform.position;
            if (suppressed) muzzle += cam.forward * GunModels.SuppressorLength;
            else
            {
                Particles.Burst(Puff.Flash, muzzle, cam.forward, 3);
                Particles.Burst(Puff.Sparks, muzzle, cam.forward, 5, new Color(1f, 0.8f, 0.4f), 0.9f);
            }
            Particles.Burst(Puff.Smoke, muzzle, cam.forward + Vector3.up * 0.3f, suppressed ? 2 : 7, new Color(0.72f, 0.70f, 0.68f, 0.55f), 0.9f);
            if (ejectPort != null)
            {
                Vector3 v = cam.right * Random.Range(1.6f, 2.4f) + cam.up * Random.Range(1.4f, 2.2f) - cam.forward * 0.4f;
                Particles.Casing(ejectPort.position, v + refs.Movement.Velocity);
            }
        }

        /// <summary>A bullet hitting the world: sparks off metal, a puff of dust off everything (dirt, rock, concrete).</summary>
        private static void SpawnImpact(RaycastHit hit)
        {
            string n = hit.collider.name;
            bool metal = !(n.Contains("Ground") || n.Contains("Rock") || n.Contains("Cliff") || n.Contains("Heap") || n.Contains("Boulder")
                           || n.Contains("Crater") || n.Contains("Ridge") || n.Contains("Mound") || n.Contains("Terrain") || n.Contains("Chunk"));
            if (metal) Particles.Burst(Puff.Sparks, hit.point, hit.normal, 9, null, 0.8f);
            Particles.Burst(Puff.Dust, hit.point + hit.normal * 0.05f, hit.normal, metal ? 2 : 5, new Color(0.55f, 0.45f, 0.36f, 0.6f), 0.7f);
            Particles.Burst(Puff.Flash, hit.point + hit.normal * 0.02f, hit.normal, 1, new Color(1f, 0.8f, 0.45f));
        }
    }
}
