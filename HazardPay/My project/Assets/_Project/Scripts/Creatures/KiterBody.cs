using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Kiter's visible parts that the rig does not move: the neck (raised for the lookout tell) and the bladder
    /// (swells when the animal lifts off). KiterBehaviour sets the targets, this eases toward them.
    /// </summary>
    public class KiterBody : MonoBehaviour
    {
        public Transform Neck;
        /// <summary>The modelled animal bends its neck in two places and keeps its head level (null on the code-built one).</summary>
        public Transform NeckTop, HeadLevel;
        public CreatureRig Rig;
        public WeakPoint Bladder;

        /// <summary>0 grazing .. 1 head and neck up, scanning.</summary>
        public float Lookout;
        /// <summary>0 normal .. 1 fully swollen (lift-off).</summary>
        public float Swell;
        /// <summary>0 legs down .. 1 legs folded up.</summary>
        public float Fold;
        /// <summary>0 .. 1 neck lowered to browse the plants.</summary>
        public float Graze;

        private float lookNow, swellNow, foldNow, grazeNow;
        private Quaternion neckRest;
        private bool ready;

        public float LookoutNow => lookNow;
        public float SwellNow => swellNow;

        private void LateUpdate()
        {
            if (Neck == null) return;
            if (!ready)
            {
                neckRest = Neck.localRotation;
                ready = true;
            }
            float dt = Time.deltaTime;
            lookNow = Mathf.MoveTowards(lookNow, Lookout, dt * 2.2f);
            swellNow = Mathf.MoveTowards(swellNow, Swell, dt * 0.7f);
            foldNow = Mathf.MoveTowards(foldNow, Fold, dt * 1.6f);
            grazeNow = Mathf.MoveTowards(grazeNow, Graze, dt * 0.8f);

            if (Rig != null) Rig.Fold = foldNow;
            if (Bladder != null && !Bladder.Destroyed) Bladder.SizeScale = 1f + 0.4f * swellNow;
            if (HeadLevel != null)
            {
                Bend(Vector3.Lerp(KiterModel.RestPose, KiterModel.GrazePose, grazeNow * (1f - lookNow)) * (1f - lookNow), Mathf.Sin(Time.time * 0.9f) * 38f * lookNow);
                return;
            }
            // Raised neck: swings upright (about 34 degrees) and the head turns slowly to scan.
            Neck.localRotation = neckRest * Quaternion.Euler(-34f * lookNow + 24f * grazeNow * (1f - lookNow), Mathf.Sin(Time.time * 0.9f) * 38f * lookNow, 0f);
        }

        private void Bend(Vector3 pitch, float yaw)
        {
            Neck.localRotation = Quaternion.Euler(0f, yaw * 0.5f, 0f) * Quaternion.Euler(pitch.x, 0f, 0f);
            NeckTop.localRotation = Quaternion.Euler(pitch.y, 0f, 0f);
            HeadLevel.localRotation = Quaternion.Euler(0f, yaw * 0.5f, 0f) * Quaternion.Euler(pitch.z, 0f, 0f);
        }

        /// <summary>Dead: the bladder is gone (popped) or hangs slack. Everything settles.</summary>
        public void OnDeath()
        {
            Lookout = Swell = Fold = 0f;
            lookNow = swellNow = foldNow = grazeNow = 0f;
            if (Rig != null) Rig.Fold = 0f;
            if (HeadLevel != null) Bend(KiterModel.RestPose, 0f);
            if (TryGetComponent(out KiterParts parts)) parts.OnDeath();
            enabled = false;
        }
    }
}
