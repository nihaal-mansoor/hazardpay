using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Pictures of every animal and every region, made without playing the game (works in batch mode; nothing is saved to the scene):
    ///   Unity.exe -batchmode -quit -projectPath ... -executeMethod HazardPay.EditorTools.PlanetPictures.All
    /// They go to ClaudeBridge/screenshots/planet.
    /// </summary>
    public static class PlanetPictures
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static string Dir => Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClaudeBridge", "screenshots", "planet");

        private static Camera camera;
        private static Vector3? air; // whose air to show (null: where the camera is)
        private static DayCycle day;
        private static PostFx post;

        [MenuItem("Hazard Pay/Pictures of the planet")]
        public static void All()
        {
            Setup();
            Try("animals", Animals);
            Try("cuts", Cuts);
            Try("regions", RegionViews);
            Debug.Log("ok: pictures in " + Dir);
        }

        public static void CutsOnly() { Setup(); Try("cuts", Cuts); Debug.Log("ok: pictures in " + Dir); }

        public static void AnimalsOnly() { Setup(); Try("animals", Animals); Debug.Log("ok: pictures in " + Dir); }

        /// <summary>The field of the fight test with its rocks, and the Great Chameleon hidden, showing itself and in each warning colour.</summary>
        public static void FightOnly()
        {
            Setup();
            Try("fight", () =>
            {
                const BindingFlags any = Any | BindingFlags.Static;
                WorldBuilder.BuildLandForPictures(WorldPalette.Instance);
                Physics.SyncTransforms();
                var test = new GameObject("FightTest").AddComponent<FightTest>();
                var centre = (Vector3)typeof(FightTest).GetMethod("FindField", any).Invoke(null, null);
                typeof(FightTest).GetField("centre", any).SetValue(test, centre);
                typeof(FightTest).GetMethod("ClearPlants", any).Invoke(test, null);
                typeof(FightTest).GetMethod("PlaceRocks", any).Invoke(test, null);
                Physics.SyncTransforms();
                object[] yaw = { 0f };
                var at = (Vector3)typeof(FightTest).GetMethod("InFront", any).Invoke(test, yaw);
                Shoot("fight_above", centre + new Vector3(-34f, 30f, -34f), centre, 13f, 60f, 1600, 900);

                Creature c = Creature.Build(SpeciesKits.For("Great Chameleon").Data, at, false, false, false, CreatureVariant.Normal, null);
                var skin = c.GetComponent<ChameleonBody>();
                var rig = c.GetComponent<CreatureRig>();
                typeof(ChameleonBody).GetMethod("Start", any).Invoke(skin, null);
                void Look(string name, float blend, float warn, Color colour, float hour, float turn)
                {
                    c.transform.rotation = Quaternion.Euler(0f, (float)yaw[0] + turn, 0f);
                    for (int i = 0; i < 20; i++) rig.Animate(0.05f);
                    typeof(ChameleonBody).GetProperty("Blend").SetValue(skin, blend);
                    skin.Hide = blend;
                    skin.Warn = warn;
                    skin.WarnColour = colour;
                    typeof(ChameleonBody).GetMethod("LateUpdate", any).Invoke(skin, null);
                    Shoot(name, OnGround(centre, 1.65f), at + Vector3.up, hour, 70f, 1600, 900);
                }
                Look("fight_shown", 0f, 0f, Color.white, 9f, 215f);
                Look("fight_hidden", 1f, 0f, Color.white, 9f, 250f);
                Look("fight_hidden_dusk", 1f, 0f, Color.white, 18.8f, 250f);
                Look("fight_red", 0f, 1f, new Color(1f, 0.16f, 0.06f), 13f, 180f);
                Look("fight_purple", 0f, 1f, new Color(0.72f, 0.16f, 1f), 16.5f, 180f);
                Look("fight_blue", 0f, 1f, new Color(0.25f, 0.75f, 1f), 18.8f, 200f);
            });
            Debug.Log("ok: pictures in " + Dir);
        }

        private static void Try(string what, System.Action action)
        {
            try { action(); }
            catch (System.Exception e) { Debug.LogError($"[Pictures] {what}: {e}"); }
        }

        private static void Setup()
        {
            Directory.CreateDirectory(Dir);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Prototype.unity");
            Content.Load();
            GameObject game = WorldPalette.Instance.gameObject;
            WorldPalette.Instance.UseToon = true; // as ArtStyle does when the game starts
            WorldPalette.Instance.SetOutlines(true);
            WorldPalette.Instance.SetInkStyle(ArtStyleKind.RustBeltDusk);
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            Try("sky", Sky.Ensure);
            day = game.AddComponent<DayCycle>();
            day.Sun = sun;
            post = game.AddComponent<PostFx>();
            Try("post", () => typeof(PostFx).GetMethod("Awake", Any).Invoke(post, null));

            foreach (Camera old in Object.FindObjectsByType<Camera>()) old.gameObject.SetActive(false);
            var go = new GameObject("PictureCamera") { tag = "MainCamera" };
            camera = go.AddComponent<Camera>();
            camera.farClipPlane = 1200f;
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 60f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // ---------- animals ----------

        private static void Animals()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 60f;
            var before = new HashSet<GameObject>(floor.scene.GetRootGameObjects());
            foreach (CreatureData data in Content.Creatures)
            {
                if (data == null) continue;
                SpeciesKit kit = SpeciesKits.For(data);
                Region region = Regions.Get(kit != null ? kit.Region : 1);
                floor.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(region.GroundA, Surface.Ground);
                air = new Vector3(region.Centre.x, 0f, region.Centre.y);
                Try(data.displayName, () => Animal(data));
                foreach (GameObject left in floor.scene.GetRootGameObjects()) // what an animal put into the world (a shadow, a ridge of sand)
                    if (!before.Contains(left)) Object.DestroyImmediate(left);
            }
            air = null;
            Object.DestroyImmediate(floor);
        }

        private static void Animal(CreatureData data)
        {
            Creature c = Creature.Build(data, Vector3.zero, false, false, false, CreatureVariant.Normal, null);
            c.transform.rotation = Quaternion.identity;
            var rules = c.GetComponent<SpeciesRules>();
            var rig = c.GetComponent<CreatureRig>();
            for (int i = 0; i < 20; i++)
            {
                if (rules != null) rules.Look(0.033f);
                if (rig != null) rig.Animate(0.05f);
            }
            CrewModel man = null;
            Try("contractor", () => man = CrewModel.Build(null, new Vector3(-data.bodySize.x * 0.5f - 0.7f, 0f, -0.3f), 40f, CrewModel.Pose.Standing));

            var bounds = new Bounds(c.transform.position + Vector3.up, Vector3.one);
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) bounds.Encapsulate(r.bounds);
            float reach = Mathf.Max(bounds.extents.magnitude, 1.4f);
            string name = data.displayName.Replace(' ', '_').ToLowerInvariant();
            Shoot(name + "_1", bounds.center + new Vector3(1f, 0.45f, 1.25f).normalized * reach * 2.3f, bounds.center, 11f, 45f, 1000, 750);
            if (man != null) man.gameObject.SetActive(false);
            Shoot(name + "_2", bounds.center + new Vector3(-1.4f, 0.12f, 0.15f).normalized * reach * 2.3f, bounds.center, 17f, 45f, 1000, 750);
            Object.DestroyImmediate(c.gameObject);
            if (man != null) Object.DestroyImmediate(man.gameObject);
        }

        // ---------- opened bodies ----------

        /// <summary>Every species dead on its side, closed and cut open (UI/CutWindow, the real one) with its organs inside.</summary>
        private static void Cuts()
        {
            var gm = Object.FindAnyObjectByType<GameManager>();
            typeof(GameManager).GetProperty("Instance").SetValue(null, gm);
            typeof(GameManager).GetProperty("DayCycle").SetValue(gm, day);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 60f;
            floor.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(new Color(0.35f, 0.24f, 0.16f), Surface.Clean);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            foreach (CreatureData data in Content.Creatures)
            {
                if (data == null || data.role == CreatureRole.Tank || data.role == CreatureRole.Ambusher || data.role == CreatureRole.Thief || data == Content.Scuttler || data == Content.BurrowMother || data.role == CreatureRole.Stalker) continue;
                var before = new HashSet<GameObject>(floor.scene.GetRootGameObjects());
                Try(data.displayName + " cut", () => Cut(data));
                foreach (GameObject left in floor.scene.GetRootGameObjects())
                    if (!before.Contains(left)) Object.DestroyImmediate(left);
            }
            Object.DestroyImmediate(floor);
            typeof(GameManager).GetProperty("Instance").SetValue(null, null);
        }

        private static void Cut(CreatureData data)
        {
            var known = new HashSet<GameObject>(camera.gameObject.scene.GetRootGameObjects());
            Creature c = Creature.Build(data, Vector3.zero, false, false, false, CreatureVariant.Normal, null);
            c.transform.rotation = Quaternion.identity;
            var rules = c.GetComponent<SpeciesRules>();
            var rig = c.GetComponent<CreatureRig>();
            bool dead = false;
            void Settle() { for (int i = 0; i < 12; i++) { if (rules != null && !dead) rules.Look(0.033f); if (rig != null) rig.Animate(0.05f); } }
            Settle();
            foreach (WeakPoint w in c.GetComponentsInChildren<WeakPoint>()) Object.DestroyImmediate(w.gameObject);
            Creature.SilentDeaths = true;
            try { typeof(Creature).GetMethod("BecomeCarcass", Any).Invoke(c, new object[] { null, 1, 10 }); }
            finally { Creature.SilentDeaths = false; }
            dead = true;
            Settle();
            foreach (GameObject left in c.gameObject.scene.GetRootGameObjects()) // Destroy does nothing in edit mode
                if (!known.Contains(left) && left != c.gameObject) Object.DestroyImmediate(left);
            var body = c.GetComponent<Carcass>();
            string name = "cut_" + data.displayName.Replace(' ', '_').ToLowerInvariant();
            body.LieDown(Vector3.up, Vector3.right, Vector3.forward);

            var holder = new GameObject("Cut").transform;
            var window = new UI.CutWindow(body, holder);
            Vector3 up = Vector3.Cross(window.Axis, Vector3.up), away = (Vector3.up - up * 0.32f).normalized, look = window.Middle;
            float d = Mathf.Clamp(Mathf.Max(window.HalfLong * 4.2f, 1.7f) * 0.8f, 1f, 3.2f);
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.position = look + Vector3.up * 0.9f - window.Axis * 0.3f + up * 0.15f;
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            lamp.range = 3.5f + window.HalfLong;
            lamp.intensity = 1.25f;
            for (int i = 0; i <= 16; i++) Object.DestroyImmediate(PropKit.Piece(holder, LowPoly.Blob(8, 4), window.SeamPoint(i / 16f), Vector3.one * 0.03f * window.Unit, new Color(1f, 0.9f, 0.5f), default, true).GetComponent<Collider>());
            Shoot(name + "_1", look + away * d * 1.7f, look, 11f, 50f, 1000, 750, up);
            while (holder.childCount > 0) Object.DestroyImmediate(holder.GetChild(0).gameObject);
            window.Open();
            window.Fold(1f);
            List<OrganInstance> organs = Core.Organs.Roll(data.displayName, 1f, false, false, data.role == CreatureRole.Boss, false, new int[4], 5);
            for (int i = 0; i < organs.Count; i++)
            {
                int n = organs.Count;
                float u = n == 1 ? 0f : Mathf.Lerp(-0.68f, 0.68f, i / (n - 1f)), t = n < 3 ? 0f : i % 2 == 0 ? -0.2f : 0.24f;
                float r = Mathf.Min(window.HalfWide * 0.5f, window.HalfLong * 1.5f / Mathf.Max(2.6f, n) * 0.64f);
                OrganShapes.Build(organs[i], holder, window.Floor(u, t) + Vector3.up * r * 0.72f, r).rotation = Quaternion.LookRotation(-window.Belly, Vector3.up);
            }
            Shoot(name + "_2", look + away * d * 1.2f, look, 11f, 50f, 1000, 750, up);
        }

        // ---------- regions ----------

        private static void RegionViews()
        {
            WorldBuilder.BuildLandForPictures(WorldPalette.Instance);
            foreach (Region r in Regions.All)
            {
                var middle = new Vector3(r.Centre.x, 0f, r.Centre.y);
                string name = r.Name.Replace(' ', '_').ToLowerInvariant();
                var rng = new System.Random(r.Id * 7);
                Shoot(name + "_middle", OnGround(middle, 1.7f), OnGround(middle + new Vector3(30f, 0f, 22f), 3f), 11f, 70f, 1600, 900);
                for (int i = 1; i <= 3; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = r.Radius * (0.25f + 0.18f * i);
                    Vector3 from = middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                    Shoot($"{name}_{i}", OnGround(from, 1.7f), OnGround(middle, 4f), i == 1 ? 8f : i == 2 ? 17.5f : 24f, 70f, 1600, 900);
                }
                Shoot(name + "_above", middle + new Vector3(-r.Radius * 0.9f, r.Radius * 0.75f, -r.Radius * 0.9f), middle, 12f, 60f, 1600, 900);
            }
        }

        private static Vector3 OnGround(Vector3 p, float above) => new Vector3(p.x, Land.Height(p.x, p.z) + above, p.z);

        // ---------- camera ----------

        private static void Shoot(string name, Vector3 from, Vector3 at, float hour, float fov, int w, int h, Vector3? up = null)
        {
            camera.transform.position = from;
            camera.transform.LookAt(at, up ?? Vector3.up);
            camera.fieldOfView = fov;
            Try("land", () => { if (Land.Streamer != null) Land.Streamer.Refresh(true); });
            day.Preview(hour, air ?? from);
            Try("grade", () => post.Snap());
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture before = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            camera.targetTexture = rt;
            camera.Render();
            camera.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            camera.targetTexture = null;
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(Dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }
}
