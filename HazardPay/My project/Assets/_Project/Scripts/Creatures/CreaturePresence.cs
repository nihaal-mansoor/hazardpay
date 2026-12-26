using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Things you hear but can't see. At night, outside, a creature somewhere far off calls every half minute or so:
    /// a wail, a chatter, a low groan, from 45-75 m away in the dark (from a real creature out there when one is
    /// that far away, otherwise from an empty direction). Muffled with distance. Purely local and cosmetic: each crewmate
    /// hears their own. Added by GameManager.
    /// </summary>
    public class CreaturePresence : MonoBehaviour
    {
        private AudioSource source;
        private AudioLowPassFilter muffle;
        private float nextCall;

        private void Start()
        {
            var go = new GameObject("DistantCall");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 20f;
            source.maxDistance = 140f;
            source.dopplerLevel = 0f;
            source.spread = 60f;
            source.playOnAwake = false;
            muffle = go.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = 2200f;
            nextCall = Time.time + Random.Range(10f, 20f);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.DayCycle == null) return;
            bool outside = gm.State == RunState.Landed && gm.Player.transform.position.x < WorldBuilder.InteriorOrigin.x - 20f
                           && (gm.Ship == null || !gm.Ship.Contains(gm.Player.transform.position));
            if (!gm.DayCycle.IsNight || !outside)
            {
                nextCall = Mathf.Max(nextCall, Time.time + 8f);
                return;
            }
            if (Time.time < nextCall || source.isPlaying) return;
            nextCall = Time.time + Random.Range(22f, 48f);

            Vector3 player = gm.Player.transform.position;
            Vector3 from = Vector3.zero;
            bool found = false;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead) continue;
                float d = Vector3.Distance(c.transform.position, player);
                if (d < 45f || d > 80f || Random.value < 0.5f) continue;
                from = c.transform.position;
                found = true;
                break;
            }
            if (!found)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                from = player + new Vector3(dir.x, 0f, dir.y) * Random.Range(50f, 75f);
            }
            source.transform.position = from + Vector3.up * 2f;
            int voice = Random.Range(0, 3);
            source.clip = Sfx.Call(voice);
            UI.Subtitles.Say(voice == 0 ? "[a distant wail]" : voice == 1 ? "[clicking chatter, far off]" : "[a low groan in the dark]", 3.5f, from);
            source.pitch = Random.Range(0.85f, 1.1f);
            source.volume = 0.9f * Settings.EffectsVolume;
            muffle.cutoffFrequency = Mathf.Lerp(2600f, 1100f, Mathf.InverseLerp(45f, 80f, Vector3.Distance(from, player)));
            source.Play();
        }
    }
}
