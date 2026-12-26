using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// Code-built placeholder for the company buggy (no Blender art yet). Origin = chassis underside, +z forward.
    /// Mustard body, cream trim, walnut bed rails, dark roll cage. Collision: the chassis box, the bed floor and four low rails.
    /// </summary>
    public static class BuggyPlaceholderModel
    {
        private static readonly Color Mustard = new Color(0.784f, 0.588f, 0.18f);
        private static readonly Color Cream = new Color(0.89f, 0.827f, 0.69f);
        private static readonly Color Walnut = new Color(0.353f, 0.227f, 0.141f);
        private static readonly Color Cage = new Color(0.16f, 0.16f, 0.17f);
        private static readonly Color Seat = new Color(0.43f, 0.416f, 0.227f);

        public static void Build(Transform root, out Vector3[] anchors, out Transform[] pivots, out Transform[] spins, List<Buggy.Seat> seats)
        {
            using var surface = PropKit.Use(Surface.Painted);

            // ---- Chassis and bed (body parts first, then collision) ----
            PropKit.Block(root, new Vector3(0f, 0.3f, 1.1f), new Vector3(1.9f, 0.6f, 3.6f), Mustard);                   // cab/chassis
            PropKit.Block(root, new Vector3(0f, 0.45f, 1.1f), new Vector3(1.92f, 0.07f, 3.62f), Cream);                  // trim stripe
            PropKit.Block(root, new Vector3(0f, 0.725f, 2.4f), new Vector3(1.7f, 0.25f, 1.0f), Mustard);                 // hood
            PropKit.Block(root, new Vector3(0f, 0.78f, 1.8f), new Vector3(1.7f, 0.35f, 0.2f), Mustard * 0.8f);           // dash
            PropKit.Block(root, new Vector3(0f, 0.22f, 2.97f), new Vector3(1.96f, 0.22f, 0.16f), Cage);                  // front bumper
            PropKit.Block(root, new Vector3(0f, 0.3f, -1.7f), new Vector3(1.7f, 0.6f, 2.0f), PropKit.Steel);             // bed floor block
            PropKit.Block(root, new Vector3(0f, 0.12f, -2.75f), new Vector3(1.96f, 0.2f, 0.12f), Cage);                  // rear bumper

            // Bed rails (walnut). The two end rails sit between the side rails so nothing overlaps.
            PropKit.Block(root, new Vector3(-0.81f, 0.75f, -1.7f), new Vector3(0.08f, 0.3f, 2.0f), Walnut);
            PropKit.Block(root, new Vector3(0.81f, 0.75f, -1.7f), new Vector3(0.08f, 0.3f, 2.0f), Walnut);
            PropKit.Block(root, new Vector3(0f, 0.75f, -2.66f), new Vector3(1.54f, 0.3f, 0.08f), Walnut);
            PropKit.Block(root, new Vector3(0f, 0.85f, -0.74f), new Vector3(1.54f, 0.5f, 0.08f), Walnut);

            // Seats: two in front, a bench behind (cushion and backrest).
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                PropKit.Block(root, new Vector3(x, 0.66f, 1.0f), new Vector3(0.6f, 0.12f, 0.56f), Seat);
                PropKit.Block(root, new Vector3(x, 0.98f, 0.7f), new Vector3(0.6f, 0.52f, 0.1f), Seat);
                PropKit.Block(root, new Vector3(x, 0.66f, -0.15f), new Vector3(0.6f, 0.12f, 0.56f), Seat);
                PropKit.Block(root, new Vector3(x, 0.98f, -0.45f), new Vector3(0.6f, 0.52f, 0.1f), Seat);
            }
            // Steering wheel.
            Transform wheel = PropKit.Root(root, "SteeringWheel", new Vector3(-0.45f, 0.98f, 1.52f));
            wheel.localRotation = Quaternion.Euler(-55f, 0f, 0f);
            PropKit.Block(wheel, new Vector3(0f, 0f, 0.15f), new Vector3(0.32f, 0.03f, 0.03f), Cage);
            PropKit.Block(wheel, new Vector3(0f, 0f, -0.15f), new Vector3(0.32f, 0.03f, 0.03f), Cage);
            PropKit.Block(wheel, new Vector3(0.15f, 0f, 0f), new Vector3(0.03f, 0.03f, 0.27f), Cage);
            PropKit.Block(wheel, new Vector3(-0.15f, 0f, 0f), new Vector3(0.03f, 0.03f, 0.27f), Cage);

            // Roll cage: a hoop behind the bench, a windscreen frame in front, roof rails between them.
            foreach (float z in new[] { -0.6f, 1.7f })
            {
                PropKit.Block(root, new Vector3(-0.9f, 1.175f, z), new Vector3(0.06f, 1.15f, 0.06f), Cage);
                PropKit.Block(root, new Vector3(0.9f, 1.175f, z), new Vector3(0.06f, 1.15f, 0.06f), Cage);
                PropKit.Block(root, new Vector3(0f, 1.78f, z), new Vector3(1.74f, 0.06f, 0.06f), Cage);
            }
            PropKit.Block(root, new Vector3(-0.9f, 1.78f, 0.55f), new Vector3(0.06f, 0.06f, 2.34f), Cage);
            PropKit.Block(root, new Vector3(0.9f, 1.78f, 0.55f), new Vector3(0.06f, 0.06f, 2.34f), Cage);

            // Lights.
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                MakeBall(root, new Vector3(x, 0.62f, 2.93f), 0.28f, Cream, true);
                PropKit.Block(root, new Vector3(x, 0.42f, -2.8f), new Vector3(0.22f, 0.1f, 0.04f), new Color(0.8f, 0.1f, 0.08f), default, true);
            }

            // ---- Collision ----
            AddBox(root, "ChassisCollider", new Vector3(0f, 0.3f, 1.1f), new Vector3(1.9f, 0.6f, 3.6f));
            AddBox(root, "BedFloorCollider", new Vector3(0f, 0.3f, -1.7f), new Vector3(1.7f, 0.6f, 2.0f));
            AddBox(root, "RailLeft", new Vector3(-0.81f, 0.75f, -1.7f), new Vector3(0.08f, 0.3f, 2.0f));
            AddBox(root, "RailRight", new Vector3(0.81f, 0.75f, -1.7f), new Vector3(0.08f, 0.3f, 2.0f));
            AddBox(root, "RailRear", new Vector3(0f, 0.75f, -2.66f), new Vector3(1.54f, 0.3f, 0.08f));
            AddBox(root, "RailFront", new Vector3(0f, 0.85f, -0.74f), new Vector3(1.54f, 0.5f, 0.08f));

            // ---- Wheels: two front (steer), two rear. Order: front-left, front-right, rear-left, rear-right. ----
            anchors = new[]
            {
                new Vector3(-1.15f, 0.39f, 2.0f), new Vector3(1.15f, 0.39f, 2.0f),
                new Vector3(-1.15f, 0.39f, -1.5f), new Vector3(1.15f, 0.39f, -1.5f)
            };
            pivots = new Transform[4];
            spins = new Transform[4];
            Mesh tyre = LowPoly.Prism(12), hub = LowPoly.Prism(8);
            for (int i = 0; i < 4; i++)
            {
                pivots[i] = new GameObject("WheelPivot" + i).transform;
                pivots[i].SetParent(root, false);
                pivots[i].localPosition = anchors[i] + Vector3.down * 0.46f + Vector3.up * 0.07f;
                spins[i] = new GameObject("WheelSpin").transform;
                spins[i].SetParent(pivots[i], false);
                PropKit.Piece(spins[i], tyre, Vector3.zero, new Vector3(0.9f, 0.4f, 0.9f), PropKit.Rubber, new Vector3(0f, 0f, 90f));
                PropKit.Piece(spins[i], hub, Vector3.zero, new Vector3(0.5f, 0.42f, 0.5f), PropKit.Steel, new Vector3(0f, 0f, 90f));
                PropKit.Block(spins[i], Vector3.zero, new Vector3(0.46f, 0.58f, 0.07f), Cream); // the spokes cross: one stands 1 cm proud, or they flicker
                PropKit.Block(spins[i], Vector3.zero, new Vector3(0.44f, 0.07f, 0.58f), Cream);
            }

            // ---- Seats: hip point (the player's origin sits here; eye is EyeAbove higher) ----
            seats.Add(MakeSeat(root, "Driver", new Vector3(-0.45f, 0.8f, 1.0f), 0.62f, true, false));
            seats.Add(MakeSeat(root, "Passenger", new Vector3(0.45f, 0.8f, 1.0f), 0.62f, false, false));
            seats.Add(MakeSeat(root, "Rear left", new Vector3(-0.45f, 0.8f, -0.15f), 0.62f, false, false));
            seats.Add(MakeSeat(root, "Rear right", new Vector3(0.45f, 0.8f, -0.15f), 0.62f, false, false));
            seats.Add(MakeSeat(root, "Bed", new Vector3(0f, 0.6f, -1.7f), 1.62f, false, true)); // stand on the bed
        }

        /// <summary>How much the Bed Rails upgrade raises the side, rear and front rails (metres).</summary>
        public static float RailRaise = 0.3f;

        /// <summary>
        /// The Bed Rails upgrade: taller sides, tail and front. Looks only: what holds the cargo is the strapping
        /// (BuggyBed.Lash), and a taller collider would stop a carried body from going in.
        /// </summary>
        public static GameObject BuildBedRails(Transform root)
        {
            using var surface = PropKit.Use(Surface.Painted);
            var go = new GameObject("BedRailsUpper");
            go.transform.SetParent(root, false);
            var brass = new Color(0.79f, 0.6f, 0.2f);
            void Rail(float x, float z, float width, float length, float bottom)
            {
                const float Gap = 0.04f, Bar = 0.02f;
                float top = bottom + RailRaise;
                // A walnut plank above a narrow gap, with a brass capping strip.
                PropKit.Block(go.transform, new Vector3(x, (bottom + Gap + top - Bar) / 2f, z), new Vector3(width, top - Bar - bottom - Gap, length), Walnut);
                PropKit.Block(go.transform, new Vector3(x, top - Bar / 2f, z), new Vector3(width + 0.01f, Bar, length + 0.01f), brass);
                for (int end = -1; end <= 1; end += 2)
                {
                    float ex = width > length ? end * (width / 2f - 0.05f) : 0f, ez = width > length ? 0f : end * (length / 2f - 0.05f);
                    PropKit.Block(go.transform, new Vector3(x + ex, bottom + Gap / 2f, z + ez), new Vector3(0.05f, Gap, 0.05f), Cage);
                }
            }
            Rail(-0.81f, -1.7f, 0.08f, 2.0f, 0.9f);
            Rail(0.81f, -1.7f, 0.08f, 2.0f, 0.9f);
            Rail(0f, -2.66f, 1.54f, 0.08f, 0.9f);
            Rail(0f, -0.74f, 1.54f, 0.08f, 1.1f);
            return go;
        }

        private static Buggy.Seat MakeSeat(Transform root, string name, Vector3 local, float eyeAbove, bool driver, bool gunner)
        {
            var point = new GameObject("Seat_" + name).transform;
            point.SetParent(root, false);
            point.localPosition = local;
            return new Buggy.Seat { Name = name, Point = point, Driver = driver, Gunner = gunner, EyeAbove = eyeAbove };
        }

        private static void AddBox(Transform root, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        private static void MakeBall(Transform parent, Vector3 pos, float diameter, Color colour, bool glow)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Headlight";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<Renderer>().sharedMaterial = PropKit.Mat(colour, glow);
        }
    }
}
