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
            EnsureNetPrefabs(palette, false);
            AssignModels(palette);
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
            PlayerSettings.resizableWindow = true;              // windowed mode can be resized
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            return "ok: built " + ScenePath;
        }

        // ---------- Blender models ----------

        /// <summary>exec HazardPay.EditorTools.PrototypeBuilder.AssignModelsInScene: hands the palette every model.</summary>
        public static string AssignModelsInScene()
        {
            var palette = Object.FindAnyObjectByType<WorldPalette>();
            if (palette == null) return "error: no WorldPalette in the open scene";
            AssignModels(palette);
            EditorUtility.SetDirty(palette);
            EditorSceneManager.SaveScene(palette.gameObject.scene);
            return $"ok: {palette.models.Length} models, colliders={(palette.modelColliders != null)}/{(palette.modelColliders2 != null)}/{(palette.modelColliders3 != null)}, fonts={palette.signFont?.name}/{palette.screenFont?.name}/{palette.paperFont?.name}";
        }

        private static void AssignModels(WorldPalette palette)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Project/Art/Models" }))
                list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));
            palette.models = list.ToArray();
            palette.modelColliders = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Models/Dross/colliders.json");
            palette.modelColliders2 = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Models/Dross/colliders_batch2.json");
            palette.modelColliders3 = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Models/Dross/colliders_kit.json"); // horror kit + Mr. Wick
            palette.modelColliders4 = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Models/Company/colliders_company.json"); // the ship + stations
            const string fonts = "Assets/_Project/UI/Fonts/World/";
            palette.signFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "SairaStencilOne-Regular.ttf");
            palette.screenFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "VT323-Regular.ttf"); // CRT terminal pixels: nothing like the UI font
            palette.paperFont = AssetDatabase.LoadAssetAtPath<Font>(fonts + "SpecialElite-Regular.ttf");
            palette.particleShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/Particle.shader");
        }

        // ---------- Co-op prefabs ----------

        private const string NetFolder = "Assets/_Project/Prefabs/Net";

        /// <summary>exec HazardPay.EditorTools.PrototypeBuilder.RebuildNetPrefabs: remakes the four network prefabs.</summary>
        public static string RebuildNetPrefabs()
        {
            var palette = Object.FindAnyObjectByType<WorldPalette>();
            EnsureNetPrefabs(palette, true);
            if (palette != null)
            {
                EditorUtility.SetDirty(palette);
                EditorSceneManager.SaveScene(palette.gameObject.scene);
            }
            return NetPrefabReport();
        }

        public static string NetPrefabReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (string name in new[] { "NetGame", "NetPlayer", "NetCreature", "NetItem", "NetProp", "NetBuggy" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{NetFolder}/{name}.prefab");
                var no = prefab != null ? prefab.GetComponent<Unity.Netcode.NetworkObject>() : null;
                sb.AppendLine($"{name}: {(no == null ? "missing" : "hash " + no.PrefabIdHash)}");
            }
            return sb.ToString();
        }

        /// <summary>
        /// The network prefabs (docs/COOP.md). They're nearly empty: a NetworkObject, the Net* script and, for things
        /// that move, a NetworkTransform. Everything visible is built in code when they spawn, like the rest of the game.
        /// Made once (their ids must stay the same for every copy of the game); pass rebuild to remake them.
        /// </summary>
        private static void EnsureNetPrefabs(WorldPalette palette, bool rebuild)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs")) AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            if (!AssetDatabase.IsValidFolder(NetFolder)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Net");

            GameObject game = NetPrefab("NetGame", rebuild, go => go.AddComponent<Networking.NetGame>());
            GameObject player = NetPrefab("NetPlayer", rebuild, go =>
            {
                go.AddComponent<Networking.NetPlayer>();
                go.AddComponent<Networking.NetVoice>(); // voice chat playback (a plain MonoBehaviour: VoiceHub adds it if missing)
                Mover(go, Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner);
            });
            GameObject creature = NetPrefab("NetCreature", rebuild, go =>
            {
                go.AddComponent<Networking.NetCreature>();
                go.AddComponent<Networking.NetCarryable>(); // its carcass is carried (S1); switches the transform to owner authority
                Mover(go, Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner);
            });
            GameObject item = NetPrefab("NetItem", rebuild, go =>
            {
                go.AddComponent<Networking.NetItem>();
                Mover(go, Unity.Netcode.Components.NetworkTransform.AuthorityModes.Server);
            });
            GameObject prop = NetPrefab("NetProp", rebuild, go =>
            {
                go.AddComponent<Networking.NetProp>();
                go.AddComponent<Networking.NetCarryable>();
                Mover(go, Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner, true);
            });
            GameObject buggy = NetPrefab("NetBuggy", rebuild, go =>
            {
                go.AddComponent<Networking.NetBuggy>(); // the Buggy itself is added in code on every machine (S2)
                Mover(go, Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner, true);
            });
            EnsureCarryOnCreature(creature);

            if (palette == null) return;
            palette.netGame = game;
            palette.netPlayer = player;
            palette.netCreature = creature;
            palette.netItem = item;
            palette.netProp = prop;
            palette.netBuggy = buggy;
        }

        /// <summary>S1: the creature prefab gains a NetCarryable in place (same asset, same network id), if it doesn't have one yet.</summary>
        private static void EnsureCarryOnCreature(GameObject prefab)
        {
            if (prefab == null || prefab.GetComponent<Networking.NetCarryable>() != null) return;
            string path = AssetDatabase.GetAssetPath(prefab);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.AddComponent<Networking.NetCarryable>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>exec HazardPay.EditorTools.PrototypeBuilder.EnsureNetPrefabsInScene: adds missing network prefabs (S1: NetProp, the
        /// creature's NetCarryable) without remaking the others, hands them to the scene's palette and saves the scene. Edit mode only.</summary>
        public static string EnsureNetPrefabsInScene()
        {
            if (EditorApplication.isPlaying) return "error: stop Play mode first";
            var palette = Object.FindAnyObjectByType<WorldPalette>();
            if (palette == null) return "error: no WorldPalette in the open scene";
            EnsureNetPrefabs(palette, false);
            EditorUtility.SetDirty(palette);
            EditorSceneManager.SaveScene(palette.gameObject.scene);
            var creature = AssetDatabase.LoadAssetAtPath<GameObject>($"{NetFolder}/NetCreature.prefab");
            return NetPrefabReport() + $"creature carry={(creature != null && creature.GetComponent<Networking.NetCarryable>() != null)}, palette.netProp={(palette.netProp != null ? palette.netProp.name : "null")}, palette.netBuggy={(palette.netBuggy != null ? palette.netBuggy.name : "null")}";
        }

        private static GameObject NetPrefab(string name, bool rebuild, System.Action<GameObject> setup)
        {
            string path = $"{NetFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !rebuild) return existing;

            var go = new GameObject(name);
            go.AddComponent<Unity.Netcode.NetworkObject>();
            setup(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? prefab;
        }

        /// <summary>Position and yaw only (bodies tilt locally; physics props sync every axis); scale is never synced (it's rebuilt from the data).</summary>
        private static void Mover(GameObject go, Unity.Netcode.Components.NetworkTransform.AuthorityModes authority, bool fullRotation = false)
        {
            var nt = go.AddComponent<Unity.Netcode.Components.NetworkTransform>();
            nt.AuthorityMode = authority;
            nt.SyncRotAngleX = fullRotation;
            nt.SyncRotAngleZ = fullRotation;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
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
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; // starts full screen
            PlayerSettings.resizableWindow = true;                           // windowed mode can be resized
            PlayerSettings.runInBackground = true;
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
