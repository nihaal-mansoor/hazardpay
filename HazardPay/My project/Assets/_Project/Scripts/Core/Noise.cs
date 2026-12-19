using System;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Sounds creatures can hear: gunshots, overloaded footsteps, harvesting at night.
    /// Creatures within the radius become aware of the position.
    /// </summary>
    public static class Noise
    {
        public static event Action<Vector3, float> Made;

        public const float Gunshot = 40f;
        public const float Kick = 8f;
        public const float HeavyFootstep = 10f;
        public const float Harvesting = 12f;

        public static void Make(Vector3 position, float radius) => Made?.Invoke(position, radius);

        /// <summary>The smell of an open carcass while you harvest it: Scuttlers (scavengers) come running.</summary>
        public static event Action<Vector3> Scent;

        public const float ScentRadius = 30f;

        public static void CarcassOpened(Vector3 position) => Scent?.Invoke(position);
    }
}
