using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.UI;
using HazardPay.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What a Mocker does while nobody fights it (host only): it hides behind a trunk and listens, plays back what it has heard, and
    /// when somebody is alone and looking the other way it creeps up behind them.
    /// </summary>
    public class MockerBehaviour : BrainModule
    {
        private const float Remembers = 180f, HearsShots = 95f, HearsSteps = 34f, StepSpeed = 2.2f;
        private const float Audience = 58f, NearestHide = 13f, FarthestHide = 27f, HeardComing = 9f;
        private const float StareRange = 34f, StareAngle = 11f, StareSeconds = 1.2f;
        private const float CreepFrom = 32f, AloneWithin = 12f, CreepSeconds = 15f, RattleAt = 6.5f, RattleSeconds = 1.1f;
        private const float BehindAngle = 70f, SeenAngle = 32f, SeenSeconds = 0.45f;
        private const int SongsBeforeCreeping = 2;

        private enum Doing { Hide, Mock, Creep, Rattle, Leave }
        private enum Voice { Shot, Steps, Ping }

        private struct Memo
        {
            public Voice Voice;
            public float At;
            public int Slot;
            public PingKind Kind;
        }

        private readonly List<Memo> heard = new List<Memo>();
        private MockerRules rules;
        private Doing now = Doing.Hide;
        private float since, until, stare, seen, nextListen, nextNote, creepReady;
        private Vector3 spot, stepAt, stepWay;
        private ICreatureTarget victim;
        private Memo song;
        private int notesLeft, songs;
        private bool atSpot;

        public override void OnAttach()
        {
            rules = Creature.GetComponent<MockerRules>();
            spot = Creature.transform.position;
            Noise.Made += Heard;
            until = Time.time + Next(3f, 9f);
            creepReady = Time.time + Next(12f, 25f);
        }

        private float Next(float from, float to) => from + (float)Brain.Random.NextDouble() * (to - from);

        // ---------- listening ----------

        private void Heard(Vector3 at, float radius)
        {
            if (Brain == null || Creature == null || Creature.IsDead)
            {
                Noise.Made -= Heard; // it is gone
                return;
            }
            if (now == Doing.Mock || radius < Noise.Gunshot * 0.75f || Creature.EcoDistance(at) > HearsShots) return;
            if (Buggy.Instance != null && (at - Buggy.Instance.transform.position).sqrMagnitude < 1f) return; // an engine
            Remember(new Memo { Voice = Voice.Shot, At = Time.time });
        }

        private void Listen()
        {
            if (Time.time < nextListen || now == Doing.Mock) return;
            nextListen = Time.time + 0.5f;
            heard.RemoveAll(m => Time.time - m.At > Remembers);
            foreach (ICreatureTarget t in Targets.All)
                if (Usable(t) && !t.Crouching && t.Speed > StepSpeed && Creature.EcoDistance(t.Transform.position) < HearsSteps * Senses.StepCarry(t))
                    Remember(new Memo { Voice = Voice.Steps, At = Time.time });
            foreach (Pings.Ping p in Pings.Active)
            {
                if (Time.time - p.Born > 0.6f) continue;
                int slot = 0;
                foreach (NetPlayer n in NetPlayer.All) if (n != null && n.OwnerClientId == p.Owner) slot = n.Slot;
                Remember(new Memo { Voice = Voice.Ping, At = Time.time, Slot = slot, Kind = p.Kind });
            }
        }

        /// <summary>One memory of each sound (and of each crewmate's ping): the newest.</summary>
        private void Remember(Memo memo)
        {
            heard.RemoveAll(m => m.Voice == memo.Voice && m.Slot == memo.Slot);
            heard.Add(memo);
        }

        /// <summary>With its fan up it is deaf.</summary>
        public override float SenseGain(Track track, SenseReading reading) => now == Doing.Mock ? 0f : 1f;

        // ---------- deciding ----------

        public override void Tick(float dt)
        {
            Listen();
            if (rules.WantsOut && !Creature.BrainWantsFight)
            {
                rules.WantsOut = false;
                if (Brain.Take(this)) Leave(Creature.Target != null && Creature.Target.Transform != null ? Creature.Target.Transform.position : Creature.HomePoint);
            }
            if (Brain.Driver == null && !Creature.BrainWantsFight && Creature.BrainInCalmState && Creature.EcoOnNavMesh) Brain.Take(this);
        }

        private void Enter(Doing d, int mode)
        {
            now = d;
            since = Time.time;
            stare = seen = 0f;
            rules.Mode = mode;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            float dt = Time.deltaTime;
            switch (now)
            {
                case Doing.Hide: Hide(speed, dt); break;
                case Doing.Mock: Mock(); break;
                case Doing.Creep: Creep(speed, dt); break;
                case Doing.Rattle: return Rattle();
                case Doing.Leave:
                    Creature.EcoMove(spot, speed * 1.35f);
                    if (Creature.EcoDistance(spot) < 1.5f || Time.time - since > 9f) Settle(Next(4f, 8f));
                    break;
            }
            return true;
        }

        private void Settle(float wait)
        {
            atSpot = false;
            Enter(Doing.Hide, MockerRules.Quiet);
            until = Time.time + wait;
        }

        private void Hide(float speed, float dt)
        {
            ICreatureTarget near = NearestOne(Audience);
            if (!atSpot)
            {
                Creature.EcoMove(spot, speed * 0.7f);
                atSpot = Creature.EcoDistance(spot) < 1.4f || Time.time - since > 14f;
            }
            else
            {
                Creature.EcoStand(near == null);
                if (near != null) Creature.EcoFace(near.Transform.position - Creature.transform.position);
            }

            // Anybody who walks up to it is heard long before they arrive.
            if (atSpot && near != null && !near.Crouching && near.Speed > StepSpeed && Creature.EcoDistance(near.Transform.position) < HeardComing * Senses.StepCarry(near))
            {
                Leave(near.Transform.position);
                return;
            }

            ICreatureTarget starer = StaredAt();
            stare = starer != null ? stare + dt : Mathf.Max(0f, stare - dt);
            if (stare >= StareSeconds && starer != null)
            {
                Leave(starer.Transform.position);
                return;
            }
            if (!atSpot || Time.time < until) return;

            if (near == null)
            {
                FindSpot(Creature.HomePoint, Creature.HomePoint, 4f, 20f);
                Settle(Next(12f, 24f));
            }
            else if (songs >= SongsBeforeCreeping && Time.time >= creepReady && Prey(near)) StartCreeping(near);
            else if (heard.Count > 0) StartMocking();
            else
            {
                // Nothing to say yet: a little closer, to hear more.
                FindSpot(near.Transform.position, near.Transform.position, NearestHide, FarthestHide);
                Settle(Next(5f, 9f));
            }
        }

        // ---------- mocking ----------

        private void StartMocking()
        {
            Memo best = heard[0];
            float score = -1f;
            foreach (Memo m in heard)
            {
                // Not always the same trick; a shot or a ping pulls harder than steps.
                float s = (float)Brain.Random.NextDouble() + (m.Voice == Voice.Steps ? 0f : 0.35f) - (m.Voice == song.Voice && songs > 0 ? 0.4f : 0f);
                if (s > score) { score = s; best = m; }
            }
            song = best;
            songs++;
            notesLeft = song.Voice == Voice.Shot ? Brain.Random.Next(2, 5) : Brain.Random.Next(8, 13);
            if (song.Voice == Voice.Ping) notesLeft = 7; // the ping, then steps towards it
            nextNote = Time.time + 1f; // the fan opens first
            Vector3 way = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Vector3.forward;
            stepAt = Creature.transform.position - way * 1.5f;
            stepWay = way * 0.55f;
            Enter(Doing.Mock, MockerRules.Mocking);
        }

        private void Mock()
        {
            Creature.EcoStand(false);
            if (Brain.Awareness.Stage != AwareStage.Unaware) Brain.Awareness.Clear(); // deaf: whatever it half noticed is drowned out
            if (Time.time < nextNote) return;
            if (notesLeft <= 0)
            {
                Settle(Next(4f, 9f));
                atSpot = true;
                if (songs % 3 == 0) // a new place now and then, so the voice moves about
                {
                    ICreatureTarget near = NearestOne(Audience);
                    Vector3 round = near != null ? near.Transform.position : Creature.HomePoint;
                    FindSpot(round, round, NearestHide, FarthestHide);
                }
                return;
            }
            notesLeft--;
            Vector3 me = Creature.transform.position;
            if (song.Voice == Voice.Shot)
            {
                rules.FakeShot(me + Vector3.up * 1.3f);
                nextNote = Time.time + Next(0.3f, 0.9f);
            }
            else if (song.Voice == Voice.Ping && notesLeft == 6)
            {
                rules.FakePing(me + Vector3.up * 0.3f, song.Slot, song.Kind);
                nextNote = Time.time + 0.7f;
            }
            else
            {
                stepAt += stepWay;
                rules.FakeStep(stepAt + Vector3.up * 0.1f);
                nextNote = Time.time + 0.36f;
            }
            if (notesLeft == 0) nextNote = Time.time + 1.2f; // it listens to the echo: still deaf, a last moment to reach it
        }

        // ---------- creeping up ----------

        /// <summary>Alone (or the only one there is) and close enough.</summary>
        private bool Prey(ICreatureTarget t)
        {
            if (Creature.EcoDistance(t.Transform.position) > CreepFrom) return false;
            foreach (ICreatureTarget o in Targets.All)
                if (o != t && Usable(o) && Senses.Flat(o.Transform.position - t.Transform.position) < AloneWithin) return false;
            return true;
        }

        private void StartCreeping(ICreatureTarget t)
        {
            victim = t;
            songs = 0;
            creepReady = Time.time + Next(20f, 35f);
            Enter(Doing.Creep, MockerRules.Creeping);
        }

        private void Creep(float speed, float dt)
        {
            if (!Usable(victim) || !Prey(victim) || Time.time - since > CreepSeconds)
            {
                Settle(Next(3f, 6f));
                return;
            }
            Vector3 at = victim.Transform.position, ahead = victim.ViewForward;
            ahead.y = 0f;
            float angle = LookAngle(victim, Creature.transform.position + Vector3.up), d = Creature.EcoDistance(at);
            seen = angle < SeenAngle && Senses.LineOfSight(Creature, victim) ? seen + dt : Mathf.Max(0f, seen - dt);
            if (seen > SeenSeconds)
            {
                Leave(at);
                return;
            }
            if (d < RattleAt && angle > BehindAngle)
            {
                Enter(Doing.Rattle, MockerRules.Rattling);
                return;
            }
            Vector3 behind = at - ahead.normalized * 5f;
            // From the front it first goes round, outside the corner of the eye.
            if (angle < BehindAngle)
            {
                Vector3 from = Creature.transform.position - at;
                from.y = 0f;
                float turn = Vector3.Dot(Vector3.Cross(ahead, from), Vector3.up) >= 0f ? 40f : -40f;
                behind = at + Quaternion.Euler(0f, turn, 0f) * from.normalized * Mathf.Max(11f, d);
            }
            Creature.EcoMove(behind, speed * 0.85f);
        }

        /// <summary>The fan snaps up behind its victim and rattles: time to turn round. Then the fight code takes over.</summary>
        private bool Rattle()
        {
            if (!Usable(victim))
            {
                Settle(3f);
                return true;
            }
            Creature.EcoTell(victim.Transform.position, true);
            if (Time.time - since < RattleSeconds) return true;
            Brain.Awareness.ServeTell("its fan rattled");
            now = Doing.Hide;
            atSpot = true;
            rules.Mode = MockerRules.Quiet;
            Brain.Release(this);
            Creature.RulesFight(victim);
            return false;
        }

        // ---------- places ----------

        private void Leave(Vector3 from)
        {
            Vector3 me = Creature.transform.position, away = me - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Creature.transform.forward;
            FindSpot(me + away * 20f, from, 0f, 16f);
            Enter(Doing.Leave, MockerRules.Quiet);
        }

        /// <summary>A place behind a trunk (seen from <paramref name="eyes"/>), between two distances of a point.</summary>
        private void FindSpot(Vector3 round, Vector3 eyes, float min, float max)
        {
            CanopyForest forest = CanopyForest.Instance;
            if (forest == null || forest.Giants.Count == 0) return;
            for (int i = 0; i < 60; i++)
            {
                CanopyForest.Giant g = forest.Giants[Brain.Random.Next(forest.Giants.Count)];
                float d = Senses.Flat(g.Foot - round);
                if (d < min || d > max + i * 0.4f) continue;
                Vector3 behind = g.Foot - eyes;
                behind.y = 0f;
                if (behind.sqrMagnitude < 0.01f) continue;
                Vector3 p = g.Foot + behind.normalized * (g.Radius + 1.1f);
                if (Regions.At(p) != 5 || !NavMesh.SamplePosition(p, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
                spot = hit.position;
                atSpot = false;
                if (Creature.IsResident) Creature.SetHome(spot, 30f);
                return;
            }
        }

        private ICreatureTarget NearestOne(float within)
        {
            ICreatureTarget best = null;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Usable(t)) continue;
                float d = Creature.EcoDistance(t.Transform.position);
                if (d < within) { within = d; best = t; }
            }
            return best;
        }

        /// <summary>Somebody who has a clear look at it and keeps looking.</summary>
        private ICreatureTarget StaredAt()
        {
            Vector3 me = Creature.transform.position + Vector3.up * 1.2f;
            foreach (ICreatureTarget t in Targets.All)
                if (Usable(t) && Senses.Flat(t.Transform.position - me) < StareRange && LookAngle(t, me) < StareAngle && Senses.Clear(Creature, t.EyePosition, me, t)) return t;
            return null;
        }

        private static bool Usable(ICreatureTarget t)
        {
            if (t == null || !t.Alive || t.Transform == null) return false;
            GameManager gm = GameManager.Instance;
            return gm == null || gm.Ship == null || !gm.Ship.Contains(t.Transform.position);
        }

        private static float LookAngle(ICreatureTarget t, Vector3 point) => Vector3.Angle(t.ViewForward, point - t.EyePosition);

        // ---------- standing down ----------

        public override void Interrupt()
        {
            if (Brain.Driver != this) return;
            now = Doing.Hide;
            atSpot = true;
            until = Time.time + Next(4f, 8f);
            rules.Mode = MockerRules.Quiet;
            Brain.Release(this);
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at) => Interrupt();

        public override string Describe() => $"mocker: {now}, remembers {heard.Count}, songs {songs}";
    }
}
