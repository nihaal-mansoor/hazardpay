using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>A low wave that runs out over the ground from a point, up and down the slopes, and fades to nothing. Drawn only.</summary>
    public class EchoRing : MonoBehaviour
    {
        private const int Segments = 60;
        private const float Crest = 0.55f, Width = 1.1f;

        private Mesh mesh;
        private readonly Vector3[] points = new Vector3[Segments * 3];
        private float range, speed, radius;

        public static void Send(Vector3 from, float range, float speed, Color colour)
        {
            var go = new GameObject("EchoRing");
            go.transform.position = from;
            var ring = go.AddComponent<EchoRing>();
            ring.range = range;
            ring.speed = speed;
            ring.radius = 0.4f;
            ring.mesh = new Mesh { name = "EchoRing" };
            ring.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = ring.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = WorldPalette.Instance.Get(colour, true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.Shape();
            ring.mesh.triangles = Triangles();
            ring.mesh.RecalculateNormals();
        }

        /// <summary>Three points per step: the foot inside, the crest, the foot outside.</summary>
        private static int[] Triangles()
        {
            var t = new int[Segments * 12];
            int n = 0;
            for (int i = 0; i < Segments; i++)
            {
                int a = i * 3, b = (i + 1) % Segments * 3;
                for (int s = 0; s < 2; s++)
                {
                    t[n++] = a + s; t[n++] = a + s + 1; t[n++] = b + s;
                    t[n++] = b + s; t[n++] = a + s + 1; t[n++] = b + s + 1;
                }
            }
            return t;
        }

        private void Update()
        {
            radius += speed * Time.deltaTime;
            if (radius >= range) { Destroy(gameObject); return; }
            Shape();
        }

        private void Shape()
        {
            float left = Mathf.Clamp01((range - radius) / (range * 0.35f)), grown = Mathf.Clamp01(radius / 2f);
            float high = Crest * left * grown, wide = Width * left * grown * 0.5f;
            Vector3 c = transform.position;
            for (int i = 0; i < Segments; i++)
            {
                float a = -i * Mathf.PI * 2f / Segments;
                float x = Mathf.Cos(a), z = Mathf.Sin(a);
                for (int s = 0; s < 3; s++)
                {
                    float r = Mathf.Max(0.05f, radius + (s - 1) * wide);
                    points[i * 3 + s] = new Vector3(x * r, Land.Height(c.x + x * r, c.z + z * r) - c.y + (s == 1 ? high : 0.03f), z * r);
                }
            }
            mesh.vertices = points;
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
