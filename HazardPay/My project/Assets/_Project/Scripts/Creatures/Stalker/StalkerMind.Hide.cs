using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace HazardPay.Creatures
{
    /// <summary>Staying out of sight: the blind-side ring, the glimpse, the break and lying low.</summary>
    public sealed partial class StalkerMind
    {
        private float nextGlimpse;
        private const float NearRing = 12f, FarRing = 30f;

        // =====================================================================
        // Lurking on the blind side
        // =====================================================================

        private void LurkTick(float dt)
        {
            if (!Fair(Target))
            {
                IdleTick();
                return;
            }
            float d = TargetDistance();
            if (d > 90f && unseenFor > 1f && TryWarpCloser()) return; // they drove off: it turns up again behind them

            // In the corner of somebody's eye: slip out before they look.
            bool edge = StalkerSight.Viewer(Creature, Feet, false, StalkerSight.ViewHalf + 8f, StalkerSight.SeenRange) != null;
            if (Time.time >= nextRing || (edge && Time.time >= nextRing - 0.1f))
            {
                nextRing = Time.time + 0.2f;
                PickRing(edge);
            }

            float left = Senses.Flat(Goal - Feet);
            float pace = Mathf.Lerp(CreepSpeed, NoisySpeed, loud) * StageSpeed;
            if (d > FarRing) pace = Mathf.Max(pace, Mathf.Lerp(7f, RunSpeed, (d - FarRing) / 30f));
            if (edge) pace = SlipSpeed;
            else if (loud < 0.05f && d <= FarRing) pace = quietFor < 7f ? 0f : 1.5f; // silence: it freezes, then creeps
            if (left < 0.6f || pace <= 0f) Creature.StalkerStop();
            else Creature.StalkerGo(Goal, pace, edge);
            if (pace <= 0f || left < 0.6f) Creature.EcoFace(Target.Transform.position - Feet);

            if (Passive) return;
            if (Time.time < nextThink) return;
            nextThink = Time.time + 0.5f;
            if (LookForGun() || LookForBody()) return;
            if (TryShoot(d)) return;
            if (TryStrike(d)) return;
            if (Time.time >= nextGlimpse && d < 45f && Target.Task != CrewTask.Riding) BeginGlimpse();
            else LookForPrey();
        }

        /// <summary>Nobody is out: it waits in the dark and feeds.</summary>
        private void IdleTick()
        {
            if (Senses.Flat(Goal - Feet) > 1f) Creature.StalkerGo(Goal, CreepSpeed * 1.5f);
            else Creature.StalkerStop();
            if (Passive || Time.time < nextThink) return;
            nextThink = Time.time + 1f;
            if (StalkerSight.Viewer(Creature, Feet, false, StalkerSight.ViewHalf, StalkerSight.SeenRange) != null) Goal = FindHidden(6f);
            if (LookForGun() || LookForBody()) return;
            LookForPrey();
        }

        /// <summary>
        /// 24 points around the target, 12-30 m out, scored: out of every view (a must), behind the target, something in between,
        /// dark, not far to go, and never across somebody's line of sight.
        /// </summary>
        private void PickRing(bool urgent)
        {
            Vector3 centre = Target.Transform.position;
            Vector3 fwd = StalkerSight.FlatForward(Target);
            float best = float.MinValue;
            Vector3 bestAt = Goal;
            bool found = false;
            float turn = (float)Brain.Random.NextDouble() * 15f;
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f + turn;
                float r = Mathf.Lerp(NearRing, FarRing, Mathf.Pow((float)Brain.Random.NextDouble(), 1.6f));
                Vector3 p = centre + Quaternion.Euler(0f, a, 0f) * fwd * r;
                float s = ScoreSpot(ref p);
                if (s <= best) continue;
                best = s;
                bestAt = p;
                found = true;
            }
            Vector3 keep = Goal;
            float now = ScoreSpot(ref keep);
            float dg = Senses.Flat(Goal - centre);
            bool keepOk = now > float.MinValue && dg > NearRing - 2f && dg < FarRing + 2f;
            if (found && (!keepOk || best > now + (urgent ? 4f : 12f))) Goal = bestAt;
            else if (!found && !keepOk) Goal = FindHidden(4f);
        }

        /// <summary>How good a hiding place is; float.MinValue if anyone can see it (or it can't stand there).</summary>
        private float ScoreSpot(ref Vector3 p)
        {
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) return float.MinValue;
            p = hit.position;
            if (StalkerSight.FlareLit(p, StalkerSight.FlareRange + 3f) || StalkerSight.ShipLit(p)) return float.MinValue;
            float score = 0f;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!StalkerSight.Living(t)) continue;
                float d = Senses.Flat(t.Transform.position - p);
                if (d > 70f) continue;
                if (d < 8f && t != Target) return float.MinValue;
                float angle = StalkerSight.FlatAngle(t, p);
                bool covered = !StalkerSight.Exposed(Creature, t, p, false);
                if (angle < StalkerSight.ViewHalf + 5f && !covered && d < StalkerSight.SeenRange + 5f) return float.MinValue;
                if (covered) score += t == Target ? 14f : 8f;
                if (angle > 110f) score += t == Target ? 26f : 8f;
                else score += (angle - 60f) * 0.2f;
                // The way there must not cross their view.
                for (int k = 1; k <= 2; k++)
                {
                    Vector3 mid = Vector3.Lerp(Feet, p, k / 3f);
                    float md = Senses.Flat(t.Transform.position - mid);
                    if (md < 5f) score -= 25f;
                    if (md < StalkerSight.SeenRange && StalkerSight.FlatAngle(t, mid) < StalkerSight.ViewHalf) score -= 30f;
                }
            }
            if (StalkerSight.Dark(p)) score += 8f;
            float dt = Senses.Flat(Target.Transform.position - p);
            score -= Mathf.Max(0f, dt - 18f) * 0.6f;
            score -= Senses.Flat(p - Feet) * 0.35f;
            return score;
        }

        private bool TryWarpCloser()
        {
            Vector3 fwd = StalkerSight.FlatForward(Target);
            for (int i = 0; i < 8; i++)
            {
                float a = Random.Range(120f, 240f);
                Vector3 p = Target.Transform.position + Quaternion.Euler(0f, a, 0f) * fwd * Random.Range(42f, 60f);
                float s = ScoreSpot(ref p);
                if (s <= float.MinValue || StalkerSight.Viewer(Creature, p, true, 70f, 90f) != null) continue;
                Creature.StalkerWarp(p);
                Goal = p;
                return true;
            }
            return false;
        }

        // =====================================================================
        // The glimpse
        // =====================================================================

        private bool shown;
        private float shownAt, minAngle, showFor, nextGlimpseGoal;

        private void ScheduleGlimpse() => nextGlimpse = Time.time + (Stage >= 2 ? Random.Range(90f, 146f) : Random.Range(40f, 82f));

        public bool BeginGlimpse()
        {
            if (!StalkerSight.Living(Target) || !PickGlimpse(out Vector3 at))
            {
                nextGlimpse = Time.time + 4f;
                return false;
            }
            Begin(StalkerPhase.Glimpse, "let them wonder");
            Goal = at;
            shown = false;
            nextGlimpseGoal = Time.time + 0.4f;
            return true;
        }

        /// <summary>A spot at the edge of the target's screen, in the open, nowhere near the middle of anyone's view.</summary>
        private bool PickGlimpse(out Vector3 at)
        {
            at = Feet;
            Vector3 fwd = StalkerSight.FlatForward(Target), centre = Target.Transform.position;
            float side = Vector3.SignedAngle(fwd, Feet - centre, Vector3.up) >= 0f ? 1f : -1f;
            float best = float.MaxValue;
            foreach (float s in new[] { side, -side })
            foreach (float a in new[] { 51.5f, 54f, 58f, 64f })
            foreach (float r in new[] { 17f, 21f, 25f, 30f })
            {
                Vector3 p = centre + Quaternion.Euler(0f, a * s, 0f) * fwd * r;
                float cost = Senses.Flat(p - Feet) + a * 0.3f + (s == side ? 0f : 40f);
                if (cost >= best || !NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                p = hit.position;
                float angle = StalkerSight.FlatAngle(Target, p);
                if (angle < 50.3f || angle > 72f || !StalkerSight.Exposed(Creature, Target, p, true)) continue;
                if (StalkerSight.FlareLit(p, 12f) || StalkerSight.ShipLit(p)) continue;
                if (StalkerSight.Viewer(Creature, p, true, 40f, 50f, Target) != null) continue; // another one would look right at it
                best = cost;
                at = p;
            }
            return best < float.MaxValue;
        }

        private void GlimpseTick(float dt)
        {
            if (!StalkerSight.Living(Target)) { Begin(StalkerPhase.Lurk, "lost them"); return; }
            float angle = StalkerSight.FlatAngle(Target, Feet);
            if (!shown)
            {
                if (PhaseTime > 9f)
                {
                    nextGlimpse = Time.time + 5f;
                    Begin(StalkerPhase.Lurk, "no way to show itself");
                    return;
                }
                if (Time.time >= nextGlimpseGoal) // they turn: so does the edge of their view
                {
                    nextGlimpseGoal = Time.time + 0.3f;
                    float g = StalkerSight.FlatAngle(Target, Goal);
                    if (g < 50.3f || g > 72f)
                    {
                        if (!PickGlimpse(out Vector3 at)) { nextGlimpse = Time.time + 5f; Begin(StalkerPhase.Lurk, "they turned"); return; }
                        Goal = at;
                    }
                }
                bool there = angle > 49.5f && angle < 73f && StalkerSight.Exposed(Creature, Target, Feet, true);
                if (Senses.Flat(Goal - Feet) > 0.5f || !there)
                {
                    Creature.StalkerGo(Goal, RunSpeed);
                    return;
                }
                shown = true;
                Tall = EyesOpen = true;
                shownAt = Time.time;
                minAngle = angle;
                showFor = Random.Range(0.45f, 0.8f);
            }
            minAngle = Mathf.Min(minAngle, angle);
            Creature.StalkerStop();
            Creature.EcoFace(Target.Transform.position - Feet);
            if (Time.time - shownAt < showFor) return;
            Glimpses.Add(new GlimpseRecord { At = shownAt, Angle = angle, MinAngle = minAngle, Shown = Time.time - shownAt });
            Run.Log($"glimpse at {angle:0} degrees, {TargetDistance():0} m, {Time.time - shownAt:0.0} s");
            if (primedAt < 0f) primedAt = Time.time;
            ScheduleGlimpse();
            BeginBreak("glimpse over", Random.Range(2f, 5f), false);
        }

        // =====================================================================
        // Gone
        // =====================================================================

        private float lieFor;
        private bool counted;
        private int breakIndex = -1;

        /// <summary>Out of every view by the shortest way, then it lies low.</summary>
        private void BeginBreak(string why, float lieLow, bool log)
        {
            if (Phase == StalkerPhase.Glimpse && shown && log) // looked at during a glimpse: that still was one
            {
                Glimpses.Add(new GlimpseRecord { At = shownAt, Angle = minAngle, MinAngle = minAngle, Shown = Time.time - shownAt });
                ScheduleGlimpse();
            }
            Begin(StalkerPhase.Break, why);
            lieFor = lieLow;
            counted = !log;
            breakIndex = -1;
            if (log)
            {
                breakIndex = Breaks.Count;
                Breaks.Add(new BreakRecord { At = Time.time, OutOfViewAfter = -1f, Why = why });
                Run.Log($"break ({why}) at {TargetDistance():0} m");
                if (why == "seen") nextStrike = Mathf.Max(nextStrike, Time.time + 20f);
            }
            Goal = FindHidden(0f);
            nextRing = Time.time + 0.3f;
            Creature.StalkerGo(Goal, BreakPace, true);
        }

        /// <summary>The same angle is a longer run from farther off, so it runs faster out there.</summary>
        private float BreakPace => Mathf.Clamp(TargetDistance() * 1.15f, BreakSpeed, 40f);

        private void BreakTick()
        {
            if (!counted && unseenFor > 0f && breakIndex >= 0)
            {
                counted = true;
                BreakRecord r = Breaks[breakIndex];
                r.OutOfViewAfter = PhaseTime;
                Breaks[breakIndex] = r;
            }
            if (Time.time >= nextRing)
            {
                nextRing = Time.time + 0.25f;
                // They keep turning after it: a new way out.
                if (StalkerSight.Viewer(Creature, Goal, false, StalkerSight.ViewHalf, StalkerSight.SeenRange) != null) Goal = FindHidden(0f);
            }
            // There, but still looked at: this was no place to stop.
            if (unseenFor <= 0f && Senses.Flat(Goal - Feet) <= 0.8f && PhaseTime < 8f) Goal = FindHidden(8f);
            if (Senses.Flat(Goal - Feet) > 0.8f && PhaseTime < 8f)
            {
                Creature.StalkerGo(Goal, BreakPace, true);
                return;
            }
            Begin(StalkerPhase.LieLow, Why, lieFor);
            if (lieFor > 8f && !Safe(Feet)) Goal = FindHidden(0f, true); // out of view for now: on to somewhere they can't look at all
        }

        /// <summary>Behind something, or too far off, for everyone.</summary>
        private bool Safe(Vector3 p)
        {
            foreach (ICreatureTarget t in Targets.All)
                if (StalkerSight.Living(t) && Senses.Flat(t.Transform.position - p) < StalkerSight.SeenRange && StalkerSight.Exposed(Creature, t, p, false)) return false;
            return true;
        }

        private void LieLowTick()
        {
            if (Time.time >= nextRing)
            {
                nextRing = Time.time + 0.2f;
                if (StalkerSight.Viewer(Creature, Feet, false, StalkerSight.ViewHalf, StalkerSight.SeenRange) != null ||
                    StalkerSight.FlareLit(Goal, StalkerSight.FlareRange + 3f)) Goal = FindHidden(0f);
            }
            if (Senses.Flat(Goal - Feet) > 0.8f) Creature.StalkerGo(Goal, SlipSpeed, true);
            else Creature.StalkerStop();
            if (Time.time < phaseUntil) return;
            if (Creature.StalkerHealth01 < 0.7f && Creature.StalkerSinceHurt < 60f) return; // licking its wounds
            Begin(StalkerPhase.Lurk, "back on the trail");
            nextRing = 0f;
        }

        /// <summary>Driven off by light: 20 m and more away from it, then it tries another side.</summary>
        private void BeginRetreat(string why, float lieLow = 12f)
        {
            lieFor = Mathf.Max(lieLow, LieLowLeft);
            Begin(StalkerPhase.Retreat, why);
            Run.Log($"driven off by {why}");
            Goal = FindHidden(20f);
            nextStrike = Mathf.Max(nextStrike, Time.time + 25f);
            Creature.StalkerGo(Goal, BreakPace, true);
        }

        private void RetreatTick()
        {
            if (Senses.Flat(Goal - Feet) > 0.8f && PhaseTime < 6f)
            {
                Creature.StalkerGo(Goal, BreakPace, true);
                return;
            }
            Begin(StalkerPhase.LieLow, Why, lieFor);
        }

        /// <summary>The straight way to a point leads through the part of their view where it would be noticed.</summary>
        private bool CrossesView(ICreatureTarget t, Vector3 to)
        {
            for (int i = 1; i <= 5; i++)
            {
                Vector3 p = Vector3.Lerp(Feet, to, i / 6f);
                if (StalkerSight.FlatAngle(t, p) < StalkerSight.SeenAngle + 10f && Senses.Flat(t.Transform.position - p) < StalkerSight.SeenRange) return true;
            }
            return false;
        }

        private readonly List<(Vector3 at, float cost)> options = new List<(Vector3, float)>();

        /// <summary>
        /// The nearest place nobody can see (at least <paramref name="atLeast"/> away). In the open that means out of the side of
        /// their view; behind a rock is better still. <paramref name="safe"/>: only where nobody could see it even if they turned round.
        /// </summary>
        private Vector3 FindHidden(float atLeast, bool safe = false)
        {
            options.Clear();
            Vector3 fallback = Feet;
            float bestFallback = float.MinValue;
            float turn = (float)Brain.Random.NextDouble() * 22f;
            // Already running from a look: keep to that side. Doubling back means crossing the middle of their view.
            Vector3 running = Phase == StalkerPhase.Break ? Creature.StalkerHeading : Vector3.zero;
            foreach (float r in new[] { 5f, 9f, 14f, 20f, 28f, 38f, 50f, 64f })
            {
                if (r < atLeast) continue;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 p = Feet + Quaternion.Euler(0f, i * 22.5f + turn, 0f) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                    p = hit.position;
                    if (StalkerSight.FlareLit(p, StalkerSight.FlareRange + 4f) || StalkerSight.ShipLit(p)) continue;
                    float cost = Senses.Flat(p - Feet), worst = 180f;
                    if (running != Vector3.zero) cost += (1f - Vector3.Dot(running, (p - Feet).normalized)) * 14f;
                    bool hidden = true;
                    foreach (ICreatureTarget t in Targets.All)
                    {
                        if (!StalkerSight.Living(t)) continue;
                        float d = Senses.Flat(t.Transform.position - p);
                        if (d > 80f) continue;
                        float angle = StalkerSight.FlatAngle(t, p);
                        worst = Mathf.Min(worst, angle);
                        bool cover = !StalkerSight.Exposed(Creature, t, p, false);
                        if (angle < StalkerSight.ViewHalf + 8f && d < StalkerSight.SeenRange + 3f && !cover) { hidden = false; break; }
                        if (safe && ((!cover && d < StalkerSight.SeenRange + 3f) || CrossesView(t, p))) { hidden = false; break; }
                        if (cover) cost -= 6f;
                        else cost -= Mathf.Min(angle, 120f) * 0.06f;
                        if (d < 8f) cost += 30f;
                        // Not through the middle of their view to get there.
                        float here = StalkerSight.FlatAngle(t, Feet), mid = StalkerSight.FlatAngle(t, Vector3.Lerp(Feet, p, 0.5f));
                        if (mid < here - 3f && mid < StalkerSight.ViewHalf) cost += 14f;
                        if (Senses.Flat(t.Transform.position - Vector3.Lerp(Feet, p, 0.5f)) < 5f) cost += 25f;
                    }
                    if (hidden) options.Add((p, cost));
                    else if (worst + r * 0.3f > bestFallback)
                    {
                        bestFallback = worst + r * 0.3f;
                        fallback = p;
                    }
                }
                if (options.Count >= 5) break; // near ones first: good enough
            }
            options.Sort((a, b) => a.cost.CompareTo(b.cost));
            for (int i = 0; i < options.Count && i < 5; i++)
            {
                float walk = Creature.StalkerPathLength(options[i].at);
                if (walk >= 0f && walk < Senses.Flat(options[i].at - Feet) * 1.6f + 3f) return options[i].at;
            }
            return options.Count > 0 ? options[0].at : fallback;
        }
    }
}
