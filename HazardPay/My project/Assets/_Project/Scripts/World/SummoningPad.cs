using System.Collections;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Place a Boss Lure here at night to summon the Burrow Mother.
    /// </summary>
    public class SummoningPad : Interactable
    {
        public Transform BossSpawnPoint;
        private bool summoning;

        public override string GetPrompt(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (gm.BossDefeated) return "The summoning site is silent. The Burrow Mother is dead.";
            if (summoning || gm.ActiveBoss != null) return "The Burrow Mother is here. Fight!";
            if (player.Inventory.CountItem(Content.BossLure) == 0) return "Summoning site: needs a Boss Lure (buy one at the terminal)";
            if (!gm.DayCycle.IsNight) return "Summoning site: the lure only works at night";
            return "E: Place the Boss Lure and summon the Burrow Mother";
        }

        public override void Interact(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (gm.BossDefeated || summoning || gm.ActiveBoss != null || !gm.DayCycle.IsNight ||
                !player.Inventory.RemoveItem(Content.BossLure, 1))
            {
                Sfx.Play2D(Sfx.Deny);
                return;
            }

            StartCoroutine(Summon());
        }

        private IEnumerator Summon()
        {
            summoning = true;
            Sfx.Play2D(Sfx.Roar);
            Hud.Toast("The ground trembles...", 3f);
            yield return new WaitForSeconds(2.5f);

            GameManager gm = GameManager.Instance;
            if (gm.State == RunState.Landed)
            {
                gm.ActiveBoss = gm.Spawner.SpawnBoss(BossSpawnPoint.position);
                Sfx.Play2D(Sfx.Roar);
                Hud.Toast("THE BURROW MOTHER HAS SURFACED. Aim for the glowing weak point on her back.", 5f);
            }
            summoning = false;
        }
    }
}
