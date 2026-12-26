using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The air on Dross: wind-blown dust sheets and fine motes around the camera, tinted like the fog so they sit in the
    /// haze. Sheets only blow outdoors on a planet; the motes hang everywhere except in orbit. Added by GameManager.
    /// </summary>
    public class Atmosphere : MonoBehaviour
    {
        private Transform follow;
        private ParticleSystem sheets, motes;
        private float sheetsRate, motesRate;

        private void Start()
        {
            follow = new GameObject("Atmosphere").transform;
            follow.SetParent(transform, false);
            ParticleSystem[] systems = Particles.AmbientDust(follow);
            sheets = systems[0];
            motes = systems[1];
            sheetsRate = sheets.emission.rateOverTime.constant;
            motesRate = motes.emission.rateOverTime.constant;
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            GameManager gm = GameManager.Instance;
            if (cam == null || gm == null || sheets == null) return;

            // Follow the camera (no rotation), a little upwind so dust arrives into view. It blows with today's wind
            // (Wind.cs): the way creatures smell you is the way the dust drifts.
            Vector3 wind = Wind.Dir;
            float gust = Wind.Strength;
            follow.position = cam.transform.position - wind * 6.5f + Vector3.down * 1.6f;
            follow.rotation = Quaternion.identity;
            SetDrift(sheets, wind, 2.2f * gust / 0.65f, 3.8f * gust / 0.65f);
            SetDrift(motes, wind, 0.8f * gust / 0.65f, 1.6f * gust / 0.65f);

            bool landed = gm.State == RunState.Landed;
            Vector3 p = cam.transform.position;
            bool indoors = p.x > WorldBuilder.InteriorOrigin.x - 20f;
            bool inShip = gm.Ship != null && gm.Ship.Contains(p);
            bool night = gm.DayCycle != null && gm.DayCycle.IsNight;

            SetRate(sheets, landed && !indoors && !inShip ? sheetsRate * (Conditions.Current == DayCondition.Clear ? 1f : 1.6f) : 0f);
            SetRate(motes, landed || inShip ? motesRate * (indoors ? 1.4f : 1f) : 0f);

            // Dust takes the colour of the air: warm haze by day, the fog colour at dusk and night, grey indoors.
            Color fog = RenderSettings.fogColor;
            Color dust = indoors ? new Color(0.6f, 0.62f, 0.58f) : Color.Lerp(new Color(0.72f, 0.58f, 0.44f), fog, night ? 0.75f : 0.35f);
            // Particles are unlit, so they take their brightness from the light around them: in the dark they nearly
            // vanish (instead of glowing like stars); the helmet lamp has its own lit motes (Particles.BeamMotes).
            float light = Mathf.Clamp01(RenderSettings.ambientLight.grayscale * 3.2f);
            float level = light * light;
            var m = sheets.main;
            m.startColor = new Color(dust.r * light, dust.g * light, dust.b * light, Mathf.Lerp(0.4f, 1f, light));
            var mm = motes.main;
            Color speck = Color.Lerp(dust, Color.white, 0.35f) * light;
            mm.startColor = new Color(speck.r, speck.g, speck.b, level);
        }

        /// <summary>Points a dust system's drift along the wind (speeds min..max in m/s).</summary>
        private static void SetDrift(ParticleSystem ps, Vector3 dir, float min, float max)
        {
            var v = ps.velocityOverLifetime;
            v.x = new ParticleSystem.MinMaxCurve(dir.x * min, dir.x * max);
            v.z = new ParticleSystem.MinMaxCurve(dir.z * min, dir.z * max);
        }

        private static void SetRate(ParticleSystem ps, float rate)
        {
            var e = ps.emission;
            if (!Mathf.Approximately(e.rateOverTime.constant, rate)) e.rateOverTime = rate;
        }
    }
}
