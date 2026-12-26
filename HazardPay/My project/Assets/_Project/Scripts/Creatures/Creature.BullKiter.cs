using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Bull Kiter, Region 1's boss (docs/BUILD-PLAN.md T10.3). It comes for whoever carried the lure, charges across open
    /// ground, stomps with an updraft (bladders inflate for 1.2 s, then everyone within 8 m is thrown) and slams its neck
    /// sideways. It has no brain profile: the boss fight code runs it, so health, wounds and leaving work as for any boss.
    /// </summary>
    public partial class Creature
    {
        public const float UpdraftRadius = 8f, UpdraftTellSeconds = 1.2f, SweepTellSeconds = 0.9f;
        public const float UpdraftCooldown = 10f, UpdraftCooldownEnraged = 7f, ChargeCooldown = 9f;

        public bool IsBullKiter => Data != null && Data == Content.BullKiter;
        /// <summary>The bladders are inflating: the updraft lands when this ends.</summary>
        public bool UpdraftTelling => !IsDead && state == State.Tell && attack == AttackType.Updraft;
        /// <summary>The neck is drawn back for a sideways slam.</summary>
        public bool SweepTelling => !IsDead && state == State.Tell && attack == AttackType.NeckSweep;
        /// <summary>Winding up or running a charge.</summary>
        public bool Charging => !IsDead && (state == State.Tell || state == State.Attack) && attack == AttackType.Charge;

        private float nextUpdraft, nextCharge;

        /// <summary>How far the neck slam reaches from its centre.</summary>
        public float SweepReach => Radius + 3.5f;

        private void BullKiterChase(Vector3 playerPos, float distance, bool ready)
        {
            if (ready)
            {
                if (distance <= UpdraftRadius - 1f && Time.time >= nextUpdraft)
                {
                    StartTell(AttackType.Updraft, UpdraftTellSeconds);
                    return;
                }
                if (distance <= SweepReach - 0.7f)
                {
                    StartTell(AttackType.NeckSweep, SweepTellSeconds);
                    return;
                }
                if (distance >= 9f && distance <= 22f && Time.time >= nextCharge && HasLineOfSight())
                {
                    nextCharge = Time.time + ChargeCooldown;
                    StartTell(AttackType.Charge, Data.tellDuration);
                    return;
                }
            }
            MoveTo(playerPos);
        }

        /// <summary>The stomp: a ring of lift that throws every contractor within 8 m up and away.</summary>
        private void DoUpdraft()
        {
            nextUpdraft = Time.time + (enraged ? UpdraftCooldownEnraged : UpdraftCooldown);
            Sfx.PlayAt(Sfx.KickHit, transform.position, 1f);
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            Fx.Burst(transform.position + Vector3.up * 0.3f, new Color(0.85f, 0.9f, 0.55f), 36, 11f, 0.18f);
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || GM.Ship.Contains(t.Transform.position)) continue;
                Vector3 away = t.Transform.position - transform.position;
                away.y = 0f;
                float d = away.magnitude;
                if (d < 20f) t.Shake(0.6f);
                if (d > UpdraftRadius) continue;
                away = d < 0.1f ? transform.forward : away / d;
                t.Hurt(Data.attackDamage * 0.6f * damageMul, away * 15f + Vector3.up * 9f, 0.8f);
            }
        }

        /// <summary>The neck whips across its front: everyone in reach and not behind it is knocked sideways.</summary>
        private void DoNeckSweep()
        {
            Sfx.PlayAt(Sfx.KickHit, transform.position, 1f);
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || GM.Ship.Contains(t.Transform.position)) continue;
                Vector3 to = t.Transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > SweepReach || Vector3.Angle(transform.forward, to) > 120f) continue;
                Vector3 push = transform.right * 11f + to.normalized * 3f + Vector3.up * 3f;
                t.Hurt(Data.attackDamage * 0.8f * damageMul, push, 0.6f);
            }
        }

        /// <summary>Dead: the bladders sag flat and the body settles low, so it can be dragged and towed.</summary>
        private void BullKiterDied()
        {
            BullKiterBody b = GetComponent<BullKiterBody>();
            if (b != null) b.OnDeath();
            if (solid != null) solid.enabled = false; // the upright living capsule would hold the body off the ground
            body.localPosition = new Vector3(0f, 0.95f * SizeScale, 0f);
            if (rig != null) rig.TuckLegs(); // or they would stay in the air where it stood
            if (GetComponent<KiterParts>() != null) return; // the model brings its own empty balloons
            Color slack = KiterModel.DullGold;
            for (int s = -1; s <= 1; s += 2)
                PropKit.Piece(body, LowPoly.Blob(6, 3), new Vector3(s * 0.7f, 0.5f, -0.3f), new Vector3(1.4f, 0.3f, 1.4f), slack);
        }
    }
}
