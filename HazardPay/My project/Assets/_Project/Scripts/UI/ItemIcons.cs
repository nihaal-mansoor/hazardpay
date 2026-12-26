using System;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HazardPay.UI
{
    /// <summary>
    /// The icon baker (docs/DESIGN-V2.md 13.5): renders each item's real world model to a 256 px texture the first time
    /// it's needed, under a studio light, slightly desaturated. No hand-drawn icons to maintain.
    /// Also renders the Examine view (the model turning) into a live render texture.
    ///
    /// How: the model is built far away (layer 31, high above the map), a private camera renders it twice (on black and
    /// on white) and the two shots give the colour and the transparency.
    /// </summary>
    public static class ItemIcons
    {
        private const int Size = 256, Layer = 31;
        private static readonly Vector3 Stage = new Vector3(-3000f, 600f, -3000f);
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        private static Camera cam;
        private static RenderTexture rt;
        private static Light key, fill;

        public static Texture2D For(InventoryEntry e)
        {
            if (e == null) return null;
            return e.IsWeapon ? For(e.Weapon) : For(e.Item);
        }

        public static Texture2D For(ItemData item)
        {
            if (item == null) return null;
            if (item.kind == ItemKind.Weapon && item.weapon != null) return For(item.weapon);
            string id = "item:" + item.displayName;
            if (cache.TryGetValue(id, out Texture2D t) && t != null) return t;
            t = Bake(() => BuildItem(item), 28f, item.size >= 4 ? 0.95f : item.size >= 2 ? 0.75f : 0.55f);
            if (t != null) cache[id] = t;
            return t;
        }

        public static Texture2D For(WeaponData weapon)
        {
            if (weapon == null) return null;
            string id = "weapon:" + weapon.displayName;
            if (cache.TryGetValue(id, out Texture2D t) && t != null) return t;
            t = Bake(() => BuildWeapon(weapon), 0f, weapon.isMelee ? 0.3f : 0.32f, true);
            if (t != null) cache[id] = t;
            return t;
        }

        // ---------- Models ----------

        private static GameObject BuildItem(ItemData item)
        {
            var go = new GameObject("Icon_" + item.displayName);
            WorldItem.Build(go, item, 1, 0, false);
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            var body = go.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
            foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>()) m.enabled = false;
            return go;
        }

        /// <summary>Weapons have no world model of their own: a small stand-in built like the first-person ones.</summary>
        private static GameObject BuildWeapon(WeaponData w)
        {
            var go = new GameObject("Icon_" + w.displayName);
            Transform t = go.transform;
            Color steel = new Color(0.8f, 0.82f, 0.86f), grip = new Color(0.13f, 0.12f, 0.12f), gun = new Color(0.2f, 0.21f, 0.23f);
            if (w.isMelee)
            {
                Mesh blade = LowPoly.Plate("iconBlade", new[]
                {
                    new Vector2(0.065f, 0.014f), new Vector2(0.24f, 0.016f), new Vector2(0.31f, 0.002f), new Vector2(0.335f, -0.014f),
                    new Vector2(0.29f, -0.032f), new Vector2(0.2f, -0.044f), new Vector2(0.11f, -0.047f), new Vector2(0.065f, -0.04f)
                });
                PropKit.Piece(t, blade, Vector3.zero, new Vector3(0.008f, 1f, 1f), steel);
                PropKit.Block(t, new Vector3(0f, 0.016f, 0.15f), new Vector3(0.011f, 0.006f, 0.17f), steel * 0.55f);
                PropKit.Block(t, new Vector3(0f, -0.012f, 0.06f), new Vector3(0.03f, 0.068f, 0.01f), grip * 1.4f);
                PropKit.Piece(t, LowPoly.Prism(8), new Vector3(0f, -0.012f, 0f), new Vector3(0.03f, 0.11f, 0.036f), grip, new Vector3(90f, 0f, 0f));
                PropKit.Piece(t, LowPoly.Prism(8), new Vector3(0f, -0.012f, -0.04f), new Vector3(0.033f, 0.016f, 0.039f), PropKit.CompanyOrange, new Vector3(90f, 0f, 0f));
                PropKit.Piece(t, LowPoly.Blob(6, 3), new Vector3(0f, -0.012f, -0.062f), new Vector3(0.036f, 0.036f, 0.03f), steel * 0.6f);
            }
            else if (w == Content.Smg) GunModels.BuildSmg(t);
            else if (w == Content.Sniper) GunModels.BuildSniper(t);
            else if (w == Content.Rifle) GunModels.BuildRifle(t);
            else
            {
                PropKit.Block(t, new Vector3(0f, 0.012f, 0.05f), new Vector3(0.05f, 0.05f, 0.22f), gun);
                PropKit.Block(t, new Vector3(0.0255f, 0.018f, 0.05f), new Vector3(0.002f, 0.012f, 0.16f), PropKit.CompanyOrange);
                PropKit.Block(t, new Vector3(0f, 0.042f, 0.14f), new Vector3(0.008f, 0.012f, 0.01f), gun * 0.5f);
                PropKit.Block(t, new Vector3(0f, -0.022f, 0.04f), new Vector3(0.046f, 0.03f, 0.18f), gun * 0.7f);
                PropKit.Piece(t, LowPoly.Prism(8), new Vector3(0f, 0.012f, 0.165f), new Vector3(0.024f, 0.02f, 0.024f), gun * 0.5f, new Vector3(90f, 0f, 0f));
                PropKit.Block(t, new Vector3(0f, -0.08f, -0.035f), new Vector3(0.042f, 0.12f, 0.055f), grip, new Vector3(15f, 0f, 0f));
                PropKit.Block(t, new Vector3(0f, -0.05f, 0.02f), new Vector3(0.008f, 0.03f, 0.04f), gun * 0.6f);
            }
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            return go;
        }

        // ---------- The stage ----------

        private static void EnsureStage()
        {
            if (cam != null) return;
            var go = new GameObject("ItemIconCamera") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { name = "ItemIconRT", antiAliasing = 4 };

            key = new GameObject("IconKey") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            key.type = LightType.Point;
            key.range = 6f;
            key.intensity = 2.2f;
            key.color = new Color(1f, 0.96f, 0.9f);
            key.shadows = LightShadows.None;
            fill = new GameObject("IconFill") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 6f;
            fill.intensity = 0.9f;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.shadows = LightShadows.None;
            key.transform.position = Stage + new Vector3(-1.2f, 1.6f, -1.4f);
            fill.transform.position = Stage + new Vector3(1.5f, 0.3f, -0.8f);
            key.enabled = fill.enabled = false;
        }

        /// <summary>Places the model at the stage, frames it, and returns its bounds radius.</summary>
        private static float Frame(GameObject model, float yaw, bool sideOn)
        {
            model.transform.position = Stage;
            model.transform.rotation = sideOn ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, yaw, 0f);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            var bounds = new Bounds(Stage, Vector3.zero);
            bool first = true;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            // Centre the model on the stage.
            model.transform.position += Stage - bounds.center;
            return bounds.extents.magnitude;
        }

        private static void Aim(float radius, bool sideOn)
        {
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            Vector3 dir = sideOn ? new Vector3(0f, 0.05f, -1f).normalized : new Vector3(0.25f, 0.62f, -1f).normalized;
            cam.transform.position = Stage + dir * dist;
            cam.transform.LookAt(Stage);
            cam.farClipPlane = dist + radius * 4f;
        }

        private static Texture2D Bake(Func<GameObject> build, float yaw, float radiusHint, bool sideOn = false)
        {
            GameObject model = null;
            try
            {
                EnsureStage();
                model = build();
                float radius = Mathf.Max(0.05f, Frame(model, yaw, sideOn));
                Aim(radius, sideOn);
                key.transform.position = Stage + new Vector3(-1.2f, 1.6f, -1.4f) * Mathf.Max(0.4f, radius * 2f);
                fill.transform.position = Stage + new Vector3(1.5f, 0.3f, -0.8f) * Mathf.Max(0.4f, radius * 2f);

                // A studio look for a moment: no fog, even ambient, the sun off.
                bool fog = RenderSettings.fog;
                AmbientMode ambientMode = RenderSettings.ambientMode;
                Color ambient = RenderSettings.ambientLight;
                Light sun = GameManager.Instance != null && GameManager.Instance.DayCycle != null ? GameManager.Instance.DayCycle.Sun : null;
                float sunIntensity = sun != null ? sun.intensity : 0f;
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.44f);
                if (sun != null) sun.intensity = 0f;
                key.enabled = fill.enabled = true;

                Texture2D black = Shot(Color.black), white = Shot(Color.white);

                key.enabled = fill.enabled = false;
                if (sun != null) sun.intensity = sunIntensity;
                RenderSettings.fog = fog;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambient;

                Texture2D icon = Combine(black, white);
                UnityEngine.Object.Destroy(black);
                UnityEngine.Object.Destroy(white);
                return icon;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UI] Icon bake failed: " + ex.Message);
                return null;
            }
            finally
            {
                if (model != null) UnityEngine.Object.DestroyImmediate(model);
            }
        }

        private static Texture2D Shot(Color background)
        {
            cam.backgroundColor = background;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            t.Apply();
            RenderTexture.active = old;
            return t;
        }

        /// <summary>Difference matting: colour from the black shot, alpha from how much the background shows through.</summary>
        private static Texture2D Combine(Texture2D onBlack, Texture2D onWhite)
        {
            Color[] b = onBlack.GetPixels(), w = onWhite.GetPixels();
            var px = new Color[b.Length];
            for (int i = 0; i < b.Length; i++)
            {
                float a = 1f - ((w[i].r - b[i].r) + (w[i].g - b[i].g) + (w[i].b - b[i].b)) / 3f;
                a = Mathf.Clamp01(a);
                Color c = a > 0.004f ? new Color(b[i].r / a, b[i].g / a, b[i].b / a) : Color.black;
                // Slight desaturation and lift, so icons sit in the grey UI.
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                c = Color.Lerp(c, new Color(l, l, l), 0.28f) * 1.08f;
                c.a = a;
                px[i] = c;
            }
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        // ---------- Examine: the model turning, live ----------

        private static GameObject examineModel;
        private static RenderTexture examineRt;
        private static float examineRadius;
        private static bool examineSide;

        public static RenderTexture BeginExamine(InventoryEntry e)
        {
            EndExamine();
            EnsureStage();
            examineModel = e.IsWeapon ? BuildWeapon(e.Weapon) : BuildItem(e.Item);
            examineSide = e.IsWeapon;
            examineRadius = Mathf.Max(0.05f, Frame(examineModel, 0f, false));
            examineModel.transform.rotation = Quaternion.identity;
            if (examineRt == null) examineRt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32) { name = "ExamineRT", antiAliasing = 4 };
            return examineRt;
        }

        /// <summary>Each frame while examining: turn the model and render it.</summary>
        public static void TickExamine(float yaw, float pitch)
        {
            if (examineModel == null || cam == null) return;
            examineModel.transform.position = Stage;
            examineModel.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            // Re-centre around its bounds.
            Bounds b = default;
            bool first = true;
            foreach (Renderer r in examineModel.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            if (!first) examineModel.transform.position += Stage - b.center;
            Aim(examineRadius * 1.45f, true);
            key.transform.position = Stage + new Vector3(-1.2f, 1.6f, -1.4f) * Mathf.Max(0.4f, examineRadius * 2f);
            fill.transform.position = Stage + new Vector3(1.5f, 0.3f, -0.8f) * Mathf.Max(0.4f, examineRadius * 2f);
            key.enabled = fill.enabled = true;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            cam.backgroundColor = new Color(0.0235f, 0.0275f, 0.0275f, 1f); // the examine overlay (Theme.uss .examine)
            cam.targetTexture = examineRt;
            cam.Render();
            cam.targetTexture = null;
            RenderSettings.fog = fog;
            key.enabled = fill.enabled = false;
        }

        public static void EndExamine()
        {
            if (examineModel != null) UnityEngine.Object.Destroy(examineModel);
            examineModel = null;
        }
    }
}
