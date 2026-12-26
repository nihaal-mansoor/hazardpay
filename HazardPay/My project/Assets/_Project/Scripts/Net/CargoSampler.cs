using System.Collections.Generic;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Co-op tests (S2): measures how still the bodies in the buggy's bed look on this machine. Runs after everything else in the frame
    /// (network transforms, the bodies' ride placement), and records each body's position in the buggy's frame: how far it wandered from
    /// where it started, and how much it moved from one frame to the next (jitter). Also the distance the buggy covered.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class CargoSampler : MonoBehaviour
    {
        private class Track
        {
            public Carcass Body;
            public Vector3 Start, Last;
            public bool Has;
            public float MaxDeviation, JitterSum, JitterMax;
            public int Frames;
        }

        private Buggy buggy;
        private readonly List<Track> tracks = new List<Track>();
        private Vector3 lastBuggy;
        private bool started;

        public float Distance { get; private set; }
        public int Frames { get; private set; }
        /// <summary>The steepest the buggy leaned (degrees), and how far it had driven when a body first moved 0.5 m from its place (-1: never).</summary>
        public float MaxTilt { get; private set; }
        public float FirstLostAt { get; private set; } = -1f;

        public static CargoSampler Begin(Buggy buggy, IEnumerable<Carcass> bodies)
        {
            var go = new GameObject("CargoSampler");
            go.hideFlags = HideFlags.DontSave;
            var s = go.AddComponent<CargoSampler>();
            s.buggy = buggy;
            foreach (Carcass c in bodies) if (c != null) s.tracks.Add(new Track { Body = c });
            return s;
        }

        private void LateUpdate()
        {
            if (buggy == null) return;
            Transform t = buggy.transform;
            Vector3 p = t.position;
            if (started) Distance += Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(lastBuggy.x, 0f, lastBuggy.z));
            started = true;
            lastBuggy = p;
            Frames++;
            MaxTilt = Mathf.Max(MaxTilt, buggy.Tilt);
            foreach (Track k in tracks)
            {
                if (k.Body == null) continue;
                Vector3 local = t.InverseTransformPoint(k.Body.transform.position);
                if (!k.Has) { k.Has = true; k.Start = local; k.Last = local; continue; }
                float step = Vector3.Distance(local, k.Last);
                k.JitterSum += step;
                k.JitterMax = Mathf.Max(k.JitterMax, step);
                k.Frames++;
                k.MaxDeviation = Mathf.Max(k.MaxDeviation, Vector3.Distance(local, k.Start));
                if (k.MaxDeviation > 0.5f && FirstLostAt < 0f) FirstLostAt = Distance;
                k.Last = local;
            }
        }

        /// <summary>Worst body: the farthest any wandered from its start (m), its biggest frame-to-frame step (m), the mean step (mm).</summary>
        public void Worst(out float deviation, out float jitterMax, out float jitterMeanMm, out int lost)
        {
            deviation = jitterMax = jitterMeanMm = 0f;
            lost = 0;
            foreach (Track k in tracks)
            {
                if (k.Body == null) { lost++; continue; }
                deviation = Mathf.Max(deviation, k.MaxDeviation);
                jitterMax = Mathf.Max(jitterMax, k.JitterMax);
                if (k.Frames > 0) jitterMeanMm = Mathf.Max(jitterMeanMm, k.JitterSum / k.Frames * 1000f);
            }
        }

        public string Summary()
        {
            Worst(out float dev, out float jmax, out float jmean, out int lost);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return $"dist={Distance.ToString("0.0", inv)} frames={Frames} dev={dev.ToString("0.000", inv)} jmax={jmax.ToString("0.000", inv)} jmean={jmean.ToString("0.00", inv)} lost={lost} tilt={MaxTilt.ToString("0", inv)} leftAt={FirstLostAt.ToString("0", inv)}";
        }

        public void End() => Destroy(gameObject);
    }
}
