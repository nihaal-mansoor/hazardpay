using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The ship's public address, in Mr. Wick's relentlessly cheerful voice (docs/DESIGN-V2.md section 6): calls at 01:30,
    /// 03:00, 03:30 and 03:50 with subtitles, the engines spooling up at 03:30 (a rumble across the map), a horn at 03:50,
    /// and an amber beacon on the ship's roof through the last hour. Inside the plant the PA is heard muffled and
    /// crackly (no clock indoors, so this is how you know). Every machine plays its own (the clock is shared).
    /// </summary>
    public class ShipPA : MonoBehaviour
    {
        private enum Extra { None, Spool, Horn }

        private static readonly (float hour, string line, Extra extra)[] Calls =
        {
            (25.5f, "Good morning, team! Two and a half hours to departure. Every gram counts!", Extra.None),
            (27f, "One hour to departure! Start wrapping up, team. The Due Diligence waits for no one!", Extra.None),
            (27.5f, "Thirty minutes! Engines are warming up. Return to the ship with your quota contribution!", Extra.Spool),
            (27.8333f, "Ten minutes! Contractors not aboard at oh-four-hundred will be reclassified as local assets. Thanks for your service!", Extra.Horn)
        };

        /// <summary>Added to the 01:30 call while a boss is up.</summary>
        private static string BossLine(Creatures.Creature boss) => $" Reminder: the {boss.Data.displayName} clocks out at oh-two-thirty!";

        /// <summary>Added to the 03:00 call while the buggy stands anywhere but on its pad.</summary>
        private const string PadLine = " And somebody park the buggy on its pad, or it stays!";

        private int nextCall;
        private int nextRate;
        private int dayMarker = -1;
        private Light beacon;
        private Transform beaconRoot;
        private float beaconPhase;
        private bool extensionAnnounced;

        /// <summary>The rate announcements ride on the PA call at the same hour (03:00) instead of a second chime.</summary>
        private static bool RateCoincidesWithCall(float hour)
        {
            foreach (var c in Calls) if (Mathf.Abs(c.hour - hour) < 0.05f) return true;
            return false;
        }

        private static bool RateKeyAt(Data.GameBalance b, float hour)
        {
            foreach (float k in b.hazardPayHours) if (Mathf.Abs(k - hour) < 0.05f) return true;
            return false;
        }

        private static string RateLine(float hour) =>
            $"Hazard pay is now x{Benefits.NightMultiplier(hour):0.0}! Thank you for your dedication!";

        // ---------- Announcements from other systems (deeds): one line at a time, never over each other ----------

        private const float SayGap = 5f;
        private static readonly System.Collections.Generic.Queue<string> pending = new System.Collections.Generic.Queue<string>();
        private static float nextSayAt;

        /// <summary>Every line the PA has actually spoken this session (newest last), for tests.</summary>
        public static readonly System.Collections.Generic.List<string> Spoken = new System.Collections.Generic.List<string>();

        /// <summary>Queues a line for Mr. Wick to read out. Lines wait their turn so two deeds at once don't talk over each other.</summary>
        public static void Say(string line)
        {
            if (!string.IsNullOrEmpty(line)) pending.Enqueue(line);
        }

        /// <summary>Drops lines still waiting their turn (a new run starts).</summary>
        public static void ClearQueue() => pending.Clear();

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.DayCycle == null || gm.Ship == null) return;
            if (beacon == null) BuildBeacon(gm);

            if (pending.Count > 0 && Time.unscaledTime >= nextSayAt)
            {
                nextSayAt = Time.unscaledTime + SayGap;
                string said = pending.Dequeue();
                Spoken.Add(said);
                if (Spoken.Count > 60) Spoken.RemoveAt(0);
                Speak(said, gm.Player != null && gm.Player.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f);
            }

            if (gm.State != RunState.Landed)
            {
                nextCall = 0;
                nextRate = 0;
                dayMarker = -1;
                extensionAnnounced = false;
                beacon.enabled = false;
                return;
            }
            int marker = gm.Day * 100 + gm.Cycle;
            if (marker != dayMarker)
            {
                dayMarker = marker;
                nextCall = 0;
                nextRate = 0;
                extensionAnnounced = false;
                // Landing late in the day (or after a skip): don't replay calls that are already past.
                while (nextCall < Calls.Length && gm.DayCycle.Hour > Calls[nextCall].hour) nextCall++;
                float[] keys = gm.Balance.hazardPayHours;
                while (nextRate < keys.Length && gm.DayCycle.Hour > keys[nextRate]) nextRate++;
            }

            float hour = gm.DayCycle.Hour;
            bool indoors = gm.Player != null && gm.Player.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
            if (nextCall < Calls.Length && hour >= Calls[nextCall].hour)
            {
                var call = Calls[nextCall];
                nextCall++;
                string line = call.line;
                if (call.hour < 26.5f && gm.ActiveBoss != null) line += BossLine(gm.ActiveBoss);
                if (Mathf.Approximately(call.hour, 27f) && Vehicles.BuggyFleet.OffPad) line += PadLine;
                if (RateKeyAt(gm.Balance, call.hour)) line += " " + RateLine(call.hour);
                Speak(line, indoors);
                if (call.extra == Extra.Spool) Sfx.PlayAt(Sfx.Tremor, gm.Ship.transform.position + Vector3.up * 3f, 1f);
                if (call.extra == Extra.Horn) Sfx.Play2D(Sfx.Siren, indoors ? 0.3f : 0.7f);
            }

            // Hazard Pay climbs by the hour: Mr. Wick announces each new rate (docs/MECHANICS-PROPOSALS.md 1).
            float[] hours = gm.Balance.hazardPayHours;
            while (nextRate < hours.Length && hour >= hours[nextRate])
            {
                float at = hours[nextRate];
                nextRate++;
                if (!RateCoincidesWithCall(at)) Speak(RateLine(at), indoors);
            }

            // Night Manager: the ship waits.
            if (!extensionAnnounced && gm.DayCycle.ExtraSeconds > 0f)
            {
                extensionAnnounced = true;
                Speak("Good news, team! Management has asked the ship to wait. Ten extra minutes!", indoors);
            }

            // The beacon: amber, sweeping, all night. Its pulse quickens with the hazard pay rate (x1.2 slow, x3.0 frantic).
            bool on = hour >= 20f;
            float rate = Benefits.NightMultiplier(hour);
            float top = Mathf.Max(gm.Balance.hazardPayRates.Length > 0 ? gm.Balance.hazardPayRates[gm.Balance.hazardPayRates.Length - 1] : 3f, 1.3f);
            float urgency = Mathf.InverseLerp(1.2f, top, rate);
            beaconPhase += Time.deltaTime * Mathf.Lerp(0.5f, 2.6f, urgency);
            beacon.intensity = Mathf.Lerp(18f, 40f, urgency);
            beacon.enabled = on && Mathf.Repeat(beaconPhase, 1f) < 0.55f;
            if (on) beaconRoot.localRotation = Quaternion.Euler(0f, Time.time * Mathf.Lerp(120f, 300f, urgency), 0f);
        }

        private static void Speak(string line, bool indoors)
        {
            Sfx.Play2D(Sfx.PaChime, indoors ? 0.35f : 0.8f);
            if (Settings.ShowSubtitles) Subtitles.Say(indoors ? $"PA (muffled): {Crackle(line)}" : $"PA, {Names.Mascot}: {line}", 7f);
            else if (!indoors) Hud.Toast($"{Names.Mascot}: {line}", 5f); // (each crewmate's own PA speaks, so nothing is sent)
        }

        /// <summary>Through the plant's walls the PA breaks up: some words are lost.</summary>
        private static string Crackle(string line)
        {
            string[] words = line.Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (Random.value < 0.3f) words[i] = "--";
            return string.Join(" ", words);
        }

        private void BuildBeacon(GameManager gm)
        {
            beaconRoot = new GameObject("PA_Beacon").transform;
            beaconRoot.SetParent(gm.Ship.transform, false);
            beaconRoot.localPosition = new Vector3(0f, 7.15f, -8.6f); // on the dorsal fin
            var go = new GameObject("BeaconLight");
            go.transform.SetParent(beaconRoot, false);
            go.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            beacon = go.AddComponent<Light>();
            beacon.type = LightType.Spot;
            beacon.spotAngle = 40f;
            beacon.range = 80f;
            beacon.intensity = 40f;
            beacon.color = new Color(1f, 0.55f, 0.15f);
            beacon.shadows = LightShadows.None;
            beacon.enabled = false;
        }
    }
}
