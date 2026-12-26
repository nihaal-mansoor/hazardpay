using System.IO;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.EditorTools
{
    /// <summary>Terrain checks driven through the bridge (docs: Core/Land.cs).</summary>
    public static class TerrainTools
    {
        /// <summary>Writes a top-down height map (flat = dark blue, higher = brighter, steep = red) to ClaudeBridge/screenshots.</summary>
        public static string HeightMap(string name)
        {
            const int px = 440; const float half = 110f;
            var tex = new Texture2D(px, px);
            for (int j = 0; j < px; j++)
                for (int i = 0; i < px; i++)
                {
                    float x = -half + (i + 0.5f) / px * half * 2f, z = -half + (j + 0.5f) / px * half * 2f;
                    float h = Land.Height(x, z);
                    float gx = Land.Height(x + 1f, z) - Land.Height(x - 1f, z), gz = Land.Height(x, z + 1f) - Land.Height(x, z - 1f);
                    float slope = Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz) / 2f) * Mathf.Rad2Deg;
                    Color c = h < 0.01f ? new Color(0.1f, 0.15f, 0.35f) : Color.Lerp(new Color(0.2f, 0.4f, 0.2f), Color.white, h / 20f);
                    if (slope > 35f) c = Color.Lerp(c, Color.red, 0.7f);
                    else if (slope > 25f) c = Color.Lerp(c, Color.yellow, 0.5f);
                    if (Mathf.Abs(x) > 88f || Mathf.Abs(z) > 88f) c *= 0.6f;
                    tex.SetPixel(i, j, c);
                }
            foreach (SiteInfo s in Sites.All)
            {
                if (s.Hidden) continue;
                int cx = Mathf.RoundToInt((s.Centre.x + half) / (half * 2f) * px), cy = Mathf.RoundToInt((s.Centre.z + half) / (half * 2f) * px);
                for (int d = -3; d <= 3; d++) { Set(tex, cx + d, cy, Color.black); Set(tex, cx, cy + d, Color.black); }
            }
            tex.Apply();
            string path = Path.Combine(Application.dataPath, "..", "ClaudeBridge", "screenshots", name);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            return Path.GetFullPath(path);
        }

        private static void Set(Texture2D t, int x, int y, Color c) { if (x >= 0 && y >= 0 && x < t.width && y < t.height) t.SetPixel(x, y, c); }

        /// <summary>Is every site (and spawn point) on the navmesh and connected to the ship by a complete path?</summary>
        public static string Reach(string unused)
        {
            var sb = new System.Text.StringBuilder();
            Vector3 from = new Vector3(3.5f, 0f, -34f); // on the main road, outside the ship
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 6f, NavMesh.AllAreas)) return "ship pad not on navmesh";
            int bad = 0;
            foreach (SiteInfo s in Sites.All)
            {
                if (s.Hidden || s.Centre.x > 200f) continue; // interior sites are not part of the outdoor map
                var path = new NavMeshPath();
                bool onMesh = NavMesh.SamplePosition(s.Centre, out NavMeshHit hit, 6f, NavMesh.AllAreas);
                bool ok = s.SpawnPoints.Count > 0 || (onMesh && NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete);
                float len = 0f; if (ok) for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                int spawnBad = 0;
                foreach (Vector3 sp in s.SpawnPoints)
                {
                    var p2 = new NavMeshPath();
                    if (!NavMesh.SamplePosition(sp, out NavMeshHit h2, 3f, NavMesh.AllAreas) || !NavMesh.CalculatePath(start.position, h2.position, NavMesh.AllAreas, p2) || p2.status != NavMeshPathStatus.PathComplete) spawnBad++;
                }
                if (!ok || spawnBad > 0) bad++;
                sb.AppendLine($"{(ok && spawnBad == 0 ? "PASS" : "FAIL")} {s.Name}: onMesh={onMesh} path={(ok ? len.ToString("0") + " m" : "none")} spawnsUnreachable={spawnBad}/{s.SpawnPoints.Count}");
            }
            sb.AppendLine(bad == 0 ? "ALL REACHABLE" : bad + " FAILING");
            return sb.ToString();
        }
    }
}
