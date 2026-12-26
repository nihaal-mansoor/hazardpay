using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>Bridge commands for checking the item and character models (exec HazardPay.EditorTools.ItemCommands.Row).</summary>
    public static class ItemCommands
    {
        /// <summary>Lays every item out in rows on the ground ahead of the player (cleared first).</summary>
        public static string Row(string unused)
        {
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null) Object.Destroy(w.gameObject);
            Transform p = GameManager.Instance.Player.transform;
            Vector3 origin = p.position + p.forward * 2.2f - p.right * 2.6f;
            int n = 0;
            foreach (ItemData item in Content.Items)
            {
                if (item == null) continue;
                var go = new GameObject();
                Vector3 pos = origin + p.right * (n % 7) * 0.85f + p.forward * (n / 7) * 0.85f;
                go.transform.SetPositionAndRotation(pos + Vector3.up * 0.02f, Quaternion.Euler(0f, p.eulerAngles.y + 180f, 0f));
                WorldItem.Build(go, item, 1, 10, false);
                n++;
            }
            return $"{n} items";
        }

        /// <summary>Dumps a model prefab hierarchy (local position, euler, scale).</summary>
        public static string Dump(string name)
        {
            var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/" + name);
            if (go == null) return "not found";
            var sb = new System.Text.StringBuilder();
            void Walk(Transform t, int d)
            {
                sb.AppendLine(new string(' ', d * 2) + t.name + " p=" + t.localPosition.ToString("0.000") + " r=" + t.localEulerAngles.ToString("0.0") + " s=" + t.localScale.ToString("0.00") + (t.GetComponent<MeshFilter>() != null ? " mesh" : ""));
                foreach (Transform c in t) Walk(c, d + 1);
            }
            Walk(go.transform, 0);
            return sb.ToString();
        }

        /// <summary>Four contractors in the poses, a few metres ahead of the player.</summary>
        public static string Crew(string unused)
        {
            Transform p = GameManager.Instance.Player.transform;
            Vector3 o = p.position + p.forward * 3f - p.right * 1.5f;
            CrewModel.Pose[] poses = { CrewModel.Pose.Standing, CrewModel.Pose.Sitting, CrewModel.Pose.Lying, CrewModel.Pose.FaceDown };
            for (int i = 0; i < 4; i++)
                CrewModel.Build(null, o + p.right * i * 1.1f, p.eulerAngles.y + 180f, poses[i], null, i);
            return "ok";
        }
    }
}
