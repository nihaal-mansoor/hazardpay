using System.IO;
using System.Linq;
using HazardPay.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Builds the grey-box movement test scene with one click: Hazard Pay > Build Test Range.
    /// Scripts inside a folder named "Editor" only run in the Unity Editor, never in the game.
    /// </summary>
    public static class TestRangeBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/TestRange.unity";
        private const string MaterialFolder = "Assets/_Project/Art/Materials";

        [MenuItem("Hazard Pay/Build Test Range")]
        public static void Build() => BuildInternal(interactive: true, force: false);

        /// <summary>
        /// No-dialog version for the ClaudeBridge: exec HazardPay.EditorTools.TestRangeBuilder.BuildFromBridge [force]
        /// Saves any open scene that has unsaved changes. Refuses to overwrite TestRange or discard an
        /// unsaved untitled scene unless "force" is passed.
        /// </summary>
        public static string BuildFromBridge(string arg) => BuildInternal(interactive: false, force: arg == "force");

        private static string BuildInternal(bool interactive, bool force)
        {
            if (interactive)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            }
            else
            {
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                {
                    var open = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                    if (!open.isDirty) continue;
                    if (string.IsNullOrEmpty(open.path))
                    {
                        if (force) continue; // "force" discards an unsaved untitled scene.
                        return "error: an untitled scene has unsaved changes; pass 'force' to discard it";
                    }
                    EditorSceneManager.SaveScene(open);
                }
            }

            if (File.Exists(ScenePath))
            {
                if (interactive)
                {
                    if (!EditorUtility.DisplayDialog("Rebuild Test Range?",
                            "TestRange already exists. Rebuild it from scratch? Any changes you made to it will be lost.",
                            "Rebuild", "Cancel"))
                        return "cancelled";
                }
                else if (!force)
                {
                    return "error: TestRange already exists; pass 'force' to rebuild it";
                }
            }

            Material floorMat = GetOrCreateMaterial("GreyBox_Floor", new Color(0.32f, 0.33f, 0.35f));
            Material wallMat = GetOrCreateMaterial("GreyBox_Wall", new Color(0.55f, 0.56f, 0.58f));
            Material propMat = GetOrCreateMaterial("GreyBox_Prop", new Color(0.78f, 0.42f, 0.18f)); // Scrapyard rust

            // A new scene with the default camera and sun light.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var level = new GameObject("Level").transform;

            // Floor: 100 x 100 metres.
            Box(level, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(100f, 1f, 100f), Vector3.zero, floorMat);

            // Boundary walls so you can't fall off.
            Box(level, "Boundary_N", new Vector3(0f, 2f, 50f), new Vector3(100f, 4f, 1f), Vector3.zero, wallMat);
            Box(level, "Boundary_S", new Vector3(0f, 2f, -50f), new Vector3(100f, 4f, 1f), Vector3.zero, wallMat);
            Box(level, "Boundary_E", new Vector3(50f, 2f, 0f), new Vector3(1f, 4f, 100f), Vector3.zero, wallMat);
            Box(level, "Boundary_W", new Vector3(-50f, 2f, 0f), new Vector3(1f, 4f, 100f), Vector3.zero, wallMat);

            // A wall to run into and strafe along.
            Box(level, "Wall", new Vector3(0f, 1.5f, 10f), new Vector3(10f, 3f, 1f), Vector3.zero, wallMat);

            // Jump test: boxes of rising height. You should clear the first two, not the third.
            Box(level, "JumpBox_0.5m", new Vector3(-6f, 0.25f, 4f), new Vector3(1.5f, 0.5f, 1.5f), Vector3.zero, propMat);
            Box(level, "JumpBox_1.0m", new Vector3(-3f, 0.5f, 4f), new Vector3(1.5f, 1f, 1.5f), Vector3.zero, propMat);
            Box(level, "JumpBox_1.5m", new Vector3(0f, 0.75f, 4f), new Vector3(1.5f, 1.5f, 1.5f), Vector3.zero, propMat);

            // A crate to hide behind.
            Box(level, "Crate", new Vector3(3f, 0.5f, 4f), Vector3.one, Vector3.zero, propMat);

            // Ramp to walk up.
            Box(level, "Ramp", new Vector3(-12f, 1f, 6f), new Vector3(3f, 0.2f, 8f), new Vector3(-15f, 0f, 0f), wallMat);

            // Stairs: 0.25 m steps, which the controller should walk up without jumping.
            var stairs = new GameObject("Stairs").transform;
            stairs.SetParent(level);
            for (int i = 0; i < 6; i++)
            {
                float h = 0.25f * (i + 1);
                Box(stairs, $"Step_{i + 1}", new Vector3(12f, h / 2f, 2f + i * 0.5f),
                    new Vector3(3f, h, 0.5f), Vector3.zero, wallMat);
            }

            // Crouch tunnel: crouch under it; you can't stand up until you're out.
            Box(level, "CrouchTunnel_Roof", new Vector3(6f, 1.5f, -4f), new Vector3(4f, 0.2f, 6f), Vector3.zero, wallMat);
            Box(level, "CrouchTunnel_Left", new Vector3(4.1f, 0.7f, -4f), new Vector3(0.2f, 1.4f, 6f), Vector3.zero, wallMat);
            Box(level, "CrouchTunnel_Right", new Vector3(7.9f, 0.7f, -4f), new Vector3(0.2f, 1.4f, 6f), Vector3.zero, wallMat);

            // The player.
            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 0.1f, -2f);
            player.layer = 2; // Ignore Raycast: keeps rays from hitting the player's own body.

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            // Move the default camera inside the player, at eye height.
            Camera cam = Object.FindObjectsByType<Camera>().FirstOrDefault();
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.transform.SetParent(player.transform, false);
            cam.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            cam.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;

            player.AddComponent<PlayerMovement>();
            player.AddComponent<PlayerLook>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = player;
            Debug.Log("Hazard Pay: Test Range built and saved to " + ScenePath + ". Press Play to try it.");
            return "ok: built " + ScenePath;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale,
            Vector3 rotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = rotation;
            go.transform.localScale = scale;
            go.isStatic = true;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        internal static Material GetOrCreateMaterial(string name, Color colour)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null; // Falls back to Unity's default material.

            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art"))
                AssetDatabase.CreateFolder("Assets/_Project", "Art");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");

            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
