using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy's two headlights: on while the engine runs, from dusk to dawn (every machine draws its own). The Stalker keeps out of
    /// the same beam (Creatures/Stalker/StalkerSight.cs).
    /// </summary>
    public class BuggyHeadlights : MonoBehaviour
    {
        private readonly List<Light> lamps = new List<Light>();
        private Buggy buggy;

        /// <summary>Shining right now (tests).</summary>
        public bool On { get; private set; }

        private void Start()
        {
            buggy = GetComponent<Buggy>();
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                var go = new GameObject("HeadlightBeam");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(x, 0.64f, 3.12f); // just in front of the glass
                go.transform.localRotation = Quaternion.Euler(3f, 0f, 0f);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.9f, 0.72f);
                l.range = 42f;
                l.spotAngle = 78f;
                l.innerSpotAngle = 14f;
                l.intensity = 90f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                lamps.Add(l);
            }
        }

        private void Update()
        {
            DayCycle day = GameManager.Instance != null ? GameManager.Instance.DayCycle : null;
            On = buggy.EngineRunning && day != null && day.Running && (day.Phase != DayPhase.Day || day.IsNight);
            foreach (Light l in lamps) l.enabled = On;
        }
    }
}
