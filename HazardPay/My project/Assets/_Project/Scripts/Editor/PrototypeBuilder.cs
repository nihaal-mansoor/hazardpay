using System.IO;
using System.Linq;
using HazardPay.Core;
using HazardPay.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Creates the Prototype scene (the playable game) and makes Windows builds.
    /// The level itself is generated at runtime by WorldBuilder, so this scene only holds the Game object.
    /// </summary>
    public static class PrototypeBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Prototype.unity";
        private const string MaterialFolder = "Assets/_Project/Art/Materials";

        [MenuItem("Hazard Pay/Build Prototype Scene")]
        public static void BuildSceneMenu() => Debug.Log(BuildScene(true, false));

        [MenuItem("Hazard Pay/Make Windows Build")]
        public static void BuildPlayerMenu() => Debug.Log(BuildWindows());

        /// <summary>exec HazardPay.EditorTools.PrototypeBuilder.BuildSceneFromBridge [force]</summary>
        public static string BuildSceneFromBridge(string arg) => BuildScene(false, arg == "force");

        private static string BuildScene(bool interactive, bool force)
        {
            if (interactive)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            }
            else
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene open = SceneManager.GetSceneAt(i);
                    if (!open.isDirty) continue;
                    if (string.IsNullOrEmpty(open.path))
                    {
                        if (force) continue;
                        return "error: an untitled scene has unsaved changes; pass 'force' to discard it";
                    }
                    EditorSceneManager.SaveScene(open);
                }
            }

            Material baseLit = TestRangeBuilder.GetOrCreateMaterial("GreyBox_Wall", new Color(0.55f, 0.56f, 0.58f));
            Material glow = GetOrCreateGlowMaterial();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Fog and flat ambient are switched on in the scene so builds keep the fog shader variants.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.01f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.skybox = null;

            var game = new GameObject("Game");
            var palette = game.AddComponent<WorldPalette>();
            palette.baseLit = baseLit;
            palette.glow = glow;
            palette.worldText = GetOrCreateTextMaterial();
            palette.toonShader = Shader.Find("HazardPay/Toon");
            palette.hudFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/ChakraPetch-Medium.ttf");
            palette.hudFontSemiBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/ChakraPetch-SemiBold.ttf");
            palette.hudFontBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/UI/Fonts/ChakraPetch-Bold.ttf");
            palette.outlineFeatures = EnsureOutlineFeatures();
            game.AddComponent<GameManager>();
            game.AddComponent<Hud>();
            game.AddComponent<TerminalUI>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            PlayerSettings.productName = "Hazard Pay";
            // Keep running when the window loses focus (needed for co-op, and so alt-tab doesn't freeze the game).
            PlayerSettings.runInBackground = true;
            return "ok: built " + ScenePath;
        }

        /// <summary>
        /// Adds the ink-outline full-screen effect to every URP renderer in the project (once), and returns them.
        /// The art style switches them on and off at runtime.
        /// </summary>
        private static UnityEngine.Rendering.Universal.ScriptableRendererFeature[] EnsureOutlineFeatures()
        {
            string matPath = MaterialFolder + "/InkOutline.mat";
            var outlineMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (outlineMat == null)
            {
                Shader shader = Shader.Find("HazardPay/InkOutline");
                if (shader == null) return new UnityEngine.Rendering.Universal.ScriptableRendererFeature[0];
                outlineMat = new Material(shader) { name = "InkOutline" };
                AssetDatabase.CreateAsset(outlineMat, matPath);
            }
            outlineMat.SetFloat("_Thickness", 1.5f);
            EditorUtility.SetDirty(outlineMat);

            var features = new System.Collections.Generic.List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;

                var existing = data.rendererFeatures.FirstOrDefault(f => f != null && f.name == "InkOutline");
                if (existing != null)
                {
                    features.Add(existing);
                    continue;
                }

                var feature = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>();
                feature.name = "InkOutline";
                feature.passMaterial = outlineMat;
                feature.injectionPoint = UnityEngine.Rendering.Universal.FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
                feature.fetchColorBuffer = true;
                feature.requirements = UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Depth |
                                       UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Normal;

                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
                {
                    var so = new SerializedObject(data);
                    SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                    if (map != null)
                    {
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                data.SetDirty();
                EditorUtility.SetDirty(data);
                features.Add(feature);
            }
            AssetDatabase.SaveAssets();
            return features.ToArray();
        }

        private static Material GetOrCreateTextMaterial()
        {
            string path = MaterialFolder + "/WorldText.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("HazardPay/WorldText");
            if (shader == null) return null;
            var mat = new Material(shader) { name = "WorldText" };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material GetOrCreateGlowMaterial()
        {
            string path = MaterialFolder + "/GreyBox_Glow.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art")) AssetDatabase.CreateFolder("Assets/_Project", "Art");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");

            var mat = new Material(shader) { name = "GreyBox_Glow" };
            mat.SetColor("_BaseColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.white * 2f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>exec HazardPay.EditorTools.PrototypeBuilder.BuildWindows</summary>
        public static string BuildWindows()
        {
            if (!File.Exists(ScenePath)) return "error: build the Prototype scene first";
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string output = Path.Combine(projectRoot, "Builds", "Windows", "HazardPay.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            return s.result == BuildResult.Succeeded
                ? $"ok: {output} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalSeconds:0}s)"
                : $"error: build {s.result}, {s.totalErrors} errors";
        }
    }
}
