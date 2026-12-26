using UnityEditor;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Import rules for the Blender-made models in Assets/_Project/Art/Models (tools/blender, docs/art/DROSS-THEME.md).
    /// Their colours live in the vertex colours, so no materials are imported; the game assigns the toon materials
    /// (see Core/Models.cs). Axis conversion is baked into the mesh so every model comes in upright with no rotation.
    /// </summary>
    public class ModelImport : AssetPostprocessor
    {
        private const string CreatureFolder = "/_Project/Art/Models/Creatures/";

        private void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/_Project/Art/Models/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = assetPath.Replace('\\', '/').Contains(CreatureFolder); // the knife opens these meshes, gilding recolours them
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.addCollider = false;
        }

        /// <summary>
        /// Imports the animal models and hands every model to the Prototype scene's palette. No dialogs, so it also runs with
        /// -batchmode -quit -executeMethod HazardPay.EditorTools.ModelImport.ImportCreatures (an exception ends that with exit code 1).
        /// </summary>
        public static void ImportCreatures()
        {
            AssetDatabase.Refresh();
            string folder = "Assets" + CreatureFolder.TrimEnd('/');
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var go = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                var mf = go != null ? go.GetComponentInChildren<UnityEngine.MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) throw new System.Exception(path + " has no mesh");
                if (!mf.sharedMesh.isReadable || mf.sharedMesh.colors32.Length == 0) throw new System.Exception(path + " came in without readable colours");
                count++;
            }
            if (count == 0) throw new System.Exception("No models in " + folder);

            if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path != PrototypeBuilder.ScenePath)
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            string result = PrototypeBuilder.AssignModelsInScene();
            if (!result.StartsWith("ok")) throw new System.Exception(result);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"ImportCreatures: {count} animal parts. {result}");
        }

        /// <summary>exec HazardPay.EditorTools.ModelImport.Reimport: re-imports every model and lists its mesh bounds.</summary>
        public static string Reimport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Project/Art/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var go = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                var mf = go != null ? go.GetComponentInChildren<UnityEngine.MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null)
                {
                    sb.AppendLine(path + ": no mesh");
                    continue;
                }
                UnityEngine.Mesh m = mf.sharedMesh;
                sb.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(path)}: bounds c={m.bounds.center} s={m.bounds.size} " +
                              $"subMeshes={m.subMeshCount} colours={m.colors32.Length > 0} verts={m.vertexCount} tris={m.triangles.Length / 3} " +
                              $"rootRot={go.transform.localEulerAngles} childRot={mf.transform.localEulerAngles}");
            }
            return sb.ToString();
        }
    }
}
