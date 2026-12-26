using System.Collections.Generic;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Bloomfen's flora (Region 2; its pools, islets and landmarks are in WorldBuilder.Bloomfen.Places.cs): giant flower stalks with nodding heads, smaller bell flowers and teal reed tufts.
    /// Code-built placeholders in the Moebius style (flat colour, big simple shapes); the art pass replaces the models.
    /// Same rules as The Flats: one upright collider per big plant, flush on flat ground, clear of tracks and the passes.
    /// </summary>
    public static partial class WorldBuilder
    {
        private static void BuildBloomfenFlora(Transform root, Region region, FloraKit kit)
        {
            BuildBloomfenPlaces(root, region);
            var rng = new System.Random(4000 + region.Id);
            Material stalk, stalkDark, petalA, petalB, petalC, heart, bell, reedA, reedB;
            using (PropKit.Use(Surface.Organic))
            {
                stalk = pal.Get(new Color(0.30f, 0.55f, 0.46f), Surface.Organic);
                stalkDark = pal.Get(new Color(0.22f, 0.42f, 0.40f), Surface.Organic);
                petalA = pal.Get(new Color(0.46f, 0.36f, 0.70f), Surface.Organic);   // #6B5BA8 family
                petalB = pal.Get(new Color(0.90f, 0.55f, 0.58f), Surface.Organic);   // coral
                petalC = pal.Get(new Color(0.70f, 0.82f, 0.92f), Surface.Organic);   // pale blue
                heart = pal.Get(new Color(0.96f, 0.85f, 0.45f), Surface.Organic);    // yellow centre
                bell = pal.Get(new Color(0.55f, 0.80f, 0.74f), Surface.Organic);
            }
            reedA = pal.Get(new Color(0.28f, 0.58f, 0.52f), Surface.Clean);
            reedB = pal.Get(new Color(0.55f, 0.74f, 0.60f), Surface.Clean);
            foreach (Material m in new[] { stalk, stalkDark, petalA, petalB, petalC, heart, bell, reedA, reedB }) m.enableInstancing = true;

            Mesh ball = LowPoly.Blob(7, 4, 0.1f, 5);
            Mesh petal = LowPoly.Blob(6, 3, 0.05f, 9);
            Mesh stem = LowPoly.Limb(6, 0.55f);
            var placed = new List<Vector2>();
            bool Spaced(float x, float z, float spacing)
            {
                foreach (Vector2 q in placed) if ((q - new Vector2(x, z)).sqrMagnitude < spacing * spacing) return false;
                return true;
            }
            Vector2 RandomIn(float margin)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - margin);
                return region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            }

            // Giant flower stalks: 4.5-9 m, a nodding head of five petals round a bright heart. One upright capsule each.
            Transform stalkGroup = Group("Stalks", root);
            int stalks = 0;
            for (int attempt = 0; attempt < 900 && stalks < kit.Fins; attempt++)
            {
                Vector2 p = RandomIn(12f);
                float height = 4.5f + (float)rng.NextDouble() * 4.5f, radius = 0.32f + (float)rng.NextDouble() * 0.18f;
                if (NearReservedArea(p.x, p.y, 3f) || !ClearOfPlaces(p.x, p.y, 5f) || !Spaced(p.x, p.y, 12f)) continue;
                placed.Add(p);
                var go = new GameObject("FlowerStalk");
                go.transform.SetParent(stalkGroup, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                FloraPiece(go.transform, "Stem", stem, Vector3.zero, new Vector3(radius * 2f, height, radius * 2f), rng.NextDouble() < 0.6 ? stalk : stalkDark);
                FloraPiece(go.transform, "Leaf", petal, new Vector3(0.5f, height * 0.3f, 0f), new Vector3(1.6f, 0.18f, 0.7f), stalkDark, new Vector3(0f, 0f, 18f));
                Transform head = new GameObject("Head").transform;
                head.SetParent(go.transform, false);
                head.localPosition = new Vector3(0.35f, height, 0f);
                head.localRotation = Quaternion.Euler(0f, 0f, -22f); // nodding
                float headSize = 1.2f + (float)rng.NextDouble() * 0.9f;
                Material colour = rng.NextDouble() < 0.4 ? petalA : rng.NextDouble() < 0.6 ? petalB : petalC;
                FloraPiece(head, "Petals", Creatures.OldIslandShape.Crown(), Vector3.zero, Vector3.one * headSize * 1.6f, colour);
                FloraPiece(head, "Heart", ball, new Vector3(0f, 0.12f, 0f), Vector3.one * headSize * 0.5f, heart);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = radius * 0.9f;
                cap.height = height;
                cap.center = new Vector3(0f, height / 2f, 0f);
                stalks++; FloraCount++;
            }

            if (stalks > 1) StaticBatchingUtility.Combine(stalkGroup.gameObject);

            // Bell flowers: 1.3-2.2 m, a curved stem with a hanging bell. Upright capsule (taller than 1.1 m, so never a trip ledge).
            int bells = 0;
            for (int attempt = 0; attempt < 1200 && bells < kit.Bulbs; attempt++)
            {
                Vector2 p = RandomIn(10f);
                float height = 1.3f + (float)rng.NextDouble() * 0.9f;
                if (NearReservedArea(p.x, p.y, 1.5f) || !ClearOfPlaces(p.x, p.y, 3f) || !Spaced(p.x, p.y, 5f)) continue;
                placed.Add(p);
                var go = new GameObject("BellFlower");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                float size = 0.6f + (float)rng.NextDouble() * 0.4f;
                Transform sway = Group("Sway", go.transform);
                FloraPiece(sway, "Stem", stem, Vector3.zero, new Vector3(0.14f, height, 0.14f), stalk);
                FloraPiece(sway, "Bell", ball, new Vector3(0.18f, height - size * 0.2f, 0f), new Vector3(size, size * 1.2f, size), rng.NextDouble() < 0.5 ? bell : petalC);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = 0.3f;
                cap.height = height;
                cap.center = new Vector3(0f, height / 2f, 0f);
                SoftPlant.Make(go, sway, cap);
                bells++; FloraCount++;
            }

            // Reed tufts: visual only, anywhere on the ground that is not a track or the pad.
            Transform tufts = Group("Tufts", root);
            int made = 0;
            for (int attempt = 0; attempt < 2000 && made < kit.Tufts; attempt++)
            {
                Vector2 p = RandomIn(6f);
                if (NearRoad(p.x, p.y, 0.6f) || !ClearOfPlaces(p.x, p.y, 0.2f)) continue;
                float y = Land.Height(p.x, p.y);
                if (y > 3f) continue;
                float s = 0.9f + (float)rng.NextDouble() * 1.2f;
                FloraPiece(tufts, "Reed", TuftMesh(), new Vector3(p.x, y - 0.03f, p.y), new Vector3(s, s * 1.3f, s), rng.NextDouble() < 0.6 ? reedA : reedB,
                    new Vector3(0f, (float)rng.NextDouble() * 360f, 0f));
                made++; FloraCount++;
            }
            if (made > 1) StaticBatchingUtility.Combine(tufts.gameObject);
        }
    }
}
