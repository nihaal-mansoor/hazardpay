using HazardPay.Data;
using HazardPay.Networking;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Fragile haul: salvage and trophies lose sell value when they are bumped or dropped (docs/MECHANICS-PROPOSALS.md).
    /// Impacts above <see cref="SafeSpeed"/> cost a share of the value, scaled by the item's <c>fragility</c>; the
    /// value never falls below <see cref="FloorShare"/> of the item's base price. The day's total is kept for the
    /// shift report ("Breakage: -36 credits"). Pure maths here; WorldItem and PlayerInventory call it.
    /// </summary>
    public static class Breakage
    {
        /// <summary>Impact speed (m/s) below which nothing breaks: a gentle drop from the hands.</summary>
        public const float SafeSpeed = 3.8f;
        /// <summary>Share of the value lost per m/s over the safe speed, at fragility 1.</summary>
        public const float LossPerMetre = 0.1f;
        /// <summary>Value never drops below this share of base price (item.sellValue x count).</summary>
        public const float FloorShare = 0.3f;

        /// <summary>Credits lost to breakage today (host's tally; mirrored to crewmates).</summary>
        public static int Total;

        /// <summary>Raised on the host / solo when value is lost (position, lost credits): effects hook here.</summary>
        public static event System.Action<Vector3, int> Broke;

        public static void ResetDay() => Total = 0;

        /// <summary>The share of value an impact at this speed costs this item (0 when it is sturdy or the hit is soft).</summary>
        public static float LossShare(ItemData item, float speed)
        {
            if (item == null || item.fragility <= 0f) return 0f;
            return Mathf.Clamp01(item.fragility * Mathf.Clamp(speed - SafeSpeed, 0f, 14f) * LossPerMetre);
        }

        /// <summary>The value after an impact (never below the floor, never an increase).</summary>
        public static int Damaged(ItemData item, int count, int value, float speed)
        {
            float share = LossShare(item, speed);
            if (share <= 0f || value <= 0) return value;
            int floor = Mathf.RoundToInt(item.sellValue * Mathf.Max(1, count) * FloorShare);
            int lost = Mathf.RoundToInt(value * share);
            return Mathf.Max(value - lost, Mathf.Min(value, floor));
        }

        /// <summary>Books a loss for the report. In co-op a crewmate's loss is sent to the host's tally.</summary>
        public static void Record(int lost, Vector3 at)
        {
            if (lost <= 0) return;
            if (Net.IsClientOnly) NetGame.Instance?.BreakageRpc(lost);
            else Total += lost;
            Broke?.Invoke(at, lost);
        }

        /// <summary>Apply a bump to something carried in the bag or hands; returns the new value.</summary>
        public static int Carried(ItemData item, int count, int value, float speed, Vector3 at)
        {
            int now = Damaged(item, count, value, speed);
            if (now < value)
            {
                Record(value - now, at);
                Particles.Burst(Puff.Dust, at, Vector3.up, 8, new Color(0.7f, 0.65f, 0.55f), 0.6f);
                Sfx.PlayAtLocal(Sfx.Crack, at, 0.8f);
            }
            return now;
        }
    }
}
