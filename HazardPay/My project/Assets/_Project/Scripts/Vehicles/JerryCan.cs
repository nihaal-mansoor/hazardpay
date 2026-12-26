using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// A jerry can of fuel (store item, 25 credits): 20 kg, carried in both hands like a carcass. Hold E at the buggy's hood to pour
    /// 40% of a tank (2 s); the can is used up. Anything left on the planet at launch is gone.
    /// Co-op: a NetProp network object like the sled and the lure (the host makes it, carries are granted, the host pours it).
    /// </summary>
    public class JerryCan : Carryable
    {
        public const float PourAmount = 0.4f;
        public static readonly List<JerryCan> Cans = new List<JerryCan>();

        public override string Label => "Jerry can";
        public override float HoldRadius => 0.35f;

        public static JerryCan Spawn(Vector3 position)
        {
            WorldPalette palette = WorldPalette.Instance;
            bool networked = Networking.Net.IsOnline && Networking.Net.IsServer && palette != null && palette.netProp != null;
            GameObject go = networked ? Instantiate(palette.netProp) : new GameObject();
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            JerryCan can = BuildOn(go);
            if (networked) go.GetComponent<Networking.NetProp>().ServerSpawn(Networking.NetProp.Kind.JerryCan);
            return can;
        }

        /// <summary>Builds the can on an object (the host's new one, or a crewmate's network copy as it arrives).</summary>
        public static JerryCan BuildOn(GameObject go)
        {
            go.name = "JerryCan";
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 20f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.5f;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.42f, 0.56f, 0.2f);

            Color olive = new Color(0.43f, 0.416f, 0.227f);
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(go.transform, Vector3.zero, new Vector3(0.42f, 0.56f, 0.2f), olive);
                PropKit.Block(go.transform, new Vector3(0.08f, 0.31f, 0f), new Vector3(0.14f, 0.06f, 0.06f), PropKit.DarkSteel);   // spout
                PropKit.Block(go.transform, new Vector3(-0.07f, 0.3f, 0f), new Vector3(0.16f, 0.04f, 0.05f), PropKit.DarkSteel);   // handle
                PropKit.Block(go.transform, new Vector3(0f, 0f, 0.101f), new Vector3(0.3f, 0.2f, 0.004f), new Color(0.9f, 0.72f, 0.12f)); // yellow label
            }

            var can = go.AddComponent<JerryCan>();
            can.Mass = 20f;
            can.Root = rb;
            PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && player.Body != null) Physics.IgnoreCollision(box, player.Body, true);
            if (can.Networked && !can.HasAuthority) can.SetPhysicsAuthority(false); // a crewmate's copy follows the network
            return can;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Cans.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Cans.Remove(this);
        }

        /// <summary>E is for pouring while the can is pointed at the buggy's hood.</summary>
        public override bool WantsHeldE(PlayerRefs player)
        {
            var interactor = player.GetComponent<PlayerInteractor>();
            return interactor != null && interactor.Target is BuggyService;
        }

        /// <summary>The can in this player's arms goes into the tank (a crewmate asks the host, which fills it and removes the can).</summary>
        public void Pour(Buggy buggy, PlayerRefs player)
        {
            PlayerCarry.Of(player).Drop();
            if (Networking.Net.IsClientOnly) GetComponent<Networking.NetProp>()?.PourRpc();
            else ServerPour(buggy);
        }

        /// <summary>Host / solo: fuel in, can gone. A can only pours once.</summary>
        public bool ServerPour(Buggy buggy)
        {
            if (poured || buggy == null || buggy.Fuel >= 0.999f) return false;
            poured = true;
            buggy.AddFuel(PourAmount);
            Destroy(gameObject);
            return true;
        }

        private bool poured;

        /// <summary>Launch: the cans left lying around go with the planet (co-op: the host removes them for everyone).</summary>
        public static void DestroyAll()
        {
            if (Networking.Net.IsClientOnly) return;
            foreach (JerryCan c in Cans.ToArray())
                if (c != null && !c.IsCarried) Destroy(c.gameObject);
        }
    }
}
