using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>A short line of its footprints on the ground: all anyone finds of it by day. They fade after three minutes.</summary>
    public class StalkerPrints : MonoBehaviour
    {
        public static readonly List<StalkerPrints> All = new List<StalkerPrints>();
        private const float Lasts = 180f, Stride = 1.25f;
        private const int MaxTrails = 6;

        private float bornAt;
        public int Count { get; private set; }

        /// <summary>Lays <paramref name="count"/> prints from a point, walking along <paramref name="yaw"/>. Every machine draws its own.</summary>
        public static StalkerPrints Lay(Vector3 from, float yaw, int count)
        {
            var root = new GameObject("StalkerPrints").AddComponent<StalkerPrints>();
            root.bornAt = Time.time;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Mesh pad = LowPoly.Blob(7, 3);
            var dark = new Color(0.1f, 0.08f, 0.09f);
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 p = from + turn * new Vector3(side * 0.16f, 0f, i * Stride);
                if (!Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.75f || hit.collider.GetComponentInParent<Creature>() != null || hit.collider.GetComponentInParent<Carryable>() != null) continue;
                var print = new GameObject("Print").transform;
                print.SetParent(root.transform, false);
                print.SetPositionAndRotation(hit.point + hit.normal * 0.012f, Quaternion.LookRotation(Vector3.ProjectOnPlane(turn * Vector3.forward, hit.normal), hit.normal));
                // A long narrow sole and three splayed toes.
                PropKit.Piece(print, pad, Vector3.zero, new Vector3(0.15f, 0.012f, 0.44f), dark);
                for (int t = -1; t <= 1; t++)
                    PropKit.Piece(print, pad, new Vector3(t * 0.075f, 0f, 0.29f), new Vector3(0.05f, 0.012f, 0.18f), dark, new Vector3(0f, t * 22f, 0f));
                root.Count++;
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (root.Count == 0)
            {
                Destroy(root.gameObject);
                return null;
            }
            All.Add(root);
            while (All.Count > MaxTrails)
            {
                StalkerPrints old = All[0];
                All.RemoveAt(0);
                if (old != null) Destroy(old.gameObject);
            }
            return root;
        }

        private void Update()
        {
            float left = Lasts - (Time.time - bornAt);
            if (left < 10f) // blown over: they sink into the ground
                foreach (Transform t in transform) t.position += Vector3.down * 0.002f * Time.deltaTime;
            GameManager gm = GameManager.Instance;
            if (left <= 0f || gm == null || gm.State != RunState.Landed) Destroy(gameObject);
        }

        private void OnDestroy() => All.Remove(this);
    }
}
