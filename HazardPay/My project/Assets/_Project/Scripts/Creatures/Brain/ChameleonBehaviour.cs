using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Chameleon's own rules (docs/BUILD-PLAN.md T10.2). While nothing is fighting it, this drives it: it picks a spot
    /// near a Kiter herd, freezes there and pounces on prey or a contractor who comes within 4 m without looking at it.
    /// Stared at from close by (or lit by a flare) it gives up and moves. At night it leaves cover to hunt (FoodChain).
    /// A contractor is only struck after the eyes have followed them for the full tell time (the fairness rule).
    /// </summary>
    public class ChameleonBehaviour : BrainModule
    {
        public const float StrikeRange = 4f;
        public const float TrackRange = 9f;
        /// <summary>A contractor whose view is within this angle of it is looking at it (no pounce).</summary>
        public const float FacingAngle = 50f;
        public const float StareRange = 10f, StareAngle = 12f, StareSeconds = 2f;
        public const float CoilSeconds = 0.4f;
        private const float LungeSeconds = 0.28f, PreyDamage = 65f;

        /// <summary>Tests: stay where it is (no new spots, no night hunts).</summary>
        public static bool StayPut;

        public enum Mode { Seek, Lurk, Coil, Lunge, Relocate }
        public Mode Now { get; private set; } = Mode.Lurk;
        public int Strikes { get; private set; }
        public int PreyStrikes { get; private set; }
        public int Relocations { get; private set; }
        /// <summary>Why it last moved ("stare", "flare").</summary>
        public string LastRelocation { get; private set; }
        public float StareTime { get; private set; }

        private ChameleonBody body;
        private FoodChain food;
        private readonly Dictionary<ICreatureTarget, float> followed = new Dictionary<ICreatureTarget, float>();
        private Creature prey;
        private Vector3 spot, lungeDir;
        private float modeSince, lurkFor = 40f, strikeReady, nextHunt, flareTime, lungeSpeed;
        private bool bitten, started;

        public override void OnAttach()
        {
            body = Creature.GetComponent<ChameleonBody>();
        }

        public override void Tick(float dt)
        {
            if (food == null) food = Brain.Get<FoodChain>();
            if (!started)
            {
                started = true;
                spot = Creature.transform.position;
                Enter(Mode.Lurk);
            }
            if (Brain.Driver == null && !Creature.BrainWantsFight && Creature.BrainInCalmState && Creature.EcoOnNavMesh && Time.time >= strikeReady - 4f)
                Brain.Take(this);
        }

        private void Enter(Mode m)
        {
            Now = m;
            modeSince = Time.time;
            if (body != null) body.Coil = m == Mode.Coil || m == Mode.Lunge;
            if (m == Mode.Lurk) lurkFor = 30f + (float)Brain.Random.NextDouble() * 30f;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            float dt = Time.deltaTime;
            if (Watched(dt)) return true;
            switch (Now)
            {
                case Mode.Seek:
                case Mode.Relocate:
                    Creature.EcoMove(spot, speed * (Now == Mode.Relocate ? 1.3f : 0.6f));
                    if (Creature.EcoDistance(spot) < 1.6f || Time.time - modeSince > (Now == Mode.Relocate ? 8f : 25f)) Enter(Mode.Lurk);
                    break;

                case Mode.Lurk:
                    Creature.EcoStand(false);
                    if (PounceOnContractor(dt)) return false;
                    if (PounceOnPrey()) break;
                    if (StayPut) break;
                    if (NightHunt()) return Brain.Driver != null && Brain.Driver.Drive(speed, playerOk);
                    if (Time.time - modeSince > lurkFor) PickSpot();
                    break;

                case Mode.Coil:
                    if (prey == null || prey.IsDead || prey.Airborne || Creature.EcoDistance(prey.transform.position) > StrikeRange + 2f)
                    {
                        Enter(Mode.Lurk);
                        break;
                    }
                    Creature.EcoTell(prey.transform.position, true); // tail curled, hissing
                    if (Time.time - modeSince < CoilSeconds) break;
                    lungeDir = prey.transform.position - Creature.transform.position;
                    lungeDir.y = 0f;
                    lungeSpeed = Mathf.Max(1f, lungeDir.magnitude) / LungeSeconds;
                    lungeDir.Normalize();
                    bitten = false;
                    Sfx.PlayAt(Sfx.Hiss, Creature.transform.position, 0.8f);
                    Enter(Mode.Lunge);
                    break;

                case Mode.Lunge:
                    Creature.EcoStand(false);
                    Creature.EcoLunge(lungeDir * lungeSpeed * dt);
                    if (!bitten && prey != null && !prey.IsDead && Creature.EcoDistance(prey.transform.position) < Creature.BodyRadius + prey.BodyRadius + 0.5f)
                    {
                        bitten = true;
                        prey.EcoBitten(Creature, PreyDamage * FoodChain.BiteScale);
                        if (Brain.Needs != null) Brain.Needs.Feed(0.3f);
                    }
                    if (Time.time - modeSince >= LungeSeconds)
                    {
                        prey = null;
                        strikeReady = Time.time + 6f;
                        Enter(Mode.Lurk);
                    }
                    break;
            }
            return true;
        }

        /// <summary>Stared at from close by, or lit by a flare for a moment: it gives up this spot.</summary>
        private bool Watched(float dt)
        {
            if (Now == Mode.Relocate || Now == Mode.Lunge) return false;
            ICreatureTarget starer = null;
            Vector3 me = Creature.transform.position + Vector3.up * 0.4f;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Usable(t) || Senses.Flat(t.Transform.position - me) > StareRange) continue;
                if (LookAngle(t, me) > StareAngle || !Senses.Clear(Creature, t.EyePosition, me, t)) continue;
                starer = t;
                break;
            }
            StareTime = starer != null ? StareTime + dt : Mathf.Max(0f, StareTime - dt);
            if (StareTime >= StareSeconds && starer != null)
            {
                Relocate(starer.Transform.position, "stare");
                return true;
            }

            LitMarker flare = null;
            foreach (LitMarker m in LitMarker.All)
                if (m != null && m.IsFlare && (m.transform.position - me).sqrMagnitude < ChameleonBody.FlareReveals * ChameleonBody.FlareReveals) flare = m;
            flareTime = flare != null ? flareTime + dt : 0f;
            if (flareTime >= 2f)
            {
                Relocate(flare.transform.position, "flare");
                return true;
            }
            return false;
        }

        /// <summary>A contractor within reach who isn't looking. True once the pounce is handed to the fight code.</summary>
        private bool PounceOnContractor(float dt)
        {
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Usable(t)) continue;
                float d = Senses.Flat(t.Transform.position - Creature.transform.position);
                followed.TryGetValue(t, out float seen);
                Track track = Brain.Awareness.Get(t, false);
                bool sensed = track != null && Time.time - track.LastSensed < 0.5f;
                // The eyes swivel to them and stay on them: that is the tell.
                seen = d < TrackRange && sensed ? seen + dt : Mathf.Max(0f, seen - dt * 0.5f);
                followed[t] = seen;

                if (d > StrikeRange || Time.time < strikeReady || flareTime > 0f) continue;
                bool exempt = Brain.Awareness.Exempt; // touched or shot
                if (!exempt)
                {
                    if (seen < Brain.Awareness.TellNeeded) continue;
                    if (LookAngle(t, Creature.transform.position + Vector3.up * 0.4f) < FacingAngle) continue;
                    if (!Senses.LineOfSight(Creature, t)) continue;
                    Brain.Awareness.ServeTell("its eyes followed them");
                }
                Strikes++;
                followed[t] = 0f;
                strikeReady = Time.time + 6f;
                Brain.Release(this);
                Creature.AmbushStrike(t);
                return true;
            }
            return false;
        }

        private bool PounceOnPrey()
        {
            if (Time.time < strikeReady || flareTime > 0f) return false;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.Airborne || food == null || !food.IsPrey(c)) continue;
                if (Creature.EcoDistance(c.transform.position) > StrikeRange) continue;
                prey = c;
                PreyStrikes++;
                Enter(Mode.Coil);
                return true;
            }
            return false;
        }

        /// <summary>At night, when it is hungry and a herd is in view, it leaves cover and hunts.</summary>
        private bool NightHunt()
        {
            if (!Brain.Night || Time.time < nextHunt || Time.time - modeSince < 6f || food == null) return false;
            if (Brain.Awareness.Stage != AwareStage.Unaware || food.Candidate == null) return false;
            if (Brain.Needs != null && Brain.Needs.Hunger < 0.2f) return false;
            nextHunt = Time.time + 45f;
            Brain.Release(this);
            food.Execute(BrainAction.Hunt);
            return true;
        }

        /// <summary>A new ambush spot: 6 to 11 m from the nearest Kiter herd if there is one near, else close to home.</summary>
        private void PickSpot()
        {
            Creature near = null;
            float bd = 60f;
            foreach (Creature c in Creature.Alive)
            {
                if (food == null || !food.IsPrey(c)) continue;
                float d = Creature.EcoDistance(c.transform.position);
                if (d < bd) { bd = d; near = c; }
            }
            Vector3 centre = near != null ? near.transform.position : Creature.HomePoint;
            int region = Regions.At(Creature.transform.position);
            for (int i = 0; i < 6; i++)
            {
                float a = (float)Brain.Random.NextDouble() * Mathf.PI * 2f;
                float r = 6f + (float)Brain.Random.NextDouble() * 5f;
                Vector3 p = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Regions.At(p) != region || CreatureSpawner.AtTheShip(p) || !NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                spot = hit.position;
                if (near != null) Creature.SetHome(spot, 14f);
                Enter(Mode.Seek);
                return;
            }
            Enter(Mode.Lurk);
        }

        /// <summary>It heard an Animal Call: it goes to lie in wait where the caller stood.</summary>
        public void Lure(Vector3 at)
        {
            if (Now == Mode.Lunge) return;
            spot = at;
            Creature.SetHome(at, 14f);
            prey = null;
            Enter(Mode.Seek);
        }

        /// <summary>Something pushed it out of its spot: it leaves, looked at or not.</summary>
        public void Disturbed(Vector3 from)
        {
            if (Brain.Driver == this && Now != Mode.Relocate && Now != Mode.Lunge) Relocate(from, "pushed");
        }

        private void Relocate(Vector3 from, string why)
        {
            StareTime = 0f;
            flareTime = 0f;
            followed.Clear();
            Vector3 me = Creature.transform.position;
            Vector3 away = me - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -Creature.transform.forward;
            for (int i = 0; i < 10; i++)
            {
                Vector3 d = Quaternion.Euler(0f, ((float)Brain.Random.NextDouble() - 0.5f) * (60f + i * 25f), 0f) * away;
                Vector3 p = me + d * (15f + (float)Brain.Random.NextDouble() * 7f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                spot = hit.position;
                Creature.SetHome(spot, 14f);
                Relocations++;
                LastRelocation = why;
                strikeReady = Time.time + 6f;
                prey = null;
                Brain.Awareness.Note($"found out ({why}): moving");
                Enter(Mode.Relocate);
                return;
            }
        }

        private bool Usable(ICreatureTarget t)
        {
            if (t == null || !t.Alive || t.Transform == null) return false;
            GameManager gm = GameManager.Instance;
            return gm == null || gm.Ship == null || !gm.Ship.Contains(t.Transform.position);
        }

        /// <summary>The angle between where a contractor looks and the direction to a point (flat for anyone without a camera).</summary>
        private static float LookAngle(ICreatureTarget t, Vector3 point)
        {
            Vector3 to = point - t.EyePosition;
            if (t is PlayerRefs p && p.Camera != null) return Vector3.Angle(p.Camera.transform.forward, to);
            if (t is Networking.NetPlayer crewmate) return Vector3.Angle(crewmate.ViewForward, to); // their camera, not the way their body faces
            Vector3 look = t.Transform.forward;
            to.y = 0f;
            look.y = 0f;
            return Vector3.Angle(look, to);
        }

        public override void Interrupt()
        {
            if (Brain.Driver != this) return;
            prey = null;
            Enter(Mode.Lurk);
            Brain.Release(this);
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at) => Interrupt();

        public override string Describe() =>
            $"chameleon: {Now}{(Brain.Driver == this ? "" : " (not driving)")}, strikes {Strikes} on contractors / {PreyStrikes} on prey, moved {Relocations}x" +
            (body != null ? $", blend {body.Blend:0.00}{(body.Revealed ? " REVEALED" : "")}, colour off ground {body.ColourDistance:0.000}" : "");
    }
}
