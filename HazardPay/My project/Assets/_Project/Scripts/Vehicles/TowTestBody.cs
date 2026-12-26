using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>A plain heavy box that can be towed. Tests only (VehicleCommands.Tow): it lives outside the Editor folder because components can't be Editor scripts.</summary>
    public class TowTestBody : Carryable
    {
        public override string Label => "test body";
        public override bool Towable => true;

        public static TowTestBody Make(Vector3 at, float kg)
        {
            var go = new GameObject("TowTestBody");
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.9f, 0.5f, 1.8f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = kg;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.8f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var body = go.AddComponent<TowTestBody>();
            body.Root = rb;
            body.Mass = kg;
            return body;
        }
    }
}
