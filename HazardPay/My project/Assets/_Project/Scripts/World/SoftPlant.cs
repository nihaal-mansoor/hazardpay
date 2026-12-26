using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A plant with a soft stalk. On foot it is solid; the buggy bends it aside instead of stopping dead against it, and it rises
    /// again once the buggy is gone.
    /// </summary>
    public class SoftPlant : MonoBehaviour
    {
        /// <summary>Every soft plant in the world.</summary>
        public static readonly List<SoftPlant> All = new List<SoftPlant>();

        private const float FlatAngle = 84f, DownPerSecond = 9f, UpPerSecond = 0.6f;

        private Transform sway;
        private Collider solid;
        private Vector3 axis = Vector3.right;
        private float wanted, pushedAt = -1f;

        /// <summary>0 upright, 1 flat on the ground.</summary>
        public float Lean { get; private set; }

        /// <summary>Makes a plant soft: <paramref name="sway"/> holds everything that bends, its collider stays upright.</summary>
        public static void Make(GameObject plant, Transform sway, Collider solid)
        {
            var soft = plant.AddComponent<SoftPlant>();
            soft.sway = sway;
            soft.solid = solid;
            soft.enabled = false; // nothing to do until something leans on it
        }

        private void Awake() => All.Add(this);
        private void OnDestroy() => All.Remove(this);

        /// <summary>Said again every physics step by whatever leans on it: which way it gives (level, world) and how far (0-1).</summary>
        public void Push(Vector3 aside, float amount)
        {
            if (Lean < 0.02f) axis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, aside)).normalized;
            wanted = Mathf.Clamp01(amount);
            pushedAt = Time.time;
            if (wanted > 0.15f) solid.enabled = false;
            enabled = true;
        }

        private void Update()
        {
            if (Time.time - pushedAt > 0.1f) wanted = 0f;
            Lean = Mathf.MoveTowards(Lean, wanted, (wanted > Lean ? DownPerSecond : UpPerSecond) * Time.deltaTime);
            sway.localRotation = Quaternion.AngleAxis(Mathf.SmoothStep(0f, FlatAngle, Lean), axis);
            if (wanted > 0f) return;
            if (Lean < 0.3f) solid.enabled = true;
            if (Lean <= 0f) enabled = false;
        }
    }
}
