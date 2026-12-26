using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>The parts of the fight test (<see cref="FightTest"/>) that need the game's private state.</summary>
    public partial class GameManager
    {
        /// <summary>Straight onto the planet: no ship, no day, no money, nothing saved.</summary>
        internal void BeginFight()
        {
            Conditions.Reset();
            State = RunState.Landed;
            UIState.OverlayOpen = false;
            DayCycle.StartDay();
            Spawner.enabled = Director.enabled = false;
            foreach (System.Type t in new[] { typeof(StalkerDirector), typeof(ShipPA), typeof(Creatures.CreaturePresence), typeof(HazardPay.UI.Compass), typeof(Sonar), typeof(DaySummary) })
                if (GetComponent(t) is MonoBehaviour part) part.enabled = false;
        }

        /// <summary>On your feet again, healed, where the next fight starts.</summary>
        internal void StandUpForFight(Vector3 at, float yaw)
        {
            PlayerDeadThisDay = false;
            EndDeathState();
            Player.Movement.Pinned = false;
            Player.Movement.Pull = Vector3.zero;
            var cc = Player.GetComponent<CharacterController>();
            cc.enabled = false;
            Player.transform.SetPositionAndRotation(at + Vector3.up * 0.1f, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            Player.Movement.ResetVelocity();
            Player.Look.ResetPitch();
            Player.Health.RestoreFull();
        }
    }
}
