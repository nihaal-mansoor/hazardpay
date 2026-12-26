using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Setting a body down on a free spot, so several that arrive at once lie side by side and never inside each other.</summary>
    public partial class Carcass
    {
        /// <summary>The smallest large body is well above the biggest medium one.</summary>
        private const float LargeKg = 250f;

        /// <summary>A large body is never bundled, and takes three slots of a buggy bed.</summary>
        public bool IsLarge => !IsBoss && Mass > LargeKg;

        /// <summary>A bed leaves it alone until then (something has just torn it loose).</summary>
        public float NoStrapUntil { get; set; }

        private static readonly Collider[] blocking = new Collider[32];

        /// <summary>Host or solo: beside (or behind) something, trying <paramref name="side"/> first.</summary>
        public bool SetDownBeside(Transform by, Vector3 side)
        {
            Vector3 centre = by.position;
            var spots = new List<Vector3>();
            side.y = 0f;
            float first = side.sqrMagnitude > 0.01f ? Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg : 90f;
            for (float out2 = 2.2f; out2 <= 8f; out2 += 0.7f)
                for (int k = 0; k < 12; k++)
                {
                    float a = first + (k % 2 == 0 ? k : -(k + 1)) * 15f;
                    Vector3 p = centre + Quaternion.Euler(0f, a, 0f) * Vector3.forward * out2;
                    if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<Carcass>() == null) spots.Add(hit.point);
                }
            return SetDownOn(spots, by.eulerAngles.y);
        }

        /// <summary>Host or solo: into the ship's hold, at <paramref name="preferred"/> if nothing is in the way there.</summary>
        public bool SetDownAboard(Vector3? preferred = null)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Ship == null) return false;
            Transform ship = gm.Ship.transform;
            float floor = ship.TransformPoint(new Vector3(0f, HoldFloor, 0f)).y;
            var grid = new List<Vector3>();
            for (float z = -8.4f; z <= -3f; z += 0.2f)
                for (float x = -3.8f; x <= 3.8f; x += 0.2f)
                    grid.Add(new Vector3(x, HoldFloor, z));
            var middle = new Vector3(0f, HoldFloor, -5.8f);
            grid.Sort((a, b) => (a - middle).sqrMagnitude.CompareTo((b - middle).sqrMagnitude));
            var spots = new List<Vector3>(grid.Count * 2 + 1);
            if (preferred.HasValue)
            {
                // Where it lay, else the nearest free room around that.
                var was = new Vector3(preferred.Value.x, floor, preferred.Value.z);
                spots.Add(was);
                for (float ring = 0.2f; ring <= 2.5f; ring += 0.2f)
                    for (int k = 0; k < 16; k++)
                    {
                        Vector3 p = was + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * ring;
                        if (gm.Ship.Contains(p + Vector3.up * 0.5f)) spots.Add(p);
                    }
            }
            foreach (Vector3 g in grid) spots.Add(ship.TransformPoint(g));
            foreach (Vector3 g in grid) spots.Add(ship.TransformPoint(g) + Vector3.up * 1.4f); // a second layer if the floor is full
            bool set = SetDownOn(spots, ship.eulerAngles.y);
            if (set) enteredHoldAt = Time.time;
            return set;
        }

        private const float HoldFloor = 1.2f;

        private bool SetDownOn(List<Vector3> floorPoints, float yaw)
        {
            if (Root == null) return false;
            Quaternion upright = Quaternion.Euler(0f, yaw, 0f);
            transform.rotation = upright;
            Root.rotation = upright;
            Physics.SyncTransforms();
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; }
                else b.Encapsulate(c.bounds);
            }
            if (!any) return false;
            Vector3 offset = b.center - transform.position, half = b.extents;
            foreach (Vector3 ground in floorPoints)
            {
                Vector3 centre = ground + Vector3.up * (half.y + 0.08f);
                if (!Free(centre, half)) continue;
                Put(centre - offset);
                return true;
            }
            return false;
        }

        private bool Free(Vector3 centre, Vector3 half)
        {
            int n = Physics.OverlapBoxNonAlloc(centre, half + new Vector3(0.02f, -0.02f, 0.02f), blocking, Quaternion.identity, ~(1 << 2), QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider other = blocking[i];
                if (other.transform.IsChildOf(transform)) continue;
                if (other.isTrigger && other.GetComponent<CarcassIntake>() == null) continue; // the intake would sell it
                return false;
            }
            return n < blocking.Length;
        }

        private void Put(Vector3 at)
        {
            transform.position = at;
            Root.position = at;
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }
    }
}
