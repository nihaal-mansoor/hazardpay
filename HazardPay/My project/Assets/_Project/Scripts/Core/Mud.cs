using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Bloomfen's mud: the flat basin floor of Region 2, outside the pass track and other flat pads. One function decides
    /// both where the ground looks muddy (Land's mesh) and where the rule applies (movement, smell).
    /// </summary>
    public static class Mud
    {
        public const int Region = 2;
        /// <summary>Ground lower than this is basin floor.</summary>
        public const float MaxHeight = 0.05f;
        /// <summary>Land.Blend at or below this is a pad (or its trodden edge): firm ground.</summary>
        public const float PadEdge = 0.25f;
        /// <summary>Feet higher than this stand on something, not in the mud.</summary>
        public const float FeetHeight = 0.3f;

        public const float SpeedFactor = 0.65f, WaderSpeedFactor = 0.95f;
        public const float StepNoise = 10f, StepSeconds = 0.35f;

        public static bool At(float x, float z) => At(x, z, Land.Height(x, z));

        /// <summary>For callers that already know the ground height there.</summary>
        public static bool At(float x, float z, float height) =>
            height < MaxHeight && Regions.At(new Vector3(x, 0f, z)) == Region && Land.Blend(x, z) > PadEdge;

        /// <summary>Is someone whose feet are here standing in mud?</summary>
        public static bool Under(Vector3 feet) => feet.y < FeetHeight && At(feet.x, feet.z);
    }
}
