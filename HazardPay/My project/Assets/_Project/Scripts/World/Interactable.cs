using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Anything the player can look at and press E on. The prompt text is shown under the crosshair.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string GetPrompt(PlayerRefs player);
        public abstract void Interact(PlayerRefs player);
    }
}
