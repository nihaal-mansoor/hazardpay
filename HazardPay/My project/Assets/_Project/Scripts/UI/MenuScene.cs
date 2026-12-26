using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HazardPay.UI
{
    /// <summary>
    /// The living backdrop of the main menu (docs/DESIGN-V2.md 13.1): the Due Diligence on its pad at dusk, fog and the
    /// sodium lamps on, the camera drifting slowly. Also bakes the loading screen's greyscale stills of a few sites
    /// while the menu is up (the world is lit for dusk then).
    /// </summary>
    public class MenuScene : MonoBehaviour
    {
        public const float Hour = 18.7f; // early dusk: the orange haze, the ship still readable, lamps coming on

        /// <summary>Greyscale stills of sites, with the site's name (for the loading screen).</summary>
        public static readonly List<(Texture2D still, string site)> Stills = new List<(Texture2D, string)>();

        private Camera cam;
        private Camera playerCam;
        private bool active;
        private float startedAt;
        private NightLamp[] lamps;
        private int stillsDone;
        private readonly List<Light> padLamps = new List<Light>();

        private void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            bool want = gm != null && gm.State == RunState.Briefing && gm.Ship != null;
            if (want && !active) Begin(gm);
            else if (!want && active) End(gm);
            if (!active) return;

            gm.DayCycle.Preview(Hour);
            if (lamps == null || Time.frameCount % 120 == 0) lamps = FindObjectsByType<NightLamp>();
            foreach (NightLamp l in lamps)
                if (l != null && l.Light != null) l.Light.enabled = true; // after NightLamp's own Update: on for the menu

            // A slow drift around the ship's rear quarter.
            float t = (Time.unscaledTime - startedAt) * 0.018f;
            Transform ship = gm.Ship.transform;
            float a = Mathf.Sin(t) * 9f;
            Vector3 dir = Quaternion.AngleAxis(-140f + a, Vector3.up) * ship.forward;
            Vector3 eye = ship.position + dir * 24f + Vector3.up * (2.4f + Mathf.Sin(t * 0.7f) * 0.3f);
            // The ship sits right of centre; the menu words get the emptier left side.
            Vector3 toShip = ship.position - eye;
            toShip.y = 0f;
            Vector3 camRight = Vector3.Cross(Vector3.up, toShip.normalized);
            cam.transform.position = eye;
            cam.transform.LookAt(ship.position + Vector3.up * 6.5f - camRight * 3f);
            cam.backgroundColor = RenderSettings.fogColor;

            if (stillsDone < 3 && Time.unscaledTime - startedAt > 1.5f + stillsDone * 0.3f) BakeStill();
        }

        private void Begin(GameManager gm)
        {
            active = true;
            startedAt = Time.unscaledTime;
            playerCam = gm.Player != null ? gm.Player.Camera : null;
            var go = new GameObject("MenuCamera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            if (playerCam != null) playerCam.enabled = false;
            // Two sodium pad lamps for the shot: warm rims on the hull against the cold night.
            Transform ship = gm.Ship.transform;
            for (int i = 0; i < 2; i++)
            {
                var l = new GameObject("MenuPadLamp").AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.28f);
                l.range = 26f;
                l.intensity = 9f;
                l.shadows = LightShadows.None;
                l.transform.position = ship.position + (i == 0 ? -1f : 1f) * ship.forward * 12f
                                       + Quaternion.AngleAxis(-140f, Vector3.up) * ship.forward * 9f + Vector3.up * 7f;
                padLamps.Add(l);
            }
        }

        private void End(GameManager gm)
        {
            active = false;
            if (cam != null) Destroy(cam.gameObject);
            if (playerCam != null && !ShipCinematic.Playing) playerCam.enabled = true; // a landing that started the same frame owns the camera
            foreach (Light l in padLamps) if (l != null) Destroy(l.gameObject);
            padLamps.Clear();
            if (gm != null && gm.DayCycle != null && !gm.DayCycle.Running) gm.DayCycle.StopDay();
        }

        private void OnDestroy()
        {
            if (cam != null) Destroy(cam.gameObject);
        }

        /// <summary>One site, seen at dusk from its edge, in greyscale (RE's loading stills).</summary>
        private void BakeStill()
        {
            var sites = new List<SiteInfo>();
            foreach (SiteInfo s in Sites.All)
                if (!s.Hidden && s.Centre.x < WorldBuilder.InteriorOrigin.x - 40f && !string.IsNullOrEmpty(s.Name)) sites.Add(s);
            if (sites.Count == 0 || Stills.Count >= 3) { stillsDone = 3; return; }
            SiteInfo site = sites[(stillsDone * 3 + 1) % sites.Count];
            stillsDone++;
            foreach (var st in Stills) if (st.site == site.Name) return;

            const int w = 960, h = 540;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            // Stand at the site's edge where the view of its centre is clear (try a few directions).
            Vector3 look = site.Centre + Vector3.up * 1.5f;
            Vector3 from = site.Centre + new Vector3(site.Radius, 4f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 20f) * Mathf.Deg2Rad;
                Vector3 p = site.Centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Max(12f, site.Radius * 1.1f);
                if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out RaycastHit ground, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    p.y = ground.point.y + 3.5f;
                else p.y = site.Centre.y + 3.5f;
                from = p;
                if (!Physics.Linecast(p, look, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
            }
            Vector3 pos = cam.transform.position;
            Quaternion rot = cam.transform.rotation;
            cam.transform.position = from;
            cam.transform.LookAt(look);
            // Late-afternoon light for the still (it's greyscale; the menu itself stays at night).
            GameManager.Instance.DayCycle.Preview(16.5f);
            cam.backgroundColor = RenderSettings.fogColor;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            cam.transform.SetPositionAndRotation(pos, rot);
            GameManager.Instance.DayCycle.Preview(Hour);

            RenderTexture old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            Color[] px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                float l = px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f;
                l = Mathf.Clamp01((l - 0.04f) * 1.35f);
                px[i] = new Color(l, l, l * 1.02f);
            }
            tex.SetPixels(px);
            tex.Apply();
            Stills.Add((tex, site.Name));
        }
    }
}
