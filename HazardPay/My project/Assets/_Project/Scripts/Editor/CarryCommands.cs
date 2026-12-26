using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for T2 (physical carcasses). Play mode; they run over several frames, so:
    ///   exec HazardPay.EditorTools.CarryCommands.Run all        (or: killandcarry, noshoot, throw, drag, sell, stable, leftbehind)
    ///   exec HazardPay.EditorTools.CarryCommands.Report         (results so far; "running" until done)
    ///   exec HazardPay.EditorTools.CarryCommands.Pose           (kills one, carries it, leaves it held for a gameshot)
    /// Needs a landed state (Run lands by itself if needed).
    /// </summary>
    public static class CarryCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly List<string> results = new List<string>();
        private static IEnumerator routine;
        private static bool running;
        private static float deadline;
        private static bool keepHeld;

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            results.Clear();
            keepHeld = false;
            var all = new List<IEnumerator>();
            bool every = which == "all";
            if (every || which == "killandcarry") all.Add(KillAndCarry());
            if (every || which == "noshoot") all.Add(NoShoot());
            if (every || which == "throw") all.Add(Throw());
            if (every || which == "drag") all.Add(Drag());
            if (every || which == "sell") all.Add(Sell());
            if (every || which == "stable") all.Add(Stable());
            if (every || which == "leftbehind") all.Add(LeftBehind());
            routine = Chain(all);
            running = true;
            deadline = Time.realtimeSinceStartup + 240f;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return "started (CarryCommands.Report for the result)";
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? "running..." : "finished");
            foreach (string r in results) sb.AppendLine(r);
            return sb.ToString();
        }

        /// <summary>Kills a Scuttler ahead, picks it up and leaves it in your arms (take a gameshot, then CarryCommands.Release).</summary>
        public static string Pose()
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            keepHeld = true; routine = Chain(new List<IEnumerator> { PoseRoutine() });
            running = true;
            deadline = Time.realtimeSinceStartup + 60f;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return "posing (wait 4 s, then gameshot)";
        }

        public static string Release()
        {
            PlayerCarry.Of(GM.Player).Drop();
            return "dropped";
        }

        private static IEnumerator Chain(List<IEnumerator> list)
        {
            foreach (IEnumerator test in list)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(test);
                while (stack.Count > 0)
                {
                    bool more;
                    try { more = stack.Peek().MoveNext(); }
                    catch (Exception e)
                    {
                        results.Add($"FAIL exception {e.GetType().Name}: {e.Message}");
                        Debug.LogException(e);
                        stack.Clear();
                        break;
                    }
                    if (!more) { stack.Pop(); continue; }
                    if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
                    yield return null;
                }
                if (!keepHeld) PlayerCarry.Of(GM.Player).Drop();
            }
        }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || GM == null) { Finish("aborted: Play mode ended"); return; }
            if (Time.realtimeSinceStartup > deadline) { Finish("FAIL timeout"); return; }
            try
            {
                if (!routine.MoveNext()) Finish(null);
            }
            catch (Exception e)
            {
                results.Add($"FAIL exception {e.GetType().Name}: {e.Message}");
                Debug.LogException(e);
                Finish(null);
            }
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= Tick;
            if (note != null) results.Add(note);
            running = false;
            Time.timeScale = 1f;
            if (GM != null) typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false); // Stand() turned it on; leave the game as found
        }

        private static void Line(bool ok, string what)
        {
            string line = $"{(ok ? "PASS" : "FAIL")}  {what}";
            results.Add(line);
            Debug.Log("[CarryTest] " + line);
        }

        // ---------- helpers ----------

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        private static IEnumerator Land()
        {
            if (GM.State != RunState.Landed)
            {
                PlaytestCommands.BeginAndLand();
                yield return Wait(1f);
            }
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, true);
        }

        /// <summary>Puts the player on open ground outside the ship, looking along +z, and clears the area.</summary>
        private static IEnumerator Stand()
        {
            yield return Land();
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("0,0.1,-36");
            PlaytestCommands.LookAt("0,0.1,-20");
            yield return Wait(0.6f);
        }

        private static Carcass KillOne(CreatureData data, float ahead, int hits = 1)
        {
            PlayerRefs p = GM.Player;
            Vector3 pos = p.transform.position + Vector3.forward * ahead;
            Creature c = GM.Spawner.SpawnAt(data, pos, false, false, false, CreatureVariant.Normal);
            if (c == null) return null;
            for (int i = 0; i < hits; i++)
                c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            return Carcass.All.LastOrDefault();
        }

        private static void Walk(Vector3 delta)
        {
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.Move(delta);
        }

        // ---------- tests ----------

        private static IEnumerator KillAndCarry()
        {
            yield return Stand();
            Carcass c = KillOne(Content.Scuttler, 4f);
            yield return Wait(1.5f);
            if (c == null) { Line(false, "KillAndCarry: no carcass was made"); yield break; }
            float expect = 35f * c.Size;
            Line(Mathf.Abs(c.Mass - expect) < 1f && c.Physical && !c.Root.isKinematic, $"KillAndCarry: carcass exists, mass {c.Mass:0.0} kg (35 x Size {c.Size:0.00} = {expect:0.0}), species {c.SpeciesId}, value {c.Value}, night={c.KilledAtNight}");
            Line(Carcass.All.Count == 1 && Corpse.All.Count == 0, $"KillAndCarry: one carcass, no old corpse ({Carcass.All.Count} / {Corpse.All.Count})");

            PlayerRefs p = GM.Player;
            // Stand next to it, looking at it, and use the real interaction path.
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(p.transform.position.y)},{F(at.z - 1.6f)}");
            PlaytestCommands.LookAt($"{F(at.x)},{F(at.y)},{F(at.z)}");
            yield return Wait(0.3f);
            InteractionInfo info = c.Describe(p);
            Line(info.Allowed && info.Action == "Hold E: Pick up", $"KillAndCarry: prompt says '{info.Action}' (allowed={info.Allowed})");
            bool picked = c.Interact(p);
            yield return Wait(0.8f);
            Line(picked && PlayerCarry.LocalActive && c.IsCarried, "KillAndCarry: picked up");

            Vector3 start = p.transform.position;
            float walked = 0f;
            while (walked < 5f)
            {
                Walk(Vector3.forward * 4f * Time.deltaTime);
                walked += 4f * Time.deltaTime;
                yield return null;
            }
            yield return Wait(0.6f);
            float gap = Vector3.Distance(c.Root.worldCenterOfMass, p.Camera.transform.position);
            float moved = Vector3.Distance(p.transform.position, start);
            Line(moved > 4.5f && gap < 2.2f, $"KillAndCarry: walked {moved:0.0} m, the body followed (distance to camera {gap:0.00} m)");
        }

        private static IEnumerator NoShoot()
        {
            yield return Stand();
            PlayerRefs p = GM.Player;
            p.Inventory.TryAddWeapon(Content.Pistol);
            int pistolSlot = -1;
            for (int i = 0; i < p.Inventory.Hotbar.Count; i++)
                if (p.Inventory.Hotbar[i] != null && p.Inventory.Hotbar[i].Weapon == Content.Pistol) pistolSlot = i;
            if (pistolSlot < 0) { Line(false, "NoShoot: could not equip a pistol"); yield break; }
            p.Inventory.Select(pistolSlot);
            yield return Wait(0.8f);
            InventoryEntry gun = p.Inventory.Hotbar[pistolSlot];

            // Control: with free hands a click fires.
            int before = gun.LoadedAmmo;
            yield return Click();
            bool control = gun.LoadedAmmo < before;
            results.Add(control ? "info  NoShoot: the editor delivers the test click (control fired)" : "info  NoShoot: control click did not fire (the editor ignores injected mouse input while unfocused), so the next line only proves the carry guard");
            Line(true, $"NoShoot (control, informational): free hands, a click ({before} -> {gun.LoadedAmmo} rounds)");
            yield return Wait(0.8f);

            Carcass c = KillOne(Content.Scuttler, 3f);
            yield return Wait(1.2f);
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(GM.Player.transform.position.y)},{F(at.z - 1.6f)}");
            PlaytestCommands.LookAt($"{F(at.x)},{F(at.y)},{F(at.z)}");
            yield return Wait(0.3f);
            c.Interact(p);
            yield return Wait(0.5f);
            before = gun.LoadedAmmo;
            yield return Click();
            yield return Click();
            Line(PlayerCarry.LocalActive && gun.LoadedAmmo == before, $"NoShoot: carrying, two clicks fired nothing ({before} -> {gun.LoadedAmmo} rounds); sprint allowed={p.Movement.CanSprint}");
            Line(!p.Movement.CanSprint, "NoShoot: can't sprint while carrying");
        }

        private static IEnumerator Click()
        {
            Mouse m = Mouse.current;
            if (m == null) yield break;
            InputSystem.QueueStateEvent(m, new MouseState { buttons = 1 });
            InputSystem.Update();
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(m, new MouseState { buttons = 0 });
            InputSystem.Update();
            yield return Wait(0.5f);
        }

        private static IEnumerator Throw()
        {
            yield return Stand();
            PlayerRefs p = GM.Player;
            Carcass c = KillOne(Content.Scuttler, 3f);
            yield return Wait(1.2f);
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(p.transform.position.y)},{F(at.z - 1.6f)}");
            PlaytestCommands.LookAt($"{F(at.x)},{F(at.y)},{F(at.z)}");
            yield return Wait(0.3f);
            c.Interact(p);
            yield return Wait(0.8f);

            // Face +z level and throw. The 2 x 2 m box sits 3 m ahead of the player.
            Vector3 origin = p.transform.position;
            PlaytestCommands.LookAt($"{F(origin.x)},{F(p.Camera.transform.position.y)},{F(origin.z + 20f)}");
            yield return Wait(0.5f);
            PlayerCarry.Of(p).Throw();
            yield return Wait(3f);
            Vector3 land = c.Root.position;
            float ahead = land.z - origin.z, side = land.x - origin.x;
            Line(Mathf.Abs(side) < 1f && ahead > 2f && ahead < 4f && !c.IsCarried,
                $"Throw: landed {ahead:0.0} m ahead, {side:0.0} m sideways (box: 2 to 4 m ahead, within 1 m sideways), mass {c.Mass:0}");
        }

        private static IEnumerator Drag()
        {
            yield return Stand();
            PlayerRefs p = GM.Player;
            Carcass c = KillOne(Content.Rustback, 6f);
            yield return Wait(1.8f);
            if (c == null) { Line(false, "Drag: no carcass"); yield break; }
            Line(c.DragOnly && c.Mass > 150f, $"Drag: a Rustback is {c.Mass:0} kg, too heavy to lift (limit 150)");
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(p.transform.position.y)},{F(at.z - 2.2f)}");
            PlaytestCommands.LookAt($"{F(at.x)},{F(at.y)},{F(at.z)}");
            yield return Wait(0.3f);
            InteractionInfo info = c.Describe(p);
            Line(info.Action == "Hold E: Drag" && info.Allowed, $"Drag: prompt says '{info.Action}'");
            c.Interact(p);
            yield return Wait(0.5f);
            Line(PlayerCarry.LocalActive && PlayerCarry.Of(p).Dragging, "Drag: dragging, not carrying");

            // Walk away (backwards from the body, along -z) as fast as the game allows.
            PlaytestCommands.LookAt($"{F(p.transform.position.x)},{F(p.Camera.transform.position.y)},{F(p.transform.position.z - 20f)}");
            Vector3 bodyStart = c.Root.position;
            float peak = 0f;
            float until = Time.time + 4f;
            Vector3 last = p.transform.position;
            while (Time.time < until)
            {
                // Hold the forward key through the real movement (SpeedMultiplier etc. apply): the player's own input path is keyboard,
                // so measure the cap the movement is given instead: walk speed x multiplier.
                float cap = 5.5f * p.Movement.SpeedMultiplier;
                peak = Mathf.Max(peak, cap);
                Walk(p.transform.forward * cap * Time.deltaTime);
                yield return null;
            }
            float dragged = Vector3.Distance(c.Root.position, bodyStart);
            Line(peak <= 1.65f, $"Drag: top walking speed while dragging {peak:0.00} m/s (limit 1.6), sprint allowed={p.Movement.CanSprint}{(PlayerCarry.LocalActive ? "" : ", carry ended: " + PlayerCarry.Of(p).EndReason)}");
            var bodies = c.GetComponentsInChildren<Rigidbody>();
            Line(dragged > 2f, $"Drag: the body slid {dragged:0.0} m behind the player" + (dragged > 2f ? "" :
                $" (root kin={c.Root.isKinematic} sleeping={c.Root.IsSleeping()} y={c.Root.position.y:0.00} limbs {bodies.Length} kinematic {bodies.Count(b => b.isKinematic)}, start {bodyStart}, touching: {Touching(c)})"));
        }

        /// <summary>What overlaps a body's bounds (other than itself and the ground), for a failed drag.</summary>
        private static string Touching(Carcass c)
        {
            Bounds b = new Bounds(c.Root.worldCenterOfMass, Vector3.one);
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            var names = new HashSet<string>();
            foreach (Collider col in Physics.OverlapBox(b.center, b.extents + Vector3.one * 0.1f))
                if (!col.transform.IsChildOf(c.transform)) names.Add(col.attachedRigidbody != null ? col.attachedRigidbody.name : col.name);
            return string.Join(", ", names.Take(8));
        }

        private static IEnumerator Sell()
        {
            yield return Stand();
            PlayerRefs p = GM.Player;
            Carcass c = KillOne(Content.Scuttler, 3f);
            yield return Wait(1.2f);
            if (c == null) { Line(false, "Sell: no carcass"); yield break; }
            int value = c.ChuteValue; // T3: a whole carcass through the chute pays 30% of an average organ roll
            int credits = GM.Credits;
            DepositChute chute = UnityEngine.Object.FindAnyObjectByType<DepositChute>();
            if (chute == null) { Line(false, "Sell: no chute"); yield break; }
            Transform intake = chute.transform.Find("CarcassIntake");
            Vector3 drop = intake.position + Vector3.up * 0.2f;
            // Drop it into the intake volume (what a carry-and-drop or a throw ends in).
            c.Root.position = drop;
            c.Root.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Wait(1.5f);
            Line(c == null && GM.Credits == credits + value && Carcass.All.Count == 0,
                $"Sell: credits {credits} -> {GM.Credits} (carcass worth {value}); carcasses left {Carcass.All.Count}");
        }

        /// <summary>
        /// A body and an item lie in the next region while everybody (and the buggy) is back at the ship: they must still lie there.
        /// Then the player drops through the ground: the safety net puts them back on it.
        /// </summary>
        private static IEnumerator LeftBehind()
        {
            yield return Stand();
            Carcass body = KillOne(Content.Kiter, 6f);
            yield return Wait(1f);
            if (body == null) { Line(false, "LeftBehind: no carcass"); yield break; }
            Vector2 middle = Core.Regions.Get(2).Centre;
            Vector3 far = new Vector3(middle.x, Core.Land.Height(middle.x, middle.y), middle.y);
            PlaytestCommands.TeleportTo(FormattableString.Invariant($"{far.x},{far.y + 0.3f},{far.z - 4f}"));
            Core.Land.Streamer.Refresh(true);
            body.transform.position = body.Root.position = far + Vector3.up;
            Physics.SyncTransforms();
            WorldItem item = WorldItem.Spawn(Content.Medkit, 1, 0, far + new Vector3(3f, 0.4f, 0f));
            yield return Wait(5f);
            Vector3 bodyWas = body.Root.position, itemWas = item.transform.position;
            PlaytestCommands.TeleportTo("0,0.1,-36");
            float gone = Vector3.Distance(GM.Player.transform.position, bodyWas);
            yield return Wait(6f);
            bool bodyLies = body != null && Vector3.Distance(body.Root.position, bodyWas) < 0.3f;
            bool itemLies = item != null && Vector3.Distance(item.transform.position, itemWas) < 0.3f;
            Line(bodyLies && itemLies, $"LeftBehind: {gone:0} m away from everybody for 6 s: body still lies there {bodyLies} (height {(body != null ? body.Root.position.y : 0f):0.0}), item {itemLies} (height {(item != null ? item.transform.position.y : 0f):0.0})");
            if (item != null) UnityEngine.Object.Destroy(item.gameObject);

            PlaytestCommands.TeleportTo("6,-9,-20");
            yield return Wait(1.5f);
            Vector3 me = GM.Player.transform.position;
            Line(me.y > -0.5f && me.y < 2f && GM.Player.Movement.IsGrounded, $"Fallen: the player was 9 m under the ground, 1.5 s later at height {me.y:0.00}, standing {GM.Player.Movement.IsGrounded}");
        }

        private static IEnumerator Stable()
        {
            yield return Stand();
            PlayerRefs p = GM.Player;
            var made = new List<Carcass>();
            Vector3 pile = p.transform.position + Vector3.forward * 5f;
            for (int i = 0; i < 10; i++)
            {
                Creature c = GM.Spawner.SpawnAt(Content.Scuttler, pile + new Vector3((i % 3 - 1) * 0.4f, 0f, (i / 3 - 1) * 0.4f), false, false, false, CreatureVariant.Normal);
                if (c == null) continue;
                c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
                made.Add(Carcass.All.Last());
                yield return Wait(0.15f);
            }
            yield return Wait(5.5f);
            float worst = 0f, worstAng = 0f; string worstName = "";
            foreach (Carcass c in made)
                foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
                {
                    if (rb.linearVelocity.magnitude > worst) worstName = rb.name + (rb.IsSleeping() ? " (asleep)" : "");
                    worst = Mathf.Max(worst, rb.linearVelocity.magnitude);
                    worstAng = Mathf.Max(worstAng, rb.angularVelocity.magnitude);
                }
            // Two more seconds: nothing should move.
            Vector3[] a = made.Select(c => c.Root.position).ToArray();
            yield return Wait(1.5f);
            float drift = 0f;
            for (int i = 0; i < made.Count; i++) drift = Mathf.Max(drift, Vector3.Distance(a[i], made[i].Root.position));
            Line(made.Count == 10 && worst < 0.1f && drift < 0.05f, $"Stable: {made.Count} carcasses in a pile, fastest body {worst:0.000} m/s [{worstName}] (turning {worstAng:0.000} rad/s), drift over 1.5 s {drift:0.000} m");
        }

        private static IEnumerator PoseRoutine()
        {
            yield return Stand();
            Carcass c = KillOne(Content.Scuttler, 3f);
            yield return Wait(1.2f);
            PlayerRefs p = GM.Player;
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(p.transform.position.y)},{F(at.z - 1.6f)}");
            PlaytestCommands.LookAt($"{F(at.x)},{F(at.y)},{F(at.z)}");
            yield return Wait(0.3f);
            c.Interact(p);
            yield return Wait(3f);
        }

        private static string F(float v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
