using System;
using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The Blender-made models (tools/blender, docs/art/DROSS-THEME.md). Each model carries its colours in its vertex
    /// colours and comes with collision boxes authored next to it (colliders.json, written by the Blender script),
    /// so the collision always matches the model and follows the no-stuck rules.
    /// Blender axes are converted the same way the FBX import does: Blender (x, y, z) is Unity (x, z, y).
    /// </summary>
    public static class Models
    {
        [Serializable] private class Box { public float[] c; public float[] s; public float yaw; }
        [Serializable] private class Entry { public string name; public Box[] boxes; }
        [Serializable] private class Library { public Entry[] models; }

        private static Dictionary<string, GameObject> prefabs;
        private static Dictionary<string, Box[]> boxes;
        private static Material material;

        public static bool Available => Load() && prefabs.Count > 0;

        public static bool Has(string name) => Load() && prefabs.ContainsKey(name);

        private static bool Load()
        {
            if (prefabs != null) return true;
            WorldPalette palette = WorldPalette.Instance;
            if (palette == null) return false;
            prefabs = new Dictionary<string, GameObject>();
            boxes = new Dictionary<string, Box[]>();
            if (palette.models != null)
                foreach (GameObject m in palette.models)
                    if (m != null) prefabs[m.name] = m;
            foreach (TextAsset file in new[] { palette.modelColliders, palette.modelColliders2, palette.modelColliders3, palette.modelColliders4 }) // batch 1, batch 2, kit, company
            {
                if (file == null) continue;
                Library lib = JsonUtility.FromJson<Library>(file.text);
                if (lib?.models != null)
                    foreach (Entry e in lib.models) boxes[e.name] = e.boxes ?? new Box[0];
            }
            return true;
        }

        /// <summary>The shared vertex-colour toon material (models, roads).</summary>
        public static Material VertexMaterial => Material;

        /// <summary>One toon material for every model: white base, the vertex colours on top, light grime detail.</summary>
        private static Material Material
        {
            get
            {
                if (material != null) return material;
                WorldPalette palette = WorldPalette.Instance;
                material = new Material(palette.toonShader) { name = "HP_Model" };
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_VertexColour", 1f);
                material.SetFloat("_VertexGlow", 2.6f);
                TextureKit.Settings set = TextureKit.For(Surface.Grime);
                material.SetTexture("_DetailMap", TextureKit.Get(Surface.Grime));
                material.SetFloat("_DetailScale", set.Scale);
                material.SetFloat("_DetailStrength", set.Strength * 0.6f);
                return material;
            }
        }

        /// <summary>
        /// Places a model with its base centre at <paramref name="localPos"/> (yaw in degrees), with its collision boxes.
        /// Returns null if the model isn't in the library.
        /// </summary>
        public static Transform Spawn(string name, Transform parent, Vector3 localPos, float yaw = 0f, bool solid = true)
        {
            if (!Load() || !prefabs.TryGetValue(name, out GameObject prefab)) return null;
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                // Every material slot (the glow faces are a second slot on some models: lamp lenses, flames) gets the vertex-colour
                // toon material; glow comes from vertex alpha 0 in the same material.
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = Material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (solid && boxes.TryGetValue(name, out Box[] list))
                foreach (Box b in list) AddBox(go.transform, b);
            return go.transform;
        }

        /// <summary>
        /// A model with no collision (weapons in hand, avatars, loot): placed at a local position / rotation / scale under
        /// <paramref name="parent"/>. Returns null if the model isn't in the library.
        /// </summary>
        public static Transform Attach(string name, Transform parent, Vector3 localPos, Vector3 euler, float scale = 1f)
        {
            Transform t = Spawn(name, parent, localPos, 0f, false);
            if (t == null) return null;
            t.localRotation = Quaternion.Euler(euler);
            t.localScale = Vector3.one * scale;
            return t;
        }

        /// <summary>Finds a descendant by name (the models' joints and empties).</summary>
        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>Local-space bounds of all renderers under <paramref name="root"/> (relative to the root).</summary>
        public static Bounds LocalBounds(Transform root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        private static void AddBox(Transform root, Box b)
        {
            var centre = new Vector3(b.c[0], b.c[2], b.c[1]);
            var size = new Vector3(b.s[0], b.s[2], b.s[1]);
            if (Mathf.Abs(b.yaw) < 0.01f)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = centre;
                box.size = size;
                return;
            }
            var child = new GameObject("Collider");
            child.transform.SetParent(root, false);
            child.transform.localPosition = centre;
            child.transform.localRotation = Quaternion.Euler(0f, -b.yaw, 0f); // Blender's counter-clockwise yaw, mirrored
            child.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>The footprint half-size of a model's collision (for placement checks), in model space.</summary>
        public static Vector3 HalfExtents(string name)
        {
            if (!Load() || !boxes.TryGetValue(name, out Box[] list) || list.Length == 0) return Vector3.one;
            var bounds = new Bounds(new Vector3(list[0].c[0], list[0].c[2], list[0].c[1]), Vector3.zero);
            foreach (Box b in list)
                bounds.Encapsulate(new Bounds(new Vector3(b.c[0], b.c[2], b.c[1]), new Vector3(b.s[0], b.s[2], b.s[1])));
            return bounds.extents;
        }
    }
}
