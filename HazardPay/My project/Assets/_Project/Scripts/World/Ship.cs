using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The crew's ship, the Due Diligence: a cargo ramp that lowers to a 20 degree slope at the tail, a safe interior,
    /// and the spawn point. The ramp is closed whenever the ship is in the air and while the navigation mesh is baked
    /// (creatures can never path inside); lowered it is a walkable slope into the cargo hold.
    /// </summary>
    public class Ship : MonoBehaviour
    {
        /// <summary>The cargo ramp (pivot = its hinge; built standing up, closed). Lowered = rotated -110 degrees about x.</summary>
        public Transform Ramp;
        public const float RampOpenAngle = -110f;
        /// <summary>Ship-local position of the ramp's hinge: where the ramp meets the hold's floor.</summary>
        public Vector3 RampHinge = new Vector3(0f, 1.2f, -9.15f);
        public Bounds Interior;
        public Transform SpawnPoint;

        public bool DoorOpen { get; private set; }

        /// <summary>The ramp's current angle (0 closed .. RampOpenAngle lowered).</summary>
        public float RampAngle { get; private set; }

        public void SetDoorOpen(bool open)
        {
            if (DoorOpen == open) return;
            DoorOpen = open;
            if (Ramp != null) Sfx.PlayAt(Sfx.Door, Ramp.position, 0.9f);
        }

        /// <summary>Snaps the ramp to open or closed without the animation (tests).</summary>
        public void SnapRamp(bool open)
        {
            DoorOpen = open;
            RampAngle = open ? RampOpenAngle : 0f;
            if (Ramp != null) Ramp.localRotation = Quaternion.Euler(RampAngle, 0f, 0f);
        }

        public bool Contains(Vector3 position) => Interior.Contains(position);

        private void Update()
        {
            if (Ramp == null) return;
            float target = DoorOpen ? RampOpenAngle : 0f;
            if (Mathf.Approximately(RampAngle, target)) return;
            RampAngle = Mathf.MoveTowards(RampAngle, target, 100f * Time.deltaTime);
            Ramp.localRotation = Quaternion.Euler(RampAngle, 0f, 0f);
        }
    }
}
