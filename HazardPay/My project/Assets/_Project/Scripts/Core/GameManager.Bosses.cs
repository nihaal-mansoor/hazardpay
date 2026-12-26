using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Region bosses (T8 item 3, M4.3). Each region's boss has its own wounds, and its own licence: the deed earned when its
    /// carcass is inside the hold, which opens the next region at the next landing. A boss that was killed but never brought
    /// home can be called again.
    /// </summary>
    public partial class GameManager
    {
        private readonly float[] bossHealth = { 1f, 1f, 1f, 1f, 1f };
        private readonly int[] bossSacs = new int[Regions.Count];

        private static int Slot(int region) => Mathf.Clamp(region, 1, Regions.Count) - 1;

        /// <summary>The region a species is the boss of, or 0.</summary>
        public static int BossRegion(string species)
        {
            if (species == Content.BullKiter.displayName) return 1;
            if (species == Content.BurrowMother.displayName) return 2; // in older saves
            SpeciesKit kit = SpeciesKits.For(species);
            return kit != null && kit.Boss ? kit.Region : 0;
        }

        /// <summary>The boss of the last region that exists: its licence opens the next planet (Region 5's, once that is built).</summary>
        public static int FinalBossRegion
        {
            get
            {
                for (int id = Regions.Count; id > 1; id--)
                    if (Regions.Get(id).Built) return id;
                return 1;
            }
        }

        /// <summary>This region's licence is held: its boss answers no more lures.</summary>
        public bool IsBossDefeated(int region) => Deeds.Has(Deeds.WeaponDeed(region));

        /// <summary>A region boss's health left from earlier summons this run (share of the maximum).</summary>
        public float BossHealth(int region) => bossHealth[Slot(region)];
        public int BossSacs(int region) => bossSacs[Slot(region)];

        public void SetBossWounds(int region, float health, int sacs)
        {
            if (region < 1 || region > Regions.Count) return;
            bossHealth[Slot(region)] = health;
            bossSacs[Slot(region)] = sacs;
        }

        private void ResetBosses()
        {
            for (int i = 0; i < Regions.Count; i++) { bossHealth[i] = 1f; bossSacs[i] = 0; }
            BossDefeated = false;
        }

        public void OnBossKilled(string bossName = "Burrow Mother")
        {
            ActiveBoss = null;
            int region = BossRegion(bossName);
            if (region == 0) return;
            SetBossWounds(region, 1f, 0); // dead: if the body is lost, the next one to answer is unhurt
            AnnounceToAll($"The {bossName} is down. Haul the carcass to the ship to qualify for the next Survey Licence.", 9f);
        }

        /// <summary>The region whose Survey Licence is for sale: the boss before it is beaten and it isn't open yet. 0 for none.</summary>
        public int LicenceForSale
        {
            get
            {
                for (int id = 2; id <= Regions.Count; id++)
                    if (Regions.Get(id).Built && !Regions.IsUnlocked(id) && IsBossDefeated(id - 1)) return id;
                return 0;
            }
        }

        /// <summary>A boss carcass is aboard (host or solo): the next region's licence goes on sale. Safe to call again: a loaded save raises it a second time.</summary>
        public void GrantLicence(int region)
        {
            if (region < 1 || region > Regions.Count) return;
            bool first = Deeds.Earn(Deeds.WeaponDeed(region));
            if (region == FinalBossRegion) BossDefeated = true;
            if (!first) return;
            Region next = Regions.Get(region + 1);
            if (next != null && next.Built)
                NetGame.PaForAll($"You qualify for {next.Name}! The Survey Licence is at Requisitions for {Names.Scrip(Content.LicencePrices[next.Id])}. Do enjoy the new scenery.");
            if (region == FinalBossRegion)
                AnnounceToAll($"Coordinates for {Names.Planet2} received. Set them at the nav table.", 9f);
        }

        private static void AnnounceToAll(string line, float seconds)
        {
            Hud.Announce(line, seconds);
            NetGame.TellCrew(line, seconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookBosses()
        {
            Carcass.BossBroughtAboard -= OnBossAboard;
            Carcass.BossBroughtAboard += OnBossAboard;
        }

        private static void OnBossAboard(Carcass body)
        {
            if (Instance != null && body != null) Instance.GrantLicence(BossRegion(body.SpeciesId));
        }
    }
}
