using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The crew's ship: a sliding door, a safe interior, and the spawn point.
    /// </summary>
    public class Ship : MonoBehaviour
    {
        public Transform Door;
        public Vector3 DoorClosedLocal;
        public Vector3 DoorOpenLocal;
        public Bounds Interior;
        public Transform SpawnPoint;

        public bool DoorOpen { get; private set; }

        public void SetDoorOpen(bool open)
        {
            if (DoorOpen == open) return;
            DoorOpen = open;
            if (Door != null) Sfx.PlayAt(Sfx.Door, Door.position, 0.9f);
        }

        public bool Contains(Vector3 position) => Interior.Contains(position);

        private void Update()
        {
            if (Door == null) return;
            Vector3 target = DoorOpen ? DoorOpenLocal : DoorClosedLocal;
            Door.localPosition = Vector3.MoveTowards(Door.localPosition, target, 2.5f * Time.deltaTime);
        }
    }
}
