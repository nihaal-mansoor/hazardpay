using HazardPay.Core;
using HazardPay.Data;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>
    /// The flashlight, a store item (docs/DESIGN-V2.md 12.2: comfort is bought and takes space). It only works from a
    /// quick slot. In a quick slot but not in your hand it's clipped to your chest: a weaker beam, aimed a little low.
    /// Selected (held) it's the full torch beam. F toggles it either way. The battery runs down while it's on
    /// (about 4 minutes), flickers when nearly flat, and recharges while you're aboard the ship.
    /// The beam hangs a fraction behind your view when you turn. No cookie (URP light cookies break the toon shader).
    /// </summary>
    public class PlayerFlashlight : MonoBehaviour
    {
        public const float BatterySeconds = 240f;
        public const float RechargeSeconds = 20f;

        private Light spot;
        private PlayerRefs refs;
        private Transform lamp;
        private ParticleSystem motes;
        private bool hinted, wantOn;

        public bool IsOn => spot != null && spot.enabled;

        /// <summary>A flashlight sits in one of the quick slots.</summary>
        public bool Available => Entry != null;

        /// <summary>The flashlight is the selected quick slot (full beam).</summary>
        public bool Held => Entry != null && refs.Inventory.Selected == Entry && !refs.Inventory.HandsFull;

        /// <summary>Battery 0..1 of the flashlight in the quick slots (0 if there is none).</summary>
        public float Charge => Entry != null ? Entry.Charge : 0f;

        private InventoryEntry Entry => refs != null && refs.Inventory != null ? refs.Inventory.FindTool(ItemKind.Light) : null;

        /// <summary>Test hook (PlaytestCommands.Lamp). Only lights up if a flashlight is in a quick slot.</summary>
        public void SetOn(bool on)
        {
            wantOn = on;
            hinted = true;
        }

        private void Start()
        {
            refs = GetComponent<PlayerRefs>();
            var go = new GameObject("Flashlight");
            go.transform.SetParent(transform, false); // follows the camera in LateUpdate, with a little lag
            lamp = go.transform;
            spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.93f, 0.8f);
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.9f;
            spot.cullingMask = ~(1 << 2); // not your own shadow body (Forward+ ignores masks; harmless)
            spot.enabled = false;
            ApplyBeam(true);
            motes = Particles.BeamMotes(go.transform, 7f, spot.spotAngle);
            Place(1f);
        }

        /// <summary>Full beam in the hand, a weaker wider one clipped to the chest.</summary>
        private void ApplyBeam(bool held)
        {
            spot.range = held ? 34f : 26f;
            spot.spotAngle = held ? 58f : 70f;
            spot.innerSpotAngle = held ? 18f : 26f;
            spot.intensity = held ? 60f : 42f;
        }

        private void Place(float t)
        {
            Transform cam = refs.Camera.transform;
            bool held = Held;
            // Held: just right of the view. Clipped: on the chest, aimed lower.
            lamp.position = cam.TransformPoint(held ? new Vector3(0.18f, -0.08f, 0.25f) : new Vector3(0.1f, -0.38f, 0.12f));
            Quaternion aim = cam.rotation * Quaternion.Euler(held ? 3f : 14f, 0f, 0f);
            lamp.rotation = t >= 1f ? aim : Quaternion.Slerp(lamp.rotation, aim, t);
        }

        private void LateUpdate()
        {
            if (refs == null || lamp == null) return;
            Place(1f - Mathf.Exp(-Time.deltaTime * 22f));

            // Dust hanging in the beam, catching the light.
            if (motes != null)
            {
                if (spot.enabled && !motes.isEmitting) motes.Play();
                else if (!spot.enabled && motes.isEmitting) motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || refs == null) return;
            InventoryEntry entry = Entry;

            // Recharge aboard the ship (no station to visit: minimal clicks).
            if (entry != null && gm.Ship != null && gm.Ship.Contains(transform.position) && entry.Charge < 1f)
                SetEntryCharge(entry, entry.Charge + Time.deltaTime / RechargeSeconds);

            if (!UIState.AnyMenuOpen && !PlayerCarry.LocalActive && Keys.Down(GameKey.Lamp))
            {
                if (entry == null)
                {
                    Hud.Toast(refs.Inventory.HasTool(ItemKind.Light)
                        ? "Put the flashlight in a quick slot to use it."
                        : $"No flashlight. {Names.Store} sells them.", 3f);
                    Sfx.Play2D(Sfx.Deny, 0.6f);
                }
                else if (entry.Charge <= 0f)
                {
                    Hud.Toast("The flashlight's battery is flat. It recharges aboard.", 3f);
                    Sfx.Play2D(Sfx.Deny, 0.6f);
                }
                else
                {
                    wantOn = !wantOn;
                    Sfx.Play2D(Sfx.Empty, 0.6f);
                }
                hinted = true;
            }

            bool on = wantOn && entry != null && entry.Charge > 0f && refs.Health.IsAlive;
            if (on)
            {
                SetEntryCharge(entry, entry.Charge - Time.deltaTime / BatterySeconds);
                if (entry.Charge <= 0f) wantOn = false;
            }
            if (!refs.Health.IsAlive) wantOn = false; // the light goes out when you go down

            ApplyBeam(Held);
            // Nearly flat: it stutters.
            if (on && entry.Charge < 0.1f) on = Mathf.PerlinNoise(Time.time * 7f, 0.3f) > 0.32f;
            spot.enabled = on;

            // One nudge, the first time it gets properly dark (night outside, or inside the plant).
            if (!hinted && gm.State == RunState.Landed && gm.DayCycle != null)
            {
                bool indoors = transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
                if (gm.DayCycle.IsNight || indoors)
                {
                    hinted = true;
                    Hud.Toast(entry != null
                        ? $"It's dark. {Keys.Label(GameKey.Lamp)}: flashlight (things see it too)."
                        : $"It's dark. {Names.Store} sells flashlights.", 4f);
                }
            }
        }

        private static void SetEntryCharge(InventoryEntry entry, float charge)
        {
            entry.Charge = Mathf.Clamp01(charge);
            entry.Value = Mathf.CeilToInt(entry.Charge * 100f); // survives being dropped (WorldItem value)
        }
    }
}
