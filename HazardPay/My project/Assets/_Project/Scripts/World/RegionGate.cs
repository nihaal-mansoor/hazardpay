using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The barrier in the pass from The Flats into another region: a rockfall pile and a hazard-striped company barrier with one upright box
    /// collider across the pass. It is closed until the region it leads to is unlocked (<see cref="Regions.IsUnlocked"/>) and
    /// is cleared at the next landing (<see cref="RefreshAll"/>, called from GameManager.LandLocal).
    /// Placeholder visuals (code-built); T11 or the art pass may replace them.
    /// </summary>
    public class RegionGate : MonoBehaviour
    {
        public static readonly List<RegionGate> All = new List<RegionGate>();

        public int TargetRegion;
        public bool Closed { get; private set; } = true;
        private GameObject barrier;

        public static RegionGate Build(Transform parent, Region into)
        {
            Vector2 p = into.EntryPoint;
            float yaw = Mathf.Atan2(into.EntryDir.x, into.EntryDir.y) * Mathf.Rad2Deg; // local +z points through the pass
            var root = new GameObject("RegionGate_" + into.Id);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(p.x, Land.Height(p.x, p.y), p.y), Quaternion.Euler(0f, yaw, 0f));
            var gate = root.AddComponent<RegionGate>();
            gate.TargetRegion = into.Id;

            gate.barrier = new GameObject("Barrier");
            gate.barrier.transform.SetParent(root.transform, false);
            Transform b = gate.barrier.transform;

            // One upright box across the pass (and a little into the slopes beside it): 22 m wide, 4 m tall, 2.5 m deep.
            var box = gate.barrier.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0f);
            box.size = new Vector3(22f, 4f, 2.5f);

            using (PropKit.Use(Surface.Painted))
            {
                // The striped barrier: a long beam on posts, hazard yellow and charcoal.
                const int stripesN = 14;
                for (int i = 0; i < stripesN; i++)
                {
                    float x = -9.1f + i * (18.2f / (stripesN - 1));
                    PropKit.Block(b, new Vector3(x, 2.6f, -0.9f), new Vector3(1.4f, 0.7f, 0.25f), i % 2 == 0 ? PropKit.HazardYellow : PropKit.DarkSteel);
                }
                foreach (float x in new[] { -9.5f, -3.2f, 3.2f, 9.5f })
                    PropKit.Block(b, new Vector3(x, 1.5f, -0.9f), new Vector3(0.35f, 3f, 0.35f), PropKit.DarkSteel);
            }
            // The rockfall pile behind it (visual only: the box above is the collision).
            for (int i = 0; i < 9; i++)
            {
                float x = -8f + i * 2f + ((i * 37) % 7) * 0.12f;
                float s = 2.2f + (i % 4) * 0.7f;
                PropKit.Boulder(b, new Vector3(x, 0f, 0.7f + (i % 3) * 0.5f), new Vector3(s, s * 0.9f, s), 900 + i, false);
            }
            All.Add(gate);
            gate.Refresh();
            return gate;
        }


        /// <summary>Opens every gate whose region is unlocked. Called at each landing. Co-op crewmates copy the host's gates instead
        /// (<see cref="ApplyOpenMask"/>): a region unlocked today opens only at the next landing, for everyone at once.</summary>
        public static void RefreshAll()
        {
            All.RemoveAll(g => g == null);
            Networking.NetGame net = Networking.NetGame.Instance;
            if (Networking.Net.IsClientOnly && net != null && net.IsSpawned)
            {
                appliedMask = -1;
                ApplyOpenMask(net.GateMask.Value);
                return;
            }
            foreach (RegionGate g in All) g.Refresh();
            WorldBuilder.RefreshRegionLinks();
        }

        /// <summary>The gates that stand open, as a bit mask (bit n-1 = the gate into region n).</summary>
        public static int OpenMask()
        {
            int mask = 0;
            foreach (RegionGate g in All)
                if (g != null && !g.Closed && g.TargetRegion >= 1 && g.TargetRegion <= 31) mask |= 1 << (g.TargetRegion - 1);
            return mask;
        }

        private static int appliedMask = -1;

        /// <summary>Crewmates: open and close the gates as the host has them.</summary>
        public static void ApplyOpenMask(int mask)
        {
            All.RemoveAll(g => g == null);
            if (mask == appliedMask && All.TrueForAll(g => g.Closed == ((mask & (1 << (g.TargetRegion - 1))) == 0))) return;
            appliedMask = mask;
            bool changed = false;
            foreach (RegionGate g in All) changed |= g.SetOpen((mask & (1 << (g.TargetRegion - 1))) != 0);
            if (changed) WorldBuilder.RefreshRegionLinks();
        }

        public void Refresh() => SetOpen(Regions.IsUnlocked(TargetRegion));

        /// <summary>Opens or closes the barrier; true when it changed.</summary>
        public bool SetOpen(bool open)
        {
            if (open && Closed)
            {
                Closed = false;
                if (barrier != null) barrier.SetActive(false); // collider and visuals go together
                return true;
            }
            if (!open && !Closed)
            {
                Closed = true;
                if (barrier != null) barrier.SetActive(true);
                return true;
            }
            return false;
        }

        private void OnDestroy() => All.Remove(this);
    }
}
