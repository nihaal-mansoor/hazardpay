using System.Collections;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Probe commands for the networked buggy and the rest of S2 (see CoopProbe): buggy, seat i, leave, drive metres speed [ids],
    /// straight seconds throttle, push speed, hook, unhook, addfuel x, damage x, pump seconds, tap, avatar clientId, pose id, deeds, store,
    /// issued, gates, gear, givegear n, cleargear, raw on|off.
    /// </summary>
    public static partial class CoopProbe
    {
        private static bool BuggyCommand(string[] a, PlayerRefs me, out IEnumerator body)
        {
            body = null;
            Buggy b = Buggy.Instance;
            switch (a[0])
            {
                case "buggy": Answer(BuggyState(b)); return true;
                case "seat": body = TakeSeat(me, b, (int)P(a, 1)); return true;
                case "leave": body = Leave(b); return true;
                case "drive":
                {
                    var ids = new List<ulong>();
                    for (int i = 3; i < a.Length; i++) ids.Add(Id(a, i));
                    body = Drive(b, P(a, 1), P(a, 2), ids);
                    return true;
                }
                case "straight": body = Straight(b, P(a, 1), P(a, 2)); return true;
                case "push": body = Push(b, P(a, 1)); return true;
                case "hook": body = Hook(me, b); return true;
                case "unhook": body = Hook(me, b); return true;
                case "addfuel": body = Then(() => b.AddFuel(P(a, 1)), () => BuggyState(b)); return true;
                case "damage": body = Then(() => b.Damage(P(a, 1)), () => BuggyState(b)); return true;
                case "pump": body = PumpFor(me, b, P(a, 1)); return true;
                case "tap": body = Tap(me, b); return true;
                case "avatar": Answer(Avatar(Id(a, 1))); return true;
                case "pose": Answer(Pose(Id(a, 1))); return true;
                case "deeds": Answer($"deeds mask={Deeds.Mask}"); return true;
                case "store": Answer($"store open={StoreMask()} sledOwned={Sled.Owned}"); return true;
                case "issued": Answer($"issued issued={GameManager.Instance.BuggyIssued}"); return true;
                case "gates": Answer($"gates unlocked={GameManager.Instance.RegionsUnlocked} open={RegionGate.OpenMask()} r2={Regions.IsUnlocked(2)}"); return true;
                case "gear": Answer(Gear(me)); return true;
                case "givegear":
                    me.Inventory.TryAddToBag(Content.Bolts, (int)P(a, 1), 0, out _);
                    CrewGear.PushSoon();
                    Answer(Gear(me));
                    return true;
                case "cleargear":
                    me.Inventory.Import(new SavedInventory());
                    CrewGear.PushSoon();
                    Answer(Gear(me));
                    return true;
                case "raw": NetBuggy.SoftCargo = a.Length < 2 || a[1] != "on"; Answer($"raw softCargo={NetBuggy.SoftCargo}"); return true;
            }
            return false;
        }

        public static string StoreMask()
        {
            int mask = 0;
            foreach (ShopKind k in System.Enum.GetValues(typeof(ShopKind)))
                if (Shop.IsOpen(k, GameManager.Instance)) mask |= 1 << (int)k;
            return mask.ToString();
        }

        private static string Gear(PlayerRefs me) =>
            $"gear bolts={me.Inventory.CountItem(Content.Bolts)} received={CrewGear.Received} key={CrewGear.LocalKey}";

        private static IEnumerator Then(System.Action act, System.Func<string> report)
        {
            act();
            yield return new WaitForSeconds(0.8f);
            Answer(report());
        }

        private static string BuggyState(Buggy b)
        {
            if (b == null) return "buggy none";
            NetBuggy n = b.Link;
            Rigidbody rb = b.Body;
            string seats = "";
            if (n != null) for (int i = 0; i < NetBuggy.SeatCount; i++) seats += (i > 0 ? "," : "") + (n.SeatHolder(i) == NetBuggy.Nobody ? "-" : n.SeatHolder(i).ToString());
            Carryable towed = b.Tow != null ? b.Tow.Towed : null;
            return $"buggy net={b.Networked} pos={V(b.transform.position)} owner={(n != null && n.IsOwner)} kin={(rb != null && rb.isKinematic)} fuel={F(b.Fuel)} health={F(b.Health)} " +
                   $"engine={b.EngineRunning} seats={seats} riding={(n != null ? n.RidingCount() : 0)} towed={(towed != null && towed.Networked ? towed.Net.NetworkObjectId.ToString() : "-")} " +
                   $"seated={Buggy.LocalSeated} driver={Buggy.LocalIsDriver} speed={F(b.Velocity.magnitude)} credits={GameManager.Instance.Credits} pass={(n != null ? n.PassThroughCount : 0)}";
        }

        private static IEnumerator TakeSeat(PlayerRefs me, Buggy b, int index)
        {
            if (b == null || index < 0 || index >= b.Seats.Count) { Answer("seat error: no buggy or seat"); yield break; }
            Buggy.Seat s = b.Seats[index];
            Vector3 near = s.Point.position + b.transform.right * (s.Point.localPosition.x < 0f ? -1.6f : 1.6f);
            TeleportExact(me, new Vector3(near.x, Ground(near.x, near.z, b.transform.position.y) + 0.1f, near.z), me.transform.eulerAngles.y);
            yield return null;
            bool asked = b.RequestBoard(me, s);
            float until = Time.time + 4f;
            while (Time.time < until && !Buggy.LocalSeated) yield return null;
            if (s.Driver) { until = Time.time + 3f; while (Time.time < until && Buggy.LocalSeated && !b.HasAuthority) yield return null; }
            yield return new WaitForSeconds(0.3f);
            Answer($"seat asked={asked} ok={(Buggy.LocalSeat == s)} index={index} owner={b.HasAuthority} kin={b.Body.isKinematic}");
        }

        private static IEnumerator Leave(Buggy b)
        {
            if (b == null || !Buggy.LocalSeated) { Answer("left error: not seated"); yield break; }
            b.Exit(Buggy.LocalSeat);
            float until = Time.time + 3f;
            while (Time.time < until && b.HasAuthority && !b.IsHostSide) yield return null;
            yield return new WaitForSeconds(0.3f);
            Answer($"left seated={Buggy.LocalSeated} owner={b.HasAuthority} kin={b.Body.isKinematic}");
        }

        /// <summary>Drives along the Flats track (WorldBuilder.RoadPaths[1]) for a distance, measuring the bed's bodies on this machine.</summary>
        private static IEnumerator Drive(Buggy b, float metres, float speed, List<ulong> ids)
        {
            if (b == null || !Buggy.LocalIsDriver || !b.HasAuthority) { Answer($"drove error: not driving (seated {Buggy.LocalSeated}, owner {(b != null && b.HasAuthority)})"); yield break; }
            var bodies = new List<Carcass>();
            foreach (ulong id in ids) { NetworkObject o = Obj(id); Carcass c = o != null ? o.GetComponent<Carcass>() : null; if (c != null) bodies.Add(c); }
            Buggy.ScriptedWins = true;
            float fuel0 = b.Fuel;
            CargoSampler sampler = CargoSampler.Begin(b, bodies);
            float t0 = Time.time, top = 0f;
            Vector3[] road = WorldBuilder.RoadPaths.Count > 1 ? WorldBuilder.RoadPaths[1] : null;
            float lastMove = Time.time;
            Vector3 lastPos = b.transform.position;
            string why = "distance";
            while (sampler.Distance < metres)
            {
                if (Time.time - t0 > 75f) { why = "timeout"; break; }
                Vector3 pos = b.transform.position, flat = new Vector3(pos.x, 0f, pos.z);
                Vector3 want = b.transform.forward;
                if (road != null && road.Length > 2)
                {
                    int nearest = 0;
                    for (int i = 0; i < road.Length; i++)
                        if ((new Vector3(road[i].x, 0f, road[i].z) - flat).sqrMagnitude < (new Vector3(road[nearest].x, 0f, road[nearest].z) - flat).sqrMagnitude) nearest = i;
                    Vector3 target = road[Mathf.Min(road.Length - 1, nearest + 14)];
                    target.y = 0f;
                    if ((target - flat).sqrMagnitude > 1f) want = (target - flat).normalized;
                    if (nearest >= road.Length - 3) { why = "road end"; break; }
                }
                float angle = Vector3.SignedAngle(b.transform.forward, want, Vector3.up);
                float speedWant = Mathf.Abs(angle) > 40f ? Mathf.Min(6f, speed) : speed;
                b.SetInput(Mathf.Clamp((speedWant - b.ForwardSpeed) * 0.6f, -1f, 1f), Mathf.Clamp(angle / 25f, -1f, 1f), 0f, false);
                top = Mathf.Max(top, b.Velocity.magnitude);
                if ((pos - lastPos).magnitude > 0.5f) { lastPos = pos; lastMove = Time.time; }
                if (Time.time - lastMove > 6f) { why = "stuck"; break; }
                yield return null;
            }
            float brakeUntil = Time.time + 5f;
            while (Time.time < brakeUntil && b.Velocity.magnitude > 0.3f) { b.SetInput(0f, 0f, 1f, true); yield return null; }
            b.ClearInput();
            Buggy.ScriptedWins = false;
            yield return new WaitForSeconds(0.5f);
            string summary = sampler.Summary();
            sampler.End();
            int inBed = 0;
            foreach (Carcass c in bodies) if (c != null && b.Bed.Holds(c.Root.worldCenterOfMass)) inBed++;
            Answer($"drove why={why} {summary} secs={F(Time.time - t0)} top={F(top)} riding={b.Link.RidingCount()} inBed={inBed} fuel0={F(fuel0)} fuel={F(b.Fuel)} owner={b.HasAuthority}");
        }

        private static IEnumerator Straight(Buggy b, float seconds, float throttle)
        {
            if (b == null || !Buggy.LocalIsDriver || !b.HasAuthority) { Answer("straight error: not driving"); yield break; }
            Buggy.ScriptedWins = true;
            Vector3 start = b.transform.position;
            float t0 = Time.time, top = 0f;
            while (Time.time - t0 < seconds) { b.SetInput(throttle, 0f, 0f, false); top = Mathf.Max(top, b.Velocity.magnitude); yield return null; }
            float brakeUntil = Time.time + 5f;
            while (Time.time < brakeUntil && b.Velocity.magnitude > 0.3f) { b.SetInput(0f, 0f, 1f, true); yield return null; }
            b.ClearInput();
            Buggy.ScriptedWins = false;
            yield return new WaitForSeconds(0.5f);
            Answer($"straight moved={F(Vector3.Distance(start, b.transform.position))} top={F(top)} health={F(b.Health)} towed={(b.Tow.Towed != null)} end={b.Tow.EndReason}");
        }

        /// <summary>The driver's machine shoves the buggy forward (the rope's speed limit, without needing a long straight).</summary>
        private static IEnumerator Push(Buggy b, float speed)
        {
            if (b == null || !b.HasAuthority || b.Body.isKinematic) { Answer("push error: not the buggy's owner"); yield break; }
            for (int i = 0; i < 6; i++) { b.Body.linearVelocity = b.transform.forward * speed; yield return new WaitForFixedUpdate(); }
            yield return new WaitForSeconds(1.2f);
            Answer($"pushed towed={(b.Tow.Towed != null)} end={b.Tow.EndReason}");
        }

        private static IEnumerator Hook(PlayerRefs me, Buggy b)
        {
            if (b == null) { Answer("hook error: no buggy"); yield break; }
            BuggyHook hook = b.GetComponentInChildren<BuggyHook>();
            Vector3 at = b.Tow.HookWorld - b.transform.forward * 1.2f;
            if (!PlayerCarry.LocalActive) TeleportExact(me, new Vector3(at.x, Ground(at.x, at.z, b.transform.position.y) + 0.1f, at.z), me.transform.eulerAngles.y);
            yield return null;
            bool ok = hook.Interact(me);
            yield return new WaitForSeconds(2f);
            Carryable towed = b.Tow.Towed;
            Answer($"hook ok={ok} towed={(towed != null && towed.Networked ? towed.Net.NetworkObjectId.ToString() : "-")} carrying={PlayerCarry.LocalActive}");
        }

        private static IEnumerator PumpFor(PlayerRefs me, Buggy b, float seconds)
        {
            FuelPump pump = FuelPump.Instance;
            if (pump == null || b == null) { Answer("pump error: no pump or buggy"); yield break; }
            Vector3 at = pump.transform.position + (b.transform.position - pump.transform.position).normalized * 1.2f;
            TeleportExact(me, new Vector3(at.x, Ground(at.x, at.z, pump.transform.position.y) + 0.1f, at.z), me.transform.eulerAngles.y);
            yield return null;
            float fuel0 = b.Fuel;
            int credits0 = GameManager.Instance.Credits;
            bool started = pump.Interact(me);
            float t0 = Time.time;
            bool going = started;
            while (going && Time.time - t0 < seconds) { going = pump.Pump(Time.deltaTime); yield return null; }
            yield return new WaitForSeconds(1.2f);
            Answer($"pumped started={started} fuel0={F(fuel0)} fuel={F(b.Fuel)} credits0={credits0} credits={GameManager.Instance.Credits}");
        }

        private static IEnumerator Tap(PlayerRefs me, Buggy b)
        {
            FuelPump pump = FuelPump.Instance;
            if (pump == null || b == null) { Answer("tap error: no pump or buggy"); yield break; }
            float h0 = b.Health;
            int credits0 = GameManager.Instance.Credits;
            bool ok = pump.Tap(me);
            yield return new WaitForSeconds(1.2f);
            Answer($"tapped ok={ok} health0={F(h0)} health={F(b.Health)} credits0={credits0} credits={GameManager.Instance.Credits}");
        }

        /// <summary>Where this machine draws a crewmate's avatar, against the seat it should be in.</summary>
        private static string Avatar(ulong clientId)
        {
            NetPlayer p = NetPlayer.For(clientId);
            if (p == null) return $"avatar {clientId} missing";
            Buggy.Seat s = p.SeatInBuggy(out Buggy b);
            if (s == null) return $"avatar seat=-1 pos={V(p.AvatarPosition)}";
            Transform car = s.Point.parent != null ? s.Point.parent : s.Point;
            Vector3 expect = s.Gunner ? s.Point.position : s.Point.position - car.up * CrewModel.HipHeight;
            return $"avatar seat={b.SeatIndex(s)} off={F(Vector3.Distance(p.AvatarPosition, expect))} pos={V(p.AvatarPosition)}";
        }

        private static string Pose(ulong id)
        {
            NetworkObject o = Obj(id);
            Carcass c = o != null ? o.GetComponent<Carcass>() : null;
            if (c == null) return $"pose {id} missing";
            return $"pose streaming={c.PoseStreaming} received={c.Net.PosesReceived} sent={c.Net.PosesSent} owner={c.Net.IsOwner} limbs={c.CapturePoseLite()}";
        }
    }
}
