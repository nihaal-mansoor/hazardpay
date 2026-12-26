using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Materials for animals modelled in Blender. Their colours are in the mesh, so a variant is a tint, a dead one is a duller
    /// copy, and a gilded one gets its own mesh with every colour turned to gold.
    /// </summary>
    public static class ModelHide
    {
        private const float DetailShare = 0.4f; // the painted shapes should read, not the grain
        private const float RimLight = 0.7f;
        private const float DeadShade = 0.86f;

        private static readonly Color GoldDark = new Color(0.52f, 0.33f, 0.08f), GoldLight = new Color(1f, 0.87f, 0.4f);

        private static readonly Dictionary<Color, Material> living = new Dictionary<Color, Material>();
        private static readonly Dictionary<Material, Material> dead = new Dictionary<Material, Material>();
        private static readonly Dictionary<Mesh, Mesh> gilded = new Dictionary<Mesh, Mesh>();

        public static Material Living(Color tint)
        {
            tint.a = 1f;
            if (living.TryGetValue(tint, out Material m) && m != null) return m;
            m = new Material(Models.VertexMaterial) { name = "ModelHide" };
            TextureKit.Settings set = TextureKit.For(Surface.Organic);
            m.SetTexture("_DetailMap", TextureKit.Get(Surface.Organic));
            m.SetFloat("_DetailScale", set.Scale);
            m.SetFloat("_DetailStrength", set.Strength * DetailShare);
            m.SetFloat("_ObjectSpace", 1f);
            if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", RimLight);
            m.SetColor("_BaseColor", tint);
            living[tint] = m;
            return m;
        }

        /// <summary>This material takes its colours from the mesh.</summary>
        public static bool Is(Material m) => m != null && m.HasProperty("_VertexColour") && m.GetFloat("_VertexColour") > 0.5f;

        public static Material Dead(Material alive)
        {
            if (dead.TryGetValue(alive, out Material m) && m != null) return m;
            m = new Material(alive) { name = "ModelHideDead" };
            Color c = alive.GetColor("_BaseColor") * DeadShade;
            c.a = 1f;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_VertexGlow", 0f);
            dead[alive] = m;
            return m;
        }

        public static Mesh Gilded(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable) return mesh;
            if (gilded.TryGetValue(mesh, out Mesh gold) && gold != null) return gold;
            gold = Object.Instantiate(mesh);
            gold.name = mesh.name + "_gold";
            Color[] c = mesh.colors;
            for (int i = 0; i < c.Length; i++)
            {
                Color g = Color.Lerp(GoldDark, GoldLight, Mathf.Pow(c[i].grayscale, 0.7f));
                g.a = Mathf.Min(c[i].a, 0.93f);
                c[i] = g;
            }
            gold.colors = c;
            gilded[mesh] = gold;
            return gold;
        }

        /// <summary>Hangs a model on a joint. Null when the model isn't in the library.</summary>
        public static Transform Attach(string model, Transform joint, float scale, Material material, bool gold = false, Vector3 at = default, Vector3 euler = default)
        {
            Transform t = Models.Attach(model, joint, at, euler, scale);
            if (t == null) return null;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            if (gold)
                foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>()) mf.sharedMesh = Gilded(mf.sharedMesh);
            return t;
        }
    }
}
