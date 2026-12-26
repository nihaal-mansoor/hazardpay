using System.Collections;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Probe commands for the Stalker (see CoopProbe): stalker (what this copy sees of it), look yaw, kit flares [gun], hold on|off,
    /// hitstalker damage times.
    /// </summary>
    public static partial class CoopProbe
    {
        private static bool StalkerCommand(string[] a, PlayerRefs me, out IEnumerator body)
        {
            body = null;
            switch (a[0])
            {
                case "stalker": Answer(StalkerSeen(me)); return true;
                case "look":
                    me.transform.rotation = Quaternion.Euler(0f, P(a, 1), 0f);
                    me.Look.ResetPitch();
                    Answer("looking");
                    return true;
                case "kit":
                    me.Inventory.LoseCarriedItems();
                    if (P(a, 1) > 0f) me.Inventory.TryAddHotbarItem(Content.Flares, (int)P(a, 1));
                    if (a.Length > 2) me.Inventory.TryAddWeapon(Content.Pistol);
                    Answer(StalkerSeen(me));
                    return true;
                case "hold": StalkerVictim.TestHold = a[1] == "on"; Answer("hold " + StalkerVictim.TestHold); return true;
                case "hitstalker": body = HitStalker(me, P(a, 1), (int)P(a, 2)); return true;
            }
            return false;
        }

        private static Creature FindStalker()
        {
            foreach (Creature c in Creature.Alive)
                if (c != null && c.Data.role == CreatureRole.Stalker) return c;
            return null;
        }

        private static IEnumerator HitStalker(PlayerRefs me, float damage, int times)
        {
            Creature c = FindStalker();
            for (int i = 0; c != null && i < times; i++)
            {
                Vector3 at = c.transform.position + Vector3.up * 1.1f;
                c.TakeHit(new HitInfo { Damage = damage, WeakMultiplier = 1f, Collider = c.GetComponent<BoxCollider>(), Point = at, Direction = (at - me.EyePosition).normalized });
                yield return new WaitForSeconds(0.1f);
            }
            Answer($"hit {c != null}");
        }

        private static string StalkerSeen(PlayerRefs me)
        {
            Creature c = FindStalker();
            StalkerLook look = StalkerLook.Unpack(c != null ? c.StalkerNet : 0);
            StalkerBody skin = c != null ? c.GetComponent<StalkerBody>() : null;
            int flares = 0;
            foreach (LitMarker m in LitMarker.All) if (m != null && m.IsFlare) flares++;
            return $"stalker out={c != null} replica={c != null && c.IsReplica} phase={(c != null ? look.Phase.ToString() : "-")} stage={look.Stage} tall={look.Tall} eyes={skin != null && skin.EyesOpen} gun={skin != null && skin.ShowsGun} " +
                   $"pos={(c != null ? V(c.transform.position) : "-")} pinned={StalkerVictim.Active} held={me.Movement.Pinned} hasFlare={StalkerVictim.HasFlare} flares={me.Inventory.CountItem(Content.Flares)} burning={flares} " +
                   $"alive={me.Health.IsAlive} health={F(me.Health.Current)} shots={StalkerGun.Seen} prints={StalkerPrints.All.Count} me={V(me.transform.position)}";
        }
    }
}
