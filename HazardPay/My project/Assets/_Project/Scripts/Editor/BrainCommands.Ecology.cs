using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Creature brain v2, part b (docs/BUILD-PLAN.md T5): needs, memory and grudges, the food chain, scavengers and the carcass thieves.
    /// Run with the others: BrainCommands.Run all (or Needs | Memory | FoodChain | Scavenge | Scent | Thief | Tug | Raid), then Report.
    /// </summary>
    public static partial class BrainCommands
    {
        // ---------- shared ----------

        private static Buggy testBuggy;
        private static Sled testSled;

        private static void ResetEcology()
        {
            Scavenger.EatSeconds = 20f;
            Scavenger.ForceBold = false;
            Scavenger.Disabled = false;
            Scavenger.PlanOverride = 0;
            FoodChain.BiteScale = 1f;
            KiterBehaviour.NoAutoLift = false;
            if (PlayerCarry.Local != null && PlayerCarry.Local.Item != null) PlayerCarry.Local.Drop();
            if (testBuggy != null) { Buggy.Despawn(); testBuggy = null; }
            if (testSled != null) { Sled.ResetRun(); testSled = null; }
        }

        /// <summary>A dead creature of a species, lying where it was spawned (no kill credit). Wait a second for it to settle.</summary>
        private static Carcass MakeBody(Data.CreatureData data, Vector3 at)
        {
            Creature c = Spawn(data, at, Vector3.forward);
            bool was = Creature.SilentDeaths;
            Creature.SilentDeaths = true;
            try
            {
                c.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            }
            finally { Creature.SilentDeaths = was; }
            Carcass body = c.GetComponent<Carcass>();
            if (body == null) throw new Exception("the " + data.displayName + " did not leave a carcass");
            return body;
        }

        private static void Kill(Creature c)
        {
            if (c == null) return;
            made.Remove(c);
            Object.Destroy(c.gameObject);
        }

        private static Scavenger ScavengerOf(Creature c) => c.Brain.Get<Scavenger>();

        // =====================================================================
        // Needs
        // =====================================================================

        /// <summary>Hunger keeps a grazer grazing, fear keeps it moving; hunger climbs and fear fades with time.</summary>
        private static IEnumerator NeedsTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            Time.timeScale = 3f;
            var conditions = new[] { (hunger: 0f, fear: 0f), (hunger: 1f, fear: 0f), (hunger: 1f, fear: 1f) };
            var shares = new float[3];
            for (int i = 0; i < conditions.Length; i++)
            {
                Creature k = Spawn(Content.Kiter, spot, Vector3.forward);
                yield return Wait(0.6f);
                Needs n = k.Brain.Needs;
                n.Frozen = true;
                n.Hunger = conditions[i].hunger;
                n.Fear = conditions[i].fear;
                float total = 0f, grazing = 0f, until = Time.time + 45f;
                while (Time.time < until && k != null)
                {
                    total += Time.deltaTime;
                    if (k.Brain.Action == BrainAction.Graze) grazing += Time.deltaTime;
                    yield return null;
                }
                shares[i] = total > 0f ? grazing / total : 0f;
                Kill(k);
                yield return null;
            }

            // Drift: a Scuttler's hunger climbs and a scare fades.
            Creature s = Spawn(Content.Scuttler, spot, Vector3.forward);
            yield return Wait(0.6f);
            Needs ns = s.Brain.Needs;
            ns.Hunger = 0f;
            ns.Fear = 1f;
            float t0 = Time.time;
            while (Time.time - t0 < 12f) yield return null;
            float hungerAfter = ns.Hunger, fearAfter = ns.Fear;
            Kill(s);
            Time.timeScale = 1f;

            bool hungerMatters = shares[1] - shares[0] >= 0.12f;
            bool fearMatters = shares[1] - shares[2] >= 0.2f;
            bool drift = hungerAfter > 0.025f && fearAfter < 0.7f;
            Add($"{Pass(hungerMatters && fearMatters && drift)} Needs: a Kiter grazed {shares[0]:P0} of the time when fed, {shares[1]:P0} when hungry, {shares[2]:P0} when hungry and frightened " +
                $"(need hunger +12 points, fear -20 points); in 12 s a Scuttler's hunger rose 0 -> {hungerAfter:0.00} and a full scare fell 1 -> {fearAfter:0.00}");
        }

        // =====================================================================
        // Memory
        // =====================================================================

        /// <summary>Grudges and hurt spots last the day; a last-known position fades over 30 s; it keeps away from where it was hurt.</summary>
        private static IEnumerator MemoryTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 25f, Vector3.forward);
            Time.timeScale = 3f;
            Creature c = Spawn(Content.Scuttler, spot, Vector3.forward);
            yield return Wait(0.8f);
            Memory m = c.Brain.Memory;
            Vector3 hurtAt = c.transform.position;
            c.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = hurtAt + Vector3.up * 0.3f, Direction = Vector3.forward });
            ICreatureTarget by = c.Target;
            float g1 = by != null ? m.GrudgeOf(by) : 0f;
            c.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = hurtAt + Vector3.up * 0.3f, Direction = Vector3.forward });
            float g2 = by != null ? m.GrudgeOf(by) : 0f;
            Track tr = by != null ? c.Brain.Awareness.Get(by) : null;
            float gain = tr != null ? m.SenseGain(tr, default) : 0f;

            bool avoidsNear = m.Avoids(hurtAt + Vector3.right * 4f);
            bool ignoresFar = !m.Avoids(hurtAt + Vector3.right * 40f);

            // Last known position: fresh -> confident, 31 s old -> gone.
            bool r1 = false, r2 = true;
            float conf = 0f;
            if (tr != null)
            {
                tr.LastSensed = Time.time - 5f;
                r1 = m.Recall(by, out _, out conf);
                tr.LastSensed = Time.time - 31f;
                r2 = m.Recall(by, out _, out _);
            }

            // It keeps out of the place it was hurt: after leaving the zone it hardly ever goes back.
            float outside = 0f, inside = 0f;
            bool left = false;
            float until = Time.time + 80f;
            while (Time.time < until && c != null)
            {
                float d = Flat(c.transform.position - hurtAt);
                if (d > 14f) left = true;
                if (left)
                {
                    if (d < Memory.AvoidRadius - 1f) inside += Time.deltaTime;
                    else outside += Time.deltaTime;
                }
                yield return null;
            }
            Kill(c);
            Time.timeScale = 1f;
            float shareInside = inside + outside > 0f ? inside / (inside + outside) : 1f;
            bool ok = g1 >= 0.34f && g2 >= 0.69f && Mathf.Abs(gain - (1f + g2)) < 0.01f && avoidsNear && ignoresFar && r1 && conf > 0.7f && conf < 0.95f && !r2 && left && shareInside <= 0.12f;
            Add($"{Pass(ok)} Memory: grudge after one hit {g1:0.00}, two {g2:0.00} (meter fills x{gain:0.00} faster); hurt spot avoided {avoidsNear} (a spot 40 m away is not: {ignoresFar}); " +
                $"last known position recalled at 5 s old {r1} (confidence {conf:0.00}) and forgotten at 31 s {!r2}; after leaving it spent {shareInside:P0} of the time back inside the hurt zone (left it: {left})");
        }

        // =====================================================================
        // Food chain
        // =====================================================================

        /// <summary>A Scuttler hunts a Kiter mainly at night: by day the urge is weak, at night it stalks, charges and bites; the kill leaves a carcass and gives the crew no credit.</summary>
        private static IEnumerator FoodChainTest()
        {
            // By day: prey in view, but the urge to hunt is weak.
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            KiterBehaviour.NoAutoLift = true;
            Time.timeScale = 2f;
            Creature prey = Spawn(Content.Kiter, spot + Vector3.right * 18f, Vector3.left);
            Creature pred = Spawn(Content.Scuttler, spot, Vector3.right);
            yield return Wait(0.6f);
            Needs pn = pred.Brain.Needs;
            pn.Frozen = true;
            pn.Hunger = 0.9f;
            float dayScore = 0f;
            float until = Time.time + 8f;
            while (Time.time < until)
            {
                dayScore = Mathf.Max(dayScore, pred.Brain.Scores[BrainAction.Hunt]);
                yield return null;
            }
            string dayInfo = pred.Brain.Get<FoodChain>().Describe() + " / " + string.Join(", ", pred.Brain.Scores.Top(3).Select(x => $"{x.action} {x.score:0.00}"));
            Kill(prey);
            Kill(pred);
            yield return null;

            // By night.
            yield return Setup(night: true);
            spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            KiterBehaviour.NoAutoLift = true;
            FoodChain.BiteScale = 4f;
            Time.timeScale = 2f;
            int killsBefore = GM.Kills;
            prey = Spawn(Content.Kiter, spot + Vector3.right * 18f, Vector3.left);
            pred = Spawn(Content.Scuttler, spot, Vector3.right);
            yield return Wait(0.6f);
            pn = pred.Brain.Needs;
            pn.Frozen = true;
            pn.Hunger = 0.9f;
            FoodChain fc = pred.Brain.Get<FoodChain>();
            float nightScore = 0f, closest = 999f;
            bool preyFled = false;
            float maxHealth = prey.Health;
            until = Time.time + 100f;
            while (Time.time < until && prey != null && !prey.IsDead)
            {
                nightScore = Mathf.Max(nightScore, pred.Brain.Scores[BrainAction.Hunt]);
                closest = Mathf.Min(closest, Flat(pred.transform.position - prey.transform.position));
                if (prey.Disposition == Disposition.Fleeing) preyFled = true;
                yield return null;
            }
            yield return Wait(1.2f);
            Time.timeScale = 1f;
            Carcass body = prey != null ? prey.GetComponent<Carcass>() : null;
            bool killed = prey != null && prey.IsDead && body != null && body.SpeciesId == "Kiter";
            bool noCredit = GM.Kills == killsBefore;
            bool ok = dayScore > 0f && dayScore < 0.35f && nightScore >= 1.0f && fc.Hunts >= 1 && fc.Bites >= 1 && killed && noCredit && preyFled && prey.KilledByCreature;
            Add($"{Pass(ok)} FoodChain: by day the Hunt score peaked at {dayScore:0.00} (a weak urge; {dayInfo}), at night {nightScore:0.00}; the Scuttler hunted {fc.Hunts}x, bit {fc.Bites}x, got within {closest:0.0} m, " +
                $"the Kiter fled {preyFled} and died {killed} (health {maxHealth:0} -> {(prey != null ? Mathf.Max(0f, prey.Health) : 0f):0}), kills credited to the crew {GM.Kills - killsBefore}, carcass {(body != null ? body.SpeciesId : "none")}");
            Kill(prey);
            Kill(pred);
        }

        // =====================================================================
        // Scavenging
        // =====================================================================

        /// <summary>An unattended body is eaten one organ slot at a time (the organ is gone from the cut and the chute pays less).</summary>
        private static IEnumerator ScavengeTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            Scavenger.EatSeconds = 2.5f;
            Scavenger.PlanOverride = 1;
            Time.timeScale = 2f;
            Carcass body = MakeBody(Content.Kiter, spot);
            yield return Wait(1.2f);
            int organsBefore = body.Organs.Count;
            int valueBefore = body.ChuteValue;
            Creature c = Spawn(Content.Scuttler, spot + Vector3.right * 12f, Vector3.left);
            yield return Wait(0.6f);
            Needs n = c.Brain.Needs;
            n.Frozen = true;
            n.Hunger = 1f;
            Scavenger sc = ScavengerOf(c);
            float until = Time.time + 70f;
            bool sawEat = false;
            while (Time.time < until && c != null && sc.SlotsEaten < 1)
            {
                if (sc.Phase == Scavenger.Step.Eat) sawEat = true;
                yield return null;
            }
            yield return Wait(0.3f);
            Time.timeScale = 1f;
            int slots = body != null ? body.ScavengedSlots : -1;
            bool gone = body == null || body.Consumed;
            int organsAfter = body != null ? body.Organs.Count : 0;
            int valueAfter = body != null ? body.ChuteValue : 0;
            bool ok = sc.SlotsEaten >= 1 && sawEat && slots == sc.SlotsEaten && (organsAfter == organsBefore - slots || gone) && (valueBefore <= 0 || valueAfter < valueBefore || gone);
            Add($"{Pass(ok)} Scavenge: a hungry Scuttler walked to an unattended Kiter body and ate {sc.SlotsEaten} slot(s) (feeding {Scavenger.EatSeconds:0.0} s each in the test, 20 s for real); " +
                $"the body's organs {organsBefore} -> {organsAfter}, chute value {valueBefore} -> {valueAfter}, its hunger {n.Hunger:0.00}");
            Kill(c);
        }

        /// <summary>Following the smell of a cut carcass to a contractor at the spot, a Scuttler turns on them (the fight code still demands its tell).</summary>
        private static IEnumerator ScentTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            Time.timeScale = 2f;
            Vector3 toward = Vector3.right;
            PlaceBot(spot + toward * 3f, Vector3.left);
            bot.Speed = 0f;
            Creature c = Spawn(Content.Scuttler, spot - toward * 14f, toward);
            yield return Wait(0.6f);
            c.Brain.Needs.Frozen = true;
            bool hostileBefore = c.BrainWantsFight;
            Noise.CarcassOpenedLocal(spot);
            float until = Time.time + 45f;
            float turnedAt = -1f;
            while (Time.time < until && c != null)
            {
                if (c.BrainWantsFight) { turnedAt = Time.time; break; }
                yield return null;
            }
            // And it still has to show its tell before any strike (the fairness gate).
            float tellWait = Time.time + 6f;
            bool struckWithoutTell = false;
            Action<Creature> onAttack = _ => { if (!c.Brain.Awareness.MayStrike) struckWithoutTell = true; };
            Creature.AttackStarted += onAttack;
            while (Time.time < tellWait && c != null && !c.IsDead) yield return null;
            Creature.AttackStarted -= onAttack;
            Time.timeScale = 1f;
            bool ok = !hostileBefore && turnedAt > 0f && !struckWithoutTell;
            Add($"{Pass(ok)} Scent: a Scuttler 14 m away smelled a carcass opened at a spot where a contractor stood; hostile {(turnedAt > 0f ? $"after {turnedAt - (until - 45f):0.0} s" : "never")}, any strike without its tell: {struckWithoutTell}");
            Kill(c);
        }

        /// <summary>An unattended body is dragged toward the thief's home at walking pace (at least 10 m).</summary>
        private static IEnumerator ThiefTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            Scavenger.PlanOverride = 2;
            Time.timeScale = 2f;
            Carcass body = MakeBody(Content.Kiter, spot);
            yield return Wait(1.2f);
            Vector3 start = body.Root.position;
            Vector3 home = Ground(spot + Vector3.back * 32f);
            Creature c = Spawn(Content.Scuttler, spot + Vector3.right * 10f, Vector3.left);
            c.SetHome(home, 45f);
            yield return Wait(0.6f);
            Needs n = c.Brain.Needs;
            n.Frozen = true;
            n.Hunger = 0.2f;
            Scavenger sc = ScavengerOf(c);
            float homeBefore = Flat(start - home);
            float until = Time.time + 90f;
            float moved = 0f;
            bool sawDrag = false;
            while (Time.time < until && c != null && body != null)
            {
                moved = Flat(body.Root.position - start);
                if (sc.Phase == Scavenger.Step.Drag) sawDrag = true;
                if (moved >= 14f && sawDrag) break;
                yield return null;
            }
            Time.timeScale = 1f;
            float homeAfter = body != null ? Flat(body.Root.position - home) : 999f;
            bool ok = sawDrag && moved >= 10f && homeAfter < homeBefore - 8f;
            Add($"{Pass(ok)} Thief: an unattended Kiter body was dragged {moved:0.0} m (need 10) toward the Scuttler's home: {homeBefore:0} m away before, {homeAfter:0} m after; " +
                $"hauled {sc.DragMetres:0.0} m, phase {sc.Phase}");
            Kill(c);
        }

        // =====================================================================
        // Tug
        // =====================================================================

        /// <summary>A carried body is contested: a tell first, then the carrier is slowed; a hit frees it; left alone the thief tears it out of their hands.</summary>
        private static IEnumerator TugTest()
        {
            yield return Setup(night: true);
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            Time.timeScale = 2f;
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.position = spot + Vector3.up * 0.1f;
            cc.enabled = true;
            GM.Player.Movement.ResetVelocity();
            yield return Wait(0.6f);
            Carcass body = MakeBody(Content.Kiter, spot + Vector3.forward * 4f);
            yield return Wait(1.2f);
            PlayerCarry carry = PlayerCarry.Of(GM.Player);
            carry.Begin(body);
            yield return Wait(0.4f);
            if (!PlayerCarry.LocalActive) throw new Exception("could not pick the body up");
            float baseFactor = PlayerCarry.SpeedFactor;

            // A: it approaches, tells, tugs, and slows the carrier.
            Creature thief = Spawn(Content.Scuttler, spot + Vector3.back * 14f, Vector3.forward);
            yield return Wait(0.6f);
            thief.Brain.Needs.Frozen = true;
            thief.Brain.Needs.Hunger = 1f;
            Scavenger sc = ScavengerOf(thief);
            float tell = 0f, until = Time.time + 40f;
            while (Time.time < until && sc.Phase != Scavenger.Step.Tug)
            {
                if (sc.Phase == Scavenger.Step.Tell && thief.StateName == "Watch") tell += Time.deltaTime;
                yield return null;
            }
            bool tugging = sc.Phase == Scavenger.Step.Tug;
            yield return Wait(1.5f);
            float slowed = PlayerCarry.SpeedFactor;
            int tuggers = body.Tuggers;
            bool stillHeld = PlayerCarry.LocalActive;

            // B: a hit frees it.
            thief.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = thief.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            yield return Wait(0.4f);
            bool freed = sc.Phase == Scavenger.Step.Idle && body.Tuggers == 0;
            float after = PlayerCarry.SpeedFactor;
            bool stillCarrying = PlayerCarry.LocalActive;
            Kill(thief);
            yield return Wait(0.5f);

            // C: left alone, the tug wins and the body is torn out of the carrier's hands.
            Creature thief2 = Spawn(Content.Scuttler, spot + Vector3.back * 12f, Vector3.forward);
            yield return Wait(0.6f);
            thief2.Brain.Needs.Frozen = true;
            thief2.Brain.Needs.Hunger = 1f;
            Scavenger sc2 = ScavengerOf(thief2);
            until = Time.time + 50f;
            while (Time.time < until && PlayerCarry.LocalActive) yield return null;
            bool torn = !PlayerCarry.LocalActive;
            yield return Wait(1.5f);
            bool dragging = sc2.Phase == Scavenger.Step.Drag || sc2.Stolen >= 1;
            Time.timeScale = 1f;

            bool ok = tugging && tell >= 1.0f && slowed < baseFactor * 0.85f && tuggers >= 1 && stillHeld && freed && Mathf.Abs(after - baseFactor) < 0.01f && stillCarrying && torn && dragging;
            Add($"{Pass(ok)} Tug: the thief showed its tell for {tell:0.0} s before tugging; carrying speed factor {baseFactor:0.00} -> {slowed:0.00} while {tuggers} thief tugged; " +
                $"one hit freed it ({freed}, factor back to {after:0.00}, still carrying {stillCarrying}); a second thief left alone tore the body from the player's hands {torn} and started dragging it {dragging}");
            Kill(thief2);
        }

        // =====================================================================
        // Raid
        // =====================================================================

        /// <summary>Bodies in the buggy bed and on the hand sled are raided when no contractor is within 8 m (and not while someone is).</summary>
        private static IEnumerator RaidTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            Scavenger.PlanOverride = 2;
            Time.timeScale = 2f;

            // ---- the buggy bed ----
            Buggy.Despawn();
            testBuggy = Buggy.SpawnAt(Ground(spot) + Vector3.up * 0.6f, 0f);
            yield return Wait(2f);
            Buggy b = testBuggy;
            Carcass body = MakeBody(Content.Kiter, spot + Vector3.right * 20f);
            yield return Wait(1f);
            Vector3 bed = b.transform.TransformPoint(new Vector3(0f, 1.05f, -1.7f));
            body.Root.linearVelocity = Vector3.zero;
            body.transform.position = bed + Vector3.up * 0.2f;
            Physics.SyncTransforms();
            yield return Wait(1.5f);
            bool inBed = b.Bed.Holds(body.Root.worldCenterOfMass);
            if (!inBed) throw new Exception("could not put the body in the bed");
            Vector3 bodyStart = body.Root.position;

            // A contractor stands next to the buggy: the thief stays away.
            PlaceBot(b.transform.position + Vector3.left * 4f, Vector3.right);
            bot.Speed = 0f;
            Creature c = Spawn(Content.Scuttler, b.transform.position + Vector3.right * 14f, Vector3.left);
            yield return Wait(0.6f);
            c.Brain.Needs.Frozen = true;
            c.Brain.Needs.Hunger = 0.3f;
            Scavenger sc = ScavengerOf(c);
            float until = Time.time + 8f;
            while (Time.time < until) yield return null;
            bool stayedAway = sc.Raids == 0 && b.Bed.Holds(body.Root.worldCenterOfMass);

            // Everyone leaves: it raids.
            PlaceBot(spot + Vector3.back * 150f, Vector3.forward);
            until = Time.time + 70f;
            while (Time.time < until && c != null && sc.Raids < 1) yield return null;
            // The bed straps every body: it is torn loose first (docs/ITEMS.md), then has to come over the boards, which takes a varying time.
            float raidStart = Time.time;
            while (Time.time - raidStart < Scavenger.TearSeconds + 25f && Flat(body.Root.position - bodyStart) < 4f) yield return null;
            float raidSeconds = Time.time - raidStart;
            bool outOfBed = !b.Bed.Holds(body.Root.worldCenterOfMass);
            float movedBed = Flat(body.Root.position - bodyStart);
            Add($"{Pass(stayedAway && sc.Raids >= 1 && outOfBed && movedBed >= 4f)} Raid (buggy bed): with a contractor 4 m from the buggy the Scuttler left the body alone {stayedAway}; " +
                $"once they left it hauled the body out of the bed {outOfBed} and dragged it {movedBed:0.0} m in {raidSeconds:0.0} s (raids {sc.Raids})");
            Kill(c);
            Buggy.Despawn();
            testBuggy = null;
            yield return null;

            // ---- the hand sled ----
            Vector3 spot2 = spot + Vector3.back * 40f;
            Sled.ResetRun();
            Vector3 at = Ground(spot2);
            testSled = Sled.SpawnAt(new Vector3(at.x, Land.Height(at.x, at.z) + 0.3f, at.z), 0f);
            yield return Wait(1.2f);
            Carcass body2 = MakeBody(Content.Kiter, spot2 + Vector3.right * 20f);
            yield return Wait(1f);
            for (int attempt = 0; attempt < 3 && !testSled.OnDeck(body2); attempt++) // a long-legged body can roll off the narrow deck
            {
                body2.Root.linearVelocity = Vector3.zero;
                body2.transform.position = testSled.transform.TransformPoint(new Vector3(0f, 0.55f, 0f));
                Physics.SyncTransforms();
                yield return Wait(1.5f);
            }
            if (!testSled.OnDeck(body2)) throw new Exception("could not put the body on the sled");
            Vector3 body2Start = body2.Root.position;
            Creature c2 = Spawn(Content.Scuttler, testSled.transform.position + Vector3.right * 14f, Vector3.left);
            yield return Wait(0.6f);
            c2.Brain.Needs.Frozen = true;
            c2.Brain.Needs.Hunger = 0.3f;
            Scavenger sc2 = ScavengerOf(c2);
            until = Time.time + 70f;
            while (Time.time < until && c2 != null && sc2.Raids < 1) yield return null;
            yield return Wait(5f);
            bool offSled = !testSled.OnDeck(body2);
            float movedSled = Flat(body2.Root.position - body2Start);
            Add($"{Pass(sc2.Raids >= 1 && offSled && movedSled >= 4f)} Raid (hand sled): the Scuttler hauled the body off the deck {offSled} and dragged it {movedSled:0.0} m (raids {sc2.Raids})");
            Time.timeScale = 1f;
            Kill(c2);
        }
    }
}
