using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace HazardPay.UI
{
    /// <summary>
    /// Opening a body on the table, about ten seconds: hold the mouse and draw the knife along the row of beads, the hide folds
    /// open, then grab each organ and pull it out. A steady pull brings it out whole. Pulling faster than its strands stretch
    /// strains them (they redden, the organ shakes, the ticking rises) until it tears: half price once, only fuel the second time.
    /// Every organ goes to the tray the moment it is out, so stopping halfway keeps those and leaves the rest in the body.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class CutView : MonoBehaviour
    {
        // The knife. Distances are for a seam of SeamDrawn metres and grow with the body.
        public const float NickDistance = 0.045f, SkinningNickDistance = 0.07f;
        private const float SeamDrawn = 0.75f, SeamSeconds = 2.2f, KnifeCatchUp = 1.5f, OffTheSeam = 0.13f, KnifeLift = 0.01f;
        private const float NickGrace = 0.3f, NextNick = 0.8f;      // seconds off the seam before something is nicked, and before the next
        private const float Assist = 0.3f, SkinningAssist = 0.5f;   // how much of the way back to the seam the knife helps itself
        private const int Beads = 17;

        // The pull.
        private const float PullShare = 0.3f;                       // of the screen's height: how far the mouse goes to bring one out
        private const float PullSpeed = 0.95f, SpringBack = 2.4f;   // shares of a pull per second
        private const float SlackLead = 0.32f, MostLead = 1.5f;     // how far the hand may run ahead of the organ for free, and at all
        private const float StrainGain = 2.6f, StrainEase = 1.3f, RarityStrain = 0.12f;
        private const int StrandCount = 5;
        private const float OpenSeconds = 0.55f, FlySeconds = 0.75f, FinishSeconds = 1.5f;
        private const int HintTimes = 3;
        private const string HintKey = "cut.hints";

        private static readonly Color StrandCalm = new Color(0.97f, 0.87f, 0.75f), StrandTense = new Color(0.95f, 0.13f, 0.08f);

        public static CutView Current { get; private set; }

        // Test hooks: cut without a mouse. An offset of 0 is a clean cut and steady pulls; one past NickDistance nicks and tears.
        [System.NonSerialized] public float? ScriptedOffset;
        /// <summary>Which side of the seam a scripted offset lies on.</summary>
        public float ScriptedSide = 1f;
        public float SpeedScale = 1f;
        /// <summary>Test hooks: stop the knife at this share of the seam (0-1); keep the finished cut on screen.</summary>
        public float PauseAt = -1f;
        public bool HoldReveal;

        public Carcass Carcass { get; private set; }
        /// <summary>Everything that was inside when the view opened (the body's own list shrinks as they come out).</summary>
        public List<OrganInstance> Organs { get; private set; }
        public bool SkinningKnife { get; private set; }
        public float NickLimit => (SkinningKnife ? SkinningNickDistance : NickDistance) * Mathf.Max(1f, length / SeamDrawn);
        public bool Done { get; private set; }
        public bool Cancelled { get; private set; }
        /// <summary>How often an organ tore.</summary>
        public int Slips { get; private set; }
        public float Length => length;
        public float Progress => progress;
        public Camera Cam => cam;
        public int VisibleDots { get { int n = 0; foreach (Transform b in beads) if (b != null) n++; return n; } }
        public int Marks => 2;
        public int Stroke => 0;
        public int Strokes => 1;
        /// <summary>The hide is open: from here on organs are pulled.</summary>
        public bool Pulling => phase == Phase.Pulling;
        /// <summary>The seam is cut through.</summary>
        public bool SeamDone => phase != Phase.Seam;
        /// <summary>An organ is on its way to the tray (which waits with drawing it).</summary>
        public bool Flying { get { foreach (Piece p in pieces) if (p.OutAt > 0f && p.Body != null) return true; return false; } }

        private enum Phase { Seam, Opening, Pulling, Finish }

        /// <summary>One thing in the body.</summary>
        private class Piece
        {
            public OrganInstance Organ;
            public Transform Body;
            public Vector3 Rest, Shown, FlyFrom, FlyTo;
            public Quaternion Turn;
            public float Radius, Pull, Strain, OutAt, Stretch;
            public Vector3 Way;
            public Transform[] Strands = new Transform[0];
            public Vector3[] Roots;
            public float[] Holds;                                    // the share of the pull at which each strand lets go
            public Material Tint;
        }

        private Phase phase;
        private CutWindow window;
        private Camera cam, mainCam;
        private Vector3 camBase;
        private Vector3[] seam;
        private float[] along;
        private float length, progress, speed, phaseTime, shake;
        private Transform knife, tip;
        private Material tipCalm, tipStray;
        private Vector3 knifeAt;
        private float offFor;
        private float scriptedReach, scriptedAt, scriptedDemand;
        private bool scriptedTorn;
        private readonly List<Transform> beads = new List<Transform>();
        private readonly List<float> beadAt = new List<float>();
        private Mesh slit;
        private readonly HashSet<OrganInstance> nicked = new HashSet<OrganInstance>();
        private bool untold;                                         // the host doesn't know yet what happened here (a crewmate's cut)
        private readonly List<Piece> pieces = new List<Piece>();
        private Piece held, hovered;
        private Vector2 grabbedAt;
        private float tick;
        private int outs;
        private CutTally tally;
        private AudioSource voice;
        private bool closed;

        public static CutView Begin(Carcass carcass)
        {
            if (Current != null || carcass == null || carcass.Cut) return null;
            var v = new GameObject("CutView").AddComponent<CutView>();
            v.Setup(carcass);
            return v;
        }

        private void Setup(Carcass carcass)
        {
            Current = this;
            Carcass = carcass;
            Organs = new List<OrganInstance>(carcass.Organs);
            SkinningKnife = GameManager.Instance != null && GameManager.Instance.Has(CrewUpgrade.SkinningKnife);
            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 0f;
            voice.playOnAwake = false;

            Transform old = carcass.transform.Find(SlitName);
            if (old != null) { old.SetParent(null); Destroy(old.gameObject); } // before the body's meshes are read
            window = new CutWindow(carcass, transform);
            const int steps = 40;
            seam = new Vector3[steps + 1];
            along = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                seam[i] = window.SeamPoint(i / (float)steps);
                if (i > 0) along[i] = along[i - 1] + Flat(seam[i] - seam[i - 1]).magnitude;
            }
            length = along[steps];
            speed = length / SeamSeconds;

            BuildCamera();
            tally = new CutTally();
            UIState.OverlayOpen = true;
            if (carcass.Opened) { progress = length; StartOpening(); }
            else
            {
                BuildSeam();
                BuildKnife();
                knifeAt = PointAt(0f) + Vector3.up * KnifeLift;
                Hint("Hold the left mouse button and draw the knife along the beads.");
            }
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private static void Hint(string line)
        {
            if (PlayerPrefs.GetInt(HintKey, 0) < HintTimes) Hud.Toast(line, 6f);
        }

        private void Say(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume * Settings.EffectsVolume);
        }

        // ---------- the seam ----------

        /// <summary>The world point at <paramref name="s"/> metres along the seam.</summary>
        public Vector3 PointAt(float s)
        {
            s = Mathf.Clamp(s, 0f, length);
            for (int i = 1; i < seam.Length; i++)
                if (s <= along[i] || i == seam.Length - 1) return Vector3.Lerp(seam[i - 1], seam[i], Mathf.InverseLerp(along[i - 1], along[i], s));
            return seam[seam.Length - 1];
        }

        private Vector3 WayAt(float s)
        {
            Vector3 d = PointAt(Mathf.Min(length, s + 0.02f)) - PointAt(Mathf.Max(0f, s - 0.02f));
            return d.sqrMagnitude > 1e-8f ? d.normalized : window.Axis;
        }

        /// <summary>Horizontal distance from <paramref name="p"/> to the seam, and how far along it the nearest point is.</summary>
        public float Nearest(Vector3 p, out float s)
        {
            float best = float.MaxValue;
            s = 0f;
            for (int i = 1; i < seam.Length; i++)
            {
                Vector3 a = Flat(seam[i - 1]), d = Flat(seam[i]) - a;
                float t = Mathf.Clamp01(Vector3.Dot(Flat(p) - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude)), dist = (Flat(p) - (a + d * t)).magnitude;
                if (dist < best) { best = dist; s = Mathf.Lerp(along[i - 1], along[i], t); }
            }
            return best;
        }

        private void BuildSeam()
        {
            WorldPalette pal = WorldPalette.Instance;
            Material bead = pal.Get(new Color(1f, 0.95f, 0.69f), true, 1.3f), end = pal.Get(new Color(1f, 0.76f, 0.24f), true, 1.5f), under = pal.Get(new Color(0.2f, 0.09f, 0.16f), Surface.Clean);
            Mesh ball = LowPoly.Blob(8, 4);
            float k = window.Unit;
            for (int i = 0; i < Beads; i++)
            {
                float s = length * i / (Beads - 1);
                bool mark = i == 0 || i == Beads - 1;
                Vector3 size = (mark ? new Vector3(0.044f, 0.016f, 0.044f) : new Vector3(0.02f, 0.013f, 0.034f)) * k;
                var root = new GameObject("CutBead").transform;
                root.SetParent(transform, false);
                root.SetPositionAndRotation(PointAt(s), Quaternion.LookRotation(WayAt(s), Vector3.up));
                PropKit.Piece(root, ball, Vector3.up * 0.002f * k, new Vector3(size.x * 1.5f, size.y * 0.8f, size.z * 1.3f), Color.white).GetComponent<Renderer>().sharedMaterial = under; // reads on a pale hide too
                PropKit.Piece(root, ball, Vector3.up * 0.007f * k, size, Color.white).GetComponent<Renderer>().sharedMaterial = mark ? end : bead;
                beads.Add(root);
                beadAt.Add(s);
            }
            slit = new Mesh { name = "CutSlit" };
            NewSlit(transform);
        }

        private const string SlitName = "CutSlit";

        private GameObject NewSlit(Transform parent)
        {
            var go = new GameObject(SlitName);
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = slit;
            go.AddComponent<MeshRenderer>().sharedMaterial = OrganShapes.MaterialFor(Color.white);
            return go;
        }

        /// <summary>The crew's own knife, held low with its tip in the seam (the Skinning Knife's blade is teal).</summary>
        private void BuildKnife()
        {
            WorldPalette pal = WorldPalette.Instance;
            float k = Mathf.Clamp(window.Unit, 0.8f, 1.6f) * 0.75f;
            const float reach = 0.335f;
            knife = new GameObject("CutKnife").transform;
            knife.SetParent(transform, false);
            var blade = new GameObject("Blade").transform;
            blade.SetParent(knife, false);
            blade.localRotation = Quaternion.Euler(38f, 0f, 0f);
            blade.localPosition = blade.localRotation * Vector3.back * reach * k;
            blade.localScale = Vector3.one * k;
            Color steel = SkinningKnife ? new Color(0.35f, 0.85f, 0.78f) : new Color(0.8f, 0.82f, 0.86f);
            Transform model = Models.Attach("severance", blade, new Vector3(0f, -0.012f, 0f), Vector3.zero);
            if (model != null && SkinningKnife)
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = ModelHide.Living(new Color(0.55f, 1f, 0.95f));
            if (model == null)
            {
                PropKit.Block(blade, new Vector3(0f, 0f, 0.2f), new Vector3(0.008f, 0.04f, 0.27f), steel);
                PropKit.Block(blade, new Vector3(0f, 0f, 0f), new Vector3(0.03f, 0.036f, 0.12f), new Color(0.36f, 0.23f, 0.14f));
            }
            tipCalm = pal.Get(SkinningKnife ? new Color(0.35f, 0.95f, 0.85f) : new Color(1f, 0.97f, 0.88f), true, 1.4f);
            tipStray = pal.Get(new Color(0.95f, 0.15f, 0.1f), true, 1.8f);
            tip = PropKit.Piece(knife, LowPoly.Blob(8, 4), Vector3.zero, Vector3.one * 0.018f * window.Unit, Color.white).transform;
            foreach (Renderer r in knife.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- the camera ----------

        private void BuildCamera()
        {
            mainCam = Camera.main;
            float aspect = Mathf.Max(1.2f, (float)Screen.width / Mathf.Max(1, Screen.height));
            Vector3 axis = window.Axis, look = window.Middle;
            float wide = window.HalfLong * 4.2f;
            CutTable table = CutTable.Instance;
            if (table != null && table.IsOn(Carcass))
            {
                // Far enough back that the tray at the end of the table is in the picture.
                look += axis * (Mathf.Sign(Vector3.Dot(table.TrayPlace(0) - look, axis)) * 0.1f);
                wide = Mathf.Max(wide, 1.7f);
            }
            // Tilted a little toward the belly side, and never above the ceiling.
            Vector3 up = Vector3.Cross(axis, Vector3.up), away = (Vector3.up - up * 0.32f).normalized;
            float d = Mathf.Clamp(wide * 0.8f, 1f, 3.2f);
            foreach (RaycastHit hit in Physics.RaycastAll(look, away, d + 0.2f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<Carcass>() != Carcass && hit.collider.GetComponentInParent<Player.PlayerRefs>() == null)
                    d = Mathf.Min(d, Mathf.Max(0.6f, hit.distance - 0.2f));
            var go = new GameObject("CutCamera");
            go.transform.SetParent(transform, true);
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(wide / (2f * d * aspect)) * Mathf.Rad2Deg, 26f, 80f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.depth = mainCam != null ? mainCam.depth + 5f : 10f;
            cam.allowHDR = true;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camBase = look + away * d;
            // Screen-right runs along the body; the player's own view is switched off while this one is up.
            go.transform.SetPositionAndRotation(camBase, Quaternion.LookRotation(-away, up));
            var lamp = new GameObject("CutLamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, true);
            lamp.transform.position = window.Middle + Vector3.up * Mathf.Min(0.9f, d) - axis * 0.3f + up * 0.15f;
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.93f, 0.8f);
            lamp.range = 3.5f + window.HalfLong;
            lamp.intensity = 1.25f;
            if (mainCam != null) mainCam.enabled = false;
        }

        private Vector3? MouseOnSkin()
        {
            if (Mouse.current == null || cam == null) return null;
            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            var plane = new Plane(Vector3.up, PointAt(progress)); // level with the skin where the knife is
            return plane.Raycast(ray, out float e) ? ray.GetPoint(e) : (Vector3?)null;
        }

        // ---------- every frame ----------

        private void Update()
        {
            if (closed) return;
            if (Carcass == null) { Close(true); return; }
            Hud.UseEscape(); // Esc stops the cut; the pause menu must not open
            GameManager gm = GameManager.Instance;
            bool dead = gm != null && gm.Player != null && !gm.Player.Health.IsAlive;
            bool stop = Keys.Down(GameKey.Interact);
            if (stop && gm != null && gm.Player != null && gm.Player.Interactor != null) gm.Player.Interactor.WaitForRelease(); // or the same press lifts the body off
            if (dead || stop || Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Leave(); return; }

            float dt = Time.deltaTime;
            phaseTime += dt * SpeedScale;
            shake = Mathf.Max(0f, shake - dt);
            cam.transform.position = camBase + (shake > 0f ? Random.insideUnitSphere * (shake * 0.05f) : Vector3.zero);

            switch (phase)
            {
                case Phase.Seam: SeamStep(dt); break;
                case Phase.Opening:
                    float t = Mathf.Clamp01(phaseTime / OpenSeconds);
                    window.Fold(1f - (1f - t) * (1f - t) * (1f - t) + Mathf.Sin(t * Mathf.PI) * 0.06f); // quick, with a little spring at the end
                    if (t >= 1f) { window.Fold(1f); Enter(pieces.Count > 0 ? Phase.Pulling : Phase.Finish); }
                    break;
                case Phase.Pulling: PullStep(dt * SpeedScale); break;
                case Phase.Finish:
                    if (HoldReveal) phaseTime = Mathf.Min(phaseTime, FinishSeconds * 0.5f);
                    if (phaseTime >= FinishSeconds && !Flying) { Close(false); return; }
                    break;
            }
            foreach (Piece p in pieces) Draw(p, dt);
        }

        private void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
            if (next == Phase.Pulling) Hint("Grab an organ and pull it out slowly. Ease off when its strands turn red.");
            if (next == Phase.Finish && Organs.Count == 0) Hud.Toast("There is nothing left inside.", 3f);
        }

        private void SeamStep(float dt)
        {
            bool drawn;
            Vector3? target;
            float pace = speed * SpeedScale;
            if (ScriptedOffset.HasValue)
            {
                // Aiming a fixed distance ahead, a knife held to the side can come to rest; so the aim runs on while the cut stands still.
                if (scriptedReach == 0f || progress > scriptedAt) scriptedReach = Mathf.Max(0.06f, scriptedReach - (progress - scriptedAt));
                else if (PauseAt < 0f || progress < PauseAt * length) scriptedReach = Mathf.Min(0.3f, scriptedReach + pace * dt);
                scriptedAt = progress;
                float lead = Mathf.Min(length, progress + scriptedReach);
                target = PointAt(lead) + Vector3.Cross(Vector3.up, WayAt(lead)).normalized * (ScriptedOffset.Value * ScriptedSide);
                drawn = true;
            }
            else
            {
                target = MouseOnSkin();
                drawn = Mouse.current != null && Mouse.current.leftButton.isPressed;
            }
            if (PauseAt >= 0f && progress >= PauseAt * length) drawn = false;

            float off = 0f;
            if (drawn && target.HasValue)
            {
                Vector3 goal = target.Value;
                float far = Nearest(goal, out float near);
                if (!ScriptedOffset.HasValue && far < OffTheSeam * window.Unit) goal = Vector3.Lerp(goal, PointAt(near), SkinningKnife ? SkinningAssist : Assist);
                Vector3 next = Vector3.MoveTowards(Flat(knifeAt), Flat(goal), pace * KnifeCatchUp * dt);
                off = Nearest(next, out float s);
                knifeAt = new Vector3(next.x, Mathf.MoveTowards(knifeAt.y, PointAt(s).y + KnifeLift, dt), next.z);
                if (off < OffTheSeam * window.Unit) Advance(Mathf.MoveTowards(progress, Mathf.Max(progress, s), pace * dt));
                offFor = off > NickLimit ? offFor + dt * SpeedScale : 0f;
                if (offFor > NickGrace)
                {
                    offFor = NickGrace - NextNick;
                    Nick(s / length);
                }
            }
            else offFor = 0f;

            knife.SetPositionAndRotation(knifeAt + Vector3.up * (drawn ? 0f : 0.02f), Quaternion.LookRotation(Flat(WayAt(progress))));
            tip.GetComponent<Renderer>().sharedMaterial = drawn && off > NickLimit ? tipStray : tipCalm;
            if (beads[0] != null && progress <= 0f) beads[0].localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(Time.time * 6f)); // start here
            if (progress >= length - 0.02f * window.Unit)
            {
                Advance(length);
                StartOpening();
            }
        }

        private void Advance(float to)
        {
            if (to <= progress) return;
            progress = to;
            window.Slit(slit, progress / length);
            for (int i = 0; i < beads.Count; i++)
            {
                if (beads[i] == null || beadAt[i] > progress) continue;
                Particles.Burst(Puff.Sparks, beads[i].position + Vector3.up * 0.01f, Vector3.up, 2, new Color(1f, 0.9f, 0.55f), 0.35f);
                Say(Sfx.UiTick, 0.6f, 0.8f + 0.6f * i / beads.Count);
                Destroy(beads[i].gameObject);
                beads[i] = null;
            }
        }

        /// <summary>The knife wandered: what lies under it there is damaged, never worse than that.</summary>
        private void Nick(float share)
        {
            shake = 0.2f;
            Say(Sfx.Grab, 0.45f);
            OrganInstance nearest = null;
            float best = float.MaxValue;
            foreach (OrganInstance o in Organs)
            {
                if (o.Def.IsFind || o.Condition != OrganCondition.Intact) continue;
                float d = Mathf.Abs(o.Pos - share);
                if (d < best) { best = d; nearest = o; }
            }
            if (nearest == null) return;
            Damage(nearest, OrganCondition.Nicked);
            Hud.Toast($"The knife slipped: {nearest.Def.DisplayName} is worth half now.", 3f);
        }

        private void Damage(OrganInstance o, OrganCondition to)
        {
            nicked.Add(o);
            Core.Organs.SetCondition(o, to);
            untold = true;
        }

        // ---------- the organs ----------

        private void StartOpening()
        {
            foreach (Transform b in beads) if (b != null) Destroy(b.gameObject);
            beads.Clear();
            if (knife != null) Destroy(knife.gameObject);
            Transform line = transform.Find(SlitName);
            if (line != null) Destroy(line.gameObject);
            if (!Carcass.Opened) { Carcass.Opened = true; untold = true; }
            window.Open();
            LayOrgans();
            phase = Phase.Opening;
            phaseTime = 0f;
            Say(Sfx.Harvest, 0.8f);
        }

        private void LayOrgans()
        {
            var order = new List<OrganInstance>(Organs);
            order.Sort((a, b) => a.Pos.CompareTo(b.Pos));
            int n = order.Count;
            for (int i = 0; i < n; i++)
            {
                OrganInstance o = order[i];
                float u = n == 1 ? 0f : Mathf.Lerp(-0.68f, 0.68f, i / (n - 1f)), t = n < 3 ? 0f : i % 2 == 0 ? -0.2f : 0.24f;
                float room = window.HalfLong * 1.5f / Mathf.Max(2.6f, n);
                float r = Mathf.Min(window.HalfWide * 0.5f, room * 0.64f) * (0.9f + 0.05f * (int)o.Def.Rarity) * Mathf.Lerp(0.9f, 1.12f, Mathf.InverseLerp(0.7f, 1.4f, o.Size));
                if (o.Def.IsFind) r *= 0.75f;
                Vector3 floor = window.Floor(u, t);
                var p = new Piece { Organ = o, Radius = r, Rest = floor + Vector3.up * r * 0.72f, Way = cam.transform.up };
                p.Shown = p.Rest;
                p.Turn = Quaternion.LookRotation(-window.Belly, Vector3.up) * Quaternion.Euler(0f, (i * 47) % 50 - 25f, 0f);
                p.Body = OrganShapes.Build(o, transform, p.Rest, r);
                p.Body.rotation = p.Turn;
                if (!o.Def.IsFind) Tie(p, u, t, i);
                if (o.Def.Rarity >= Rarity.Uncommon && !o.Def.IsFind && o.Condition != OrganCondition.Burst)
                {
                    var glow = new GameObject("Glow").AddComponent<Light>();
                    glow.transform.SetParent(p.Body, false);
                    glow.transform.localPosition = Vector3.up * 1.6f;
                    glow.type = LightType.Point;
                    glow.color = o.Def.Colour;
                    glow.range = r * 7f;
                    glow.intensity = 0.35f + (int)o.Def.Rarity * 0.3f;
                }
                pieces.Add(p);
            }
        }

        /// <summary>The strands that hold an organ, spread round it.</summary>
        private void Tie(Piece p, float u, float t, int seed)
        {
            p.Tint = new Material(WorldPalette.Instance.Get(StrandCalm, Surface.Clean)) { name = "CutStrand" };
            p.Strands = new Transform[StrandCount];
            p.Roots = new Vector3[StrandCount];
            p.Holds = new float[StrandCount];
            for (int i = 0; i < StrandCount; i++)
            {
                float a = (i + 0.3f * (seed % 3)) * Mathf.PI * 2f / StrandCount;
                float du = Mathf.Cos(a) * p.Radius * 1.25f / window.HalfLong, dt = Mathf.Sin(a) * p.Radius * 1.25f / window.HalfWide;
                p.Roots[i] = window.Floor(Mathf.Clamp(u + du, -0.93f, 0.93f), Mathf.Clamp(t + dt, -0.9f, 0.9f));
                p.Holds[i] = Mathf.Lerp(0.34f, 0.97f, ((i * 2 + seed) % StrandCount) / (StrandCount - 1f));
                p.Strands[i] = PropKit.Piece(transform, LowPoly.Limb(6, 0.75f), Vector3.zero, Vector3.one, Color.white).transform;
                p.Strands[i].GetComponent<Renderer>().sharedMaterial = p.Tint;
            }
        }

        /// <summary>Whether pulling too hard can still hurt it. A boss's heart is promised: it is never worse than damaged.</summary>
        private bool Tears(Piece p)
        {
            OrganInstance o = p.Organ;
            if (o.Def.IsFind || o.Condition == OrganCondition.Burst) return false;
            return !(CutTable.Promised(Carcass, o) && o.Condition == OrganCondition.Nicked);
        }

        private void PullStep(float dt)
        {
            float demand = 0f;
            if (ScriptedOffset.HasValue)
            {
                if (held == null) { held = pieces.Find(p => p.OutAt <= 0f); scriptedDemand = 0f; }
                if (held != null && !scriptedTorn && ScriptedOffset.Value > NickDistance && Tears(held)) { scriptedTorn = true; Tear(held); return; }
                scriptedDemand += PullSpeed * dt;
                demand = Mathf.Min(1.05f, scriptedDemand);
            }
            else demand = Hand();

            foreach (Piece p in pieces)
            {
                if (p.OutAt > 0f) continue;
                if (p != held)
                {
                    p.Pull = Mathf.MoveTowards(p.Pull, 0f, SpringBack * dt);
                    p.Strain = Mathf.MoveTowards(p.Strain, 0f, StrainEase * 2f * dt);
                    continue;
                }
                float before = p.Pull;
                p.Pull = Mathf.MoveTowards(p.Pull, demand, PullSpeed * (p.Strands.Length == 0 ? 2f : 1f) * dt);
                float lead = demand - p.Pull - SlackLead;
                if (Tears(p))
                    p.Strain = Mathf.Clamp01(lead > 0f ? p.Strain + lead * StrainGain * (1f + RarityStrain * (int)p.Organ.Def.Rarity) * dt : p.Strain - StrainEase * dt);
                for (int i = 0; i < p.Strands.Length; i++)
                    if (p.Strands[i] != null && p.Pull >= p.Holds[i]) Snap(p, i);
                Tick(p, p.Pull - before, dt);
            }
            if (held == null) return;
            if (held.Strain >= 1f) Tear(held);
            else if (held.Pull >= 1f) Out(held);
        }

        /// <summary>The mouse: what it holds or points at, and how far it wants the organ to be (1 = out).</summary>
        private float Hand()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return 0f;
            Vector2 at = mouse.position.ReadValue();
            if (!mouse.leftButton.isPressed) held = null;
            if (held == null)
            {
                hovered = Under(at);
                if (!mouse.leftButton.wasPressedThisFrame || hovered == null) return 0f;
                held = hovered;
                grabbedAt = at;
                Say(Sfx.Pickup, 0.3f, 0.7f);
            }
            Vector2 drag = at - grabbedAt;
            if (drag.magnitude > 6f) held.Way = Vector3.Slerp(held.Way, (cam.transform.right * drag.x + cam.transform.up * drag.y).normalized, 10f * Time.deltaTime);
            return Mathf.Min(MostLead, drag.magnitude / (Screen.height * PullShare));
        }

        private Piece Under(Vector2 at)
        {
            Piece best = null;
            float least = 1f;
            foreach (Piece p in pieces)
            {
                if (p.OutAt > 0f) continue;
                Vector2 on = cam.WorldToScreenPoint(p.Shown), edge = cam.WorldToScreenPoint(p.Shown + cam.transform.right * p.Radius);
                float d = (at - on).magnitude / Mathf.Max((edge - on).magnitude * 1.6f, Screen.height * 0.045f);
                if (d < least) { least = d; best = p; }
            }
            return best;
        }

        /// <summary>The ticking of the strands: faster and higher the closer they are to tearing.</summary>
        private void Tick(Piece p, float moved, float dt)
        {
            if (moved < 0.0005f && p.Strain < 0.05f) return;
            tick -= dt;
            if (tick > 0f) return;
            tick = Mathf.Lerp(0.13f, 0.04f, p.Strain);
            Say(Sfx.UiTick, 0.25f + 0.65f * p.Strain, 0.75f + 0.35f * p.Pull + 1.1f * p.Strain);
        }

        private void Snap(Piece p, int i)
        {
            Vector3 middle = Vector3.Lerp(p.Roots[i], p.Shown, 0.6f);
            Destroy(p.Strands[i].gameObject);
            p.Strands[i] = null;
            p.Stretch = 1f;
            Particles.Burst(Puff.Sparks, middle, Vector3.up, 2, StrandCalm, 0.3f);
            Say(Sfx.Hit, 0.3f, 0.8f + 0.5f * p.Pull);
        }

        private void Tear(Piece p)
        {
            Slips++;
            bool again = p.Organ.Condition == OrganCondition.Nicked;
            Damage(p.Organ, again ? OrganCondition.Burst : OrganCondition.Nicked);
            OrganShapes.Dress(p.Body, p.Organ);
            p.Strain = 0f;
            p.Stretch = 1f;
            held = null;
            shake = 0.35f;
            Say(Sfx.Weak, 0.6f, 0.8f);
            Hud.Toast(again ? $"Torn again: {p.Organ.Def.DisplayName} is only good for fuel now." : $"Too fast! {p.Organ.Def.DisplayName} tore: half price now.", 3.5f);
        }

        /// <summary>It is out: onto the tray at once, whatever happens next.</summary>
        private void Out(Piece p)
        {
            OrganInstance o = p.Organ;
            held = null;
            for (int i = 0; i < p.Strands.Length; i++) if (p.Strands[i] != null) Snap(p, i);
            p.OutAt = Time.time;
            p.FlyFrom = p.Shown;
            if (Networking.Net.IsClientOnly)
            {
                Tell(o);
                Carcass.TakeOut(o);
            }
            else
            {
                Carcass.TakeOut(o);
                ShipStock.Add(o);
                CutTable.BroadcastReveal(new List<OrganInstance> { o }, p.Shown, Networking.Net.LocalId);
            }
            CutTable table = CutTable.Instance;
            p.FlyTo = table != null && table.IsOn(Carcass) ? table.TrayPlace(Networking.Net.IsClientOnly ? ShipStock.Count + outs : ShipStock.Count - 1)
                : cam.ViewportToWorldPoint(new Vector3(1.1f, 0.35f, Vector3.Distance(camBase, p.Shown) * 0.8f));
            outs++;
            tally.Add(o);
            Celebrate(o, p.Shown);
            if (pieces.TrueForAll(q => q.OutAt > 0f)) Enter(Phase.Finish);
        }

        private void Celebrate(OrganInstance o, Vector3 at)
        {
            int rarity = o.Def.IsFind ? 1 : (int)o.Def.Rarity;
            bool good = o.Condition != OrganCondition.Burst;
            Say(Sfx.Pickup, 0.8f, 1f + 0.1f * outs);
            Particles.Burst(Puff.Sparks, at, Vector3.up, good ? 5 + rarity * 5 : 2, OrganShapes.Tone(o.Def), 0.6f + 0.15f * rarity);
            if (o.Def.IsFind || !good) return;
            if (o.Def.Rarity == Rarity.Legendary)
            {
                Hud.Announce($"LEGENDARY: {o.Def.DisplayName}" + o.ConditionNote, 5f);
                shake = 0.5f;
                Say(Sfx.PaChime, 0.9f);
            }
            else if (o.Def.Rarity >= Rarity.Uncommon) Say(Sfx.Rare, 0.35f + 0.12f * rarity, 0.85f + 0.08f * rarity);
        }

        private void Draw(Piece p, float dt)
        {
            if (p.Body == null) return;
            p.Stretch = Mathf.MoveTowards(p.Stretch, 0f, dt * 4f);
            float swell = 1f + 0.12f * Mathf.Sin(p.Stretch * Mathf.PI) + (p == hovered && held == null && phase == Phase.Pulling ? 0.07f : 0f);
            if (p.OutAt > 0f)
            {
                float t = (Time.time - p.OutAt) / FlySeconds;
                if (t >= 1f) { Destroy(p.Body.gameObject); p.Body = null; return; }
                float ease = t * t * (3f - 2f * t);
                Vector3 toward = (camBase - p.FlyFrom) * 0.22f; // it comes up to your eyes on its way
                p.Body.position = Vector3.Lerp(p.FlyFrom, p.FlyTo, ease) + toward * Mathf.Sin(t * Mathf.PI);
                p.Body.rotation = p.Turn * Quaternion.Euler(0f, 220f * ease, 0f);
                p.Body.localScale = Vector3.one * Mathf.Lerp(p.Radius, CutTable.TrayRadius, ease);
                return;
            }
            float reach = window.HalfWide * 1.35f;
            Vector3 lift = (camBase - p.Rest).normalized;
            p.Shown = p.Rest + (p.Way * 0.75f + lift * 0.65f) * (reach * p.Pull);
            Vector3 tremble = p.Strain > 0.15f ? Random.insideUnitSphere * (p.Radius * 0.16f * p.Strain) : Vector3.zero;
            p.Body.position = p.Shown + tremble;
            p.Body.rotation = Quaternion.AngleAxis(-24f * p.Pull, Vector3.Cross(p.Way, lift)) * p.Turn;
            p.Body.localScale = Vector3.one * (p.Radius * swell);
            if (p.Tint != null) p.Tint.SetColor("_BaseColor", Color.Lerp(StrandCalm, StrandTense, Mathf.SmoothStep(0f, 1f, p.Strain * 1.4f)));
            for (int i = 0; i < p.Strands.Length; i++)
            {
                if (p.Strands[i] == null) continue;
                Vector3 root = p.Roots[i], end = Vector3.MoveTowards(p.Shown + tremble - lift * p.Radius * 0.3f, root, p.Radius * 0.45f), way = end - root;
                float now = Mathf.Max(0.004f, way.magnitude), thin = p.Radius * 0.2f / Mathf.Sqrt(1f + now / p.Radius); // stretched is thinner
                p.Strands[i].SetPositionAndRotation(root, Quaternion.FromToRotation(Vector3.up, way));
                p.Strands[i].localScale = new Vector3(thin, now, thin);
            }
        }

        // ---------- what the others hear ----------

        /// <summary>Which organs were damaged here, as bits in the order of <see cref="Organs"/>.</summary>
        public int NickedMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < Organs.Count && i < 31; i++) if (nicked.Contains(Organs[i])) mask |= 1 << i;
                return mask;
            }
        }

        private ulong NetId
        {
            get
            {
                var obj = Carcass != null ? Carcass.GetComponent<Unity.Netcode.NetworkObject>() : null;
                return obj != null && obj.IsSpawned ? obj.NetworkObjectId : ulong.MaxValue;
            }
        }

        /// <summary>A crewmate's cut: tells the host the damage so far and which organ came out (null = none).</summary>
        private void Tell(OrganInstance cameOut)
        {
            untold = false;
            if (Networking.Net.IsClientOnly && NetId != ulong.MaxValue)
                Networking.NetGame.Instance?.CutResultRpc(NetId, CutTable.Pack(Carcass.Organs, cameOut, Carcass.Opened), false);
        }

        // ---------- ending ----------

        /// <summary>Stops: what is out stays out, what is inside stays in the body and can be taken later.</summary>
        private void Leave()
        {
            bool finished = phase != Phase.Seam && pieces.TrueForAll(p => p.OutAt > 0f);
            Close(!finished);
        }

        /// <summary>The ship takes off or lands: the same as stopping.</summary>
        public void EndNow()
        {
            if (!closed) Leave();
        }

        private void Close(bool cancelled)
        {
            if (closed) return;
            closed = true;
            Cancelled = cancelled;
            Done = !cancelled;
            if (!cancelled) PlayerPrefs.SetInt(HintKey, PlayerPrefs.GetInt(HintKey, 0) + 1);
            Release();
            if (Networking.Net.IsClientOnly)
            {
                if (untold || !cancelled && Organs.Count == 0) Tell(null);
                if (!cancelled && Carcass != null) HuntRecords.NoteCut(Carcass.SpeciesId, Organs); // your own Field Guide
                if (NetId != ulong.MaxValue) Networking.NetGame.Instance?.CutClosedRpc(NetId, cancelled); // the host clears the body away
            }
            else if (!cancelled && Carcass != null)
            {
                Carcass.Cut = true;
                ShipStock.NoteCut(Carcass.SpeciesId, Carcass.Taken);
                CutTable.Remains(Carcass);
            }
            else if (Carcass != null) Carcass.CutBy = Networking.NetCarryable.Nobody;
            if (cancelled && Carcass != null && Carcass.Opened)
            {
                // The hide is folded back over; the line shows where it was opened.
                slit = window.Slit(new Mesh { name = "CutSlit" }, 1f);
                NewSlit(Carcass.transform);
            }
            Destroy(gameObject);
        }

        /// <summary>Gives the view, the keys and the body's skin back.</summary>
        private void Release()
        {
            if (mainCam != null) mainCam.enabled = true;
            if (cam != null) cam.enabled = false;
            UIState.OverlayOpen = false;
            if (Current == this) Current = null;
            window?.CloseUp();
            tally?.Remove();
            if (slit != null) Destroy(slit);
            foreach (Piece p in pieces) if (p.Tint != null) Destroy(p.Tint);
        }

        private void OnDestroy()
        {
            if (closed) return; // the view was given back then, and somebody else may be using it by now
            closed = true;
            Release();
        }
    }
}
