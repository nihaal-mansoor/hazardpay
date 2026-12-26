using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The Ship Floodlights upgrade (docs/DESIGN-V2.md 12.3, opens in cycle 2): four lamps on the hull that light a
    /// ring around the ship from sundown, so the walk home ends in light. Creature AI uses
    /// <see cref="GameManager.InShipLight"/> (lone creatures keep out). Built the first time the upgrade is owned;
    /// added by GameManager.
    /// </summary>
    public class ShipFloodlights : MonoBehaviour
    {
        private Light[] lamps;

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Ship == null) return;
            if (!gm.HasFloodlights)
            {
                if (lamps != null) foreach (Light l in lamps) l.enabled = false;
                return;
            }
            if (lamps == null) Build(gm.Ship.transform);
            bool on = gm.State == RunState.Landed && gm.DayCycle != null && gm.DayCycle.Hour >= 18f;
            foreach (Light l in lamps) l.enabled = on;
        }

        private void Build(Transform ship)
        {
            lamps = new Light[4];
            for (int i = 0; i < 4; i++)
            {
                // Two lamps on each hull side (aft by the wings, forward by the bridge), throwing out and down.
                float yaw = new[] { 120f, -120f, 60f, -60f }[i];
                Vector3 mount = new[] { new Vector3(6.5f, 3.3f, -5.5f), new Vector3(-6.5f, 3.3f, -5.5f), new Vector3(4.6f, 3.3f, 7.6f), new Vector3(-4.6f, 3.3f, 7.6f) }[i];
                var go = new GameObject($"Floodlight_{i}");
                go.transform.SetParent(ship, false);
                Quaternion dir = Quaternion.Euler(0f, yaw, 0f);
                go.transform.localPosition = mount;
                go.transform.localRotation = dir * Quaternion.Euler(28f, 0f, 0f); // out and down at the ground
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 95f;
                l.innerSpotAngle = 50f;
                l.range = 34f;
                l.intensity = 30f;
                l.color = new Color(1f, 0.92f, 0.78f);
                l.shadows = LightShadows.None;
                l.enabled = false;
                lamps[i] = l;
            }
        }
    }
}
