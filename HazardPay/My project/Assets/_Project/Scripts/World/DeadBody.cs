using System;
using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A fallen contractor: a ragdoll lying where they dropped. A crewmate can hold E to lift them in both hands
    /// (heavy; no weapons while carrying) and carry them back aboard the ship, which brings them back. G drops them.
    /// The carrying itself is decided by the host (NetPlayer.CarriedBy); this only shows it.
    /// </summary>
    public class DeadBody : Interactable
    {
        public CrewModel Model { get; private set; }
        public Ragdoll Physics { get; private set; }
        public string Name = "Contractor";

        /// <summary>Asked to pick this body up (the owner's NetPlayer forwards it to the host).</summary>
        public Action<PlayerRefs> OnCarryRequest;
        /// <summary>False for your own body (you're the one lying there).</summary>
        public bool CanBeCarried = true;

        private Transform carrier;

        public static DeadBody Make(CrewModel model, Vector3 push, string name)
        {
            DeadBody b = model.GetComponent<DeadBody>();
            if (b == null) b = model.gameObject.AddComponent<DeadBody>();
            b.Model = model;
            b.Name = name;
            model.transform.SetParent(null, true);
            b.Physics = Ragdoll.Make(model, push);
            return b;
        }

        /// <summary>A previous crew's body lying where it fell in the world (solo): carriable once, and it can be rendered at the chute.</summary>
        public bool Found { get; private set; }
        private Collider foundCollider;

        public static DeadBody MakeFound(CrewModel model, string name, Vector3 colliderCentre, Vector3 colliderSize)
        {
            DeadBody b = model.gameObject.AddComponent<DeadBody>();
            b.Model = model;
            b.Name = name;
            b.Found = true;
            var box = model.gameObject.AddComponent<BoxCollider>();
            box.center = colliderCentre;
            box.size = colliderSize;
            b.foundCollider = box;
            b.OnCarryRequest = p => GameManager.Instance.SoloCarry(b, p);
            return b;
        }

        /// <summary>A found body turns into a ragdoll the moment it is lifted.</summary>
        public void EnsureRagdoll()
        {
            if (Physics != null) return;
            if (foundCollider != null) Destroy(foundCollider);
            Model.transform.SetParent(null, true);
            Physics = Ragdoll.Make(Model, Vector3.zero);
        }

        public bool IsCarried => carrier != null;

        public override string TaskName => "Carry body";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            var info = new InteractionInfo
            {
                Title = $"{Name} (down)",
                Hint = "Carry them into the ship to revive them",
                Action = "Hold E: Carry",
                HoldSeconds = 1f,
                Allowed = CanBeCarried && !IsCarried
            };
            if (Found)
            {
                info.Hint = null;
                info.Details = "A previous crew. Return company property at the Intake Chute.";
                if (Networking.Net.IsOnline) { info.Allowed = false; info.Reason = "Beyond help"; }
                else if (GameManager.Instance.SoloCarried != null) { info.Allowed = false; info.Reason = "Your arms are full"; }
            };
            if (!CanBeCarried) info.Reason = "That's you";
            else if (IsCarried) info.Reason = "Someone is carrying them";
            else if (!player.Inventory.CanCarryInHands(out string reason))
            {
                info.Allowed = false;
                info.Reason = reason;
            }
            return info;
        }

        public override bool Interact(PlayerRefs player)
        {
            if (!CanBeCarried || IsCarried || !player.Inventory.CanCarryInHands(out _)) return false;
            if (Found && (Networking.Net.IsOnline || GameManager.Instance.SoloCarried != null)) return false;
            OnCarryRequest?.Invoke(player);
            return true;
        }

        /// <summary>Lifted: limp across the carrier's arms, in front of their chest.</summary>
        public void AttachTo(Transform who)
        {
            carrier = who;
            Physics.Freeze(false);
            Transform root = Model.transform;
            root.SetParent(who, false);
            root.localPosition = new Vector3(0.05f, 1.05f, 0.42f);
            root.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f); // on its back, across the arms
            Model.Hips.localPosition = new Vector3(0f, 0.92f, 0f);
            Model.Hips.localRotation = Quaternion.identity;
            Model.Spine.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            Model.Head.localRotation = Quaternion.Euler(-45f, 0f, 0f);                 // head lolls back
            Model.ThighL.localRotation = Model.ThighR.localRotation = Quaternion.Euler(-70f, 0f, 0f);
            Model.KneeL.localRotation = Model.KneeR.localRotation = Quaternion.Euler(75f, 0f, 0f); // legs hang over the arm
            Model.ShoulderL.localRotation = Quaternion.Euler(-80f, 0f, -10f);           // arms dangle
            Model.ShoulderR.localRotation = Quaternion.Euler(-80f, 0f, 10f);
            Model.ElbowL.localRotation = Model.ElbowR.localRotation = Quaternion.Euler(-10f, 0f, 0f);
        }

        /// <summary>Put down at a spot: it slumps to the ground again.</summary>
        public void DropAt(Vector3 position, Vector3 push)
        {
            carrier = null;
            Transform root = Model.transform;
            root.SetParent(null, true);
            root.position = position;
            Physics.Go(push);
        }
    }
}
