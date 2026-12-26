using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.World
{
    /// <summary>
    /// A region lure mixed at the vat (T9): a two-handed sac in a brass cage (a placeholder). Carried around its own region
    /// between dusk and midnight it warms up (about 90 s of walking); the sac beats faster as it does, and when it is full
    /// the region's boss comes up out of sight and goes for whoever holds it. It smells strongly and draws hunters.
    /// Co-op: a NetProp network object; the host works the heat, every machine draws the beat.
    /// </summary>
    public class LureSac : Carryable
    {
        public const float FillSeconds = 90f, StillShare = 0.25f, DecayPerSecond = 0.02f, MovingSpeed = 0.6f;
        public const float HunterEvery = 30f, SmellTimes = 3f, LureMass = 35f;
        public const float SummonMin = 40f, SummonMax = 60f, HiddenAngle = 70f;
        public const int MaxHunters = 3;
        public const float PrimeSizeMin = 1.3f, PrimeSizeMax = 1.4f;

        public static readonly List<LureSac> Lures = new List<LureSac>();
        /// <summary>Tests run the heat meter faster (or slower).</summary>
        public static float RateScale = 1f;
        /// <summary>Tests: the boss the last full lure called, and the last thing Mr. Wick said about a lure.</summary>
        public static Creature LastSummoned;
        public static string LastLine = "";

        public int Region { get; private set; } = 1;
        public bool Prime { get; private set; }
        /// <summary>0 cold, 1 full.</summary>
        public float Heat { get; private set; }

        private Transform sac;
        private Light glow;
        private NetProp prop;
        private Vector3 lastPos;
        private float speed, nextHunter, beatPhase, nextLine, nextTry;
        private bool wasCarried;
        private readonly List<Creature> hunters = new List<Creature>();

        public override string Label => (Prime ? "Prime lure: " : "Lure: ") + (Core.Regions.Get(Region)?.Name ?? "?");
        public override float HoldRadius => Prime ? 0.45f : 0.35f;

        private static GameManager GM => GameManager.Instance;

        /// <summary>The boss a region's lure calls.</summary>
        public static CreatureData BossFor(int region) => SpeciesKits.BossOf(region)?.Data ?? Content.BullKiter;

        // ---------- making and removing ----------

        public static LureSac Spawn(Vector3 position, int region, bool prime)
        {
            WorldPalette palette = WorldPalette.Instance;
            bool networked = Networking.Net.IsOnline && Networking.Net.IsServer && palette != null && palette.netProp != null;
            GameObject go = networked ? Instantiate(palette.netProp) : new GameObject();
            go.transform.position = position;
            LureSac lure = BuildOn(go, region, prime);
            if (networked)
            {
                NetProp p = go.GetComponent<NetProp>();
                p.PropData.Value = region | (prime ? 256 : 0);
                p.ServerSpawn(NetProp.Kind.Lure);
            }
            return lure;
        }

        /// <summary>Builds the lure on an object (the host's new one, or a crewmate's network copy as it arrives).</summary>
        public static LureSac BuildOn(GameObject go, int region, bool prime)
        {
            go.name = prime ? "PrimeLure" : "Lure";
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = LureMass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 1.5f;
            float k = prime ? 1.3f : 1f;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.46f, 0.52f, 0.46f) * k;

            var lure = go.AddComponent<LureSac>();
            lure.Region = region;
            lure.Prime = prime;
            lure.Mass = LureMass;
            lure.Root = rb;

            Color flesh = prime ? new Color(0.95f, 0.68f, 0.15f) : new Color(0.75f, 0.24f, 0.18f);
            Color brass = new Color(0.62f, 0.46f, 0.2f);
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Sac";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.SetParent(go.transform, false);
            ball.transform.localScale = new Vector3(0.36f, 0.42f, 0.36f) * k;
            ball.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(flesh, true, 1.1f);
            lure.sac = ball.transform;
            using (PropKit.Use(Surface.Metal))
            {
                PropKit.Block(go.transform, new Vector3(0f, -0.24f * k, 0f), new Vector3(0.44f, 0.05f, 0.44f) * k, brass);
                PropKit.Block(go.transform, new Vector3(0f, 0.24f * k, 0f), new Vector3(0.3f, 0.04f, 0.3f) * k, brass);
                foreach (float x in new[] { -0.2f, 0.2f })
                    foreach (float z in new[] { -0.2f, 0.2f })
                        PropKit.Block(go.transform, new Vector3(x, 0f, z) * k, new Vector3(0.03f, 0.48f, 0.03f) * k, brass);
            }
            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(go.transform, false);
            lure.glow = lightGo.AddComponent<Light>();
            lure.glow.type = LightType.Point;
            lure.glow.color = flesh;
            lure.glow.range = 6f;
            lure.glow.intensity = 0.2f;

            PlayerRefs player = GM != null ? GM.Player : null;
            if (player != null && player.Body != null) Physics.IgnoreCollision(box, player.Body, true);
            lure.lastPos = go.transform.position;
            if (lure.Networked && !lure.HasAuthority) lure.SetPhysicsAuthority(false);
            return lure;
        }

        public static void DestroyAll()
        {
            foreach (LureSac l in Lures.ToArray()) if (l != null) l.Remove();
        }

        /// <summary>Launch: a lure left on the planet is gone.</summary>
        public static void DestroyOutside(Ship ship)
        {
            foreach (LureSac l in Lures.ToArray())
                if (l != null && (ship == null || !ship.Contains(l.transform.position))) l.Remove();
        }

        private void Remove()
        {
            foreach (PlayerRefs c in Carriers.ToArray()) if (c != null) PlayerCarry.Of(c).Drop();
            if (Networking.Net.IsClientOnly) return; // only the host removes a network object
            Lures.Remove(this);
            Destroy(gameObject);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Lures.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Lures.Remove(this);
        }

        // ---------- who carries it ----------

        /// <summary>The first carrier, as something creatures can hunt (null when nobody holds it).</summary>
        public ICreatureTarget Carrier
        {
            get
            {
                foreach (PlayerRefs c in Carriers) if (c != null) return c;
                if (Networked && Net.AnyCarrier) return NetPlayer.For(Net.Lead.Value);
                return null;
            }
        }

        /// <summary>Is this contractor carrying any lure? (The smell hook in Creatures/Brain/Senses.)</summary>
        public static bool CarriedBy(ICreatureTarget t)
        {
            if (t == null) return false;
            foreach (LureSac l in Lures)
            {
                if (l == null || !l.IsCarried) continue;
                foreach (PlayerRefs c in l.Carriers) if (ReferenceEquals(c, t)) return true;
                if (l.Networked && l.Net.IsCarrier(t.ClientId)) return true;
            }
            return false;
        }

        // ---------- the ritual ----------

        public static bool WindowOpen
        {
            get
            {
                if (GM == null || GM.State != RunState.Landed) return false;
                float h = GM.DayCycle.Hour;
                return h >= SummoningPad.SummonFrom && h < SummoningPad.SummonUntil;
            }
        }

        private void Update()
        {
            if (GM == null) return;
            if (prop == null) prop = GetComponent<NetProp>();
            float dt = Time.deltaTime;
            if (Networking.Net.IsClientOnly)
            {
                if (prop != null) Heat = prop.PropValue.Value;
            }
            else
            {
                Tick(dt);
                if (this == null) return; // it was used up
                if (prop != null && prop.IsSpawned) prop.PropValue.Value = Heat;
            }
            Beat(dt);
        }

        private void Tick(float dt)
        {
            if (dt <= 0f) return;
            Vector3 moved = transform.position - lastPos;
            moved.y = 0f;
            lastPos = transform.position;
            // A jump (respawn, a test teleport) is not walking.
            float now = moved.magnitude > 2f ? 0f : moved.magnitude / dt;
            speed = Mathf.Lerp(speed, now, Mathf.Clamp01(dt * 8f));

            bool carried = IsCarried;
            bool pickedUp = carried && !wasCarried;
            wasCarried = carried;
            if (!carried)
            {
                Heat = Mathf.Max(0f, Heat - DecayPerSecond * RateScale * dt);
                return;
            }
            if (GM.State != RunState.Landed || GM.Ship.Contains(transform.position))
            {
                nextHunter = Time.time + HunterEvery;
                return;
            }

            ICreatureTarget who = Carrier;
            Hunters(who);

            string why = null;
            if (!WindowOpen) why = "Not yet.";
            else if (Core.Regions.At(transform.position) != Region) why = "Not here.";
            else if (GM.IsBossDefeated(GameManager.BossRegion(BossFor(Region).displayName))) why = "Nothing left down there to answer.";
            else if (GM.ActiveBoss != null) why = "One at a time!";
            if (why != null)
            {
                if (pickedUp || (why == "Not yet." && Time.time >= nextLine)) Say($"{Names.Mascot}: {why}");
                return;
            }

            float share = speed > MovingSpeed ? 1f : StillShare;
            Heat = Mathf.Clamp01(Heat + dt * RateScale * share / FillSeconds);
            if (Heat >= 1f && who != null && Time.time >= nextTry)
            {
                nextTry = Time.time + 1f; // no hidden spot just now: try again shortly
                Summon(who);
            }
        }

        private void Say(string line)
        {
            nextLine = Time.time + 25f;
            LastLine = line;
            ShipPA.Say(line);
            if (Networking.Net.IsOnline && NetGame.Instance != null) NetGame.Instance.AnnounceRpc(line, 4f);
        }

        /// <summary>One small hunter every 30 s while it is carried about outside.</summary>
        private void Hunters(ICreatureTarget who)
        {
            if (who == null || GM.Spawner == null) return;
            if (nextHunter <= 0f) nextHunter = Time.time + HunterEvery;
            if (Time.time < nextHunter) return;
            nextHunter = Time.time + HunterEvery;
            hunters.RemoveAll(c => c == null || c.IsDead);
            if (hunters.Count >= MaxHunters) return;
            if (HiddenSpot(who.Transform.position, 25f, 35f, out Vector3 at)) hunters.AddRange(GM.Spawner.SpawnHunt(at, 1, who));
        }

        private void Summon(ICreatureTarget who)
        {
            SpeciesKit kit = SpeciesKits.BossOf(Region);
            if ((kit == null || !kit.SummonSpot(who, out Vector3 at)) && !HiddenSpot(who.Transform.position, SummonMin, SummonMax, out at)) return;
            float scale = Prime ? Random.Range(PrimeSizeMin, PrimeSizeMax) : 1f;
            Creature boss = GM.Spawner.SpawnBoss(at, BossFor(Region), scale);
            if (boss == null) return;
            GM.ActiveBoss = boss;
            LastSummoned = boss;
            boss.BeginHunt(who);
            Sfx.PlayAt(Sfx.Roar, at, 1f);
            string line = kit != null ? kit.SummonLine : "Something big has answered the lure.";
            Hud.Announce(line, 5f);
            if (Networking.Net.IsOnline && NetGame.Instance != null) NetGame.Instance.AnnounceRpc(line, 5f);
            Remove(); // the sac is spent
        }

        /// <summary>A walkable spot between the two distances that no contractor can see, with a way from it to the point.</summary>
        public static bool HiddenSpot(Vector3 from, float min, float max, out Vector3 spot)
        {
            spot = default;
            if (!NavMesh.SamplePosition(from, out NavMeshHit goal, 4f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            for (int i = 0; i < 60; i++)
            {
                float a = Random.value * Mathf.PI * 2f, d = Random.Range(min + 1f, max - 1f);
                var p = new Vector3(from.x + Mathf.Cos(a) * d, 0f, from.z + Mathf.Sin(a) * d);
                p.y = Land.Height(p.x, p.z);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                Vector3 flat = hit.position - from;
                flat.y = 0f;
                if (flat.magnitude < min || flat.magnitude > max || GM.Ship.Contains(hit.position) || Seen(hit.position)) continue;
                if (!NavMesh.CalculatePath(hit.position, goal.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                spot = hit.position;
                return true;
            }
            return false;
        }

        /// <summary>Could any living contractor see something standing here (within their view and not behind anything)?</summary>
        public static bool Seen(Vector3 ground)
        {
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                Vector3 to = ground + Vector3.up * 1.5f - t.EyePosition;
                if (Vector3.Angle(t.ViewForward, to) > HiddenAngle) continue;
                if (!Physics.Linecast(t.EyePosition, ground + Vector3.up * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        /// <summary>The diegetic meter: the sac swells and thumps, faster and brighter as it warms.</summary>
        private void Beat(float dt)
        {
            float period = Mathf.Lerp(1.7f, 0.45f, Heat);
            beatPhase += dt / period;
            if (beatPhase >= 1f)
            {
                beatPhase -= 1f;
                if (Heat > 0.02f) Sfx.PlayAtLocal(Sfx.Heartbeat, transform.position, 0.2f + 0.6f * Heat);
            }
            float beat = Mathf.Exp(-beatPhase * 7f) * (Heat > 0.02f ? 1f : 0.3f);
            float k = Prime ? 1.3f : 1f;
            if (sac != null) sac.localScale = new Vector3(0.36f, 0.42f, 0.36f) * k * (1f + beat * (0.06f + 0.1f * Heat));
            if (glow != null) glow.intensity = 0.2f + Heat * 1.5f + beat * (0.4f + 2f * Heat);
        }

        /// <summary>Tests.</summary>
        public void SetHeat(float heat) => Heat = Mathf.Clamp01(heat);
    }
}
