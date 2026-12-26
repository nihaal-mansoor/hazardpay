using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Bought gear you can see on a contractor (crewmates, and your own body): the Gas Mask's snout below the visor and the
    /// Quiet Boots' felt soles. Placed on CrewModel's joints, so it moves with every pose and with the ragdoll.
    /// </summary>
    public static class CrewWear
    {
        private const string MaskName = "GasMask", SoleName = "QuietSole";
        private static readonly Color Mustard = new Color(0.784f, 0.588f, 0.18f);
        private static readonly Color Brass = new Color(0.72f, 0.53f, 0.26f);
        private static readonly Color Rubber = new Color(0.16f, 0.12f, 0.1f);
        private static readonly Color Felt = new Color(0.863f, 0.796f, 0.643f);

        /// <summary>Puts on what is worn and takes off what isn't. Safe to call again.</summary>
        public static void Apply(CrewModel crew, WornGear worn)
        {
            if (crew == null) return;
            bool mask = (worn & WornGear.GasMask) != 0, soles = (worn & WornGear.QuietBoots) != 0;
            if (Missing(crew.Head, MaskName, mask)) BuildMask(crew.Head);
            if (Missing(crew.KneeL, SoleName, soles)) BuildSole(crew.KneeL);
            if (Missing(crew.KneeR, SoleName, soles)) BuildSole(crew.KneeR);
        }

        /// <summary>True if the part should be there and isn't; removes it if it shouldn't be there.</summary>
        private static bool Missing(Transform joint, string name, bool wanted)
        {
            if (joint == null) return false;
            Transform part = joint.Find(name);
            if (part != null && !wanted) Object.Destroy(part.gameObject);
            return part == null && wanted;
        }

        private static void BuildMask(Transform head)
        {
            using var surface = PropKit.Use(Surface.Metal);
            Transform t = PropKit.Root(head, MaskName, Vector3.zero);
            Mesh round = LowPoly.Prism(10);
            var ahead = new Vector3(90f, 0f, 0f);
            PropKit.Piece(t, LowPoly.Prism(16), new Vector3(0f, 0.088f, 0f), new Vector3(0.276f, 0.018f, 0.298f), Rubber);     // strap round the helmet
            PropKit.Piece(t, round, new Vector3(0f, 0.044f, 0.148f), new Vector3(0.155f, 0.085f, 0.086f), Mustard, ahead);     // cup under the visor
            PropKit.Piece(t, round, new Vector3(0f, 0.042f, 0.2f), new Vector3(0.1f, 0.05f, 0.064f), Mustard * 0.85f, ahead);  // snout
            PropKit.Piece(t, round, new Vector3(0f, 0.042f, 0.229f), new Vector3(0.044f, 0.018f, 0.044f), Brass, ahead);       // valve
            foreach (float side in new[] { -1f, 1f })
            {
                float yaw = 40f * side;
                Vector3 at = new Vector3(0.082f * side, 0.036f, 0.165f), dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var turned = new Vector3(90f, yaw, 0f);
                PropKit.Piece(t, round, at, new Vector3(0.078f, 0.05f, 0.078f), Mustard * 0.7f, turned);                       // filter
                PropKit.Piece(t, round, at + dir * 0.026f, new Vector3(0.086f, 0.014f, 0.086f), Brass, turned);
                PropKit.Piece(t, round, at + dir * 0.033f, new Vector3(0.056f, 0.006f, 0.056f), Rubber, turned);
            }
        }

        private static void BuildSole(Transform knee)
        {
            using var surface = PropKit.Use(Surface.Fabric);
            Transform t = PropKit.Root(knee, SoleName, Vector3.zero);
            PropKit.Block(t, new Vector3(0f, -0.43f, 0.035f), new Vector3(0.144f, 0.052f, 0.308f), Felt);                      // thick felt round the sole
            PropKit.Piece(t, LowPoly.Prism(10), new Vector3(0f, -0.335f, -0.012f), new Vector3(0.17f, 0.03f, 0.17f), Felt * 0.8f); // ankle band
        }
    }
}
