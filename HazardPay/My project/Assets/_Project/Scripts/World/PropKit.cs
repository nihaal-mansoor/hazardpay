using System.Collections.Generic;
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

        // ---------- Surfaces: what the next pieces are made of (metal, wood, rock...) ----------

        private static Surface current = Surface.Grime;
        public static Surface CurrentSurface => current;

        public readonly struct SurfaceScope : System.IDisposable
        {
            private readonly Surface previous;
            public SurfaceScope(Surface previous) => this.previous = previous;
            public void Dispose() => current = previous;
        }

        /// <summary>Everything built until the scope ends uses this surface: <c>using var s = PropKit.Use(Surface.Metal);</c></summary>
        public static SurfaceScope Use(Surface surface)
        {
            var scope = new SurfaceScope(current);
            current = surface;
            return scope;
        }

        public static Material Mat(Color colour, bool glow) => glow ? Pal.Get(colour, true) : Pal.Get(colour, current);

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
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(colour, glow);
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
            go.GetComponent<Renderer>().sharedMaterial = Mat(colour, glow);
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
            using var surface = Use(Surface.Painted);
            Mesh prism = LowPoly.Prism(8);
            Piece(r, prism, new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.7f), colour);
            Piece(r, prism, new Vector3(0f, 0.3f, 0f), new Vector3(0.714f, 0.06f, 0.714f), colour * 0.7f); // narrower than the 0.72 m cluster spacing
            Piece(r, prism, new Vector3(0f, 0.8f, 0f), new Vector3(0.714f, 0.06f, 0.714f), colour * 0.7f);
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
            using var surface = Use(Surface.Wood);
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
            using var surface = Use(Surface.Metal);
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
            using var surface = Use(Surface.Grime);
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
            using var surface = Use(Surface.Metal);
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
            using var surface = Use(Surface.Painted);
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
            using var surface = Use(Surface.Metal);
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
            using var surface = Use(Surface.Rock);
            Piece(r, LowPoly.Rock(seed), new Vector3(0f, size.y / 2f, 0f), size, RockColour * (0.85f + (seed % 5) * 0.06f));
            if (solid) Solid(r, new Vector3(0f, size.y / 2f, 0f), new Vector3(size.x * 0.8f, size.y, size.z * 0.8f));
            return r;
        }

        // ---------- Dross set (docs/art/CREATURES.md, "Dross props") ----------

        /// <summary>A Tallow &amp; Sons supply pod: an upright drop capsule with the orange brand band, on three feet.</summary>
        public static Transform SupplyPod(Transform parent, Vector3 pos, float yaw, bool open = false)
        {
            Transform r = Root(parent, "SupplyPod", pos, yaw);
            if (FromModel(r, open ? "supply_pod_open" : "supply_pod")) return r;
            using var surface = Use(Surface.Painted);
            Mesh body = LowPoly.Prism(8);
            Piece(r, body, new Vector3(0f, 1.05f, 0f), new Vector3(1.35f, 1.7f, 1.35f), new Color(0.82f, 0.8f, 0.74f));
            Piece(r, LowPoly.Dome(8, 2), new Vector3(0f, 1.9f, 0f), new Vector3(1.35f, 0.7f, 1.35f), CompanyOrange);
            Piece(r, body, new Vector3(0f, 1.3f, 0f), new Vector3(1.39f, 0.22f, 1.39f), CompanyOrange);
            Piece(r, body, new Vector3(0f, 0.32f, 0f), new Vector3(1.39f, 0.16f, 1.39f), HazardYellow);
            Piece(r, LowPoly.Prism(12), new Vector3(0f, 0.95f, 0.67f), new Vector3(0.42f, 0.03f, 0.42f), Color.white, new Vector3(90f, 0f, 0f)); // logo disc
            Piece(r, LowPoly.Prism(12), new Vector3(0f, 0.95f, 0.69f), new Vector3(0.24f, 0.03f, 0.24f), CompanyOrange, new Vector3(90f, 0f, 0f));
            if (open)
                Block(r, new Vector3(0.62f, 1.0f, 0.42f), new Vector3(0.06f, 1.0f, 0.6f), new Color(0.75f, 0.73f, 0.68f), new Vector3(0f, -55f, 0f)); // hatch
            Mesh leg = LowPoly.Limb(5, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Piece(r, leg, dir * 0.5f + Vector3.up * 0.6f, new Vector3(0.12f, 0.85f, 0.12f), DarkSteel,
                    (Quaternion.LookRotation(dir) * Quaternion.Euler(135f, 0f, 0f)).eulerAngles);
            }
            Solid(r, new Vector3(0f, 1.1f, 0f), new Vector3(1.4f, 2.2f, 1.4f));
            return r;
        }

        /// <summary>A rendering vat: where the loot ends up. Big tank on legs, pipe, ladder, orange band.</summary>
        public static Transform RenderVat(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "RenderVat", pos, yaw);
            if (FromModel(r, "render_vat")) return r;
            using var surface = Use(Surface.Metal);
            Mesh tank = LowPoly.Prism(12);
            Piece(r, tank, new Vector3(0f, 2.2f, 0f), new Vector3(3.2f, 3.2f, 3.2f), Steel * 0.9f);
            Piece(r, LowPoly.Dome(12, 2), new Vector3(0f, 3.8f, 0f), new Vector3(3.2f, 1.1f, 3.2f), Steel * 0.8f);
            Piece(r, tank, new Vector3(0f, 2.9f, 0f), new Vector3(3.25f, 0.35f, 3.25f), CompanyOrange);
            Piece(r, tank, new Vector3(0f, 1.6f, 0f), new Vector3(3.24f, 0.4f, 3.24f), Rust); // rust bloom
            Piece(r, tank, new Vector3(0f, 0.3f, 0f), new Vector3(2.6f, 0.6f, 2.6f), DarkSteel); // plinth (no gap underneath)
            Mesh pipe = LowPoly.Prism(8);
            Piece(r, pipe, new Vector3(1.9f, 3.0f, 0f), new Vector3(0.4f, 1.2f, 0.4f), DarkSteel, new Vector3(0f, 0f, 90f));
            Piece(r, pipe, new Vector3(2.5f, 2.0f, 0f), new Vector3(0.4f, 2.4f, 0.4f), DarkSteel);
            for (int i = 0; i < 9; i++) Block(r, new Vector3(-1.66f, 0.8f + i * 0.35f, 0f), new Vector3(0.06f, 0.04f, 0.6f), DarkSteel); // ladder rungs
            Block(r, new Vector3(-1.68f, 2.2f, 0.3f), new Vector3(0.05f, 3.0f, 0.05f), DarkSteel);
            Block(r, new Vector3(-1.68f, 2.2f, -0.3f), new Vector3(0.05f, 3.0f, 0.05f), DarkSteel);
            Solid(r, new Vector3(0f, 2.15f, 0f), new Vector3(3.2f, 4.3f, 3.2f));
            Solid(r, new Vector3(2.2f, 1.6f, 0f), new Vector3(1.2f, 3.2f, 0.5f)); // flush with the tank: no gap to wedge into
            return r;
        }

        /// <summary>A huge creature skull half sunk in the dust, jaw open. Collision is one upright box.</summary>
        public static Transform Skull(Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            Transform r = Root(parent, "Skull", pos, yaw);
            if (FromModel(r, "skull", scale)) return r;
            using var surface = Use(Surface.Bone);
            float s = scale;
            Piece(r, LowPoly.Blob(9, 5, 0.08f, 11), new Vector3(0f, 0.9f, 0f) * s, new Vector3(2.2f, 1.8f, 2.6f) * s, Bone);
            Piece(r, LowPoly.Blob(7, 4), new Vector3(0f, 0.5f, 1.4f) * s, new Vector3(1.6f, 0.9f, 1.4f) * s, Bone * 0.95f);    // snout
            Piece(r, LowPoly.Blob(6, 3), new Vector3(-0.55f, 1.15f, 0.95f) * s, new Vector3(0.55f, 0.5f, 0.4f) * s, Oil);       // eye sockets
            Piece(r, LowPoly.Blob(6, 3), new Vector3(0.55f, 1.15f, 0.95f) * s, new Vector3(0.55f, 0.5f, 0.4f) * s, Oil);
            Mesh tooth = LowPoly.Limb(4, 0f);
            foreach (float x in new[] { -0.55f, -0.2f, 0.2f, 0.55f })
                Piece(r, tooth, new Vector3(x, 0.25f, 1.95f) * s, new Vector3(0.16f, 0.5f, 0.16f) * s, Bone, new Vector3(180f, 0f, 0f));
            Piece(r, tooth, new Vector3(-1.0f, 1.5f, -0.4f) * s, new Vector3(0.35f, 1.4f, 0.35f) * s, Bone * 0.9f, new Vector3(-40f, 0f, 30f)); // horns
            Piece(r, tooth, new Vector3(1.0f, 1.5f, -0.4f) * s, new Vector3(0.35f, 1.4f, 0.35f) * s, Bone * 0.9f, new Vector3(-40f, 0f, -30f));
            Solid(r, new Vector3(0f, 0.9f, 0.4f) * s, new Vector3(2.2f, 1.8f, 3.4f) * s);
            return r;
        }

        /// <summary>Scattered small bones (visual only: too low to block anything).</summary>
        public static void Bones(Transform parent, Vector3 pos, System.Random rng, int count = 6)
        {
            using var surface = Use(Surface.Bone);
            Mesh bone = LowPoly.Limb(5, 0.7f);
            for (int i = 0; i < count; i++)
            {
                var p = pos + new Vector3((float)rng.NextDouble() * 3f - 1.5f, 0.06f, (float)rng.NextDouble() * 3f - 1.5f);
                Piece(parent, bone, p, new Vector3(0.1f, 0.5f + (float)rng.NextDouble() * 0.4f, 0.1f), Bone * 0.9f,
                    new Vector3(90f, (float)rng.NextDouble() * 360f, 0f));
            }
        }

        /// <summary>A floodlight mast: a white pool of light at night, visible from far away.</summary>
        public static Transform FloodlightTower(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "Floodlight", pos, yaw);
            if (FromModel(r, "floodlight_tower"))
            {
                FloodLight(r);
                return r;
            }
            using var surface = Use(Surface.Metal);
            Mesh pole = LowPoly.Prism(4);
            foreach (float x in new[] { -0.3f, 0.3f })
            foreach (float z in new[] { -0.3f, 0.3f })
                Piece(r, pole, new Vector3(x, 3.5f, z), new Vector3(0.1f, 7f, 0.1f), DarkSteel);
            for (int i = 1; i < 7; i++) Block(r, new Vector3(0f, i, 0f), new Vector3(0.66f, 0.05f, 0.66f), DarkSteel);
            Block(r, new Vector3(0f, 7.1f, 0f), new Vector3(1.6f, 0.15f, 0.5f), DarkSteel);
            foreach (float x in new[] { -0.5f, 0f, 0.5f })
            {
                Block(r, new Vector3(x, 7.4f, 0.1f), new Vector3(0.42f, 0.42f, 0.3f), DarkSteel, new Vector3(25f, 0f, 0f));
                Block(r, new Vector3(x, 7.36f, 0.26f), new Vector3(0.34f, 0.34f, 0.04f), new Color(1f, 0.96f, 0.85f), new Vector3(25f, 0f, 0f), true);
            }
            Block(r, new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.6f, 1.2f), Steel * 0.7f); // ballast
            FloodLight(r);
            Solid(r, new Vector3(0f, 3.6f, 0f), new Vector3(1.2f, 7.2f, 1.2f));
            return r;
        }

        private static void FloodLight(Transform r)
        {
            var go = new GameObject("FloodLight");
            go.transform.SetParent(r, false);
            go.transform.localPosition = new Vector3(0f, 7.2f, 0.4f);
            go.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.95f, 0.85f);
            light.range = 28f;
            light.spotAngle = 75f;
            light.intensity = 6f;
            light.shadows = LightShadows.None;
        }

        /// <summary>
        /// Uses the Blender model (batch 1/2, Core/Models) for this prop when it is in the library: it goes under the
        /// prop's root with its own collision boxes. False if there's no such model (the code-built version is used).
        /// </summary>
        private static bool FromModel(Transform root, string name, float scale = 1f)
        {
            if (!Models.Has(name)) return false;
            Transform m = Models.Spawn(name, root, Vector3.zero, 0f);
            if (m == null) return false;
            if (!Mathf.Approximately(scale, 1f)) m.localScale = Vector3.one * scale;
            return true;
        }

        /// <summary>A corporate warning sign on a post. The board is out of reach above head height.</summary>
        public static Transform HazardSign(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "HazardSign", pos, yaw);
            if (FromModel(r, "hazard_sign")) return r;
            using var surface = Use(Surface.Painted);
            Piece(r, LowPoly.Prism(6), new Vector3(0f, 1.2f, 0f), new Vector3(0.12f, 2.4f, 0.12f), DarkSteel);
            Block(r, new Vector3(0f, 2.3f, 0.07f), new Vector3(1.3f, 0.9f, 0.05f), HazardYellow);
            Block(r, new Vector3(0f, 2.3f, 0.1f), new Vector3(0.5f, 0.5f, 0.02f), Oil, new Vector3(0f, 0f, 45f)); // warning diamond
            Block(r, new Vector3(0f, 2.3f, 0.11f), new Vector3(0.08f, 0.28f, 0.02f), HazardYellow);
            Block(r, new Vector3(0f, 1.78f, 0.07f), new Vector3(1.3f, 0.14f, 0.05f), CompanyOrange);
            Solid(r, new Vector3(0f, 1.2f, 0f), new Vector3(0.3f, 2.4f, 0.3f));
            return r;
        }

        /// <summary>A striped concrete barrier, 1.1 m tall (an obstacle, never a stumble).</summary>
        public static Transform Barrier(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "Barrier", pos, yaw);
            if (FromModel(r, "concrete_barrier")) return r;
            using var surface = Use(Surface.Grime);
            Block(r, new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 1.1f, 0.6f), new Color(0.62f, 0.6f, 0.56f));
            Block(r, new Vector3(0f, 0.2f, 0f), new Vector3(2.16f, 0.4f, 0.75f), new Color(0.55f, 0.53f, 0.5f)); // inside the ends: flush barriers never overlap
            for (int i = 0; i < 4; i++)
                Block(r, new Vector3(-0.82f + i * 0.55f, 0.8f, 0f), new Vector3(0.26f, 0.3f, 0.62f), i % 2 == 0 ? CompanyOrange : Color.white, new Vector3(0f, 0f, 35f));
            Solid(r, new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 1.1f, 0.75f));
            return r;
        }

        /// <summary>A wooden cable drum lying on its side.</summary>
        public static Transform CableSpool(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "CableSpool", pos, yaw);
            if (FromModel(r, "cable_spool")) return r;
            using var surface = Use(Surface.Wood);
            Mesh disc = LowPoly.Prism(10);
            Piece(r, disc, new Vector3(-0.42f, 0.7f, 0f), new Vector3(1.4f, 0.1f, 1.4f), Wood, new Vector3(0f, 0f, 90f));
            Piece(r, disc, new Vector3(0.42f, 0.7f, 0f), new Vector3(1.4f, 0.1f, 1.4f), Wood, new Vector3(0f, 0f, 90f));
            Piece(r, disc, new Vector3(0f, 0.7f, 0f), new Vector3(1.05f, 0.75f, 1.05f), new Color(0.15f, 0.15f, 0.16f), new Vector3(0f, 0f, 90f));
            Solid(r, new Vector3(0f, 0.7f, 0f), new Vector3(0.95f, 1.4f, 1.4f));
            return r;
        }

        /// <summary>A horizontal fuel tank on saddles.</summary>
        public static Transform FuelTank(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "FuelTank", pos, yaw);
            if (FromModel(r, "fuel_tank")) return r;
            using var surface = Use(Surface.Painted);
            Mesh tank = LowPoly.Prism(10);
            Piece(r, tank, new Vector3(0f, 0.95f, 0f), new Vector3(1.6f, 4f, 1.6f), FadedTeal, new Vector3(90f, 0f, 0f));
            Piece(r, tank, new Vector3(0f, 0.95f, 0f), new Vector3(1.64f, 0.4f, 1.64f), HazardYellow, new Vector3(90f, 0f, 0f));
            Block(r, new Vector3(0f, 0.3f, 1.3f), new Vector3(1.5f, 0.6f, 0.3f), DarkSteel);
            Block(r, new Vector3(0f, 0.3f, -1.3f), new Vector3(1.5f, 0.6f, 0.3f), DarkSteel);
            Piece(r, LowPoly.Prism(6), new Vector3(0f, 1.85f, 0.8f), new Vector3(0.3f, 0.3f, 0.3f), DarkSteel);
            Solid(r, new Vector3(0f, 0.9f, 0f), new Vector3(1.6f, 1.8f, 4.1f));
            return r;
        }

        /// <summary>
        /// A crashed contractor ship (an older model of ours), nose buried in the dust. The previous crew.
        /// Hull pieces are tilted for the look, but the collision is upright boxes (no-stuck rules).
        /// </summary>
        public static Transform ShipWreck(Transform parent, Vector3 pos, float yaw)
        {
            Transform r = Root(parent, "ShipWreck", pos, yaw);
            if (FromModel(r, "ship_wreck")) return r;
            using var surface = Use(Surface.Metal);
            Color hull = new Color(0.46f, 0.47f, 0.5f);
            Block(r, new Vector3(0f, 1.9f, 0f), new Vector3(9f, 3.6f, 12f), hull, new Vector3(-6f, 0f, 4f));
            Block(r, new Vector3(0f, 3.85f, -0.3f), new Vector3(9.2f, 0.3f, 12.2f), hull * 0.8f, new Vector3(-6f, 0f, 4f));      // roof
            Block(r, new Vector3(0f, 2.9f, -0.4f), new Vector3(9.1f, 0.35f, 12.1f), CompanyOrange * 0.75f, new Vector3(-6f, 0f, 4f)); // faded band
            Block(r, new Vector3(0.3f, 1.2f, 6.5f), new Vector3(7.5f, 2.4f, 2f), hull * 0.75f, new Vector3(18f, 0f, 3f));   // crumpled nose, half buried
            Block(r, new Vector3(-2.5f, 2.6f, -5.8f), new Vector3(2.2f, 2.2f, 1.2f), DarkSteel);                             // engine
            Block(r, new Vector3(2.5f, 2.4f, -5.8f), new Vector3(2.2f, 2.2f, 1.2f), DarkSteel);
            Block(r, new Vector3(-2.5f, 2.6f, -6.45f), new Vector3(1.6f, 1.6f, 0.1f), Oil);                                  // burnt nozzles
            Block(r, new Vector3(2.5f, 2.4f, -6.45f), new Vector3(1.6f, 1.6f, 0.1f), Oil);
            Block(r, new Vector3(4.6f, 1.5f, 1.5f), new Vector3(0.1f, 2.6f, 2.8f), Oil);                                     // torn-open side door
            Block(r, new Vector3(5.6f, 0.08f, 2.4f), new Vector3(2.6f, 0.14f, 2.9f), hull * 0.85f, new Vector3(0f, 25f, 0f));   // door panel on the ground
            Piece(r, LowPoly.Limb(5, 0.5f), new Vector3(-3.4f, 4f, 2f), new Vector3(0.15f, 2.2f, 0.15f), DarkSteel, new Vector3(0f, 0f, 35f)); // bent antenna
            Solid(r, new Vector3(0f, 2f, -0.5f), new Vector3(9f, 4f, 11f));
            Solid(r, new Vector3(0.3f, 1.25f, 6.2f), new Vector3(7.5f, 2.5f, 2.6f));
            return r;
        }

        /// <summary>
        /// A flat stain or dusty patch on the ground (visual only). Painted into the ground mask (no geometry, so patches
        /// can overlap each other and the roads without flicker): dark colours go to the stain channel, light ones to dust.
        /// </summary>
        public static void GroundPatch(Transform parent, Vector3 pos, float size, Color colour, float yaw)
        {
            Vector3 world = parent != null ? parent.TransformPoint(pos) : pos;
            float lum = colour.r * 0.3f + colour.g * 0.59f + colour.b * 0.11f;
            Core.GroundMask.Ellipse(world.x, world.z, size * 0.5f, size * 0.35f, yaw, Mathf.Max(0.5f, size * 0.3f), lum < 0.25f ? 1 : 3);
        }
    }
}
