using System;
using System.Collections.Generic;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for "It hears you" (voice-reactive creatures) and "Fragile haul" (loot that breaks). Run in Play mode
    /// after PlaytestCommands.BeginAndLand:  exec HazardPay.EditorTools.CoopMechanicsCommands.Run all   (or voice | haul)
    /// </summary>
    public static class CoopMechanicsCommands
    {
        private static GameManager GM => GameManager.Instance;

        public static string Run(string which)
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            if (GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            var sb = new StringBuilder();
            bool all = which == "all" || string.IsNullOrEmpty(which);
            try
            {
                if (all || which == "voice") Voice(sb);
                if (all || which == "haul") Haul(sb);
            }
            catch (Exception e)
            {
                Line(sb, false, "exception: " + e);
            }
            return sb.ToString();
        }

        private static void Line(StringBuilder sb, bool ok, string what) => sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {what}");

        // ------------------------------------------------------------------ It hears you

        private static void Voice(StringBuilder sb)
        {
            bool savedHear = VoiceSettings.CreaturesHear;
            VoiceSettings.CreaturesHear = true;
            VoiceNoise.ForgetSpeakers();

            // 1. The mapping.
            float silent = VoiceNoise.RadiusFor(0.03f), whisper = VoiceNoise.RadiusFor(0.15f), talk = VoiceNoise.RadiusFor(0.5f);
            float raised = VoiceNoise.RadiusFor(0.8f), shout = VoiceNoise.RadiusFor(1f);
            Line(sb, silent == 0f && whisper < 2f + 0.01f && talk >= 6f && talk <= 8.01f && raised >= 17.9f && shout >= 24.9f && shout <= 25.1f,
                $"level->radius: silence {silent:0.0}, whisper {whisper:0.0} (0-2), talk {talk:0.0} (6-8), raised {raised:0.0}, shout {shout:0.0} (18-25)");
            bool mono = true;
            float prev = 0f;
            for (float l = 0f; l <= 1f; l += 0.01f)
            {
                float r = VoiceNoise.RadiusFor(l);
                if (r + 0.0001f < prev) mono = false;
                prev = r;
            }
            Line(sb, mono && VoiceNoise.ToneFor(0.1f) == 0 && VoiceNoise.ToneFor(0.5f) == 1 && VoiceNoise.ToneFor(0.9f) == 2,
                $"radius never shrinks as the voice gets louder; meter tones whisper {VoiceNoise.ToneFor(0.1f)} (0), talk {VoiceNoise.ToneFor(0.5f)} (1 amber), shout {VoiceNoise.ToneFor(0.9f)} (2 red)");

            // 2. Throttle: one noise per speaker per half second.
            int made = 0;
            float lastRadius = 0f;
            Action<Vector3, float> count = (p, r) => { made++; lastRadius = r; };
            Noise.Made += count;
            Vector3 far = GM.Player.transform.position + new Vector3(0f, 0f, 500f); // nothing lives out there
            float a = VoiceNoise.Feed(901, far, 0.9f, 100f), b = VoiceNoise.Feed(901, far, 0.9f, 100.3f), c = VoiceNoise.Feed(901, far, 0.9f, 100.6f);
            float whisp = VoiceNoise.Feed(902, far, 0.05f, 100f);
            Noise.Made -= count;
            Line(sb, a > 18f && b == 0f && c > 18f && whisp == 0f && made == 2,
                $"throttle: shout at t=0 -> {a:0.0} m, t=0.3 -> {b:0.0} (suppressed), t=0.6 -> {c:0.0}; sub-whisper makes nothing; noises seen {made} (2), last radius {lastRadius:0.0}");

            // 3. Radio crackle is small, and respects the setting.
            made = 0;
            Noise.Made += count;
            VoiceNoise.RadioCrackle(far);
            int crackles = made;
            float crackleRadius = lastRadius;
            VoiceSettings.CreaturesHear = false;
            made = 0;
            VoiceNoise.RadioCrackle(far + Vector3.one);
            Noise.Made -= count;
            Line(sb, crackles == 1 && crackleRadius > 0f && crackleRadius <= 4f && made == 0,
                $"walkie crackle: radius {crackleRadius:0.0} m (small), once; with the setting off: {made} noises (0)");
            VoiceSettings.CreaturesHear = true;

            // 4. A Pipe Lurker listens: loud wakes it at 10 m, talking and whispers don't.
            Creature lurker = SpawnLurker();
            if (lurker == null)
            {
                Line(sb, false, "could not spawn a Pipe Lurker on the navmesh");
            }
            else
            {
                Vector3 at = lurker.transform.position + new Vector3(10f, 0f, 0f);
                string s0 = lurker.StateName;
                VoiceNoise.Feed(910, at, 0.15f, 200f);   // whisper
                string afterWhisper = lurker.StateName;
                VoiceNoise.Feed(911, at, 0.5f, 200f);    // normal talk (8 m): the Lurker's 60% rule needs <= 4.8 m
                string afterTalk = lurker.StateName;
                VoiceNoise.Feed(912, at, 0.9f, 200f);    // shout
                string afterShout = lurker.StateName;
                Line(sb, s0 == "Ambush" && afterWhisper == "Ambush" && afterTalk == "Ambush" && afterShout == "Chase",
                    $"Pipe Lurker 10 m away: asleep={s0}, after whisper={afterWhisper}, normal talk={afterTalk}, shout={afterShout} (Ambush, Ambush, Ambush, Chase)");
                if (lurker != null) UnityEngine.Object.Destroy(lurker.gameObject);
            }
            VoiceSettings.CreaturesHear = savedHear;
        }

        private static Creature SpawnLurker()
        {
            Vector3 centre = WorldBuilder.ShipCenter;
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 30f * Mathf.Deg2Rad;
                Vector3 p = centre + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (70f + i * 3f);
                Creature c = GM.Spawner.SpawnAt(Content.PipeLurker, p, false, ambush: true, rare: false, variant: CreatureVariant.Normal);
                if (c != null) return c;
            }
            return null;
        }

        // ------------------------------------------------------------------ Fragile haul

        private static void Haul(StringBuilder sb)
        {
            var spawned = new List<WorldItem>();
            SimulationMode savedMode = Physics.simulationMode;
            try
            {
                // Flat open ground well away from the ship, found by a ray from above.
                Vector3 spot = default;
                bool found = false;
                for (int i = 0; i < 12 && !found; i++)
                {
                    float ang = i * 30f * Mathf.Deg2Rad;
                    Vector3 p = WorldBuilder.ShipCenter + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (50f + i * 2f);
                    if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out RaycastHit hit, 100f) && hit.normal.y > 0.95f
                        && !Physics.CheckSphere(hit.point + Vector3.up * 4.5f, 3f))
                    {
                        spot = hit.point;
                        found = true;
                    }
                }
                if (!found) { Line(sb, false, "no open ground found for the drop test"); return; }

                Breakage.ResetDay();
                Physics.simulationMode = SimulationMode.Script;

                // 1. A fragile item dropped from 3 m loses some value, within range, and looks battered.
                ItemData fragile = Content.ReserveDrum;       // 160 credits, fragility 0.6
                ItemData sturdy = Content.TallowBrick;        // 18 credits, sturdy
                int baseFragile = fragile.sellValue, baseSturdy = sturdy.sellValue;
                WorldItem f = WorldItem.Spawn(fragile, 1, baseFragile, spot + Vector3.up * 3f);
                WorldItem s = WorldItem.Spawn(sturdy, 1, baseSturdy, spot + new Vector3(2f, 3f, 0f));
                WorldItem g = WorldItem.Spawn(Content.GaugeCluster, 1, Content.GaugeCluster.sellValue, spot + new Vector3(-2f, 3f, 0f));
                spawned.AddRange(new[] { f, s, g });
                for (int i = 0; i < 200; i++) Physics.Simulate(0.02f);
                int lostF = baseFragile - f.Value;
                int lostG = Content.GaugeCluster.sellValue - g.Value;
                Line(sb, lostF >= 1 && lostF <= baseFragile * 0.4f && f.Wear > 0f,
                    $"Reserve Drum dropped from 3 m: {baseFragile} -> {f.Value} (lost {lostF}, expected 1-{baseFragile * 0.4f:0}), wear {f.Wear:0.00}");
                Line(sb, lostG >= 0 && g.Value >= Mathf.RoundToInt(Content.GaugeCluster.sellValue * 0.6f),
                    $"Gauge Cluster dropped from 3 m: {Content.GaugeCluster.sellValue} -> {g.Value}");
                Line(sb, s.Value == baseSturdy && s.Wear == 0f, $"Tallow Brick (sturdy) dropped from 3 m: {baseSturdy} -> {s.Value}, wear {s.Wear:0.00}");

                // 2. Gentle handling costs nothing: a 0.4 m drop (hands to ground).
                WorldItem gentle = WorldItem.Spawn(fragile, 1, baseFragile, spot + new Vector3(0f, 0.4f, 3f));
                spawned.Add(gentle);
                for (int i = 0; i < 100; i++) Physics.Simulate(0.02f);
                Line(sb, gentle.Value == baseFragile, $"fragile item set down from 0.4 m: {baseFragile} -> {gentle.Value} (unchanged)");

                // 3. Breakage is recorded for the shift report, and equals the credits lost.
                int expectedTotal = lostF + lostG;
                Line(sb, Breakage.Total == expectedTotal && Breakage.Total > 0, $"breakage today {Breakage.Total} = credits lost {expectedTotal}");

                // 4. The floor: repeated hard hits never go below 30% of base price.
                WorldItem hammered = WorldItem.Spawn(fragile, 1, baseFragile, spot + new Vector3(4f, 0.3f, 3f));
                spawned.Add(hammered);
                for (int i = 0; i < 12; i++)
                {
                    hammered.Hit(30f, hammered.transform.position);
                    typeof(WorldItem).GetField("nextHit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(hammered, 0f);
                }
                int floor = Mathf.RoundToInt(baseFragile * Breakage.FloorShare);
                Line(sb, hammered.Value == floor, $"12 hard hits: {baseFragile} -> {hammered.Value}, floor {floor} (30%)");

                // 5. Damage shows: the tint is darker than the original colour.
                bool darker = false;
                foreach (Renderer r in hammered.GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_BaseColor")) continue;
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    Color now = block.GetColor("_BaseColor"), orig = r.sharedMaterial.GetColor("_BaseColor");
                    if (now.maxColorComponent > 0f && now.maxColorComponent < orig.maxColorComponent * 0.8f) darker = true;
                }
                Line(sb, darker, $"hammered item is visibly darker (wear {hammered.Wear:0.00})");

                // 6. Two-handed carry: a hard bump costs the carrier value; sturdy things don't.
                Player.PlayerInventory inv = GM.Player.Inventory;
                int trophyBase = Content.BossTrophy.sellValue;
                inv.TryCarryInHands(Content.BossTrophy, trophyBase, out _);
                int before = Breakage.Total;
                inv.CarryBump(9f);
                int trophyNow = inv.Hands != null ? inv.Hands.Value : -1;
                int booked = Breakage.Total - before;
                Line(sb, trophyNow >= 0 && trophyNow < trophyBase && trophyNow >= Mathf.RoundToInt(trophyBase * 0.3f) && booked == trophyBase - trophyNow,
                    $"Trophy carried into a wall at 9 m/s: {trophyBase} -> {trophyNow}, booked {booked}");
                inv.CarryBump(2f);
                Line(sb, inv.Hands != null && inv.Hands.Value == trophyNow, "a slow bump (2 m/s) costs nothing");
                inv.DropSelected();
                foreach (WorldItem w in new List<WorldItem>(WorldItem.All))
                    if (w != null && w.Item == Content.BossTrophy) spawned.Add(w);

                // 7. Selling uses the damaged value: the chute sums WorldItem.Value.
                int chuteSum = 0;
                foreach (WorldItem w in new[] { f, g, hammered }) chuteSum += w.Value;
                int fullSum = baseFragile + Content.GaugeCluster.sellValue + baseFragile;
                Line(sb, chuteSum < fullSum, $"what the chute would pay for the three damaged items: {chuteSum} (undamaged {fullSum})");
            }
            finally
            {
                Physics.simulationMode = savedMode;
                foreach (WorldItem w in spawned)
                    if (w != null) UnityEngine.Object.Destroy(w.gameObject);
                Breakage.ResetDay();
            }
        }
    }
}
