using System.Collections;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HazardPay.Networking
{
    /// <summary>
    /// Test copies of the game press the real keys. What one press of E does (load the body, or climb into the buggy as well) depends on the
    /// order the scripts run in, and that order can differ between the editor and a build.
    /// </summary>
    public static partial class CoopProbe
    {
        private static void KeysDown(params Key[] keys)
        {
            // A test copy's window is usually in the background, where the keyboard is switched off.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (!Keyboard.current.enabled) InputSystem.EnableDevice(Keyboard.current);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
        }

        /// <summary>A tap, or held for as long as a prompt asks.</summary>
        private static IEnumerator PressE(float hold = 0f)
        {
            KeysDown(Key.E);
            yield return new WaitForSeconds(hold + 0.12f);
            KeysDown();
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>The first haul in a build, solo (-autoland): a body into the buggy, a short drive, out again, onto the table, off it, into the chute.</summary>
        public static IEnumerator KeyHunt()
        {
            GameManager gm = GameManager.Instance;
            PlayerRefs me = gm.Player;
            PlayerCarry carry = PlayerCarry.Of(me);
            Buggy b = Buggy.Instance;
            Creature prey = gm.Spawner.SpawnAt(Content.Kiter, new Vector3(9f, 0f, -20f), false, false, false, CreatureVariant.Normal);
            if (b == null || prey == null) { Debug.LogError($"[AutoLand] hunt FAILED: buggy {b != null}, Kiter {prey != null}"); yield break; }
            prey.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = prey.transform.position + Vector3.up, Direction = Vector3.forward });
            yield return new WaitForSeconds(2f);
            Carcass c = Carcass.All.Last();
            carry.Begin(c);
            yield return new WaitForSeconds(0.5f);

            yield return Put(me, CarryPlace.Buggy);
            bool loaded = c.Stowed && !Buggy.LocalSeated;
            yield return PressE();
            bool seated = Buggy.LocalIsDriver;
            Vector3 from = b.transform.position;
            KeysDown(b.transform.forward.z > 0f ? Key.W : Key.S); // away from the ship
            yield return new WaitForSeconds(2.5f);
            KeysDown(Key.Space);
            yield return new WaitForSeconds(2f);
            KeysDown();
            float drove = Vector3.Distance(from, b.transform.position);
            yield return PressE();
            bool left = !Buggy.LocalSeated && c.Stowed;

            Vector3 bed = b.Bed.Middle, stand = bed - b.transform.right * 2.2f;
            TeleportExact(me, new Vector3(stand.x, Ground(stand.x, stand.z, bed.y) + 0.1f, stand.z), me.transform.eulerAngles.y);
            Face(me, bed);
            yield return new WaitForSeconds(0.4f);
            float hold = me.Interactor.Info.HoldSeconds * Settings.HoldTimeScale;
            Debug.Log($"[AutoLand] beside the bed: looks at {(me.Interactor.Target != null ? me.Interactor.Target.name : "nothing")}, '{me.Interactor.Info.Action}' (hold {hold:0.0} s), " +
                      $"{Vector3.Distance(me.transform.position, b.Bed.Middle):0.0} m from the bed, which moved {Vector3.Distance(bed, b.Bed.Middle):0.0} m");
            yield return PressE(hold);
            bool taken = carry.Item == c;

            yield return Put(me, CarryPlace.Table);
            bool onTable = CutTable.Instance.Seated == c && !PlayerCarry.LocalActive;
            Face(me, c != null ? c.transform.position : CutTable.Instance.BodySpot);
            yield return new WaitForSeconds(0.3f);
            yield return PressE();
            bool lifted = carry.Item == c;

            int credits = gm.Credits;
            yield return Put(me, CarryPlace.Chute);
            bool sold = c == null && gm.Credits > credits;
            bool all = loaded && seated && drove > 5f && left && taken && onTable && lifted && sold;
            Debug.Log($"[AutoLand] hunt {(all ? "OK" : "FAILED")} with the real keys: loaded {loaded}, got in {seated}, drove {drove:0} m, got out {left}, " +
                      $"taken out {taken}, on the table {onTable}, lifted off {lifted}, sold {sold} (+{gm.Credits - credits})");
        }
    }
}
