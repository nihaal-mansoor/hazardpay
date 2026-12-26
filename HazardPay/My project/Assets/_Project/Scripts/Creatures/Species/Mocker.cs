using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A tall bird-like animal with a throat like a loudspeaker and a fan of plumes. It plays the crew's own sounds back from where
    /// nobody is, waits until somebody comes looking alone, and kicks from behind. While its fan is up it hears nothing.
    /// </summary>
    public class Mocker : SpeciesKit
    {
        internal const int Plumes = 7;
        private const float Nominal = 2f;
        private static readonly Color Throat = new Color(0.93f, 0.52f, 0.42f);

        public override string Name => "Mocker";
        public override int Region => 5;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(230f, 24f, 6.2f, new Vector3(0.95f, 2f, 1.3f), new Color(0.27f, 0.36f, 0.50f), 90);
            c.staggerDamage = 90f;
            c.attackRange = 1.6f;
            c.tellDuration = MockerRules.KickTell;
            c.silhouette = "Upright on long legs, a round loudspeaker throat, a fan of tall plumes";
            c.dayBehaviour = "Hides behind trunks and repeats what it heard";
            c.nightBehaviour = "The same, but bolder";
            c.attackTell = "The fan snaps open and rattles, then it dashes and kicks";
            return c;
        }

        public override float MassKg => 80f;
        public override string[] OrganNames => new[] { "Reed Lung", "Drum Skin", "Plume Root", "Echo Sac", "Twin Voice Box", "Perfect Pitch" };
        public override CutPattern Cut => Organs.Pattern(0.35f, 1f, Organs.Line(-1f, 0f, -0.5f, 0.16f, 0f, 0.02f, 0.45f, -0.16f, 1f, -0.04f));
        public override string FieldNote => "Count your crew. A sound from where nobody is comes from a Mocker. While its fan is up it hears nothing: walk up to it.";
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, 4) };

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Hearing = 1f, Sight = 0.35f, Vibration = 0.25f, Smell = 0.1f,
                SightRange = 24f, Fov = 160f, HearingRange = 2f, SmellRange = 5f, VibrationRange = 8f
            },
            Response = AlertResponse.Ambush, // its module decides everything
            Gain = 0.8f, Decay = 0.15f, Herd = false, GrazeShare = 1f, TellSeconds = 1.05f,
            Modules = { () => new MockerBehaviour() }
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.80f, 0.77f, 0.62f);
            look.Dark = new Color(0.13f, 0.14f, 0.22f);
            look.Limb = new Color(0.70f, 0.60f, 0.42f);
            look.Eye = new Color(1f, 0.86f, 0.45f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / Nominal;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;

            Piece(body, LowPoly.Blob(10, 6), V(0f, 0.1f, -0.06f), V(0.7f, 0.76f, 1.08f), look.Main, new Vector3(-22f, 0f, 0f), look.Gold).name = "Body";
            // The loudspeaker: a cone set in the breast, dark inside, a round button in the middle.
            Transform throat = Joint(body, "Throat", V(0f, 0.27f, 0.62f), new Vector3(-12f, 0f, 0f));
            Piece(throat, LowPoly.Limb(12, 0.55f), Vector3.zero, V(0.66f, 0.4f, 0.66f), Throat, new Vector3(-90f, 0f, 0f));
            Piece(throat, LowPoly.Blob(12, 4), V(0f, 0f, 0.005f), V(0.52f, 0.52f, 0.07f), look.Dark);
            Piece(throat, LowPoly.Blob(8, 4), V(0f, 0f, 0.04f), V(0.2f, 0.2f, 0.12f), look.Second);

            Transform head = Joint(body, "Head", V(0f, 0.86f, 0.3f));
            Piece(body, LowPoly.Limb(7, 0.6f), V(0f, 0.32f, 0.16f), V(0.26f, 0.58f, 0.26f), look.Main, new Vector3(14f, 0f, 0f), look.Gold);
            Piece(head, LowPoly.Blob(8, 5), V(0f, 0.04f, 0.03f), V(0.3f, 0.27f, 0.38f), look.Main, default, look.Gold);
            Piece(head, LowPoly.Limb(6, 0.15f), V(0f, 0.02f, 0.18f), V(0.13f, 0.36f, 0.1f), look.Dark, new Vector3(104f, 0f, 0f));
            Eyes(head, V(0.125f, 0.08f, 0.11f), 0.075f * k, look.Eye);
            model.Rig.Head = head;

            // The fan folds back like a train; the rules open it.
            Transform fan = Joint(body, "Fan", V(0f, 0.26f, -0.42f));
            Mesh plume = LowPoly.Plate("mocker_plume", new[]
            {
                new Vector2(-0.02f, 0f), new Vector2(-0.045f, 0.5f), new Vector2(-0.12f, 0.8f), new Vector2(-0.09f, 0.95f), new Vector2(0f, 1f),
                new Vector2(0.09f, 0.95f), new Vector2(0.12f, 0.8f), new Vector2(0.045f, 0.5f), new Vector2(0.02f, 0f)
            });
            for (int i = 0; i < Plumes; i++)
            {
                Transform p = Joint(fan, "Plume" + i, new Vector3(0f, 0f, (i - Plumes / 2) * 0.022f * k));
                float length = 1.5f - Mathf.Abs(i - Plumes / 2) * 0.1f;
                Piece(p, plume, Vector3.zero, new Vector3(0.012f * k, length * k, 1.5f * k), i % 2 == 0 ? look.Second : look.Main, new Vector3(0f, 90f, 0f), look.Gold);
                Piece(p, LowPoly.Blob(8, 4), V(0f, length * 0.84f, 0f), V(0.17f, 0.2f, 0.035f), Throat).name = "Spot";
            }

            for (int s = -1; s <= 1; s += 2)
            {
                Transform hip = Joint(body, "Hip", V(0.2f * s, -0.12f, -0.06f));
                Piece(hip, LowPoly.Blob(7, 4), Vector3.zero, V(0.24f, 0.34f, 0.32f), look.Main, default, look.Gold);
                model.Rig.AddLeg(hip, 0.52f * k, 0.6f * k, 0.13f * k, look.Limb, V(0.2f * s, 0f, 0.04f), new Vector3(0.12f * s, 0f, -1f), s > 0 ? 0 : 1, false,
                    LowPoly.Blob(6, 3), V(0.2f, 0.08f, 0.4f));
            }
            model.Rig.StepHeight = 0.28f * k;
            model.Rig.StepDuration = 0.16f;
            model.Rig.StepThreshold = 0.34f * k;
            model.Rig.SwayAmount = 9f;

            Weak(model, V(0f, 0.27f, 0.68f), 0.4f * k, new Color(1f, 0.7f, 0.35f));
            root.gameObject.AddComponent<MockerRules>().Fan = fan;
        }
    }

    /// <summary>The Mocker's fan, its fake sounds (heard and seen on every machine) and its one attack: a dash that ends in a kick.</summary>
    public class MockerRules : SpeciesRules
    {
        public const int Quiet = 0, Mocking = 1, Creeping = 2, Rattling = 3;
        private const int CastShot = 1, CastStep = 2, CastRattle = 3, CastPing = 100; // + ten times the crew slot + the kind of ping

        public const float KickTell = 0.75f;
        private const float DashSpeed = 13.5f, DashSeconds = 0.6f, KickReach = 0.95f, KickPush = 10f, KickFrom = 8.5f;
        private const int KicksBeforeLeaving = 2;
        private const float OpenSpeed = 3.4f, FanHalfAngle = 78f;
        private const float ShotCarries = 9f, StepCarries = 3.5f, FarthestHeard = 95f;

        internal Transform Fan;
        private Transform[] plumes;
        private MeshRenderer[] spots;
        private Material dull, lit;
        private float open, nextRattle;
        private bool kicked;
        private int kicks;

        /// <summary>The fight is over for now (the brain module moves it off).</summary>
        internal bool WantsOut { get; set; }

        public override void OnBuilt()
        {
            plumes = new Transform[Mocker.Plumes];
            spots = new MeshRenderer[Mocker.Plumes];
            for (int i = 0; i < plumes.Length; i++)
            {
                plumes[i] = Fan.Find("Plume" + i);
                spots[i] = plumes[i].Find("Spot").GetComponent<MeshRenderer>();
            }
            dull = spots[0].sharedMaterial;
            lit = WorldPalette.Instance.Get(new Color(1f, 0.72f, 0.32f), true, 1.1f);
            Spread(1f);
        }

        public override void Look(float dt)
        {
            bool up = Mode == Mocking || Mode == Rattling || Owner.WindingUp;
            open = Mathf.MoveTowards(open, up ? 1f : 0f, OpenSpeed * dt);
            Spread(dt);
            if (Mode == Rattling && Time.time >= nextRattle)
            {
                nextRattle = Time.time + 0.3f;
                Sfx.PlayAtLocal(Sfx.Tell, transform.position + Vector3.up, 0.8f);
            }
        }

        private void Spread(float dt)
        {
            bool rattle = Mode == Rattling || Owner.WindingUp;
            float eased = Mathf.SmoothStep(0f, 1f, open);
            Fan.localRotation = Quaternion.Euler(Mathf.Lerp(-118f, -8f, eased), 0f, 0f);
            for (int i = 0; i < plumes.Length; i++)
            {
                float side = (i - plumes.Length / 2) / (float)(plumes.Length / 2);
                float shake = rattle ? Mathf.Sin(Time.time * 55f + i * 2f) * 5f : Mode == Mocking ? Mathf.Sin(Time.time * 9f + i * 0.8f) * 2f : 0f;
                plumes[i].localRotation = Quaternion.Euler(0f, 0f, side * Mathf.Lerp(7f, FanHalfAngle, eased) + shake);
                Material want = open > 0.6f ? lit : dull;
                if (spots[i].sharedMaterial != want) spots[i].sharedMaterial = want;
            }
        }

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Mode == Creeping) { pitch += 16f; offset += Vector3.down * 0.16f; }
            else if (Mode == Mocking) pitch -= 8f + Mathf.Sin(Time.time * 7f) * 2f; // it sings with its chest out
            if (Owner.Striking) pitch -= 24f; // feet first
        }

        public override RigPose? Rig => Mode == Rattling ? RigPose.Tell : (RigPose?)null;

        public override void OnDied()
        {
            open = 0.35f; // the fan falls half shut
            if (plumes == null) return;
            Fan.localRotation = Quaternion.Euler(-100f, 0f, 0f);
            for (int i = 0; i < plumes.Length; i++)
            {
                plumes[i].localRotation = Quaternion.Euler(0f, 0f, (i - plumes.Length / 2) * 9f);
                spots[i].sharedMaterial = dull;
            }
        }

        // ---------- its voices ----------

        internal void FakeShot(Vector3 at) => Cast(CastShot, at);
        internal void FakeStep(Vector3 at) => Cast(CastStep, at);
        internal void FakePing(Vector3 at, int slot, PingKind kind) => Cast(CastPing + slot * 10 + (int)(kind == PingKind.Enemy ? PingKind.Go : kind), at); // an "enemy" would stick to itself

        public override void OnCast(int what, Vector3 at)
        {
            if (what == CastShot) PlayFar(Sfx.Shot, at, 0.75f, ShotCarries);
            else if (what == CastStep) PlayFar(Sfx.HeavyStep, at, 0.8f, StepCarries);
            else if (what >= CastPing) ShowPing(at, (what - CastPing) / 10, (PingKind)((what - CastPing) % 10));
        }

        /// <summary>A ping that looks exactly like that crewmate's (it even takes the place of their last one).</summary>
        private static void ShowPing(Vector3 at, int slot, PingKind kind)
        {
            if (!Net.IsOnline)
            {
                Pings.Add(at, kind, "You", Net.LocalId, UiKit.Yellow);
                return;
            }
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.Slot == slot)
                {
                    Pings.Add(at, kind, p.DisplayName, p.OwnerClientId, p.SuitColour);
                    return;
                }
        }

        /// <summary>A sound that carries between the trunks (the ordinary ones fade out within a few metres).</summary>
        private static void PlayFar(AudioClip clip, Vector3 at, float volume, float carries)
        {
            var go = new GameObject("MockSound");
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = carries;
            s.maxDistance = FarthestHeard;
            s.volume = volume * Settings.EffectsVolume;
            s.Play();
            Destroy(go, clip.length + 0.2f);
        }

        // ---------- the fight (host) ----------

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Mode = Quiet;
            if (kicks >= KicksBeforeLeaving || kicked)
            {
                kicks = 0;
                kicked = false;
                WantsOut = true;
                Owner.RulesGiveUp(5f);
                return true;
            }
            if (ready && distance < KickFrom && Owner.SeesTarget)
            {
                Owner.RulesTell(0, KickTell);
                return true;
            }
            if (ready || distance > KickFrom + 3f) Owner.RulesMove(playerPos);
            else
            {
                // Between kicks it runs round its target, always towards the back.
                Vector3 from = transform.position - playerPos;
                from.y = 0f;
                float turn = Owner.Target != null && Vector3.Dot(Vector3.Cross(Owner.Target.ViewForward, from), Vector3.up) >= 0f ? 55f : -55f;
                Owner.RulesMove(playerPos + Quaternion.Euler(0f, turn, 0f) * from.normalized * 7f, 1.1f);
            }
            return true;
        }

        public override void TellStarted(int move)
        {
            kicks++;
            Sfx.PlayAt(Sfx.Tell, transform.position + Vector3.up, 1f);
            Sfx.PlayAt(Sfx.Hiss, transform.position + Vector3.up, 0.5f);
        }

        public override bool Tracks(int move) => Owner.TellShare < 0.6f;

        public override void Strike(int move)
        {
            kicked = false;
            ICreatureTarget t = Owner.Target;
            if (t != null && t.Transform != null)
            {
                Vector3 way = t.Transform.position - transform.position; // it went on turning for most of the wind-up
                way.y = 0f;
                if (Vector3.Angle(way, transform.forward) < 25f) Owner.AimDirection = way.normalized;
                else Owner.AimDirection = transform.forward;
            }
            Sfx.PlayAt(Sfx.Swing, transform.position + Vector3.up, 1f);
        }

        public override bool Attacking(int move, float time, float dt)
        {
            if (Owner.RulesSlide(Owner.AimDirection, DashSpeed, dt)) return false;
            Owner.RulesFace(Owner.AimDirection, 900f);
            ICreatureTarget t = Owner.Target;
            if (!kicked && t != null && t.Alive && t.Transform != null)
            {
                Vector3 gap = t.Transform.position - transform.position;
                float up = Mathf.Abs(gap.y);
                gap.y = 0f;
                if (up < 2f && gap.magnitude < Owner.BodyRadius + KickReach)
                {
                    kicked = true;
                    Owner.RulesHit(t, Owner.Data.attackDamage, Owner.AimDirection * KickPush + Vector3.up * 3.5f, 0.6f);
                    Sfx.PlayAt(Sfx.KickHit, transform.position + Vector3.up, 1f);
                    return false;
                }
            }
            return time < DashSeconds;
        }

        public override float RecoverSeconds(int move) => kicked ? 0.4f : 1.3f; // a miss leaves it off balance
    }
}
