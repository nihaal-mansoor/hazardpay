using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The Winch upgrade: a drum at the head of the bed that pulls a body from within 6 m of the tail, over the tail and in.
    /// The body stays real physics the whole way (it is given a velocity, never placed), so it can catch on things; after 8 s
    /// the winch gives up. Host or solo moves it; crewmates ask through <see cref="NetBuggy"/> and see the rope.
    /// Asked for at the tow hook (<see cref="BuggyHook"/>): hold E with empty hands and nothing on tow.
    /// </summary>
    public class BuggyWinch : MonoBehaviour
    {
        public const float Range = 6f, PullSeconds = 4f, GiveUpSeconds = 8f, HoldSeconds = 1.5f;

        private Buggy buggy;
        private GameObject drum;
        private LineRenderer rope;
        private readonly List<Vector3> path = new List<Vector3>(); // the body's middle, buggy-local
        private int leg;
        private float startedAt, speed;
        private Carcass pulling;

        public bool Installed => drum != null;
        public Carcass Pulling => pulling;
        /// <summary>How the last pull ended: "in", "gave up", "stopped" (tests).</summary>
        public string LastEnd { get; private set; } = "";
        /// <summary>Seconds the last pull took (tests).</summary>
        public float LastSeconds { get; private set; }

        private void Awake() => buggy = GetComponent<Buggy>();

        private void Update()
        {
            Fit();
            if (rope == null) return;
            Carcass shown = pulling;
            if (shown == null || shown.Root == null) { Destroy(rope.gameObject); rope = null; return; }
            rope.SetPosition(0, transform.TransformPoint(Drum + Vector3.up * 0.15f));
            rope.SetPosition(1, shown.Root.worldCenterOfMass);
        }

        private static readonly Vector3 Drum = new Vector3(0f, 1.35f, -0.74f);

        /// <summary>Fits (or, on a new run, removes) the drum to match what the crew owns.</summary>
        public void Fit()
        {
            bool want = GameManager.Instance != null && GameManager.Instance.Has(CrewUpgrade.Winch);
            if (want == Installed) return;
            if (!want) { DestroyImmediate(drum); drum = null; return; }
            using var surface = PropKit.Use(Surface.Painted);
            drum = new GameObject("WinchPlaceholderModel");
            drum.transform.SetParent(transform, false);
            var brass = new Color(0.79f, 0.6f, 0.2f);
            PropKit.Piece(drum.transform, LowPoly.Prism(8), Drum, new Vector3(0.2f, 0.5f, 0.2f), PropKit.Steel, new Vector3(0f, 0f, 90f));
            for (int side = -1; side <= 1; side += 2)
                PropKit.Block(drum.transform, Drum + new Vector3(side * 0.3f, -0.02f, 0f), new Vector3(0.06f, 0.26f, 0.24f), brass);
        }

        /// <summary>Parked: nobody at the wheel and standing still.</summary>
        private bool Parked => !buggy.HasDriver && buggy.Velocity.magnitude < 0.5f;

        private bool Loose(Carcass c) =>
            c != null && c.Root != null && !c.IsBoss && !c.Stowed && !c.IsCarried && !c.Cut && c.CutBy == NetCarryable.Nobody
            && buggy.Tow.Towed != c && (Sled.Instance == null || !Sled.Instance.OnDeck(c)) && !c.InHold
            && !buggy.Bed.Holds(c.Root.worldCenterOfMass);

        /// <summary>The nearest body the winch could reach, preferring one the bed has room for (null: none in reach).</summary>
        public Carcass Candidate()
        {
            Carcass best = null;
            float bestScore = float.MaxValue;
            Vector3 tail = buggy.Tow.HookWorld;
            foreach (Carcass c in Carcass.All)
            {
                if (!Loose(c)) continue;
                float d = Vector3.Distance(c.Root.worldCenterOfMass, tail);
                if (d > Range) continue;
                if (!RoomFor(c)) d += 100f;
                if (d >= bestScore) continue;
                bestScore = d;
                best = c;
            }
            return best;
        }

        /// <summary>Room in the bed, as this machine sees it (a crewmate's copy only counts bundles; the host has the last word).</summary>
        public bool RoomFor(Carcass c)
        {
            if (!Networking.Net.IsClientOnly) return buggy.Bed.HasRoomFor(c);
            int used = 0;
            foreach (Carcass o in Carcass.All)
                if (o != null && o.Root != null && buggy.Bed.Holds(o.transform.position)) used += o.Stowed ? 1 : o.IsLarge ? BuggyBed.LargeSlots : 0;
            return buggy.Bed.Capacity - used >= (c.IsLarge ? BuggyBed.LargeSlots : 1);
        }

        /// <summary>Why it can't pull this now, or null.</summary>
        public string Refusal(Carcass c)
        {
            if (!Installed) return "No winch fitted.";
            if (!Parked) return "Park it first.";
            if (buggy.Tow.Towed != null) return "The hook is already in use.";
            if (pulling != null) return "The winch is busy.";
            if (!Loose(c) || Vector3.Distance(c.Root.worldCenterOfMass, buggy.Tow.HookWorld) > Range + 0.5f) return "Nothing in reach of the winch.";
            if (!RoomFor(c)) return "No room in the bed.";
            return null;
        }

        /// <summary>Host or solo: start pulling. False (with the reason) if it can't.</summary>
        public bool Begin(Carcass c, out string reason)
        {
            reason = Refusal(c);
            if (reason == null && !c.HasAuthority) reason = "Someone else has hold of it.";
            if (reason != null) return false;
            var box = c.GetComponent<BoxCollider>();
            float half = box != null ? Mathf.Min(box.size.x, box.size.y, box.size.z) / 2f * c.transform.lossyScale.y : 0.4f;
            // Up, round behind the tail, over it (clear of the rails), and down into the middle of the bed.
            float over = 1.25f + (buggy.Bed.Raised ? BuggyPlaceholderModel.RailRaise : 0f) + half;
            Vector3 from = transform.InverseTransformPoint(c.Root.worldCenterOfMass);
            path.Clear();
            path.Add(new Vector3(from.x, over, from.z));
            if (from.z > -3.4f || Mathf.Abs(from.x) > 1f) path.Add(new Vector3(0f, over, -3.4f));
            path.Add(new Vector3(0f, over, -1.75f));
            path.Add(new Vector3(0f, 0.6f + half + 0.1f, -1.7f));
            float length = 0f;
            Vector3 at = from;
            foreach (Vector3 p in path) { length += Vector3.Distance(at, p); at = p; }
            speed = Mathf.Clamp(length / (PullSeconds - 0.5f), 1f, 3.5f);
            leg = 0;
            startedAt = Time.time;
            pulling = c;
            LastEnd = "";
            MakeRope();
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>()) rb.WakeUp();
            Sfx.PlayAt(Sfx.Door, buggy.Tow.HookWorld, 0.6f);
            if (buggy.Networked && Networking.Net.IsServer) buggy.Link.WinchRope(c);
            return true;
        }

        /// <summary>The rope on a crewmate's machine (null takes it away).</summary>
        public void ShowRope(Carcass c)
        {
            pulling = c;
            if (c != null) MakeRope();
        }

        private void MakeRope()
        {
            if (rope != null) return;
            var go = new GameObject("WinchRope") { hideFlags = HideFlags.DontSave };
            rope = go.AddComponent<LineRenderer>();
            rope.positionCount = 2;
            rope.startWidth = rope.endWidth = 0.04f;
            if (WorldPalette.Instance != null) rope.material = WorldPalette.Instance.Get(new Color(0.12f, 0.1f, 0.08f));
            rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void FixedUpdate()
        {
            if (pulling == null || Networking.Net.IsClientOnly) return;
            Carcass c = pulling;
            if (c != null && c.Stowed) { End("in", null); return; } // the bed strapped it down on the way
            // (its own weight rocks the buggy: only a driver or a real shove stops the pull)
            if (c == null || c.Root == null || c.IsCarried || c.Cut || !c.HasAuthority || c.Root.isKinematic || buggy.HasDriver || buggy.Velocity.magnitude > 2f || buggy.Tow.Towed == c)
            {
                End("stopped", null);
                return;
            }
            if (Time.time - startedAt > GiveUpSeconds) { End("gave up", "The winch gave up: it's caught."); return; }

            Vector3 com = c.Root.worldCenterOfMass;
            Vector3 goal = transform.TransformPoint(path[leg]);
            Vector3 to = goal - com;
            bool last = leg == path.Count - 1;
            // At the end a wide body comes to lie on the rails, a little above the goal: in the bed is in the bed.
            Vector3 local = transform.InverseTransformDirection(to);
            bool there = last && new Vector2(local.x, local.z).magnitude < 0.35f && local.y > -0.5f && buggy.Bed.Holds(com);
            if (there || to.magnitude < (last ? 0.3f : 0.35f))
            {
                if (last) { End("in", null); return; }
                leg++;
                return;
            }
            Vector3 v = to.normalized * Mathf.Min(speed, to.magnitude * 6f);
            // Lengthwise with the buggy, the right way up.
            Quaternion turn = transform.rotation * Quaternion.Inverse(c.Root.rotation);
            turn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            Vector3 spin = float.IsNaN(axis.x) || float.IsInfinity(axis.x) ? Vector3.zero : Vector3.ClampMagnitude(axis * (angle * Mathf.Deg2Rad * 3f), 3f);
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = v;
                rb.WakeUp();
            }
            c.Root.angularVelocity = spin;
        }

        private void End(string how, string toast)
        {
            LastEnd = how;
            LastSeconds = Time.time - startedAt;
            Carcass c = pulling;
            pulling = null;
            if (c != null && c.Root != null && c.HasAuthority)
                foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
                    if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            if (toast != null) { Hud.Toast(toast, 3f); NetGame.TellCrew(toast, 3f); }
            if (buggy.Networked && Networking.Net.IsServer) buggy.Link.WinchRope(null);
        }
    }
}
