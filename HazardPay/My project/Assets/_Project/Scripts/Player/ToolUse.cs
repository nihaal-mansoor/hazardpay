using HazardPay.Core;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>
    /// Using a held tool with the attack button (docs/DESIGN-V2.md section 12): drop a glow stick at your feet,
    /// throw a flare where you're looking, or ping loot with the Survey Tablet. Called by WeaponController.UseItem.
    /// The lit sticks and flares are world items (the host spawns them), so every crewmate sees the same ones.
    /// </summary>
    public static class ToolUse
    {
        public const float FlareRange = 14f;
        private static float nextPulse;

        /// <summary>True if the entry was a tool and was handled.</summary>
        public static bool Use(PlayerRefs refs, InventoryEntry entry)
        {
            switch (entry.Item.kind)
            {
                case ItemKind.GlowStick:
                    DropGlowStick(refs);
                    return true;
                case ItemKind.Flare:
                    ThrowFlare(refs);
                    return true;
                case ItemKind.Tablet:
                    Pulse(refs);
                    return true;
                case ItemKind.Call:
                    Creatures.AnimalCall.Blow(refs);
                    return true;
                case ItemKind.Trap:
                    if (!SettingTrap) refs.StartCoroutine(SetTrap(refs, entry));
                    return true;
                case ItemKind.Light:
                    return true; // the flashlight is toggled with its own key
                default:
                    return false;
            }
        }

        private static float settingUntil;
        /// <summary>Kneeling over a trap right now.</summary>
        public static bool SettingTrap => Time.time < settingUntil;

        /// <summary>Level ground for a trap in front of the contractor: straight ahead first, then closer, further and to the sides of whatever lies there.</summary>
        private static bool TrapSpot(PlayerRefs refs, out Vector3 spot)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(refs.Camera.transform.forward, Vector3.up).normalized;
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f })
            foreach (float reach in new[] { 1.2f, 0.9f, 1.6f })
            {
                Vector3 from = refs.transform.position + Quaternion.Euler(0f, turn, 0f) * ahead * reach + Vector3.up * 1.2f;
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore) || hit.normal.y < 0.75f) continue;
                spot = hit.point;
                return true;
            }
            spot = default;
            return false;
        }

        private static System.Collections.IEnumerator SetTrap(PlayerRefs refs, InventoryEntry entry)
        {
            if (!TrapSpot(refs, out _))
            {
                Hud.Toast("Not here.", 2f);
                yield break;
            }
            settingUntil = Time.time + BearTrap.SetSeconds + 0.1f;
            Sfx.Play2D(Sfx.Reload, 0.35f); // quiet: nothing hears it
            float done = Time.time + BearTrap.SetSeconds;
            while (Time.time < done)
            {
                if (refs.Inventory.Selected != entry || !refs.Health.IsAlive) { settingUntil = 0f; yield break; }
                yield return null;
            }
            settingUntil = 0f;
            if (!TrapSpot(refs, out Vector3 spot))
            {
                Hud.Toast("Not here.", 2f);
                yield break;
            }
            refs.Inventory.RemoveOneFromSelected();
            WorldItem.Spawn(Content.BearTrapSet, 1, 0, spot + Vector3.up * 0.05f);
        }

        private static void DropGlowStick(PlayerRefs refs)
        {
            Transform cam = refs.Camera.transform;
            Vector3 flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 at = refs.transform.position + flat * 0.9f + Vector3.up * 0.5f;
            if (Physics.Raycast(at, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                at = hit.point + Vector3.up * 0.1f;
            WorldItem.Spawn(Content.LitGlowStick, 1, 0, at);
            refs.Inventory.RemoveOneFromSelected();
            Sfx.Play2D(Sfx.Pickup, 0.5f);
        }

        private static void ThrowFlare(PlayerRefs refs)
        {
            Transform cam = refs.Camera.transform;
            Vector3 at = cam.position + cam.forward * FlareRange;
            if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, FlareRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                at = hit.point + hit.normal * 0.3f;
            // Settle on the ground below wherever it landed.
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                at = ground.point + Vector3.up * 0.15f;
            WorldItem.Spawn(Content.LitFlare, 1, 0, at);
            refs.Inventory.RemoveOneFromSelected();
            Sfx.Play2D(Sfx.Swing, 0.6f);
            Noise.Make(at, 6f);
        }

        private static void Pulse(PlayerRefs refs)
        {
            if (Time.time < nextPulse) return;
            nextPulse = Time.time + Sonar.Cooldown;
            Sonar.Pulse(refs.transform.position);
            Sfx.Play2D(Sfx.Ping, 0.7f);
            Noise.Make(refs.transform.position, 8f); // things nearby hear the ping
        }
    }
}
