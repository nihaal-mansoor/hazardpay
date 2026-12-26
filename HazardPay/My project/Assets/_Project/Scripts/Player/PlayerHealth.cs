using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Player
{
    public class PlayerHealth : MonoBehaviour
    {
        public float Max = 100f;
        public float Current { get; private set; } = 100f;
        public bool IsAlive => Current > 0f;

        public void TakeDamage(float amount)
        {
            GameManager gm = GameManager.Instance;
            if (!IsAlive || gm == null || gm.GodMode || gm.State != RunState.Landed) return;
            if (gm.HasArmor) amount *= 0.75f;
            amount = Benefits.DamageTaken(amount);

            Current = Mathf.Max(0f, Current - amount);
            Sfx.Play2D(Sfx.Hurt, 0.8f);
            Hud.DamageFlash();

            if (!IsAlive) gm.OnPlayerDied();
        }

        public void Heal(float amount) => Current = Mathf.Min(Max, Current + amount);

        public void RestoreFull() => Current = Max;
    }
}
