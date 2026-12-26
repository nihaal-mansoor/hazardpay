using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Being pinned by the Stalker, on the pinned player's own machine: held still, the world closing in, and with a flare in a
    /// quick slot, half a second of holding E lights it. The host decides whether that was in time.
    /// </summary>
    public class StalkerVictim : MonoBehaviour
    {
        public static StalkerVictim Instance { get; private set; }
        public static bool Active { get; private set; }
        public static bool HasFlare { get; private set; }
        /// <summary>Tests: E is held down.</summary>
        public static bool TestHold;

        private const float HoldSeconds = 0.5f;
        /// <summary>If the host never answers (it left, the line dropped), they are let go after this much longer.</summary>
        private const float LetGoAfter = 5f;

        private float startedAt, window, held;
        private bool asked;

        private static PlayerRefs Me => GameManager.Instance != null ? GameManager.Instance.Player : null;

        private void Awake()
        {
            Instance = this;
            Active = HasFlare = TestHold = false;
            PostFx.Narrow = 0f;
        }

        public void Begin(float seconds)
        {
            PlayerRefs me = Me;
            if (me == null || !me.Health.IsAlive) return;
            Active = true;
            asked = false;
            held = 0f;
            startedAt = Time.time;
            window = seconds;
            HasFlare = me.Inventory.FindTool(ItemKind.Flare) != null;
            me.Movement.Pinned = true;
            me.Look.Shake(0.7f);
            PostFx.Instance?.Hurt(0.8f);
            Sfx.Play2D(Sfx.Grab);
        }

        public void Release()
        {
            if (!Active) return;
            Active = false;
            if (Me != null) Me.Movement.Pinned = false;
        }

        private void Update()
        {
            float want = Active ? Mathf.Clamp01(0.45f + 0.55f * (Time.time - startedAt) / Mathf.Max(0.1f, window)) : 0f;
            PostFx.Narrow = Mathf.MoveTowards(PostFx.Narrow, want, Time.deltaTime * (Active ? 4f : 2f));
            if (!Active) return;

            PlayerRefs me = Me;
            if (me == null || !me.Health.IsAlive || GameManager.Instance.State != RunState.Landed || Time.time - startedAt > window + LetGoAfter)
            {
                Release();
                return;
            }
            me.Movement.Pinned = true;
            HasFlare = me.Inventory.FindTool(ItemKind.Flare) != null;
            bool down = HasFlare && !asked && (TestHold || (!UIState.CursorNeeded && Keys.Held(GameKey.Interact)));
            held = down ? held + Time.deltaTime : 0f;
            if (held < HoldSeconds) return;
            asked = true;
            if (Net.IsClientOnly) NetGame.Instance?.StalkerFlareRpc();
            else StalkerDirector.Instance.FlareEscape(me);
        }
    }
}
