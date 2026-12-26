#if UNITY_EDITOR
using UnityEngine;

namespace HazardPay.Core
{
    public static partial class WorldBuilder
    {
        /// <summary>Only the land, tracks and plants, without a game running: for pictures of the regions (Editor/PlanetPictures.cs).</summary>
        public static Transform BuildLandForPictures(WorldPalette palette)
        {
            pal = palette;
            world = new GameObject("World").transform;
            BuildTerrain();
            BuildRoads();
            Physics.SyncTransforms();
            BuildFlora(Group("Flora"));
            GroundMask.Apply();
            Physics.SyncTransforms();
            return world;
        }
    }
}
#endif
