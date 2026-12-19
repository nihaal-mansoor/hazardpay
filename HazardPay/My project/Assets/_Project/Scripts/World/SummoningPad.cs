using System.Collections;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Place a Brood Lure here at night to summon the Burrow Mother.</summary>
    public class SummoningPad : Interactable
    {
        public Transform BossSpawnPoint;
        private bool summoning;

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            var info = new InteractionInfo { Title = "Standing stones", Action = "Hold E: Place the Brood Lure", Allowed = false, HoldSeconds = 1f };

            if (gm.BossDefeated) info.Reason = "The Burrow Mother is dead";
            else if (summoning || gm.ActiveBoss != null) info.Reason = "She's already here. Fight!";
            else if (player.Inventory.CountItem(Content.BossLure) == 0) info.Reason = $"Needs a Brood Lure (buy one at {Names.Store})";
            else if (!gm.DayCycle.IsNight) info.Reason = "The lure only works at night";
            else info.Allowed = true;

            info.Details = "Summons the Burrow Mother";
            return info;
        }

        public override string TaskName => "Summon boss";

        public override bool Interact(PlayerRefs player)
        {
            if (!Describe(player).Allowed || !player.Inventory.RemoveItem(Content.BossLure, 1))
            {
                Sfx.Play2D(Sfx.Deny);
                return false;
            }
            StartCoroutine(Summon());
            return true;
        }

        private IEnumerator Summon()
        {
            summoning = true;
            Sfx.Play2D(Sfx.Tremor);
            Hud.Toast("The ground trembles...", 3f);
            yield return new WaitForSeconds(2.5f);

            GameManager gm = GameManager.Instance;
            if (gm.State == RunState.Landed)
            {
                gm.ActiveBoss = gm.Spawner.SpawnBoss(BossSpawnPoint.position);
                Sfx.Play2D(Sfx.Roar);
                Hud.Toast("THE BURROW MOTHER HAS SURFACED. Get behind her: shoot the three glowing sacs on her back.", 6f);
            }
            summoning = false;
        }
    }
}
