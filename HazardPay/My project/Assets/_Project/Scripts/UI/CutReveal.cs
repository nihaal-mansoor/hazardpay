using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// What the rest of the crew sees when a crewmate cuts a body open (co-op, S1): each organ pops up over the table as it
    /// comes out, with the same stamps as the cutter's close-up (a Legendary is announced to everyone aboard).
    /// Only shown to players aboard the ship or within 15 m of the table. The cutter has the full CutView instead.
    /// </summary>
    public class CutReveal : MonoBehaviour
    {
        /// <summary>For tests: how many organs the last reveal showed on this machine, and when.</summary>
        public static int LastCount { get; private set; } = -1;
        public static float LastAt { get; private set; } = -1f;

        private const float SameCut = 8f;
        private const float Radius = 0.055f;
        private List<OrganInstance> organs;
        private Vector3 at;
        private float timer = 0.3f, life;
        private int shown;
        private readonly List<Transform> blobs = new List<Transform>();

        public static void Play(List<OrganInstance> organs, Vector3 at)
        {
            GameManager gm = GameManager.Instance;
            if (organs == null || organs.Count == 0 || gm == null || gm.Player == null) return;
            bool aboard = gm.Ship != null && gm.Ship.Contains(gm.Player.transform.position);
            if (!aboard && Vector3.Distance(gm.Player.transform.position, at) > 15f) return;
            var sorted = new List<OrganInstance>(organs);
            sorted.Sort((a, b) => a.Def.Rarity != b.Def.Rarity ? a.Def.Rarity.CompareTo(b.Def.Rarity) : a.Pos.CompareTo(b.Pos));
            var go = new GameObject("CutReveal");
            var r = go.AddComponent<CutReveal>();
            r.organs = sorted;
            r.at = at;
            LastCount = LastAt > 0f && Time.time - LastAt < SameCut ? LastCount + sorted.Count : sorted.Count; // they come one at a time
            LastAt = Time.time;
            Sfx.PlayAt(Sfx.Harvest, at, 0.7f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            life += dt;
            for (int i = 0; i < blobs.Count; i++)
                if (blobs[i] != null) blobs[i].position += Vector3.up * dt * 0.12f;

            if (shown < organs.Count)
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    timer = 0.35f;
                    Show(organs[shown], shown);
                    shown++;
                }
            }
            else if (life > organs.Count * 0.35f + 3f) Destroy(gameObject);
        }

        private void Show(OrganInstance o, int index)
        {
            float spread = (index - (organs.Count - 1) * 0.5f) * 0.14f;
            Transform blob = World.OrganShapes.Build(o, transform, at + new Vector3(spread, 0.35f, 0f), Radius * (1f + 0.12f * (int)o.Def.Rarity));
            Camera eyes = Camera.main;
            if (eyes != null) blob.rotation = Quaternion.FromToRotation(Vector3.up, eyes.transform.position - blob.position); // its best side to you
            blobs.Add(blob);
            Particles.Burst(Puff.Sparks, blob.position, Vector3.up, 5, World.OrganShapes.Tone(o.Def), 0.5f);

            string tag = $"<color=#{ColorUtility.ToHtmlStringRGB(o.Def.Colour)}>{o.StampText}</color>";
            if (o.Def.Rarity == Rarity.Legendary)
            {
                Hud.Announce($"LEGENDARY: {o.Def.DisplayName}" + o.ConditionNote, 5f);
                Particles.Burst(Puff.Sparks, blob.position, Vector3.up, 30, o.Def.Colour, 1.2f);
            }
            else if (o.Def.Rarity >= Rarity.Uncommon) Hud.Toast(tag, 2.5f);
        }
    }
}
