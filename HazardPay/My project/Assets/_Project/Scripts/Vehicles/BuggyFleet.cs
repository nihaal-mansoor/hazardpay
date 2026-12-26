using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The run's one buggy: issued at the first landing, kept (fuel and damage) when it rides the ship out on the parking pad, lost when
    /// it is left anywhere else (150 credits to replace it the next day). The buggy object itself only exists while the ship is landed.
    /// </summary>
    public static class BuggyFleet
    {
        /// <summary>Fuel (0..1) and health (0..1) kept between landings while the buggy is aboard.</summary>
        public static float Fuel = Content.BuggyStartFuel, Health = 1f;
        /// <summary>It was left outside at the last launch: the next landing charges the replacement fee.</summary>
        public static bool Lost;
        /// <summary>The "issued" announcement is waiting for the next landing.</summary>
        public static bool IssueAnnouncement;
        /// <summary>What the last landing charged (tests and the fee toast).</summary>
        public static int LastFee;
        private static int hintedOn;

        /// <summary>There is a buggy and it isn't on its pad: it stays behind, with whatever is on it, if the ship leaves now.</summary>
        public static bool OffPad => Buggy.Instance != null && !BuggyPad.Contains(Buggy.Instance);

        /// <summary>The driver got out near the ship but off the pad: told once a day what that would cost.</summary>
        public static void OnDriverOut(Buggy b)
        {
            GameManager gm = GameManager.Instance;
            int today = gm != null ? gm.Cycle * 100 + gm.Day : 0;
            if (gm == null || gm.State != RunState.Landed || hintedOn == today || BuggyPad.Contains(b)) return;
            if ((b.transform.position - BuggyPad.Centre).sqrMagnitude > 30f * 30f) return;
            hintedOn = today;
            Hud.Toast("Park on the painted pad before launch, or the buggy stays behind.", 5f);
        }

        public static void ResetRun(GameManager gm)
        {
            if (gm != null) gm.BuggyIssued = false;
            Fuel = Content.BuggyStartFuel;
            Health = 1f;
            Lost = false;
            IssueAnnouncement = false;
            LastFee = 0;
            hintedOn = 0;
            Buggy.Despawn();
        }

        /// <summary>Loading a save: put the fleet's kept state back (the buggy itself appears at the next landing).</summary>
        public static void Restore(GameManager gm, bool issued, float fuel, float health, bool lost, bool announcement)
        {
            ResetRun(gm);
            if (gm != null) gm.BuggyIssued = issued;
            Fuel = Mathf.Clamp01(fuel);
            Health = Mathf.Clamp01(health);
            Lost = lost;
            IssueAnnouncement = announcement;
        }

        /// <summary>The company hands over a utility vehicle: it waits by the ramp from the first landing of a run.</summary>
        public static void Issue(GameManager gm)
        {
            if (gm.BuggyIssued) return;
            gm.BuggyIssued = true;
            Fuel = Content.BuggyStartFuel;
            Health = 1f;
            Lost = false;
            IssueAnnouncement = true;
        }

        /// <summary>Landing: the buggy waits by the ramp (replaced, for a fee, if it was lost).</summary>
        public static void OnLand(GameManager gm)
        {
            if (gm == null) return;
            if (!gm.BuggyIssued) Issue(gm);
            if (Lost)
            {
                int fee = Mathf.Min(Content.BuggyReplaceFee, gm.Credits);
                LastFee = fee;
                if (fee > 0) gm.TrySpend(fee);
                Fuel = Content.BuggyStartFuel;
                Health = 1f;
                Lost = false;
                Say($"{Names.Mascot}: Last day's vehicle was reclassified as a local asset. A replacement has been requisitioned ({Names.Scrip(fee)}). Thanks for your service!", 7f);
            }
            Buggy b = Buggy.SpawnAtShip(); // co-op: the host spawns it on the network for the crew
            b.ApplyState(Fuel, Health);
            if (IssueAnnouncement)
            {
                IssueAnnouncement = false;
                Sfx.Play2D(Sfx.PaChime, 0.8f);
                Say($"{Names.Mascot}: {Names.Corp} has issued your crew a utility vehicle. The first tank is on us!", 7f);
            }
        }

        /// <summary>A line for the whole crew (the host shows it and sends it on).</summary>
        private static void Say(string text, float seconds)
        {
            Hud.Toast(text, seconds);
            if (Networking.Net.IsOnline && Networking.Net.IsServer && Networking.NetGame.Instance != null && Networking.NetGame.Instance.IsSpawned)
                Networking.NetGame.Instance.AnnounceRpc(text, seconds);
        }

        /// <summary>Launch: a buggy on the parking pad rides along (fuel and damage persist); anywhere else it is lost.
        /// Co-op: only the host keeps the fleet; a crewmate just gets out of its seat (the host despawns the buggy for everyone).</summary>
        public static void OnLaunch(GameManager gm)
        {
            JerryCan.DestroyAll();
            Buggy b = Buggy.Instance;
            if (b == null) return;
            if (Networking.Net.IsClientOnly)
            {
                b.ExitLocalSeat(true);
                return;
            }
            if (BuggyPad.Contains(b))
            {
                Fuel = b.Fuel;
                Health = b.Health;
            }
            else
            {
                Lost = true;
                Say("The buggy was left behind.", 4f);
            }
            Buggy.Despawn();
        }
    }
}
