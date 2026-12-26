using System.Collections;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>Two-copy tests of the Stalker (M3.3): the host's hunts the crewmate in the probe build.</summary>
    public static partial class CoopCommands
    {
        private static StalkerDirector Dir => StalkerDirector.Instance;
        private static NetPlayer Them => NetPlayer.For(ClientId);

        private static IEnumerator StalkerNight(float yaw = 0f)
        {
            yield return Clear();
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            StalkerDirector.Suspended = true;
            StalkerMind.Passive = true;
            StalkerMind.Eager = false;
            Dir.ResetRun();
            Dir.SetStage(0);
            StalkerHour();
            PlaytestCommands.TeleportTo(V(GM.Ship.SpawnPoint.position)); // the host is safe aboard
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 200f);
            yield return Ask($"goto {F(o.x)} {F(o.z)} {F(yaw)}");
            yield return Ask($"look {F(yaw)}");
            yield return TestRun.Wait(0.8f);
        }

        private static void StalkerHour()
        {
            GameBalance b = Content.Balance;
            typeof(DayCycle).GetProperty("Elapsed").SetValue(GM.DayCycle, b.dawnSeconds + b.daySeconds + b.duskSeconds + 30f);
        }

        private static void StalkerDone()
        {
            Dir.ResetRun();
            StalkerMind.Passive = false;
            GM.Spawner.enabled = true;
            GM.Director.enabled = true;
        }

        private static StalkerMind BehindThem(float metres)
        {
            Transform t = Them.transform;
            Creature c = Dir.Spawn(t.position - StalkerSight.FlatForward(Them) * metres);
            if (c == null) return null;
            c.Stalker.Hunt(Them);
            return c.Stalker;
        }

        /// <summary>Their view and what they're doing reach the host; a glance back sends it away; the crewmate's copy follows.</summary>
        private static IEnumerator StalkerSightTest()
        {
            yield return StalkerNight(0f);
            float north = Vector3.Angle(Them.ViewForward, Vector3.forward);
            yield return Ask("look 90");
            yield return TestRun.Wait(0.35f);
            float east = Vector3.Angle(Them.ViewForward, Vector3.right);
            Vector3 at = Them.transform.position;
            Carcass c = KillAt(Content.Scuttler, at + Vector3.right * 1.6f);
            yield return TestRun.Wait(1.2f);
            CrewTask before = Them.Task;
            yield return Ask($"pick {Id(c)}");
            yield return TestRun.Wait(0.5f);
            CrewTask during = Them.Task;
            yield return Ask("drop");
            run.Pass("StalkerSight", north < 6f && east < 6f && before == CrewTask.None && during == CrewTask.Carrying,
                $"their view on the host is off by {north:0.0} and {east:0.0} degrees; task {before} -> {during} with a carcass");

            StalkerMind m = BehindThem(17f);
            if (m == null) { run.Pass("StalkerSight", false, "nowhere to stand"); yield break; }
            yield return TestRun.Wait(1.5f);
            yield return Ask("stalker");
            Vector3 host = m.Creature.transform.position;
            string pos = Val("pos");
            float gap = Vector3.Distance(host, Parse3(pos));
            bool copy = Val("out") == "True" && Val("replica") == "True" && gap < 2f;
            int breaks = m.Breaks.Count;
            Vector3 to = host - Them.transform.position;
            yield return Ask($"look {F(Quaternion.LookRotation(to).eulerAngles.y)}");
            yield return TestRun.Wait(1.5f);
            bool broke = m.Breaks.Count > breaks;
            float gone = broke ? m.Breaks[m.Breaks.Count - 1].OutOfViewAfter : -1f;
            run.Pass("StalkerSight", copy && broke && gone >= 0f && gone <= 0.6f, $"their copy is a replica {gap:0.0} m from the host's {copy}; they looked round: it broke away {broke}, out of their view after {gone:0.00} s");
            StalkerDone();
        }

        private static Vector3 Parse3(string s)
        {
            string[] p = s.Split(',');
            if (p.Length != 3) return Vector3.positiveInfinity;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return new Vector3(float.Parse(p[0], c), float.Parse(p[1], c), float.Parse(p[2], c));
        }

        private static IEnumerator StrikeThem(StalkerMind m)
        {
            yield return TestRun.Wait(0.5f);
            m.Strike();
            float until = Time.time + 8f;
            while (Dir.Pinned == null && Time.time < until) yield return null;
        }

        /// <summary>The crewmate is pinned and lights a flare on their own machine; then one without a flare dies and loses the gun.</summary>
        private static IEnumerator StalkerPinTest()
        {
            yield return StalkerNight(0f);
            yield return Ask("kit 2");
            StalkerMind m = BehindThem(12f);
            yield return StrikeThem(m);
            float at = Time.time;
            bool pinned = ReferenceEquals(Dir.Pinned, Them);
            yield return TestRun.Wait(0.4f);
            yield return Ask("stalker");
            bool felt = Val("pinned") == "True" && Val("held") == "True" && Val("hasFlare") == "True" && Val("phase") == "Pin" && Val("tall") == "True" && Val("eyes") == "True";
            run.Pass("StalkerPin", pinned && felt, $"host has them pinned {pinned}; on their machine {answer}");
            yield return Ask("hold on");
            float until = Time.time + 3f;
            while (Dir.Pinned != null && Time.time < until) yield return null;
            float took = Time.time - at;
            yield return Ask("hold off");
            yield return TestRun.Wait(0.8f);
            yield return Ask("stalker");
            run.Pass("StalkerPin", Dir.Pinned == null && Val("pinned") == "False" && Val("held") == "False" && Val("alive") == "True" && Num("flares") == 1f && Num("burning") >= 1f && Dir.Kills == 0,
                $"their flare broke it after {took:0.0} s; now {answer}");
            foreach (LitMarker l in LitMarker.All.ToArray()) Object.Destroy(l.gameObject);
            StalkerDone();
        }

        private static IEnumerator StalkerKillTest()
        {
            yield return StalkerNight(0f);
            yield return Ask("kit 0 gun");
            StalkerMind m = BehindThem(12f);
            yield return StrikeThem(m);
            bool pinned = ReferenceEquals(Dir.Pinned, Them);
            float until = Time.time + 9f;
            while (Them.Alive && Time.time < until) yield return null;
            yield return TestRun.Wait(0.3f);
            bool dead = !Them.Alive, credit = Dir.Kills == 1 && Dir.DoneTonight;
            until = Time.time + 12f;
            while (Dir.Gun == null && Dir.Body != null && Time.time < until) yield return null;
            bool gun = Dir.Gun == Content.Pistol && Dir.Stage == 3;
            yield return TestRun.Wait(0.4f);
            yield return Ask("stalker");
            string during = answer;
            bool shows = Val("gun") == "True" && Val("stage") == "3" || Val("out") == "False";
            until = Time.time + 28f;
            while (Dir.Body != null && Time.time < until) yield return null;
            yield return TestRun.Wait(0.6f);
            yield return Ask("stalker");
            run.Pass("StalkerKill", pinned && dead && credit && gun && shows && Dir.Body == null && Val("out") == "False",
                $"pinned {pinned}, dead {dead}, counted {credit}, took the pistol they dropped {gun}; their copy then: {during}; gone on both {Dir.Body == null && Val("out") == "False"}");
            Them.ReviveRpc(true);
            yield return TestRun.Wait(1f);
            StalkerDone();
        }

        private static IEnumerator StalkerShotTest()
        {
            yield return StalkerNight(0f);
            StalkerMind m = BehindThem(24f);
            yield return TestRun.Wait(0.6f);
            yield return Ask("stalker");
            float health = Num("health"), shots = Num("shots");
            Dir.SetAim(Content.Pistol, 12, 30);
            bool first = StalkerGun.Fire(m.Creature, Them);
            yield return TestRun.Wait(0.5f);
            yield return Ask("stalker");
            bool warned = !first && Mathf.Approximately(Num("health"), health) && Num("shots") == shots + 1f;
            float miss = StalkerGun.LastMiss;
            int n = 0;
            while (n < 12 && !StalkerGun.Fire(m.Creature, Them)) { n++; yield return TestRun.Wait(0.2f); }
            yield return TestRun.Wait(0.5f);
            yield return Ask("stalker");
            float lost = health - Num("health");
            run.Pass("StalkerShot", warned && lost > 0f && lost <= Content.Pistol.damage + 1f, $"the warning landed {miss:0.0} m off, they saw it and lost nothing {warned}; a later one took {lost:0} health; their copy showed {Num("shots") - shots:0} shots");

            // The crewmate shoots it off the host.
            GodMode(true);
            Vector3 o = Them.transform.position;
            PlaytestCommands.TeleportTo(V(o + new Vector3(9f, 0.3f, 0f)));
            GM.Player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Dir.SetStage(0);
            m.Place(o + new Vector3(4f, 0f, -9f)); // behind both: seen by either, it would break off instead
            m.Hunt(GM.Player);
            yield return StrikeThem(m);
            bool me = ReferenceEquals(Dir.Pinned, GM.Player) && StalkerVictim.Active;
            yield return Ask("hitstalker 18 2");
            yield return TestRun.Wait(0.4f);
            run.Pass("StalkerShot", me && Dir.Pinned == null && !GM.Player.Movement.Pinned && GM.Player.Health.IsAlive, $"the host pinned {me}; two of the crewmate's rounds got it off them {me && Dir.Pinned == null}");
            StalkerDone();
            PlaytestCommands.TeleportTo(V(GM.Ship.SpawnPoint.position));
        }
    }
}
