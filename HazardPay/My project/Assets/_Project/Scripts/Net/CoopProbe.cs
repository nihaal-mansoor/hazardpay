using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Co-op test probe (BUILD-PLAN S1). A copy started with <c>-coop-probe</c> (a test build Claude launches beside the
    /// editor) obeys simple commands from the host (NetGame.ProbeRpc) and answers with one line each (NetGame.ProbeReportRpc).
    /// It drives the real game code on the crewmate's machine: the same interactions a player would use (Carryable.Interact,
    /// PlayerCarry, CutTable, DepositChute, the crossbow bolt) and walks with the movement's test input. The host's editor
    /// tests (Editor/CoopCommands) send the commands and check the host's side. A normal copy ignores every command.
    /// Commands: ping, state, goto x z [yaw], goto3 x y z [yaw], face x z, pick id, walk yaw seconds, drop, throw, cut [sloppy], stock, sell,
    /// bolts, shoot id, where id, deck id.... The buggy and the other S2 commands are in CoopProbe.Buggy.
    /// </summary>
    public static partial class CoopProbe
    {
        /// <summary>Set from the command line (-coop-probe), or by editor tests.</summary>
        public static bool Enabled;

        // ---------- host side: the answers ----------

        public static readonly List<string> Reports = new List<string>();

        public static void Report(ulong from, string line)
        {
            Reports.Add(line);
            Debug.Log($"[CoopProbe] client {from}: {line}");
        }

        /// <summary>Host: send a command to the crewmates' probes.</summary>
        public static void Send(string command)
        {
            if (NetGame.Instance != null && NetGame.Instance.IsSpawned) NetGame.Instance.ProbeRpc(command);
        }

        // ---------- crewmate side ----------

        private static Runner runner;

        public static void Receive(string command)
        {
            if (!Enabled) return;
            Debug.Log("[CoopProbe] command: " + command);
            if (runner == null)
            {
                var go = new GameObject("CoopProbe");
                UnityEngine.Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
            runner.StartCoroutine(runner.Run(command));
        }

        private static void Answer(string line)
        {
            Debug.Log("[CoopProbe] " + line);
            NetGame.Instance?.ProbeReportRpc(line);
        }

        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        private static string V(Vector3 p) => $"{F(p.x)},{F(p.y)},{F(p.z)}";

        private class Runner : MonoBehaviour
        {
            public IEnumerator Run(string command)
            {
                string[] a = command.Split(' ');
                PlayerRefs me = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (me == null) { Answer("error: no player"); yield break; }
                IEnumerator body = null;
                try
                {
                    switch (a[0])
                    {
                        case "ping": Answer($"pong {Net.LocalId}"); break;
                        case "state": Answer(State(me)); break;
                        case "goto": Teleport(me, P(a, 1), P(a, 2), a.Length > 3 ? P(a, 3) : me.transform.eulerAngles.y); Answer($"at {V(me.transform.position)}"); break;
                        case "goto3": TeleportExact(me, new Vector3(P(a, 1), P(a, 2), P(a, 3)), a.Length > 4 ? P(a, 4) : me.transform.eulerAngles.y); Answer($"at {V(me.transform.position)}"); break;
                        case "face": Face(me, new Vector3(P(a, 1), me.transform.position.y + 0.6f, P(a, 2))); Answer("facing"); break;
                        case "pick":
                            if (a.Length > 2) me.StartCoroutine(TraceRider(Id(a, 1), Id(a, 2)));
                            body = Pick(me, Id(a, 1));
                            break;
                        case "walk": body = Walk(me, P(a, 1), P(a, 2)); break;
                        case "drop": PlayerCarry.Of(me).Drop(); Answer($"dropped active={PlayerCarry.LocalActive}"); break;
                        case "throw": PlayerCarry.Of(me).Throw(); Answer($"thrown active={PlayerCarry.LocalActive}"); break;
                        case "cut": body = Cut(me, a.Length > 1 && a[1] == "sloppy"); break;
                        case "stock": Answer($"stock count={ShipStock.Count} value={ShipStock.TotalValue}"); break;
                        case "sell": body = Sell(me); break;
                        case "bolts": Answer($"bolts n={me.Inventory.CountItem(Content.Bolts)}"); break;
                        case "shoot": body = Shoot(me, Id(a, 1)); break;
                        case "where": Answer(Where(Id(a, 1))); break;
                        case "deck": Answer(Deck(a)); break;
                        default:
                            if (!BuggyCommand(a, me, out body) && !StalkerCommand(a, me, out body) && !SweepCommand(a, me, out body) && !ItemCommand(a, me, out body)) Answer("error: unknown command " + a[0]); // CoopProbe.Buggy (S2)
                            break;
                    }
                }
                catch (Exception e) { Answer($"error: {e.GetType().Name}: {e.Message}"); }
                if (body != null) yield return Guard(body);
            }

            private IEnumerator Guard(IEnumerator body)
            {
                while (true)
                {
                    object current;
                    try
                    {
                        if (!body.MoveNext()) yield break;
                        current = body.Current;
                    }
                    catch (Exception e) { Answer($"error: {e.GetType().Name}: {e.Message}"); yield break; }
                    yield return current;
                }
            }
        }

        private static float P(string[] a, int i) => float.Parse(a[i], CultureInfo.InvariantCulture);
        private static ulong Id(string[] a, int i) => ulong.Parse(a[i], CultureInfo.InvariantCulture);

        private static NetworkObject Obj(ulong id) =>
            NetworkManager.Singleton != null && NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject o) ? o : null;

        private static void Teleport(PlayerRefs me, float x, float z, float yaw)
        {
            var cc = me.GetComponent<CharacterController>();
            cc.enabled = false;
            me.transform.SetPositionAndRotation(new Vector3(x, Ground(x, z, me.transform.position.y) + 0.1f, z), Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
        }

        /// <summary>The floor under a spot: the first solid surface below a point 1 m above <paramref name="fromY"/> (the ship's
        /// floor, a ramp), ignoring bodies and players; the terrain when there is none.</summary>
        private static float Ground(float x, float z, float fromY)
        {
            float top = Mathf.Max(fromY, Land.Height(x, z)) + 1f; // below the ship's ceiling
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, top, z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<Carryable>() != null || h.collider.GetComponentInParent<CharacterController>() != null) continue;
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
                return h.point.y;
            }
            return Land.Height(x, z);
        }

        private static void TeleportExact(PlayerRefs me, Vector3 at, float yaw)
        {
            var cc = me.GetComponent<CharacterController>();
            cc.enabled = false;
            me.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
        }

        private static void Face(PlayerRefs me, Vector3 target)
        {
            Vector3 flat = target - me.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) me.transform.rotation = Quaternion.LookRotation(flat);
            Vector3 fromCam = target - me.Camera.transform.position;
            me.Look.SetPitch(-Mathf.Atan2(fromCam.y, new Vector2(fromCam.x, fromCam.z).magnitude) * Mathf.Rad2Deg);
        }

        private static string State(PlayerRefs me)
        {
            PlayerCarry pc = PlayerCarry.Local;
            Carryable item = pc != null ? pc.Item : null;
            GameManager gm = GameManager.Instance;
            int inHold = 0, shown = 0;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null) continue;
                if (c.InHold) inHold++;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) { shown++; break; }
            }
            return $"state active={PlayerCarry.LocalActive} item={(item != null ? item.Label : "-")} auth={(item != null && item.HasAuthority)} helper={(pc != null && pc.Helper)} " +
                   $"together={(pc != null && pc.Together)} factor={F(PlayerCarry.SpeedFactor)} carcasses={Carcass.All.Count} inHold={inHold} shown={shown} sled={(Vehicles.Sled.Instance != null)} " +
                   $"sledOwned={Vehicles.Sled.Owned} fullWarned={(Carcass.FullWarnedAt > 0f)} gameState={gm.State} cinematic={ShipCinematic.Playing} credits={gm.Credits} pos={V(me.transform.position)}";
        }

        private static string Where(ulong id)
        {
            NetworkObject o = Obj(id);
            if (o == null) return $"where {id} missing";
            Rigidbody rb = o.GetComponent<Rigidbody>();
            return $"where {id} pos={V(o.transform.position)} kinematic={(rb != null && rb.isKinematic)} owner={o.IsOwner}";
        }

        /// <summary>The crewmate's view of bodies on the sled: on the deck, kinematic, owned here, height over the deck.</summary>
        private static string Deck(string[] a)
        {
            Vehicles.Sled s = Vehicles.Sled.Instance;
            if (s == null) return "deck no sled";
            var sb = new System.Text.StringBuilder("deck");
            for (int i = 1; i < a.Length; i++)
            {
                NetworkObject o = Obj(Id(a, i));
                Carryable c = o != null ? o.GetComponent<Carryable>() : null;
                if (c == null) { sb.Append($" {a[i]}:missing"); continue; }
                Vector3 local = s.transform.InverseTransformPoint(c.Root.worldCenterOfMass);
                sb.Append($" {a[i]}:on={s.OnDeck(c)},kin={c.Root.isKinematic},own={o.IsOwner},local={V(local)}");
            }
            return sb.ToString();
        }

        private static IEnumerator Pick(PlayerRefs me, ulong id)
        {
            NetworkObject o = Obj(id);
            Carryable item = o != null ? o.GetComponent<Carryable>() : null;
            if (item == null) { Answer($"pick error: no carryable {id}"); yield break; }
            // Stand 1.3 m from it, on our side, looking at it.
            Vector3 target = item.Root != null ? item.Root.worldCenterOfMass : item.transform.position;
            Vector3 away = me.transform.position - target;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 spot = target + away.normalized * 1.3f;
            TeleportExact(me, new Vector3(spot.x, Ground(spot.x, spot.z, target.y) + 0.1f, spot.z), me.transform.eulerAngles.y);
            yield return null;
            Face(me, target);
            if (!item.CanCarry(me, out string reason)) { Answer($"pick refused: {reason}"); yield break; }
            item.Interact(me);
            float until = Time.time + 4f;
            while (Time.time < until && !(PlayerCarry.LocalActive && PlayerCarry.Local.Item == item)) yield return null;
            PlayerCarry pc = PlayerCarry.Local;
            bool helper = pc != null && pc.Helper;
            until = Time.time + 3f;
            while (Time.time < until && PlayerCarry.LocalActive && !helper && !item.HasAuthority) yield return null;
            yield return new WaitForSeconds(0.3f);
            Answer($"pick active={PlayerCarry.LocalActive} helper={helper} auth={item.HasAuthority} together={(pc != null && pc.Together)} factor={F(PlayerCarry.SpeedFactor)}");
        }

        private static IEnumerator Walk(PlayerRefs me, float yaw, float seconds)
        {
            me.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 start = me.transform.position;
            float t0 = Time.time, speed = 0f;
            int n = 0;
            me.Movement.TestMoveInput = new Vector2(0f, 1f);
            while (Time.time - t0 < seconds)
            {
                speed += me.Movement.HorizontalSpeed;
                n++;
                yield return null;
            }
            me.Movement.TestMoveInput = null;
            yield return new WaitForSeconds(0.2f);
            Carryable item = PlayerCarry.Local != null ? PlayerCarry.Local.Item : null;
            Vector3 moved = me.transform.position - start;
            moved.y = 0f;
            float gap = item != null && item.Root != null ? Vector3.Distance(item.Root.worldCenterOfMass, me.transform.position) : -1f;
            Answer($"walked moved={F(moved.magnitude)} speed={F(speed / Mathf.Max(1, n))} active={PlayerCarry.LocalActive} gap={F(gap)} pos={V(me.transform.position)} pinned={me.Movement.Pinned} carryFactor={F(PlayerCarry.SpeedFactor)} hit={LastBlock(me)}");
        }

        /// <summary>What stands right in front of the player (for a walk that went nowhere).</summary>
        private static string LastBlock(PlayerRefs me)
        {
            var cc = me.GetComponent<CharacterController>();
            Vector3 c = me.transform.position + Vector3.up * (cc != null ? cc.height * 0.5f : 0.9f);
            return Physics.SphereCast(c, 0.3f, me.transform.forward, out RaycastHit h, 1.5f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(me.transform)
                ? $"{h.collider.name}@{F(h.distance)}" : "-";
        }

        private static IEnumerator Cut(PlayerRefs me, bool sloppy)
        {
            CutTable table = CutTable.Instance;
            if (table == null) { Answer("cut error: no table"); yield break; }
            Vector3 spot = table.BodySpot;
            Vector3 stand = spot + table.transform.forward * 1.1f;
            TeleportExact(me, new Vector3(stand.x, Ground(stand.x, stand.z, spot.y) + 0.1f, stand.z), 0f);
            yield return null;
            Face(me, spot);
            Carcass target = table.Target();
            if (target == null) { Answer("cut error: nothing on the table"); yield break; }
            table.Interact(me);
            float until = Time.time + 4f;
            while (Time.time < until && CutView.Current == null) yield return null;
            CutView view = CutView.Current;
            if (view == null) { Answer("cut error: no cut view (denied?)"); yield break; }
            int organs = view.Organs.Count;
            bool guide = view.VisibleDots > 0;
            view.ScriptedOffset = sloppy ? 0.05f : 0f;
            view.ScriptedSide = -1f;
            view.SpeedScale = 4f;
            until = Time.time + 40f;
            // The scripted knife held to one side can get stuck at a sharp bend of the line: then hold it closer.
            float lastProgress = -1f, stuckSince = Time.time;
            while (Time.time < until && CutView.Current == view)
            {
                if (view.Progress > lastProgress + 0.001f) { lastProgress = view.Progress; stuckSince = Time.time; }
                else if (Time.time - stuckSince > 1.5f && view.ScriptedOffset.HasValue && view.ScriptedOffset.Value > 0.005f)
                {
                    view.ScriptedOffset = view.ScriptedOffset.Value * 0.5f;
                    stuckSince = Time.time;
                }
                yield return null;
            }
            Answer($"cut done organs={organs} nickedMask={view.NickedMask} cancelled={view.Cancelled} guide={guide}");
        }

        private static IEnumerator Sell(PlayerRefs me)
        {
            DepositChute chute = DepositChute.Instance;
            if (chute == null) { Answer("sell error: no chute"); yield break; }
            int before = ShipStock.TotalValue;
            InteractionInfo info = chute.Describe(me);
            bool ok = chute.Interact(me);
            yield return new WaitForSeconds(1f);
            Answer($"sold ok={ok} allowed={info.Allowed} stockBefore={before} stockNow={ShipStock.TotalValue} credits={GameManager.Instance.Credits}");
        }

        private static IEnumerator Shoot(PlayerRefs me, ulong id)
        {
            NetworkObject o = Obj(id);
            Creature c = o != null ? o.GetComponent<Creature>() : null;
            if (c == null) { Answer($"shoot error: no creature {id}"); yield break; }
            Vector3 aim = c.transform.position + Vector3.up * Mathf.Max(0.3f, c.Data.bodySize.y * 0.5f);
            Vector3 from = aim + (me.transform.position - aim).normalized * 4f;
            from.y = aim.y + 0.2f;
            CrossbowBolt bolt = CrossbowBolt.Launch(Content.Crossbow, from, (aim - from).normalized * Content.Crossbow.projectileSpeed, me);
            float until = Time.time + 2f;
            while (Time.time < until && bolt != null) yield return null;
            yield return new WaitForSeconds(0.5f);
            Answer($"shoot outcome={CrossbowBolt.LastOutcome}");
        }
    }
}
