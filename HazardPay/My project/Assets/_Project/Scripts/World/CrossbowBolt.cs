using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A crossbow bolt in flight (BUILD-PLAN N1): 70 m/s, gravity 9.8, a thin 0.5 m mesh, and every frame a raycast from where it
    /// was to where it is now, so it can't tunnel. It sticks into what it hits:
    /// <list type="bullet">
    /// <item>the world: a pickup item that stays where it landed (tap E, or hold E for the area pickup);</item>
    /// <item>a creature that lives: counted on the animal (<see cref="Creature.BoltsStuck"/>), and handed over with its carcass;</item>
    /// <item>a carcass: counted on the carcass (<see cref="Carcass.Bolts"/>), taken by whoever first picks it up or cuts it.</item>
    /// </list>
    /// </summary>
    public class CrossbowBolt : MonoBehaviour
    {
        public static int InFlight { get; private set; }
        /// <summary>How many were shot since the game started.</summary>
        public static int Launched { get; private set; }
        /// <summary>Tests step the flight by hand (<see cref="Step"/>) instead of letting Update do it.</summary>
        public static bool ManualStepping;

        private WeaponData weapon;
        private PlayerRefs shooter;
        private Vector3 velocity, startPoint;
        private float age;
        private bool done;
        /// <summary>What the last bolt hit, for tests ("none", "world", "creature", "carcass").</summary>
        public static string LastOutcome = "none";
        public static Vector3 LastPoint;

        public Vector3 Velocity => velocity;

        public static CrossbowBolt Launch(WeaponData w, Vector3 from, Vector3 velocity, PlayerRefs by)
        {
            var go = new GameObject("CrossbowBolt");
            go.transform.position = from;
            go.transform.rotation = Quaternion.LookRotation(velocity);
            // A thin 0.5 m shaft with a steel head, visual only.
            PropKit.Block(go.transform, new Vector3(0f, 0f, 0f), new Vector3(0.014f, 0.014f, 0.5f), new Color(0.75f, 0.7f, 0.6f));
            PropKit.Block(go.transform, new Vector3(0f, 0f, 0.27f), new Vector3(0.026f, 0.026f, 0.06f), new Color(0.62f, 0.64f, 0.68f));
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bolt = go.AddComponent<CrossbowBolt>();
            bolt.weapon = w;
            bolt.shooter = by;
            bolt.velocity = velocity;
            bolt.startPoint = from;
            InFlight++;
            Launched++;
            return bolt;
        }

        private void Update()
        {
            if (!ManualStepping) Step(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (!done) InFlight = Mathf.Max(0, InFlight - 1);
        }

        /// <summary>Advances the flight by <paramref name="dt"/> seconds. Returns false once the bolt has landed or is gone.</summary>
        public bool Step(float dt)
        {
            if (done) return false;
            age += dt;
            velocity += new Vector3(0f, -9.8f * dt, 0f);
            Vector3 from = transform.position, move = velocity * dt;
            float length = move.magnitude;
            if (length > 1e-5f && Vehicles.Buggy.WeaponCast(from, move / length, out RaycastHit hit, length))
            {
                transform.position = hit.point;
                if (!visualOnly && MirageImage.Struck(hit)) return true; // nothing there: it flies on
                if (visualOnly) Finish("visual");
                else Land(hit, move / length);
                return false;
            }
            transform.position = from + move;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            float range = weapon != null ? weapon.range : 120f;
            if (age > 8f || (transform.position - startPoint).sqrMagnitude > range * range)
            {
                Finish("gone");
                return false;
            }
            return true;
        }

        private void Finish(string outcome)
        {
            done = true;
            InFlight = Mathf.Max(0, InFlight - 1);
            LastOutcome = outcome;
            LastPoint = transform.position;
            Destroy(gameObject);
        }

        private void Land(RaycastHit hit, Vector3 direction)
        {
            Creature creature = hit.collider.GetComponentInParent<Creature>();
            Carcass body = hit.collider.GetComponentInParent<Carcass>();

            if (creature != null && !creature.IsDead && body == null)
            {
                HitResult result = creature.TakeHit(new HitInfo
                {
                    Damage = weapon.damage, WeakMultiplier = weapon.weakPointMultiplier, Collider = hit.collider,
                    Point = hit.point, Direction = direction, Melee = false, BurstChance = weapon.organBurstChance
                });
                if (shooter != null && shooter == GameManager.Instance?.Player && result.Landed)
                {
                    Hud.Hitmarker(result);
                    Sfx.Play2D(result.Zone == HitZone.Weak ? Sfx.Weak : result.Zone == HitZone.Armor ? Sfx.Armor : Sfx.Hit, 0.8f);
                }
                bool sticks = result.Landed && result.Zone != HitZone.Armor && result.Zone != HitZone.Immune;
                if (sticks && Networking.Net.IsClientOnly)
                {
                    // A crewmate's copy: the host counts the bolt on its creature (or the body it just became).
                    if (creature.Link != null && creature.Link.IsSpawned) creature.Link.StickBoltRpc();
                    Finish("creature");
                }
                else if (sticks)
                {
                    Carcass fell = creature.GetComponent<Carcass>(); // a kill turns the creature's own object into the carcass
                    if (fell != null) fell.Bolts++;
                    else creature.BoltsStuck++;
                    Finish("creature");
                }
                else
                {
                    DropInWorld(hit, direction);
                }
                return;
            }
            if (body != null)
            {
                var link = body.GetComponent<Networking.NetCreature>();
                if (Networking.Net.IsClientOnly) { if (link != null && link.IsSpawned) link.StickBoltRpc(); }
                else body.Bolts++;
                Finish("carcass");
                return;
            }
            DropInWorld(hit, direction);
        }

        /// <summary>A crewmate's bolt, seen on this machine: it flies the same arc and vanishes where it lands (the shooter's machine did the hit).</summary>
        public static void LaunchVisual(Vector3 from, Vector3 velocity)
        {
            CrossbowBolt bolt = Launch(null, from, velocity, null);
            bolt.visualOnly = true;
        }

        private bool visualOnly;

        /// <summary>The bolt stays where it hit, pointing the way it flew; a pickup item (tap E).</summary>
        private void DropInWorld(RaycastHit hit, Vector3 direction)
        {
            Vector3 at = hit.point - direction * 0.12f; // the shaft stands out of the surface
            WorldItem item = WorldItem.Spawn(Content.Bolts, 1, 0, at);
            if (item != null)
            {
                item.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.right, direction));
                item.transform.localScale = new Vector3(1.3f, 0.1f, 0.1f);
                var rb = item.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.isKinematic = true; }
            }
            if (hit.collider != null && !hit.collider.GetComponentInParent<Creature>())
            {
                Particles.Burst(Puff.Dust, hit.point + hit.normal * 0.04f, hit.normal, 3, new Color(0.55f, 0.45f, 0.36f, 0.6f), 0.5f);
            }
            Finish("world");
        }
    }
}
