using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Code-built placeholder parts for the guns: the SMG, the Sniper Rifle and the Assault Rifle (in the hand, on a crewmate,
    /// on the ground, in the bag) and the suppressor. All point along +z with the grip at the origin, like the pistol.
    /// </summary>
    public static class GunModels
    {
        /// <summary>Where the SMG's barrel ends.</summary>
        public static readonly Vector3 SmgMuzzle = new Vector3(0f, 0.022f, 0.27f);
        public static readonly Vector3 SmgEject = new Vector3(0.035f, 0.04f, 0.04f);
        /// <summary>The suppressor tube's length.</summary>
        public const float SuppressorLength = 0.16f;
        public static readonly Vector3 SniperMuzzle = new Vector3(0f, 0.03f, 0.79f);
        public static readonly Vector3 SniperEject = new Vector3(0.03f, 0.04f, 0.03f);
        /// <summary>The Sniper Rifle's bolt: a child of the model that turns and slides (its rest place, and its name).</summary>
        public static readonly Vector3 SniperBolt = new Vector3(0f, 0.032f, -0.06f);
        public const string BoltName = "Bolt";
        public static readonly Vector3 RifleMuzzle = new Vector3(0f, 0.022f, 0.53f);
        public static readonly Vector3 RifleEject = new Vector3(0.033f, 0.04f, 0.05f);

        public static Transform BuildSmg(Transform parent)
        {
            using var surface = PropKit.Use(Surface.Metal);
            var root = new GameObject("SmgPlaceholderModel").transform;
            root.SetParent(parent, false);
            var gun = new Color(0.2f, 0.21f, 0.23f);
            var walnut = new Color(0.35f, 0.23f, 0.14f);
            var round = LowPoly.Prism(8);
            var along = new Vector3(90f, 0f, 0f);
            PropKit.Block(root, new Vector3(0f, 0.022f, 0.04f), new Vector3(0.058f, 0.072f, 0.28f), gun);                        // receiver
            PropKit.Block(root, new Vector3(0.0305f, 0.03f, 0.04f), new Vector3(0.002f, 0.014f, 0.22f), PropKit.CompanyOrange);   // stripe
            PropKit.Piece(root, round, new Vector3(0f, 0.022f, 0.22f), new Vector3(0.032f, 0.1f, 0.032f), gun * 0.6f, along);    // barrel
            PropKit.Block(root, new Vector3(0f, 0.066f, 0.14f), new Vector3(0.01f, 0.016f, 0.012f), gun * 0.5f);                 // front sight
            PropKit.Block(root, new Vector3(0f, 0.066f, -0.07f), new Vector3(0.032f, 0.016f, 0.014f), gun * 0.5f);               // rear sight
            PropKit.Block(root, new Vector3(0f, -0.07f, -0.035f), new Vector3(0.044f, 0.115f, 0.055f), walnut, new Vector3(15f, 0f, 0f)); // grip
            PropKit.Block(root, new Vector3(0f, -0.085f, 0.07f), new Vector3(0.034f, 0.145f, 0.046f), gun * 0.75f, new Vector3(-8f, 0f, 0f)); // magazine
            PropKit.Block(root, new Vector3(0f, -0.03f, 0.16f), new Vector3(0.04f, 0.042f, 0.07f), walnut);                      // fore-grip
            PropKit.Block(root, new Vector3(0f, 0.034f, -0.125f), new Vector3(0.012f, 0.012f, 0.07f), gun * 0.6f);               // folded stock
            PropKit.Block(root, new Vector3(0f, 0.016f, -0.162f), new Vector3(0.03f, 0.05f, 0.012f), gun * 0.6f);
            Strip(root);
            return root;
        }

        /// <summary>A long walnut hunting rifle with a big scope on top; the bolt is its own part (<see cref="BoltName"/>).</summary>
        public static Transform BuildSniper(Transform parent)
        {
            using var surface = PropKit.Use(Surface.Metal);
            var root = new GameObject("SniperPlaceholderModel").transform;
            root.SetParent(parent, false);
            var gun = new Color(0.2f, 0.21f, 0.23f);
            var walnut = new Color(0.35f, 0.23f, 0.14f);
            var mustard = new Color(0.79f, 0.59f, 0.18f);
            var glass = new Color(0.18f, 0.43f, 0.42f);
            var round = LowPoly.Prism(8);
            var along = new Vector3(90f, 0f, 0f);
            PropKit.Block(root, new Vector3(0f, -0.012f, 0.2f), new Vector3(0.046f, 0.05f, 0.42f), walnut);                       // fore-end
            PropKit.Block(root, new Vector3(0f, 0.028f, 0.05f), new Vector3(0.04f, 0.044f, 0.26f), gun);                          // receiver
            PropKit.Block(root, new Vector3(0.0205f, 0.032f, 0.11f), new Vector3(0.002f, 0.012f, 0.11f), PropKit.CompanyOrange);  // stripe
            PropKit.Piece(root, round, new Vector3(0f, 0.03f, 0.455f), new Vector3(0.026f, 0.57f, 0.026f), gun * 0.6f, along);    // barrel
            PropKit.Piece(root, round, new Vector3(0f, 0.03f, 0.76f), new Vector3(0.038f, 0.06f, 0.038f), gun * 0.45f, along);    // muzzle brake
            PropKit.Piece(root, round, new Vector3(0f, 0.03f, 0.43f), new Vector3(0.036f, 0.018f, 0.036f), mustard, along);       // barrel band
            PropKit.Block(root, new Vector3(0f, -0.055f, -0.045f), new Vector3(0.04f, 0.1f, 0.058f), walnut, new Vector3(25f, 0f, 0f)); // grip
            PropKit.Block(root, new Vector3(0f, -0.03f, -0.19f), new Vector3(0.042f, 0.085f, 0.26f), walnut);                     // butt
            PropKit.Block(root, new Vector3(0f, 0.018f, -0.23f), new Vector3(0.034f, 0.03f, 0.1f), walnut * 0.85f);               // cheek rest
            PropKit.Block(root, new Vector3(0f, -0.032f, -0.322f), new Vector3(0.045f, 0.098f, 0.026f), gun * 0.45f);             // butt pad
            PropKit.Block(root, new Vector3(0f, -0.055f, 0.1f), new Vector3(0.032f, 0.066f, 0.075f), gun * 0.75f);                // magazine

            // The scope: a tube with a bell at both ends, on two mounts.
            PropKit.Piece(root, round, new Vector3(0f, 0.092f, 0.06f), new Vector3(0.034f, 0.26f, 0.034f), gun * 0.55f, along);
            PropKit.Piece(root, round, new Vector3(0f, 0.092f, 0.2f), new Vector3(0.054f, 0.07f, 0.054f), gun * 0.7f, along);
            PropKit.Piece(root, round, new Vector3(0f, 0.092f, -0.08f), new Vector3(0.046f, 0.05f, 0.046f), gun * 0.7f, along);
            PropKit.Piece(root, round, new Vector3(0f, 0.092f, 0.234f), new Vector3(0.044f, 0.006f, 0.044f), glass, along);
            PropKit.Piece(root, round, new Vector3(0f, 0.092f, -0.104f), new Vector3(0.036f, 0.006f, 0.036f), glass, along);
            PropKit.Piece(root, round, new Vector3(0f, 0.115f, 0.06f), new Vector3(0.02f, 0.024f, 0.02f), mustard);               // dial
            PropKit.Block(root, new Vector3(0f, 0.064f, 0.13f), new Vector3(0.018f, 0.036f, 0.02f), gun * 0.5f);
            PropKit.Block(root, new Vector3(0f, 0.064f, -0.01f), new Vector3(0.018f, 0.036f, 0.02f), gun * 0.5f);

            var steel = new Color(0.62f, 0.64f, 0.68f);
            var bolt = new GameObject(BoltName).transform;
            bolt.SetParent(root, false);
            bolt.localPosition = SniperBolt;
            PropKit.Piece(bolt, round, new Vector3(0f, 0f, -0.01f), new Vector3(0.022f, 0.08f, 0.022f), steel * 0.8f, along);
            PropKit.Block(bolt, new Vector3(0.028f, -0.006f, -0.03f), new Vector3(0.046f, 0.01f, 0.012f), steel, new Vector3(0f, 0f, -18f));
            PropKit.Piece(bolt, LowPoly.Blob(6, 3), new Vector3(0.054f, -0.015f, -0.03f), new Vector3(0.024f, 0.024f, 0.024f), steel);
            Strip(root);
            return root;
        }

        /// <summary>A stocky service rifle: walnut fore-end, grip and stock, a curved magazine and open sights.</summary>
        public static Transform BuildRifle(Transform parent)
        {
            using var surface = PropKit.Use(Surface.Metal);
            var root = new GameObject("RiflePlaceholderModel").transform;
            root.SetParent(parent, false);
            var gun = new Color(0.2f, 0.21f, 0.23f);
            var walnut = new Color(0.35f, 0.23f, 0.14f);
            var round = LowPoly.Prism(8);
            var along = new Vector3(90f, 0f, 0f);
            PropKit.Block(root, new Vector3(0f, 0.024f, 0.04f), new Vector3(0.052f, 0.07f, 0.26f), gun);                          // receiver
            PropKit.Block(root, new Vector3(0.0265f, 0.034f, 0.04f), new Vector3(0.002f, 0.014f, 0.2f), PropKit.CompanyOrange);   // stripe
            PropKit.Block(root, new Vector3(0f, 0.02f, 0.255f), new Vector3(0.046f, 0.05f, 0.2f), walnut);                        // fore-end
            PropKit.Piece(root, round, new Vector3(0f, 0.022f, 0.42f), new Vector3(0.024f, 0.16f, 0.024f), gun * 0.6f, along);    // barrel
            PropKit.Piece(root, round, new Vector3(0f, 0.022f, 0.505f), new Vector3(0.034f, 0.05f, 0.034f), gun * 0.45f, along);  // flash hider
            PropKit.Block(root, new Vector3(0f, 0.064f, 0.03f), new Vector3(0.02f, 0.018f, 0.2f), gun * 0.7f);                    // top rail
            PropKit.Block(root, new Vector3(0f, 0.08f, -0.05f), new Vector3(0.03f, 0.02f, 0.014f), gun * 0.5f);                   // rear sight
            PropKit.Block(root, new Vector3(0f, 0.062f, 0.33f), new Vector3(0.01f, 0.05f, 0.012f), gun * 0.5f);                   // front sight
            PropKit.Block(root, new Vector3(0f, -0.07f, -0.035f), new Vector3(0.042f, 0.115f, 0.054f), walnut, new Vector3(15f, 0f, 0f)); // grip
            PropKit.Block(root, new Vector3(0f, -0.06f, 0.1f), new Vector3(0.034f, 0.11f, 0.058f), gun * 0.75f, new Vector3(-8f, 0f, 0f)); // magazine
            PropKit.Block(root, new Vector3(0f, -0.135f, 0.118f), new Vector3(0.032f, 0.07f, 0.055f), gun * 0.75f, new Vector3(-22f, 0f, 0f)); // its curved end
            PropKit.Block(root, new Vector3(0f, 0.006f, -0.18f), new Vector3(0.036f, 0.074f, 0.2f), walnut);                      // stock
            PropKit.Block(root, new Vector3(0f, 0.004f, -0.282f), new Vector3(0.04f, 0.09f, 0.022f), gun * 0.45f);                // butt pad
            Strip(root);
            return root;
        }

        /// <summary>A fat dark tube with a mustard band, its back end at <paramref name="muzzle"/>.</summary>
        public static Transform BuildSuppressor(Transform parent, Vector3 muzzle)
        {
            using var surface = PropKit.Use(Surface.Metal);
            var root = new GameObject("SuppressorPlaceholderModel").transform;
            root.SetParent(parent, false);
            root.localPosition = muzzle;
            var round = LowPoly.Prism(8);
            var along = new Vector3(90f, 0f, 0f);
            PropKit.Piece(root, round, new Vector3(0f, 0f, SuppressorLength / 2f), new Vector3(0.048f, SuppressorLength / 2f, 0.048f), new Color(0.12f, 0.12f, 0.13f), along);
            PropKit.Piece(root, round, new Vector3(0f, 0f, 0.03f), new Vector3(0.052f, 0.008f, 0.052f), new Color(0.79f, 0.59f, 0.18f), along);
            Strip(root);
            return root;
        }

        private static void Strip(Transform root)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }
    }
}
