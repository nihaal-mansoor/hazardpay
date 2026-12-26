using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>What a call got back (sent over the network: new ones go at the end).</summary>
    public enum CallAnswer
    {
        Nothing,
        Coming,
        HeardBefore
    }

    /// <summary>
    /// The Animal Call: the nearest calm herd in the region walks over to graze near the caller. It makes no Noise (that
    /// scares grazers), an alarmed herd ignores it, each herd answers once a day, and hunters nearby learn where you stood.
    /// The host decides; a crewmate's call arrives by RPC (NetGame).
    /// </summary>
    public static class AnimalCall
    {
        public const float Cooldown = 60f, Range = 150f, ArriveDistance = 30f, HunterRange = 60f;
        /// <summary>A herd this close is already here.</summary>
        public const float AlreadyHere = 35f;
        private const float ClusterRadius = 30f, MaxSpread = 8f;

        private static float readyAt;

        public static float CooldownLeft => Mathf.Max(0f, readyAt - Time.time);
        public static void ResetCooldown() => readyAt = 0f;

        /// <summary>The day number a herd remembers having answered (0 = never).</summary>
        private static int Today => GameManager.Instance.DaysSurvived + 1;

        // ---------- the player ----------

        public static void Blow(PlayerRefs refs)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != RunState.Landed) { Hud.Toast("Nothing out here to call.", 2f); return; }
            if (Vehicles.Buggy.LocalSeated) { Hud.Toast("Get out of the buggy first.", 2f); return; }
            if (gm.Ship.Contains(refs.transform.position)) { Hud.Toast("Step outside first.", 2f); return; }
            if (CooldownLeft > 0f) { Hud.Toast("Get your breath back first.", 1.5f); return; }
            readyAt = Time.time + Cooldown;

            Vector3 at = refs.transform.position;
            Sfx.PlayAt(Sfx.Charge, at + Vector3.up * 1.5f, 0.9f);
            if (Networking.Net.IsClientOnly) Networking.NetGame.Instance?.AnimalCallRpc(at);
            else Tell(Answer(at));
        }

        public static void Tell(CallAnswer answer)
        {
            switch (answer)
            {
                case CallAnswer.Coming: Hud.Toast("Something answers.", 2.5f); break;
                case CallAnswer.HeardBefore: Hud.Toast("They've heard that one before.", 3f); break;
                default: Hud.Toast("Nothing answers.", 2.5f); break;
            }
        }

        // ---------- the host ----------

        private class Group
        {
            public readonly List<Creature> Members = new List<Creature>();
            public KiterHerd Herd;
            public Vector3 Mean;
            public bool Calm = true, Heard;
        }

        public static CallAnswer Answer(Vector3 caller)
        {
            TellHunters(caller);

            int region = Regions.At(caller);
            Group best = null;
            float bestAt = Range;
            bool heard = false;
            foreach (Group g in Groups())
            {
                float d = Senses.Flat(g.Mean - caller);
                if (!g.Calm || d > Range || d < AlreadyHere || Regions.At(g.Mean) != region) continue;
                if (g.Heard) { heard = true; continue; }
                if (d <= bestAt) { best = g; bestAt = d; }
            }
            if (best != null && Send(best, caller, region)) return CallAnswer.Coming;
            return heard ? CallAnswer.HeardBefore : CallAnswer.Nothing;
        }

        /// <summary>Kiter herds, and the other grazers gathered into knots of those standing together.</summary>
        private static List<Group> Groups()
        {
            var groups = new List<Group>();
            var loose = new List<Creature>();
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead || c.IsBoss || c.Brain == null) continue;
                KiterBehaviour kiter = c.Brain.Get<KiterBehaviour>();
                if (kiter != null && kiter.Group != null)
                {
                    Group g = groups.Find(x => x.Herd == kiter.Group);
                    if (g == null) groups.Add(g = new Group { Herd = kiter.Group });
                    g.Members.Add(c);
                }
                else if (c.Brain.Profile.Herd && c.Brain.Profile.Prey == null) loose.Add(c); // grazers; hunters don't come for a call
            }
            while (loose.Count > 0)
            {
                var g = new Group();
                Creature first = loose[0];
                foreach (Creature c in loose)
                    if (c.Data == first.Data && Senses.Flat(c.transform.position - first.transform.position) <= ClusterRadius) g.Members.Add(c);
                loose.RemoveAll(c => g.Members.Contains(c));
                groups.Add(g);
            }
            foreach (Group g in groups)
            {
                foreach (Creature c in g.Members)
                {
                    g.Mean += c.transform.position;
                    KiterBehaviour kiter = c.Brain.Get<KiterBehaviour>();
                    if (c.Disposition != Disposition.Calm || c.Brain.Awareness.Alarmed || c.Brain.Awareness.Stage == AwareStage.Alert || kiter != null && kiter.Airborne)
                        g.Calm = false;
                    if (c.CalledDay == Today) g.Heard = true;
                }
                g.Mean /= g.Members.Count;
            }
            return groups;
        }

        /// <summary>Moves the herd's home to a grazing spot about 30 m from the caller, on the herd's side.</summary>
        private static bool Send(Group g, Vector3 caller, int region)
        {
            Vector3 side = g.Mean - caller;
            side.y = 0f;
            side.Normalize();
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f })
            {
                Vector3 to = caller + Quaternion.Euler(0f, turn, 0f) * side * ArriveDistance;
                to.y = Land.Height(to.x, to.z);
                if (Regions.At(to) != region || !NavMesh.SamplePosition(to, out NavMeshHit hit, 6f, NavMesh.AllAreas)) continue;
                if (GameManager.Instance.Ship.Contains(hit.position)) continue;
                foreach (Creature c in g.Members)
                {
                    Vector3 own = c.transform.position - g.Mean;
                    own.y = 0f;
                    Vector3 spot = hit.position + Vector3.ClampMagnitude(own, MaxSpread);
                    c.CalledDay = Today;
                    c.CallTo(hit.position, spot, KiterHerd.HomeRadius);
                }
                if (g.Herd != null) g.Herd.Settle(hit.position);
                return true;
            }
            return false;
        }

        /// <summary>The risk: hunters close enough to hear it come to where the caller stood.</summary>
        private static void TellHunters(Vector3 caller)
        {
            GameManager gm = GameManager.Instance;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead || c.IsBoss || c.Brain == null || Senses.Flat(c.transform.position - caller) > HunterRange) continue;
                if (c.Data.role == CreatureRole.Stalker)
                {
                    if (gm.DayCycle.IsNight) c.Stalker?.Hear(caller, HunterRange);
                    continue;
                }
                if (c.Brain.Profile.Prey == null) continue;
                if (!NavMesh.SamplePosition(caller, out NavMeshHit hit, 6f, NavMesh.AllAreas)) continue;
                ChameleonBehaviour lurker = c.Brain.Get<ChameleonBehaviour>();
                if (lurker != null) lurker.Lure(hit.position);
                else
                {
                    c.CallTo(hit.position, hit.position, KiterHerd.HomeRadius, false);
                    c.Brain.Awareness.Raise(c.Brain.Awareness.Anonymous(caller), 0.45f, caller);
                    c.Brain.WakeChoice();
                }
                c.Brain.Awareness.Note("heard an animal call");
            }
        }
    }
}
