using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A door between the outside and the Rendering Plant's interior (which is built elsewhere, like a separate level).
    /// Tap E: a short fade and you're through. The ship won't wait for you if you're still inside at 04:00.
    /// </summary>
    public class PlantDoor : Interactable
    {
        public string Title = "Rendering Plant 3";
        public string ActionText = "E: Go inside";
        public string Details = "Tallow & Sons property. Dark inside.";
        /// <summary>Where you come out, and which way you face.</summary>
        public Vector3 ArrivePosition;
        public Vector3 ArriveForward = Vector3.forward;

        public override string TaskName => "Door";

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = Title,
            Details = Details,
            Action = ActionText,
            Allowed = GameManager.Instance != null && GameManager.Instance.State == RunState.Landed,
            Reason = "Land first"
        };

        public override bool Interact(PlayerRefs player)
        {
            if (GameManager.Instance.State != RunState.Landed) return false;
            Teleport(player, ArrivePosition, ArriveForward);
            Sfx.Play2D(Sfx.Door, 0.8f);
            Hud.FadeFromBlack(0.6f);
            return true;
        }

        public static void Teleport(PlayerRefs player, Vector3 position, Vector3 forward)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(forward);
            cc.enabled = true;
            player.Movement.ResetVelocity();
            player.Look.ResetPitch();
        }
    }
}
