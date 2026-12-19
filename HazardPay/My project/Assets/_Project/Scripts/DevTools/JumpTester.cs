using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.DevTools
{
    /// <summary>
    /// Automated playtest: runs the player (real movement code) at scrap boxes and jumps onto them,
    /// recording the peak horizontal speed. Anything well above walking speed means the player
    /// was launched by a collision. Started from PlaytestCommands through the ClaudeBridge.
    /// </summary>
    public class JumpTester : MonoBehaviour
    {
        public static string Report = "not run yet";
        public static bool Running { get; private set; }

        private const float LaunchThreshold = 8f; // walking is 5.5 m/s, sprinting 7.5 m/s

        public void Begin(int trials, bool capped)
        {
            if (Running) return;
            StartCoroutine(Run(trials, capped));
        }

        private IEnumerator Run(int trials, bool capped)
        {
            Running = true;
            Report = "running...";
            PlayerMovement.CapCollisionSpeed = capped;

            var refs = GetComponent<PlayerRefs>();
            var mv = refs.Movement;
            var cc = GetComponent<CharacterController>();
            List<BoxCollider> boxes = FindObjectsByType<BoxCollider>()
                .Where(b => b.transform.parent != null && b.transform.parent.name.StartsWith("Pile")).ToList();
            var rng = new System.Random(11);
            var peaks = new List<float>();
            var launches = new List<string>();

            for (int i = 0; i < trials && boxes.Count > 0; i++)
            {
                BoxCollider box = boxes[rng.Next(boxes.Count)];
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 centre = box.bounds.center;
                Vector3 start = centre - dir * (Mathf.Max(box.bounds.extents.x, box.bounds.extents.z) + 3.5f);
                if (!NavMesh.SamplePosition(start, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;

                cc.enabled = false;
                transform.position = hit.position + Vector3.up * 0.05f;
                Vector3 toBox = centre - transform.position;
                toBox.y = 0f;
                transform.rotation = Quaternion.LookRotation(toBox);
                cc.enabled = true;
                mv.ResetVelocity();
                yield return null;

                // Measure what the player feels: real distance travelled over each quarter second.
                var samples = new Queue<(float time, Vector3 pos)>();
                float peak = 0f;
                mv.TestMoveInput = new Vector2(0f, 1f);
                float t = 0f;
                bool jumped1 = false, jumped2 = false;
                while (t < 1.8f)
                {
                    t += Time.deltaTime;
                    if (!jumped1 && t > 0.35f) { mv.TestJump = true; jumped1 = true; }
                    if (!jumped2 && t > 1.0f) { mv.TestJump = true; jumped2 = true; }

                    Vector3 p = transform.position;
                    p.y = 0f;
                    samples.Enqueue((Time.time, p));
                    while (samples.Count > 1 && Time.time - samples.Peek().time > 0.25f) samples.Dequeue();
                    float span = Time.time - samples.Peek().time;
                    if (span > 0.2f) peak = Mathf.Max(peak, Vector3.Distance(p, samples.Peek().pos) / span);
                    yield return null;
                }
                mv.TestMoveInput = null;
                peaks.Add(peak);
                if (peak > LaunchThreshold && launches.Count < 6)
                    launches.Add($"{peak:0.0} m/s near {box.transform.parent.name} {transform.position}");
            }

            mv.TestMoveInput = null;
            mv.ResetVelocity();
            PlayerMovement.CapCollisionSpeed = true;

            int launched = peaks.Count(p => p > LaunchThreshold);
            Report = $"{(capped ? "WITH FIX" : "WITHOUT FIX")}: {peaks.Count} jump attempts, launched {launched} " +
                     $"(peak over {LaunchThreshold} m/s), highest {(peaks.Count > 0 ? peaks.Max() : 0f):0.0} m/s, " +
                     $"median {(peaks.Count > 0 ? peaks.OrderBy(p => p).ElementAt(peaks.Count / 2) : 0f):0.0} m/s\n  " +
                     string.Join("\n  ", launches);
            Running = false;
        }
    }
}
