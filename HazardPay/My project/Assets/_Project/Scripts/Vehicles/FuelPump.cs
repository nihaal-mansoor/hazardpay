using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The fuel pump by the ship's ramp. Hold E fills the buggy (1% per 0.1 s) and charges credits as it goes (<see cref="Content.FuelPricePerTank"/>
    /// a tank); a quick tap of E patches the buggy for <see cref="Content.RepairPumpPrice"/> (+50%). The buggy must be within 9 m of the pump.
    /// </summary>
    public class FuelPump : Interactable, IQuickTap
    {
        public const float ReachOfHose = 9f;
        private const float PercentPerSecond = 0.1f; // 1% per 0.1 s

        private bool filling;
        public bool Filling => filling;
        private float debt;                 // fractional credits not yet charged
        private float spokeUntil;
        private PlayerInteractor interactor;

        public override string TaskName => "Fuel";

        /// <summary>Tests: how much the last fill cost.</summary>
        public int LastCharged { get; private set; }

        public static FuelPump Instance { get; private set; }

        protected override void OnEnable()
        {
            base.OnEnable();
            Instance = this;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Instance == this) Instance = null;
        }

        private Buggy Reachable()
        {
            Buggy b = Buggy.Instance;
            return b != null && Vector3.Distance(b.transform.position, transform.position) <= ReachOfHose ? b : null;
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            Buggy b = Reachable();
            if (b == null)
                return new InteractionInfo { Title = "Fuel pump", Details = "The hose reaches the buggy pad.", Action = "", Allowed = false };
            if (b.Fuel >= 0.999f && b.Health >= 0.999f)
                return new InteractionInfo { Title = "Fuel pump", Details = "Full tank, no dents.", Action = "", Allowed = false };
            GameManager gm = GameManager.Instance;
            string action = b.Fuel < 0.999f ? $"Hold E: Fill ({Content.FuelPricePerTank} per tank)" : "";
            if (b.Health < 0.999f) action += (action.Length > 0 ? "  Tap E: Repair " : "Tap E: Repair ") + $"({Content.RepairPumpPrice})";
            return new InteractionInfo
            {
                Title = "Fuel pump",
                Details = "",
                Action = action,
                HoldSeconds = 0.35f,
                Allowed = gm != null && gm.Credits > 0,
                Reason = "No credits for fuel."
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            Buggy b = Reachable();
            if (b == null || b.Fuel >= 0.999f) return false;
            filling = true;
            debt = 0f;
            LastCharged = 0;
            interactor = player.GetComponent<PlayerInteractor>();
            return true;
        }

        /// <summary>A quick tap: patch the buggy for credits (co-op: the host charges the crew and patches it).</summary>
        public bool Tap(PlayerRefs player)
        {
            Buggy b = Reachable();
            GameManager gm = GameManager.Instance;
            if (b == null || gm == null || b.Health >= 0.999f) return false;
            if (b.Networked && !b.IsHostSide)
            {
                if (gm.Credits < Content.RepairPumpPrice) { Hud.Toast($"Repairs cost {Names.Scrip(Content.RepairPumpPrice)}.", 2.5f); return false; }
                b.Link.RequestPumpRepair();
                return true;
            }
            bool ok = ServerTap(out string message);
            if (message != null) Hud.Toast(message, 2.5f);
            return ok;
        }

        /// <summary>Host / offline: the repair itself. The message goes to whoever tapped.</summary>
        public bool ServerTap(out string message)
        {
            message = null;
            Buggy b = Reachable();
            GameManager gm = GameManager.Instance;
            if (b == null || gm == null || b.Health >= 0.999f) return false;
            if (!gm.TrySpend(Content.RepairPumpPrice))
            {
                message = $"Repairs cost {Names.Scrip(Content.RepairPumpPrice)}.";
                return false;
            }
            b.Repair(0.5f);
            message = "The buggy is patched up.";
            return true;
        }

        private float sendPending;

        /// <summary>Pumps fuel for dt seconds (tests call this directly). Returns false when it had to stop.</summary>
        public bool Pump(float dt)
        {
            Buggy b = Reachable();
            GameManager gm = GameManager.Instance;
            if (b == null || gm == null) return false;
            if (b.Networked && !b.IsHostSide)
            {
                // A crewmate holds the nozzle: the host pumps and charges (sent in tenths of a second).
                if (b.Fuel >= 0.999f || gm.Credits <= 0) return false;
                sendPending += dt;
                if (sendPending >= 0.1f) { b.Link.RequestPump(sendPending); sendPending = 0f; }
                return true;
            }
            bool ok = ServerPump(dt, out string message);
            if (message != null && Time.time > spokeUntil) { Hud.Toast(message, 3f); spokeUntil = Time.time + 4f; }
            return ok;
        }

        /// <summary>Host / offline: the fuel and the bill for dt seconds of pumping. A message when it had to stop for lack of credits.</summary>
        public bool ServerPump(float dt, out string message)
        {
            message = null;
            Buggy b = Reachable();
            GameManager gm = GameManager.Instance;
            if (b == null || gm == null) return false;
            float add = Mathf.Min(PercentPerSecond * dt, 1f - b.Fuel);
            if (add <= 0f) return false;
            debt += add * Content.FuelPricePerTank;
            int pay = Mathf.FloorToInt(debt);
            if (pay > 0)
            {
                if (!gm.TrySpend(pay))
                {
                    message = $"Out of {Names.Currency}: the pump shuts off.";
                    return false;
                }
                debt -= pay;
                LastCharged += pay;
            }
            b.AddFuel(add);
            return true;
        }

        private void Update()
        {
            if (!filling) return;
            if (!Keys.Held(GameKey.Interact) || interactor == null || interactor.Target != this || !Pump(Time.deltaTime))
                filling = false;
        }

        public static void Build(Transform parent, Vector3 position, Color body)
        {
            var root = new GameObject("FuelPump").transform;
            root.SetParent(parent, false);
            root.position = position;
            using var surface = PropKit.Use(Surface.Painted);
            PropKit.Block(root, new Vector3(0f, 0.1f, 0f), new Vector3(0.9f, 0.2f, 0.7f), PropKit.DarkSteel);     // plinth
            PropKit.Block(root, new Vector3(0f, 0.85f, 0f), new Vector3(0.6f, 1.3f, 0.5f), body);                  // pump body
            PropKit.Block(root, new Vector3(0f, 1.2f, 0.255f), new Vector3(0.4f, 0.3f, 0.02f), new Color(0.95f, 0.66f, 0.23f), default, true); // display
            PropKit.Block(root, new Vector3(0f, 1.56f, 0f), new Vector3(0.66f, 0.08f, 0.56f), PropKit.DarkSteel);  // cap
            PropKit.Block(root, new Vector3(0.36f, 0.75f, 0f), new Vector3(0.12f, 0.5f, 0.12f), PropKit.Oil);      // hose holder
            PropKit.Block(root, new Vector3(0.52f, 0.35f, 0.05f), new Vector3(0.08f, 0.7f, 0.08f), PropKit.Oil);   // hose hanging down
            PropKit.Solid(root, new Vector3(0.1f, 0.78f, 0f), new Vector3(1.1f, 1.56f, 0.7f));
            root.gameObject.AddComponent<FuelPump>();
        }
    }
}
