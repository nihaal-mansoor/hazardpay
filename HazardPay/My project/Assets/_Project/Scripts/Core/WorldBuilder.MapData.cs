using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Read-only views of the generator's data for the Survey Tablet's map (UI/MapView, docs/DESIGN-V2.md 13.6).
    /// Kept in its own file so the road and plant builders stay untouched.
    /// </summary>
    public static partial class WorldBuilder
    {
        /// <summary>The haul roads as polylines (world space).</summary>
        public static IReadOnlyList<Vector3[]> RoadPaths => roads;

        /// <summary>World position of the plant grid's origin (grid metres + this = world).</summary>
        public static Vector3 PlantGridOrigin => plantBase;
    }
}
