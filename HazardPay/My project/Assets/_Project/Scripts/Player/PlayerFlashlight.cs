using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>F toggles the flashlight, once it has been bought at the terminal.</summary>
    public class PlayerFlashlight : MonoBehaviour
    {
        private Light spot;
        private PlayerRefs refs;

        public bool IsOn => spot != null && spot.enabled;

        private void Start()
        {
            refs = GetComponent<PlayerRefs>();
            var go = new GameObject("Flashlight");
            go.transform.SetParent(refs.Camera.transform, false);
            go.transform.localPosition = new Vector3(0.25f, -0.2f, 0.1f);
            spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 40f;
            spot.spotAngle = 60f;
            spot.innerSpotAngle = 30f;
            spot.intensity = 8f;
            spot.color = new Color(1f, 0.95f, 0.85f);
            spot.shadows = LightShadows.Soft;
            spot.enabled = false;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            Keyboard kb = Keyboard.current;
            if (gm == null || kb == null || UIState.AnyMenuOpen || !kb.fKey.wasPressedThisFrame) return;

            if (!gm.HasFlashlight)
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast($"No helmet lamp. Buy one at {Names.Store} ({Names.Scrip(Content.FlashlightPrice)}).", 3f);
                return;
            }

            spot.enabled = !spot.enabled;
            Sfx.Play2D(Sfx.Empty, 0.6f);
        }
    }
}
