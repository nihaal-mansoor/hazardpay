using System.Collections;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Place a Brood Lure here at night to summon the Burrow Mother.</summary>
    public class SummoningPad : Interactable
    {
        /// <summary>The summoning window (docs/DESIGN-V2.md section 4): from dusk (18:00) until midnight (clock hour 24).</summary>
        public const float SummonFrom = 18f, SummonUntil = 24f;

        public Transform BossSpawnPoint;
        private bool summoning;

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            var info = new InteractionInfo { Title = "Lure pad", Action = "Hold E: Place the Brood Lure", Allowed = false, HoldSeconds = 1f };

            if (gm.IsBossDefeated(2)) info.Reason = "The Burrow Mother is dead";
            else if (summoning || BossPresent(gm)) info.Reason = "She's already here. Fight!";
            else if (player.Inventory.CountItem(Content.BossLure) == 0) info.Reason = $"Needs a Brood Lure (buy one at {Names.Store})";
            else if (gm.DayCycle.Hour < SummonFrom) info.Reason = "She only answers after sundown (18:00)";
            else if (gm.DayCycle.Hour >= SummonUntil) info.Reason = "Too late. She won't surface before the ship leaves";
            else info.Allowed = true;

            info.Details = "Summons the Burrow Mother. She comes up until midnight and goes home at 02:30."
                           + (gm.BossHealth(2) < 0.999f ? " She remembers her wounds." : "");
            return info;
        }

        /// <summary>The boss is up (on a crewmate's machine, the host's boss shows up as a replica).</summary>
        private static bool BossPresent(GameManager gm) =>
            gm.ActiveBoss != null || Creature.Alive.Exists(c => c != null && c.IsBoss && !c.IsDead);

        public override string TaskName => "Summon boss";

        public override bool Interact(PlayerRefs player)
        {
            if (!Describe(player).Allowed || !player.Inventory.RemoveItem(Content.BossLure, 1))
            {
                Sfx.Play2D(Sfx.Deny);
                return false;
            }
            if (Net.IsClientOnly) NetGame.Instance?.SummonRpc(); // the host spawns her
            else ServerSummon();
            return true;
        }

        /// <summary>The host (or single player) summons the boss; everyone hears and reads about it.</summary>
        public void ServerSummon()
        {
            GameManager gm = GameManager.Instance;
            if (summoning || gm.ActiveBoss != null || gm.IsBossDefeated(2)) return;
            StartCoroutine(Summon());
        }

        private IEnumerator Summon()
        {
            summoning = true;
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            Hud.Announce("The ground trembles under the lure pad...", 3f);
            yield return new WaitForSeconds(2.5f);

            GameManager gm = GameManager.Instance;
            if (gm.State == RunState.Landed)
            {
                gm.ActiveBoss = gm.Spawner.SpawnBoss(BossSpawnPoint.position);
                Sfx.PlayAt(Sfx.Roar, BossSpawnPoint.position, 1f);
                Hud.Announce("THE BURROW MOTHER HAS SURFACED. Burst the three glowing sacs on her back. She goes home at 02:30.", 6f);
            }
            summoning = false;
        }
    }
}
