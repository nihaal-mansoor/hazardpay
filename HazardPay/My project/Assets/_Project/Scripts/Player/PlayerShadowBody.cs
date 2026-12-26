using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Player
{
    /// <summary>
    /// Your own contractor body, drawn only as a shadow: you see yourself walking on the ground and against walls,
    /// but never clip into your own helmet. Uses the same walk cycle as crewmates (CrewModel.Walk).
    /// The body sits a little behind the camera so the head never shadows the view, and it is on layer 2 (Ignore
    /// Raycast, like the player), which the helmet lamp does not light, so the lamp is never blocked by your arms.
    /// </summary>
    public class PlayerShadowBody : MonoBehaviour
    {
        private PlayerRefs refs;
        private CrewModel body;
        private float smoothSpeed;

        private void Start()
        {
            refs = GetComponent<PlayerRefs>();
            body = CrewModel.Build(transform, new Vector3(0f, 0f, -0.22f), 0f, CrewModel.Pose.Standing);
            body.name = "ShadowBody";
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                r.receiveShadows = false;
                r.gameObject.layer = 2;
            }
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        private void LateUpdate()
        {
            if (body == null || refs == null) return;
            bool alive = refs.Health.IsAlive;
            if (body.gameObject.activeSelf != alive) body.gameObject.SetActive(alive);
            if (!alive) return;

            PlayerMovement mv = refs.Movement;
            float dt = Time.deltaTime;
            smoothSpeed = Mathf.Lerp(smoothSpeed, mv.IsGrounded ? mv.HorizontalSpeed : 0f, dt * 8f);
            float pitch = Mathf.DeltaAngle(0f, refs.Camera.transform.localEulerAngles.x);
            body.Walk(smoothSpeed, dt, mv.IsCrouching, mv.IsSprinting, refs.Inventory.HandsFull, pitch, mv.Pinned);
        }
    }
}
