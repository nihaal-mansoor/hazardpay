using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// The shared run, in co-op (docs/COOP.md): the host publishes the state (quota, scrip, day, clock, conditions),
    /// everyone else mirrors it. Anything that changes shared state (landing, launching, selling, buying, summoning)
    /// is a request to the host. Also relays sounds, messages and XP.
    /// </summary>
    public class NetGame : NetworkBehaviour
    {
        public static NetGame Instance { get; private set; }

        public readonly NetworkVariable<int> State = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Credits = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Quota = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Cycle = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> Day = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> DaysSurvived = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Kills = new NetworkVariable<int>();
        public readonly NetworkVariable<int> TotalEarned = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> BossDefeated = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> Floodlights = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> Upgrades = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Forecast = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Condition = new NetworkVariable<int>();
        public readonly NetworkVariable<float> Elapsed = new NetworkVariable<float>();
        public readonly NetworkVariable<int> Crew = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> RunId = new NetworkVariable<int>();
        public readonly NetworkVariable<int> RunSeed = new NetworkVariable<int>(1);
        /// <summary>The Benefits Package: owned benefits (bit mask), the Loyalty waiver used this pay period, Night Manager used, the extra night seconds.</summary>
        public readonly NetworkVariable<int> OwnedBenefits = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> LoyaltyUsed = new NetworkVariable<bool>();
        public readonly NetworkVariable<bool> NightManagerUsed = new NetworkVariable<bool>();
        public readonly NetworkVariable<float> NightExtra = new NetworkVariable<float>();
        /// <summary>Credits lost to fragile-haul breakage today (the shift report line).</summary>
        public readonly NetworkVariable<int> Breakage = new NetworkVariable<int>();
        /// <summary>The crew owns a hand sled (Vehicles/Sled; the store shows "Owned").</summary>
        public readonly NetworkVariable<bool> SledOwned = new NetworkVariable<bool>();
        /// <summary>The crew's deeds as a bit mask (Core/Deeds); the host earns them, crewmates copy the mask.</summary>
        public readonly NetworkVariable<int> DeedMask = new NetworkVariable<int>();
        /// <summary>The vat recipes the crew has discovered (bit mask, Core/Recipes).</summary>
        public readonly NetworkVariable<int> RecipeMask = new NetworkVariable<int>();
        /// <summary>S2: unlocked regions (bit mask, region 1 = bit 0), the gates that stand open right now (bit = the region it leads to),
        /// and the buggy's issue flag (GameManager.BuggyIssued).</summary>
        public readonly NetworkVariable<int> RegionsUnlocked = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> GateMask = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> BuggyIssued = new NetworkVariable<bool>();

        private float nextClock;
        private int sentStockVersion = -1, knownClients;
        private float stockResendAt = -1f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer) Publish(true);
            else { RecordWall.HostBoard = null; Recipes.BeginMirror(); }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            RecordWall.HostBoard = null;
        }

        private void Update()
        {
            if (!IsSpawned || GameManager.Instance == null) return;
            if (IsServer) { Publish(false); PublishStock(); CrewGear.HostTick(); }
            else
            {
                GameManager.Instance.ApplyMirror(this);
                Core.Breakage.Total = Breakage.Value;
                Vehicles.Sled.MirrorOwned(SledOwned.Value);
                Deeds.Mirror(DeedMask.Value);
                Recipes.Mirror(RecipeMask.Value);
                World.RegionGate.ApplyOpenMask(GateMask.Value); // the host's gates, as they stand (a no-op when nothing changed)
            }
        }

        /// <summary>Host: the ship stock and the Record Wall go to the crew whenever they change (and again shortly after someone joins).</summary>
        private void PublishStock()
        {
            int clients = NetworkManager.ConnectedClientsIds.Count;
            if (clients != knownClients)
            {
                knownClients = clients;
                stockResendAt = Time.unscaledTime + 1.5f; // give a newcomer a moment to spawn this object
            }
            bool resend = stockResendAt > 0f && Time.unscaledTime >= stockResendAt;
            if (resend) stockResendAt = -1f;
            if (ShipStock.Version != sentStockVersion || resend)
            {
                sentStockVersion = ShipStock.Version;
                StockRpc(Organs.Encode(ShipStock.Items));
            }
            if (HuntRecords.Version != sentBoardVersion || resend)
            {
                sentBoardVersion = HuntRecords.Version;
                NetPlayer me = NetPlayer.For(NetworkManager.LocalClientId);
                BoardRpc(RecordWall.Board(me != null ? me.DisplayName : null));
            }
        }

        private int sentBoardVersion = -1;

        /// <summary>The Record Wall belongs to the ship: crewmates see the host's records on it (their own book stays theirs).</summary>
        [Rpc(SendTo.NotServer)]
        private void BoardRpc(string board) => RecordWall.HostBoard = board;

        [Rpc(SendTo.NotServer)]
        private void StockRpc(string items) => ShipStock.Mirror(Organs.Decode(items));

        private void Publish(bool force)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            State.Value = (int)gm.State;
            Credits.Value = gm.Credits;
            Quota.Value = gm.Quota;
            Cycle.Value = gm.Cycle;
            Day.Value = gm.Day;
            DaysSurvived.Value = gm.DaysSurvived;
            Kills.Value = gm.Kills;
            TotalEarned.Value = gm.TotalEarned;
            BossDefeated.Value = gm.BossDefeated;
            Floodlights.Value = gm.HasFloodlights;
            Upgrades.Value = (int)gm.Upgrades;
            Forecast.Value = (int)Conditions.Forecast;
            Condition.Value = (int)Conditions.Current;
            Crew.Value = Mathf.Max(1, NetworkManager.ConnectedClientsIds.Count);
            RunId.Value = gm.RunId;
            RunSeed.Value = gm.RunSeed;
            OwnedBenefits.Value = Benefits.Owned;
            LoyaltyUsed.Value = Benefits.LoyaltyUsed;
            NightManagerUsed.Value = Benefits.NightManagerUsed;
            NightExtra.Value = gm.DayCycle.ExtraSeconds;
            Breakage.Value = Core.Breakage.Total;
            SledOwned.Value = Vehicles.Sled.Owned;
            DeedMask.Value = Deeds.Mask;
            RecipeMask.Value = Recipes.Mask;
            RegionsUnlocked.Value = gm.RegionsUnlocked;
            GateMask.Value = World.RegionGate.OpenMask();
            BuggyIssued.Value = gm.BuggyIssued;
            if (force || Time.unscaledTime >= nextClock)
            {
                nextClock = Time.unscaledTime + 0.25f;
                Elapsed.Value = gm.DayCycle.Elapsed;
            }
        }

        // ---------- Requests to the host ----------

        public enum Action { BeginRun, Land, Launch, SkipToNight, Travel, Continue, Restart }

        [Rpc(SendTo.Server)]
        public void RequestRpc(int action)
        {
            GameManager gm = GameManager.Instance;
            switch ((Action)action)
            {
                case Action.BeginRun: gm.BeginRun(); break;
                case Action.Land: gm.Land(); break;
                case Action.Launch: gm.LaunchNow(); break;
                case Action.SkipToNight: gm.SkipToNight(); break;
                case Action.Travel: gm.TravelToPlanet2(); break;
                case Action.Continue: gm.ContinueAfterVictory(); break;
                case Action.Restart: gm.Restart(); break;
            }
        }

        /// <summary>A crewmate sold their loot at the Intake Chute (the host also sells what's in the cargo hold, and the ship stock if asked).</summary>
        [Rpc(SendTo.Server)]
        public void SellRpc(int carriedValue, bool withStock)
        {
            if (withStock) carriedValue += ShipStock.TakeAll(); // the cut organs belong to the host's list
            GameManager.Instance.SellAtChute(carriedValue);
        }

        /// <summary>A message for one crewmate (e.g. "Hold's full" for whoever put the 13th body down).</summary>
        [Rpc(SendTo.Server)]
        public void AnimalCallRpc(Vector3 at, RpcParams rpcParams = default)
        {
            CallAnswer answer = AnimalCall.Answer(at);
            AnimalCallResultRpc((int)answer, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void AnimalCallResultRpc(int answer, RpcParams rpcParams) => AnimalCall.Tell((CallAnswer)answer);

        [Rpc(SendTo.SpecifiedInParams)]
        public void TellRpc(string text, float seconds, RpcParams rpcParams)
        {
            Hud.Toast(text, seconds);
            if (text.Contains("Hold's full")) Carcass.NoteFullWarning();
        }

        /// <summary>The host hands a crewmate the bolts that were stuck in a body they picked up or cut.</summary>
        [Rpc(SendTo.SpecifiedInParams)]
        public void BoltsBackRpc(int count, RpcParams rpcParams) => Carcass.GiveBolts(GameManager.Instance.Player, count);

        /// <summary>Someone fired the crossbow: everyone else sees the bolt fly (it only hits on the shooter's machine).</summary>
        [Rpc(SendTo.NotMe)]
        public void BoltFlightRpc(Vector3 from, Vector3 velocity) => CrossbowBolt.LaunchVisual(from, velocity);

        // ---------- The cutting table (World/CutTable, UI/CutView): the host rolls, the cutter cuts, everyone aboard sees ----------

        /// <summary>A crewmate wants to cut this body open.</summary>
        [Rpc(SendTo.Server)]
        public void CutRequestRpc(ulong carcassId, RpcParams rpcParams = default)
        {
            ulong who = rpcParams.Receive.SenderClientId;
            Carcass c = FindCarcass(carcassId);
            string organs = c != null ? CutTable.ServerBeginCut(c, who) : null;
            if (organs == null) CutDeniedRpc(RpcTarget.Single(who, RpcTargetUse.Temp));
            else CutBeginRpc(carcassId, organs, RpcTarget.Single(who, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CutBeginRpc(ulong carcassId, string organs, RpcParams rpcParams) => CutTable.ClientBeginCut(FindCarcass(carcassId), organs);

        [Rpc(SendTo.SpecifiedInParams)]
        private void CutDeniedRpc(RpcParams rpcParams) => Hud.Toast("Someone is already cutting it", 2f);

        /// <summary>A crewmate's cut got further: which organs are damaged, came out or stay inside (<see cref="CutTable.Pack"/>).</summary>
        [Rpc(SendTo.Server)]
        public void CutResultRpc(ulong carcassId, int nickedMask, bool bileBurst, RpcParams rpcParams = default)
        {
            Carcass c = FindCarcass(carcassId);
            if (c != null) CutTable.ServerFinishCut(c, rpcParams.Receive.SenderClientId, nickedMask);
        }

        /// <summary>The crewmate's cut view closed (the reveal is over, or they cancelled).</summary>
        [Rpc(SendTo.Server)]
        public void CutClosedRpc(ulong carcassId, bool cancelled, RpcParams rpcParams = default)
        {
            Carcass c = FindCarcass(carcassId);
            if (c != null) CutTable.ServerCloseCut(c, rpcParams.Receive.SenderClientId, cancelled);
        }

        /// <summary>Everyone (but the cutter, who has the close-up) sees the organs come out at the table.</summary>
        [Rpc(SendTo.Everyone)]
        public void CutRevealRpc(string organs, Vector3 at, ulong cutter)
        {
            if (cutter != NetworkManager.LocalClientId) CutReveal.Play(Organs.Decode(organs), at);
        }

        /// <summary>A cut body was cleared away: crewmates draw the remains where it lay.</summary>
        [Rpc(SendTo.NotServer)]
        public void RemainsRpc(Vector3 bottom, Vector3 size) => CutTable.RemainsAt(bottom, size);

        public Carcass FindCarcass(ulong objectId)
        {
            if (NetworkManager == null || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject obj) || obj == null) return null;
            return obj.GetComponent<Carcass>();
        }

        // ---------- The vat (World/Vat): the host takes the organs and makes the product ----------

        /// <summary>A crewmate wants these organs mixed (packed like the stock, matched against the host's).</summary>
        [Rpc(SendTo.Server)]
        public void VatMixRpc(string organs, RpcParams rpcParams = default)
        {
            ulong who = rpcParams.Receive.SenderClientId;
            World.Vat vat = World.Vat.Instance;
            if (vat == null) return;
            bool busy = vat.Busy;
            if (!vat.ServerMix(World.Vat.Match(Organs.Decode(organs)))) // someone was quicker: say so, their panel has closed
                TellRpc(busy ? "The vat is already bubbling." : "Those organs are gone.", 3f, RpcTarget.Single(who, RpcTargetUse.Temp));
        }

        /// <summary>Everyone aboard hears and sees the vat work.</summary>
        [Rpc(SendTo.NotServer)]
        public void VatBubbleRpc() { if (World.Vat.Instance != null) World.Vat.Instance.Bubble(); }

        // ---------- Co-op test probe (Net/CoopProbe: a copy started with -coop-probe obeys the host's test commands) ----------

        [Rpc(SendTo.NotServer)]
        public void ProbeRpc(string command) => CoopProbe.Receive(command);

        [Rpc(SendTo.Server)]
        public void ProbeReportRpc(string line, RpcParams rpcParams = default) => CoopProbe.Report(rpcParams.Receive.SenderClientId, line);

        /// <summary>A crewmate wants to buy something: the host spends the shared scrip and answers.</summary>
        [Rpc(SendTo.Server)]
        public void BuyRpc(int kind, int price, RpcParams rpcParams = default)
        {
            bool ok = Shop.IsOpen((ShopKind)kind, GameManager.Instance) && GameManager.Instance.TrySpend(price); // the host decides what is on sale
            if (ok) Shop.ApplyShipWide((ShopKind)kind, GameManager.Instance, NetPlayer.For(rpcParams.Receive.SenderClientId));
            BuyResultRpc(kind, ok, price, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BuyResultRpc(int kind, bool ok, int price, RpcParams rpcParams)
        {
            Shop.CompleteRemotePurchase((ShopKind)kind, ok, price);
        }

        [Rpc(SendTo.Server)]
        public void NoiseRpc(Vector3 position, float radius) => Noise.MakeLocal(position, radius);

        [Rpc(SendTo.Server)]
        public void ScentRpc(Vector3 position) => Noise.CarcassOpenedLocal(position);

        /// <summary>A crewmate broke something they carried: it counts on the host's shift report.</summary>
        [Rpc(SendTo.Server)]
        public void BreakageRpc(int lost) => Core.Breakage.Total += Mathf.Max(0, lost);

        /// <summary>A crewmate dropped something: only the host can create networked items.</summary>
        [Rpc(SendTo.Server)]
        public void SpawnItemRpc(int itemId, int count, int value, Vector3 position)
        {
            ItemData item = Content.ItemById(itemId);
            if (item != null) WorldItem.Spawn(item, count, value, position);
        }

        /// <summary>A crewmate picked something up: the first one to ask gets it.</summary>
        [Rpc(SendTo.Server)]
        public void PickupRpc(ulong objectId, RpcParams rpcParams = default)
        {
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject obj) || obj == null) return;
            var item = obj.GetComponent<WorldItem>();
            if (item == null || item.Claimed) return;
            item.Claimed = true;
            GrantRpc(Content.IdOf(item.GivesAs), item.Count, item.GivesAs != item.Item ? 0 : item.Value, false, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp)); // a set trap comes back as a plain one
            Destroy(obj.gameObject);
        }

        /// <summary>The host hands a crewmate an item they picked up or harvested.</summary>
        [Rpc(SendTo.SpecifiedInParams)]
        public void GrantRpc(int itemId, int count, int value, bool harvested, RpcParams rpcParams)
        {
            ItemData item = Content.ItemById(itemId);
            if (item != null) WorldItem.Receive(item, count, value, harvested);
        }

        /// <summary>A crewmate placed a Brood Lure at the standing stones.</summary>
        [Rpc(SendTo.Server)]
        public void SummonRpc()
        {
            GameManager gm = GameManager.Instance;
            if (gm.Pad != null) gm.Pad.ServerSummon();
        }

        // ---------- From the host to everyone ----------

        /// <summary>A message for the whole crew (the host has already shown it).</summary>
        [Rpc(SendTo.NotServer)]
        public void AnnounceRpc(string text, float seconds) => Hud.Toast(text, seconds);

        /// <summary>Host: the crewmates read what the host just announced on its own screen (nothing offline).</summary>
        public static void TellCrew(string text, float seconds)
        {
            if (Net.IsOnline && Net.IsServer && Instance != null && Instance.IsSpawned) Instance.AnnounceRpc(text, seconds);
        }

        /// <summary>Host: a line for Mr. Wick to read out on every machine.</summary>
        public static void PaForAll(string line)
        {
            ShipPA.Say(line);
            if (Net.IsOnline && Net.IsServer && Instance != null && Instance.IsSpawned) Instance.PaRpc(line);
        }

        [Rpc(SendTo.NotServer)]
        private void PaRpc(string line) => ShipPA.Say(line);

        /// <summary>A pinned crewmate lit their flare: the host decides whether it was in time.</summary>
        [Rpc(SendTo.Server)]
        public void StalkerFlareRpc(RpcParams rpcParams = default)
        {
            NetPlayer who = NetPlayer.For(rpcParams.Receive.SenderClientId);
            if (who != null) Creatures.StalkerDirector.Instance.FlareEscape(who);
        }

        /// <summary>The Stalker fired its stolen gun: every crewmate sees the tracer and the impact.</summary>
        [Rpc(SendTo.NotServer)]
        public void StalkerShotRpc(Vector3 from, Vector3 to, bool bolt) => Creatures.StalkerGun.Show(from, to, bolt);

        /// <summary>By day only its footprints are found.</summary>
        [Rpc(SendTo.NotServer)]
        public void StalkerPrintsRpc(Vector3 from, float yaw, int count) => Creatures.StalkerPrints.Lay(from, yaw, count);

        /// <summary>A night hunt is coming: everyone near its target hears the call (Creatures/Director).</summary>
        [Rpc(SendTo.Everyone)]
        public void HuntCallRpc(Vector3 from, Vector3 targetPos) => Creatures.Director.PlayHuntCall(from, targetPos);

        /// <summary>XP for a kill, shared with everyone nearby (docs/GDD.md: XP is shared with nearby teammates).</summary>
        [Rpc(SendTo.Everyone)]
        public void XpRpc(int xp, Vector3 position) => GameManager.Instance.ReceiveXp(xp, position);

        /// <summary>The host restarted the contract: everyone resets their own gear.</summary>
        [Rpc(SendTo.NotServer)]
        public void RestartRpc() => GameManager.Instance.ResetLocalForNewRun();

        /// <summary>A positional sound, played on everyone else's machine.</summary>
        [Rpc(SendTo.NotMe)]
        public void SfxRpc(int clip, Vector3 position, float volume) => Sfx.PlayAtLocal(Sfx.ById(clip), position, volume);

        /// <summary>A dead crewmate asks to be re-issued aboard the ship (the host charges the fee).</summary>
        [Rpc(SendTo.Server)]
        public void RespawnRpc(RpcParams rpcParams = default) => GameManager.Instance.ServerRespawn(rpcParams.Receive.SenderClientId);

        // ---------- The Benefits Package (Core/Benefits) ----------

        /// <summary>The host opened the offer: every machine shows the same cards.</summary>
        [Rpc(SendTo.Everyone)]
        public void BenefitOfferRpc(int a, int b, int c)
        {
            var list = new System.Collections.Generic.List<BenefitId>();
            foreach (int i in new[] { a, b, c }) if (i >= 0) list.Add((BenefitId)i);
            Benefits.OpenLocal(list.ToArray());
        }

        [Rpc(SendTo.Server)]
        public void BenefitVoteRpc(int index, RpcParams rpcParams = default) => Benefits.HostVote(rpcParams.Receive.SenderClientId, index);

        /// <summary>The vote is settled.</summary>
        [Rpc(SendTo.Everyone)]
        public void BenefitChosenRpc(int id) => Benefits.CloseLocal((BenefitId)id);

        // ---------- Rendering the fallen (World/DepositChute) ----------

        /// <summary>A crewmate holds a body at the Intake Chute: the host checks and renders it.</summary>
        [Rpc(SendTo.Server)]
        public void RenderRpc(RpcParams rpcParams = default) => GameManager.Instance.ServerRender(rpcParams.Receive.SenderClientId);

        /// <summary>Everyone sees the YIELD line and hears Mr. Wick.</summary>
        [Rpc(SendTo.Everyone)]
        public void RenderedRpc(string name, int weight, int credits) => GameManager.Instance.NoteRendered(name, weight, credits);

        // ---------- Doors, valves, the breaker, lockers (World/Switchable) ----------

        /// <summary>Someone used a switchable object: the host makes it so for everyone.</summary>
        [Rpc(SendTo.Server)]
        public void SwitchRpc(int id, bool on) => SwitchStateRpc(id, on);

        [Rpc(SendTo.Everyone)]
        public void SwitchStateRpc(int id, bool on) => World.Switchable.Receive(id, on);

        // ---------- The ship pet (World/ShipPet): the host runs it, clients mirror and ask ----------

        [Rpc(SendTo.NotServer)]
        public void PetStateRpc(Vector3 local, float yaw, bool nap, ulong carrier) => World.ShipPet.Instance?.ReceiveState(local, yaw, nap, carrier);

        /// <summary>0 pet it, 1 pick it up, 2 put it down.</summary>
        [Rpc(SendTo.Server)]
        public void PetRequestRpc(int action, RpcParams rpcParams = default) => World.ShipPet.Instance?.HandleRequest(action, rpcParams.Receive.SenderClientId);

        /// <summary>0 petted, 1 wriggled free, 2 picked up: everyone plays the wiggle and the squeak.</summary>
        [Rpc(SendTo.Everyone)]
        public void PetReactRpc(int kind) => World.ShipPet.Instance?.ReactLocal(kind);
    }
}
