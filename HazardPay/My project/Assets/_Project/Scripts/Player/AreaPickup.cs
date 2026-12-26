using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>
    /// Hold E on loot: tap picks up the one you're looking at (as always); keep holding and everything small lying
    /// within 2.5 m follows, one after another (a spilled bag, a dead crewmate's stash, a Siphon's hoard), until the
    /// bag is full. Only starts when the press began on a loose item, so holding E on carcasses, valves or levers is
    /// unaffected.
    /// </summary>
    public class AreaPickup : MonoBehaviour
    {
        private const float Radius = 2.5f, HoldBefore = 0.45f, Interval = 0.12f;

        private PlayerRefs refs;
        private bool armed;
        private float pressedAt, next;
        private int taken;

        private void Awake() => refs = GetComponent<PlayerRefs>();

        private void Update()
        {
            if (refs == null || !refs.Health.IsAlive || UIState.CursorNeeded) { armed = false; return; }

            if (Keys.Down(GameKey.Interact))
            {
                armed = refs.Interactor.Target is WorldItem;
                pressedAt = Time.time;
                taken = 0;
            }
            if (!armed) return;
            if (!Keys.Held(GameKey.Interact))
            {
                if (taken > 0) Hud.Toast($"Grabbed {taken} more item{(taken == 1 ? "" : "s")} nearby.", 1.5f);
                armed = false;
                return;
            }
            if (Time.time - pressedAt < HoldBefore || Time.time < next) return;
            next = Time.time + Interval;

            WorldItem nearest = null;
            float best = Radius;
            foreach (WorldItem w in WorldItem.All)
            {
                if (w == null || w.Claimed || w.Item == null || w.Item.twoHanded || w.Item == Core.Content.BearTrapSet) continue;
                float d = Vector3.Distance(w.transform.position, transform.position);
                if (d < best) { best = d; nearest = w; }
            }
            if (nearest == null)
            {
                armed = false;
                if (taken > 0) Hud.Toast($"Grabbed {taken} more item{(taken == 1 ? "" : "s")} nearby.", 1.5f);
                return;
            }
            if (!refs.Inventory.CanFit(nearest.Item, nearest.Count, out _))
            {
                armed = false; // bag full: stop (no bag pop-up mid-sweep)
                PlayerInventory.BagFullFlashUntil = Time.time + 1.5f;
                Hud.Toast("Bag full.", 1.5f);
                return;
            }
            if (nearest.Interact(refs)) taken++;
            else armed = false;
        }
    }
}
