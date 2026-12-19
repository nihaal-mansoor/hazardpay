using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Low-poly props built in code: barrels, crates, containers, tires, girders, wrecks, lamps, rocks.
    /// Every prop's origin is on the ground at its centre. Collision follows the no-stuck rules:
    /// one upright box per prop (or per cluster), never tilted, and either under 0.35 m (step over it)
    /// or at least 1.1 m tall (clearly an obstacle).
    /// </summary>
    public static class PropKit
    {
        public static readonly Color Rust = new Color(0.55f, 0.3f, 0.16f);
        public static readonly Color RustDark = new Color(0.38f, 0.2f, 0.12f);
        public static readonly Color Steel = new Color(0.42f, 0.44f, 0.47f);
        public static readonly Color DarkSteel = new Color(0.22f, 0.23f, 0.25f);
        public static readonly Color Oil = new Color(0.1f, 0.09f, 0.09f);
        public static readonly Color HazardYellow = new Color(0.9f, 0.7f, 0.1f);
        public static readonly Color CompanyOrange = new Color(0.95f, 0.45f, 0.1f);
        public static readonly Color FadedTeal = new Color(0.22f, 0.42f, 0.42f);
        public static readonly Color FadedRed = new Color(0.5f, 0.17f, 0.13f);
        public static readonly Color Wood = new Color(0.45f, 0.33f, 0.2f);
        public static readonly Color Rubber = new Color(0.12f, 0.12f, 0.13f);
        public static readonly Color RockColour = new Color(0.33f, 0.27f, 0.24f);
        public static readonly Color Bone = new Color(0.85f, 0.82f, 0.74f);

        private static WorldPalette Pal => WorldPalette.Instance;

        // ---------- Building blocks ----------

        public static Transform Root(Transform parent, string name, Vector3 localPos, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// <summary>A visual-only mesh piece (no collision).</summary>
        public static GameObject Piece(Transform parent, Mesh mesh, Vector3 localPos, Vector3 scale, Color colour,
            Vector3 euler = default, bool glow = false)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Pal.Get(colour, glow);
            return go;
        }

        /// <summary>A visual-only box.</summary>
        public static GameObject Block(Transform parent, Vector3 localPos, Vector3 size, Color colour,
            Vector3 euler = default, bool glow = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Block";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Pal.Get(colour, glow);
            return go;
        }

        /// <summary>Upright box collision on the prop root (root must be unscaled).</summary>
        public static void Solid(Transform root, Vector3 centre, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        // ---------- Props ----------

        public static Transform Barrel(Transform parent, Vector3 pos, Color colour, bool hazardBand, bool solid = true)
        {
            Transform r = Root(parent, "Barrel", pos);
            Mesh prism = LowPoly.Prism(8);
            Piece(r, prism, new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.7f), colour);
            Piece(r, prism, new Vector3(0f, 0.3f, 0f), new Vector3(0.74f, 0.06f, 0.74f), colour * 0.7f);
            Piece(r, prism, new Vector3(0f, 0.8f, 0f), new Vector3(0.74f, 0.06f, 0.74f), colour * 0.7f);
            if (hazardBand) Piece(r, prism, new Vector3(0f, 0.55f, 0f), new Vector3(0.72f, 0.16f, 0.72f), HazardYellow);
            if (solid) Solid(r, new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.7f));
            return r;
        }

        /// <summary>A 2x2 (or 2x1) block of barrels with one shared collider: no gaps between them.</summary>
        public static Transform BarrelCluster(Transform parent, Vector3 pos, float yaw, System.Random rng)
        {
            Transform r = Root(parent, "BarrelCluster", pos, yaw);
            const int rows = 2; // always 2x2, so neighbours can sit flush against it (1.44 x 1.44 m)
            Color[] colours = { Rust, FadedTeal, FadedRed, CompanyOrange * 0.8f };
            for (int x = 0; x < 2; x++)
            for (int z = 0; z < rows; z++)
                Barrel(r, new Vector3((x - 0.5f) * 0.72f, 0f, (z - (rows - 1) * 0.5f) * 0.72f),
                    colours[rng.Next(colours.Length)], rng.NextDouble() < 0.3, false);
            Solid(r, new Vector3(0f, 0.55f, 0f), new Vector3(1.44f, 1.1f, rows * 0.72f));
            return r;
        }

        public static Transform Crate(Transform parent, Vector3 pos, float yaw, float size, Color colour)
        {
            Transform r = Root(parent, "Crate", pos, yaw);
            float h = Mathf.Max(1.1f, size);
            Block(r, new Vector3(0f, h / 2f, 0f), new Vector3(size, h, size), colour);
            // Dark edge frame.
            Color edge = colour * 0.55f;
            float e = 0.08f;
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Block(r, new Vector3(sx * (size / 2f - e / 2f + 0.01f), h / 2f, sz * (size / 2f - e / 2f + 0.01f)), new Vector3(e, h + 0.02f, e), edge);
            Block(r, new Vector3(0f, h * 0.5f, 0f), new Vector3(size + 0.03f, 0.1f, size + 0.03f), edge);
            Solid(r, new Vector3(0f, h / 2f, 0f), new Vector3(size, h, size));
            return r;
        }

        public static Transform ShippingContainer(Transform parent, Vector3 pos, float yaw, Color colour, float yOffset = 0f)
        {
            Transform r = Root(parent, "Container", pos + Vector3.up * yOffset, yaw);
            var size = new Vector3(2.4f, 2.6f, 6f);
            Block(r, new Vector3(0f, size.y / 2f, 0f), size, colour);
            Color rib = colour * 0.7f;
            for (float z = -2.6f; z <= 2.61f; z += 0.65f)
            {
                Block(r, new Vector3(size.x / 2f + 0.03f, size.y / 2f, z), new Vector3(0.06f, size.y - 0.2f, 0.12f), rib);
                Block(r, new Vector3(-size.x / 2f - 0.03f, size.y / 2f, z), new Vector3(0.06f, size.y - 0.2f, 0.12f), rib);
            }
            // Doors at one end.
            Block(r, new Vector3(0f, size.y / 2f, size.z / 2f + 0.03f), new Vector3(0.06f, size.y - 0.2f, 0.06f), rib);
            Block(r, new Vector3(-0.5f, size.y / 2f, size.z / 2f + 0.04f), new Vector3(0.05f, size.y - 0.4f, 0.06f), DarkSteel);
            Block(r, new Vector3(0.5f, size.y / 2f, size.z / 2f + 0.04f), new Vector3(0.05f, size.y - 0.4f, 0.06f), DarkSteel);
            Block(r, new Vector3(0f, size.y + 0.02f, 0f), new Vector3(size.x - 0.1f, 0.04f, size.z - 0.1f), colour * 0.85f);
            Solid(r, new Vector3(0f, size.y / 2f, 0f), size);
            return r;
        }

        public static Transform TireStack(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "Tires", pos, yaw);
            Mesh prism = LowPoly.Prism(10);
            for (int i = 0; i < 4; i++)
            {
                Piece(r, prism, new Vector3((i % 2) * 0.05f, 0.15f + i * 0.3f, 0f), new Vector3(0.95f, 0.28f, 0.95f), Rubber);
                Piece(r, prism, new Vector3((i % 2) * 0.05f, 0.15f + i * 0.3f + 0.15f, 0f), new Vector3(0.45f, 0.02f, 0.45f), Oil);
            }
            Solid(r, new Vector3(0f, 0.6f, 0f), new Vector3(0.95f, 1.2f, 0.95f));
            return r;
        }

        /// <summary>Three layers of I-beams, 1.2 m tall in total.</summary>
        public static Transform GirderStack(Transform parent, Vector3 pos, float yaw, float length = 6f)
        {
            Transform r = Root(parent, "Girders", pos, yaw);
            for (int layer = 0; layer < 3; layer++)
            for (int i = 0; i < 3 - layer; i++)
            {
                float x = (i - (2 - layer) * 0.5f) * 0.55f;
                float y = layer * 0.4f;
                float len = length - layer * 0.8f;
                Block(r, new Vector3(x, y + 0.03f, 0f), new Vector3(0.4f, 0.06f, len), Rust);
                Block(r, new Vector3(x, y + 0.2f, 0f), new Vector3(0.08f, 0.32f, len), Rust);
                Block(r, new Vector3(x, y + 0.37f, 0f), new Vector3(0.4f, 0.06f, len), RustDark);
            }
            Solid(r, new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, length));
            return r;
        }

        public static Transform WreckedTruck(Transform parent, Vector3 pos, float yaw, Color paint)
        {
            Transform r = Root(parent, "Wreck", pos, yaw);
            Mesh wheel = LowPoly.Prism(10);
            Block(r, new Vector3(0f, 0.75f, 0f), new Vector3(2.2f, 0.7f, 5f), paint);                    // chassis
            Block(r, new Vector3(0f, 1.55f, 1.4f), new Vector3(2.0f, 1.2f, 1.8f), paint * 0.9f);          // cab
            Block(r, new Vector3(0f, 1.7f, 2.32f), new Vector3(1.7f, 0.6f, 0.05f), new Color(0.15f, 0.2f, 0.22f)); // windscreen
            Block(r, new Vector3(0f, 1.25f, -1.2f), new Vector3(2.1f, 0.3f, 2.4f), paint * 0.75f);        // flatbed rail
            Block(r, new Vector3(0.6f, 1.15f, 2.5f), new Vector3(0.3f, 0.15f, 0.05f), new Color(1f, 0.85f, 0.5f)); // dead headlight
            foreach (float sx in new[] { -1.15f, 1.15f })
            foreach (float sz in new[] { -1.6f, 1.6f })
                Piece(r, wheel, new Vector3(sx, 0.45f, sz), new Vector3(0.9f, 0.3f, 0.9f), Rubber, new Vector3(0f, 0f, 90f));
            Solid(r, new Vector3(0f, 0.65f, 0f), new Vector3(2.5f, 1.3f, 5f));
            Solid(r, new Vector3(0f, 1.55f, 1.4f), new Vector3(2.0f, 1.2f, 1.8f));
            return r;
        }

        /// <summary>A sodium street lamp: a landmark and a pool of light at night.</summary>
        public static Transform LampPost(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "Lamp", pos, yaw);
            Mesh pole = LowPoly.Prism(6);
            Piece(r, pole, new Vector3(0f, 2.25f, 0f), new Vector3(0.18f, 4.5f, 0.18f), DarkSteel);
            Block(r, new Vector3(0f, 4.45f, 0.5f), new Vector3(0.12f, 0.12f, 1.1f), DarkSteel);
            Block(r, new Vector3(0f, 4.35f, 1.0f), new Vector3(0.4f, 0.12f, 0.5f), new Color(1f, 0.6f, 0.2f), default, true);
            var go = new GameObject("LampLight");
            go.transform.SetParent(r, false);
            go.transform.localPosition = new Vector3(0f, 4.1f, 1.0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.range = 15f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            Solid(r, new Vector3(0f, 2.25f, 0f), new Vector3(0.25f, 4.5f, 0.25f));
            return r;
        }

        /// <summary>A boulder. Collision is an upright box slightly inside the rock.</summary>
        public static Transform Boulder(Transform parent, Vector3 pos, Vector3 size, int seed, bool solid = true)
        {
            Transform r = Root(parent, "Boulder", pos, seed * 37f % 360f);
            Piece(r, LowPoly.Rock(seed), new Vector3(0f, size.y / 2f, 0f), size, RockColour * (0.85f + (seed % 5) * 0.06f));
            if (solid) Solid(r, new Vector3(0f, size.y / 2f, 0f), new Vector3(size.x * 0.8f, size.y, size.z * 0.8f));
            return r;
        }

        /// <summary>A flat decal-like patch on the ground (oil stain, dust). No collision.</summary>
        public static void GroundPatch(Transform parent, Vector3 pos, float size, Color colour, float yaw)
        {
            Piece(parent, LowPoly.Prism(7), pos + Vector3.up * 0.01f, new Vector3(size, 0.02f, size * 0.7f), colour, new Vector3(0f, yaw, 0f));
        }
    }
}
