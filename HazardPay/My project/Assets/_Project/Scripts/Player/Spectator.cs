using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace HazardPay.Player
{
    /// <summary>
    /// While you're down: an over-the-shoulder camera on a living crewmate (mouse orbits, click or Space cycles
    /// between them). With nobody left standing (or solo) it circles your own body. R asks to be re-issued aboard
    /// the ship for a fee once the respawn delay has passed; solo, Enter gives up the day instead.
    /// Added by GameManager; GameManager.OnPlayerDied / ReviveLocal start and stop it.
    /// </summary>
    public class Spectator : MonoBehaviour
    {
        public static bool Active { get; private set; }
        private static Spectator instance;

        private Camera cam;
        private int index;
        private float yaw, pitch = 15f, distance = 4f;

        /// <summary>Who's being watched (for the HUD), or null when it's your own body.</summary>
        public static string Watching { get; private set; }

        private void Awake() => instance = this;

        public static void Begin()
        {
            if (instance == null || Active) return;
            Active = true;
            GameManager gm = GameManager.Instance;
            instance.yaw = gm.Player.transform.eulerAngles.y;
            if (instance.cam == null)
            {
                var go = new GameObject("SpectatorCamera") { tag = "MainCamera" };
                go.transform.SetParent(instance.transform, false);
                instance.cam = go.AddComponent<Camera>();
                instance.cam.fieldOfView = 70f;
                instance.cam.nearClipPlane = 0.05f;
                instance.cam.farClipPlane = 400f;
                instance.cam.clearFlags = CameraClearFlags.SolidColor;
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            }
            instance.cam.backgroundColor = gm.Player.Camera.backgroundColor;
            instance.cam.gameObject.SetActive(true);
            gm.Player.Camera.enabled = false;
            gm.Player.Look.enabled = false;
        }

        public static void End()
        {
            if (instance == null || !Active) return;
            Active = false;
            Watching = null;
            if (instance.cam != null) instance.cam.gameObject.SetActive(false);
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || ShipCinematic.Playing) return; // the cinematic gives the view back itself
            gm.Player.Camera.enabled = true;
            gm.Player.Look.enabled = true;
        }

        private void LateUpdate()
        {
            if (!Active || cam == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            if (ShipCinematic.Playing)
            {
                cam.gameObject.SetActive(false); // the landing/launch shot takes over
                return;
            }
            if (!cam.gameObject.activeSelf) cam.gameObject.SetActive(true);

            // Who's still standing?
            var alive = new List<NetPlayer>();
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.IsSpawned && !p.IsOwner && p.IsAlive.Value) alive.Add(p);

            bool menus = UIState.AnyMenuOpen;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (!menus)
            {
                if (alive.Count > 0 && ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (kb != null && kb.spaceKey.wasPressedThisFrame)))
                    index++;
                if (mouse != null)
                {
                    Vector2 d = mouse.delta.ReadValue() * Settings.MouseSensitivity;
                    yaw += d.x;
                    pitch = Mathf.Clamp(pitch - d.y, -20f, 70f);
                    distance = Mathf.Clamp(distance - mouse.scroll.ReadValue().y * 0.004f, 2f, 8f);
                }
                if (Keys.Down(GameKey.Reload)) gm.RequestRespawn();
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && !Net.IsOnline) gm.EndDayAfterDeath();
            }

            Vector3 focus;
            if (alive.Count > 0)
            {
                NetPlayer target = alive[((index % alive.Count) + alive.Count) % alive.Count];
                focus = target.transform.position + Vector3.up * 1.6f;
                Watching = target.DisplayName;
            }
            else
            {
                focus = gm.Player.transform.position + Vector3.up * 0.6f; // your own body
                Watching = null;
                if (mouse == null || mouse.delta.ReadValue().sqrMagnitude < 0.01f) yaw += Time.deltaTime * 8f; // a slow drift around it
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 want = focus + rot * new Vector3(0.4f, 0f, -distance);
            // Don't look through walls: pull in if something is between the focus and the camera.
            Vector3 dir = want - focus;
            if (Physics.SphereCast(focus, 0.2f, dir.normalized, out RaycastHit hit, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                want = focus + dir.normalized * Mathf.Max(0.5f, hit.distance - 0.1f);
            cam.transform.SetPositionAndRotation(want, Quaternion.LookRotation(focus - want));
        }
    }
}
