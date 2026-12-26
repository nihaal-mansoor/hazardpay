using System;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace HazardPay.Core
{
    /// <summary>
    /// The landing and launch moments, seen from outside. Landing (about 5 s): the Due Diligence drops out of the haze
    /// on its engines, brakes hard, thumps down in a ring of dust, and the door opens. Launch (about 4 s): door shut,
    /// engines light, the ship lifts and climbs away into the fog. Any key skips.
    /// The ship (with everyone inside) is moved for the shot and put back exactly; the player's camera and controls are
    /// off meanwhile. Each machine plays its own (it's called from GameManager.LandLocal / LaunchLocal).
    /// </summary>
    public class ShipCinematic : MonoBehaviour
    {
        public static bool Playing { get; private set; }
        public static ShipCinematic Instance { get; private set; }

        private enum Kind { Landing, Launch }

        private Kind kind;
        private float start, duration;
        private Action onDone;
        private Transform ship;
        private Vector3 rest;
        private Quaternion restRot;
        private Vector3 eyeLocal;      // the camera spot, in the ship's rest frame (chosen clear of the hills)
        private Camera cam;
        private Camera playerCam;
        private Behaviour[] paused;
        private ParticleSystem[] exhaust;
        private AudioSource engine;
        private bool touched;
        private float shake;

        private void Awake() => Instance = this;

        /// <summary>Ends a playing cinematic now (test commands that land and immediately do things).</summary>
        public static void Skip()
        {
            if (Playing && Instance != null) Instance.End();
        }

        /// <summary>Plays the landing; <paramref name="done"/> runs when it ends (or right away if it can't play).</summary>
        public static void PlayLanding(Action done) => Play(Kind.Landing, 5.2f, done);

        public static void PlayLaunch(Action done) => Play(Kind.Launch, 4.2f, done);

        private static void Play(Kind kind, float duration, Action done)
        {
            GameManager gm = GameManager.Instance;
            if (Instance == null || gm == null || gm.Ship == null || gm.Player == null || Playing)
            {
                done?.Invoke();
                return;
            }
            Instance.Begin(kind, duration, done);
        }

        private void Begin(Kind k, float length, Action done)
        {
            GameManager gm = GameManager.Instance;
            kind = k;
            duration = length;
            onDone = done;
            start = Time.time;
            touched = false;
            ship = gm.Ship.transform;
            rest = ship.position;
            restRot = ship.rotation; // the ship stands turned 180 degrees (its ramp faces the world)
            eyeLocal = PickEye();
            Playing = true;

            // The player sits it out: no camera, no input, and the controller off so the moving floor can't push them.
            PlayerRefs p = gm.Player;
            playerCam = p.Camera;
            paused = new Behaviour[] { p.Movement, p.Look, p.Interactor, p.GetComponent<WeaponController>() };
            foreach (Behaviour b in paused) if (b != null) b.enabled = false;
            p.GetComponent<CharacterController>().enabled = false;
            playerCam.enabled = false;

            if (cam == null)
            {
                var go = new GameObject("CinematicCamera") { tag = "MainCamera" };
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
                cam.fieldOfView = 42f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            }
            cam.backgroundColor = playerCam.backgroundColor;
            cam.gameObject.SetActive(true);

            if (exhaust == null)
            {
                // The two engine pods swivel down (VTOL) for the descent and the climb; each flame comes out of its
                // nozzle (the pod's back face, local -Z) and turns with it.
                var podList = new System.Collections.Generic.List<Transform>();
                foreach (Transform c in ship)
                    if (c.name == "EnginePod") podList.Add(c);
                pods = podList.ToArray();
                podRestPos = new Vector3[pods.Length];
                podRestRot = new Quaternion[pods.Length];
                exhaust = new ParticleSystem[pods.Length + 2];
                for (int i = 0; i < pods.Length; i++)
                {
                    podRestPos[i] = pods[i].localPosition;
                    podRestRot[i] = pods[i].localRotation;
                    exhaust[i] = Particles.ExhaustLoop(pods[i], NozzleLocal);
                    exhaust[i].transform.localRotation = Quaternion.LookRotation(Vector3.back);
                }
                // The two fixed main engines in the tail (bells at x +-4.05, y 3.25, z -9.1, facing the tail).
                for (int i = 0; i < 2; i++)
                {
                    ParticleSystem main = Particles.ExhaustLoop(ship, new Vector3(i == 0 ? -4.05f : 4.05f, 3.25f, -9.75f));
                    main.transform.localRotation = Quaternion.LookRotation(Vector3.back);
                    var shape = main.shape;
                    shape.radius = 0.5f;
                    exhaust[pods.Length + i] = main;
                }
                var go = new GameObject("EngineRoar");
                go.transform.SetParent(ship, false);
                engine = go.AddComponent<AudioSource>();
                engine.clip = Sfx.Tremor;
                engine.loop = true;
                engine.spatialBlend = 0.6f;
                engine.minDistance = 15f;
                engine.maxDistance = 200f;
                engine.playOnAwake = false;
            }
            foreach (ParticleSystem ps in exhaust) ps.Play();
            engine.volume = 0.9f * Settings.EffectsVolume;
            engine.Play();

            if (kind == Kind.Launch) gm.Ship.SetDoorOpen(false);
            GatherRiders(gm);
            Update();
        }

        // ---------- The engine pods ----------

        private Transform[] pods;
        private Vector3[] podRestPos;
        private Quaternion[] podRestRot;
        private static readonly Vector3 PodCentre = new Vector3(0f, 1.55f, 0f);  // the nacelle's axis (WorldBuilder.Ship)
        private static readonly Vector3 NozzleLocal = new Vector3(0f, 1.55f, -1.95f);

        /// <summary>0 = nozzles back (parked), 1 = nozzles straight down (hovering). Turns about the nacelle's centre.</summary>
        private void SetPodTilt(float tilt)
        {
            if (pods == null) return;
            Quaternion q = Quaternion.Euler(-90f * tilt, 0f, 0f);
            for (int i = 0; i < pods.Length; i++)
            {
                pods[i].localRotation = podRestRot[i] * q;
                pods[i].localPosition = podRestPos[i] + podRestRot[i] * (PodCentre - q * PodCentre);
            }
        }

        // ---------- Everyone and everything aboard rides along ----------

        private readonly System.Collections.Generic.List<Transform> riders = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        private readonly System.Collections.Generic.List<(Transform t, Transform parent)> bodies = new System.Collections.Generic.List<(Transform, Transform)>();
        private readonly System.Collections.Generic.List<Rigidbody> frozen = new System.Collections.Generic.List<Rigidbody>();
        private readonly System.Collections.Generic.List<(Rigidbody rb, RigidbodyInterpolation mode)> smoothed = new System.Collections.Generic.List<(Rigidbody, RigidbodyInterpolation)>();

        /// <summary>
        /// The ship moves for the shot but its passengers don't (the network keeps them where they stand), so
        /// crewmates' bodies are carried along visually and loose cargo and your own body are hidden until it ends.
        /// </summary>
        private void GatherRiders(GameManager gm)
        {
            riders.Clear();
            hidden.Clear();
            foreach (Networking.NetPlayer p in Networking.NetPlayer.All)
                if (p != null && !p.IsOwner && p.AvatarRoot != null && gm.Ship.Contains(p.transform.position)) riders.Add(p.AvatarRoot);
            foreach (World.WorldItem item in World.WorldItem.All)
                if (item != null && gm.Ship.Contains(item.transform.position))
                    foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
                        if (r.enabled) hidden.Add(r);
            foreach (Renderer r in gm.Player.GetComponentsInChildren<Renderer>())
                if (r.enabled) hidden.Add(r);
            foreach (Renderer r in hidden) r.enabled = false;

            // Carcasses kept in the hold (N3) ride with the ship: frozen and parented to it, so the moving floor can't drop them.
            bodies.Clear();
            frozen.Clear();
            smoothed.Clear();
            var cargo = new System.Collections.Generic.List<World.Carryable>(World.Carcass.All.ToArray());
            cargo.AddRange(World.LureSac.Lures.ToArray()); // lures in the hold ride the same way
            foreach (World.Carryable c in cargo)
            {
                if (c == null || !gm.Ship.Contains(c.Centre)) continue;
                if (c.Networked)
                {
                    // Co-op: a network object can't be parented to the ship. It stays put (frozen on the host) and is hidden
                    // for the shot like the loose cargo; the ship is back where it was when the shot ends.
                    foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
                        if (r.enabled) { hidden.Add(r); r.enabled = false; }
                    if (c.HasAuthority)
                        foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
                            if (!rb.isKinematic) { rb.isKinematic = true; frozen.Add(rb); }
                    continue;
                }
                bodies.Add((c.transform, c.transform.parent));
                foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
                {
                    smoothed.Add((rb, rb.interpolation));
                    rb.interpolation = RigidbodyInterpolation.None; // interpolation would pin the pose and fight the moving parent
                    if (!rb.isKinematic) { rb.isKinematic = true; frozen.Add(rb); }
                }
                c.transform.SetParent(ship, true);
            }
        }

        private void MoveRiders()
        {
            Vector3 lift = ship.position - rest;
            foreach (Transform t in riders)
                if (t != null && t.parent != null) t.position = t.parent.position + lift;
        }

        private void ReleaseRiders()
        {
            foreach (Transform t in riders)
                if (t != null) t.localPosition = Vector3.zero;
            foreach (Renderer r in hidden)
                if (r != null) r.enabled = true;
            riders.Clear();
            hidden.Clear();
            foreach ((Transform t, Transform parent) in bodies)
                if (t != null) t.SetParent(parent, true);
            Physics.SyncTransforms();
            foreach (Rigidbody rb in frozen)
                if (rb != null) { rb.isKinematic = false; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            bodies.Clear();
            frozen.Clear();
            foreach ((Rigidbody rb, RigidbodyInterpolation mode) in smoothed) if (rb != null) rb.interpolation = mode;
            smoothed.Clear();
        }

        private void Update()
        {
            if (!Playing) return;
            float t = (Time.time - start) / duration;
            Keyboard kb = Keyboard.current;
            bool skip = Time.time - start > 0.4f && kb != null &&
                        (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (t >= 1f || skip)
            {
                End();
                return;
            }

            Vector3 lift;
            Quaternion tilt;
            float flame;
            if (kind == Kind.Landing)
            {
                // Falls fast, brakes hard over the last stretch (ease-out), touches down at 80%, then settles.
                float d = Mathf.Clamp01(t / 0.8f);
                float e = 1f - Mathf.Pow(1f - d, 3f);
                float height = Mathf.Lerp(45f, 0f, e);
                lift = Vector3.up * height;
                float sway = (1f - d) * 2.2f;
                tilt = Quaternion.Euler(Mathf.Sin(t * 7f) * sway, 0f, Mathf.Sin(t * 5f + 1f) * sway);
                // Nozzles down for the descent; they swing back to parked over the last couple of metres.
                float podTilt = 1f - Mathf.SmoothStep(0f, 1f, (d - 0.7f) / 0.25f);
                SetPodTilt(podTilt);
                flame = Mathf.Lerp(1f, 1.6f, d) * podTilt;
                if (d >= 1f && !touched) TouchDown();
            }
            else
            {
                // Spools up on the pad, then lifts and accelerates away into the fog.
                float d = Mathf.Clamp01((t - 0.3f) / 0.7f); // the ramp (1.1 s) is shut before the lift
                float height = 85f * d * d;
                float rumble = t < 0.3f ? Mathf.Sin(Time.time * 60f) * 0.03f : 0f;
                lift = Vector3.up * (height + rumble);
                tilt = Quaternion.Euler(-3f * d, 0f, Mathf.Sin(t * 6f) * 0.8f * d);
                // The pods swing their nozzles down as the engines spool up, then it lifts.
                float podTilt = Mathf.SmoothStep(0f, 1f, (t - 0.08f) / 0.25f);
                SetPodTilt(podTilt);
                flame = Mathf.Lerp(0.6f, 1.8f, Mathf.Clamp01(t * 2f)) * podTilt;
                if (t < 0.3f) shake = Mathf.Max(shake, 0.25f);
                if (t > 0.05f && t < 0.4f) // the engines blast the dust out from under the hull
                {
                    Vector2 r = UnityEngine.Random.insideUnitCircle.normalized;
                    Vector3 dir = new Vector3(r.x, 0f, r.y);
                    Particles.Burst(Puff.Dust, rest + new Vector3(r.x * 9f, 0.3f, r.y * 11f), dir + Vector3.up * 0.3f, 3, null, 3f);
                }
            }

            ship.SetPositionAndRotation(rest + lift, tilt * restRot);
            MoveRiders();
            for (int i = 0; i < exhaust.Length; i++)
            {
                var em = exhaust[i].emission;
                em.rateOverTime = (i < exhaust.Length - 2 ? 220f : 150f) * flame; // the main engines burn a little softer
            }
            engine.pitch = 0.7f + flame * 0.25f;

            // Camera: low, off the ship's front quarter, slowly drifting; it tracks the ship's centre.
            Vector3 eye = rest + restRot * (eyeLocal + new Vector3(4f, -1f, 6f) * t);
            Vector3 look = ship.position + Vector3.up * 3f;
            if (kind == Kind.Launch) look = Vector3.Lerp(rest + Vector3.up * 3f, ship.position + Vector3.up * 3f, 0.8f);
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.5f);
            Vector3 jitter = UnityEngine.Random.insideUnitSphere * shake * 0.25f;
            cam.transform.SetPositionAndRotation(eye + jitter, Quaternion.LookRotation(look - eye));
        }

        /// <summary>
        /// Picks the camera spot with the clearest view of the ship: tries a ring of angles, distances and heights around
        /// it (rear quarters first), and for each checks lines to the hull's nose, middle and tail plus the descent path
        /// (rays against the colliders and the terrain height), so a hill never covers the shot.
        /// </summary>
        private Vector3 PickEye()
        {
            Vector3[] targets =
            {
                rest + Vector3.up * 3f,
                rest + restRot * new Vector3(0f, 3f, 7f),
                rest + restRot * new Vector3(0f, 3f, -7f),
                rest + restRot * new Vector3(0f, 4f, 0f) + Vector3.up * 22f,
                rest + restRot * new Vector3(0f, 4f, 0f) + Vector3.up * 40f,
            };
            Vector3 best = restRot * new Vector3(-36f, 6f, -16f);
            float bestScore = float.MinValue;
            for (int a = 0; a < 16; a++)
            {
                float angle = a * 22.5f * Mathf.Deg2Rad;
                foreach (float radius in new[] { 30f, 38f, 46f, 56f })
                    foreach (float height in new[] { 4f, 8f, 13f })
                    {
                        // Local to the ship's rest frame; the tail is at -Z, so prefer angles behind it.
                        Vector3 local = new Vector3(Mathf.Sin(angle) * radius, 0f, -Mathf.Cos(angle) * radius);
                        Vector3 w = rest + restRot * local;
                        if (Regions.At(w) == 0) continue;
                        float ground = Physics.Raycast(new Vector3(w.x, 300f, w.z), Vector3.down, out RaycastHit down, 600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? down.point.y : Land.Height(w.x, w.z);
                        Vector3 eye = new Vector3(w.x, Mathf.Max(ground, rest.y) + height, w.z);
                        int clear = 0;
                        foreach (Vector3 t in targets) if (LineClear(eye, t)) clear++;
                        float rear = 1f - Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, 0f)) / 180f; // 1 = straight behind the tail
                        float score = clear * 100f + rear * 20f - Mathf.Abs(radius - 40f) * 0.3f - height * 0.5f;
                        if (score > bestScore) { bestScore = score; best = new Vector3(local.x, eye.y - rest.y, local.z); }
                    }
            }
            return best;
        }

        private static bool LineClear(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            // Terrain height along the line (hills may not have colliders on the layers a Linecast sees).
            for (int i = 1; i < 12; i++)
            {
                Vector3 p = from + d * (i / 12f);
                if (Land.Height(p.x, p.z) > p.y - 0.5f) return false;
            }
            RaycastHit[] hits = Physics.RaycastAll(from, d / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<HazardPay.World.Ship>() != null) continue;
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
                // thin props (lamps, signs) don't ruin a shot; walls, hills and big props do
                if (h.collider.bounds.size.y < 3f && h.collider.bounds.size.x < 2f && h.collider.bounds.size.z < 2f) continue;
                return false;
            }
            return true;
        }

        private void TouchDown()
        {
            touched = true;
            shake = 1f;
            Vector3 c = rest;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Particles.Burst(Puff.Dust, c + new Vector3(dir.x * 9f, 0.3f, dir.z * 12f), dir + Vector3.up * 0.2f, 6, null, 3.5f);
            }
            Sfx.PlayAtLocal(Sfx.HeavyStep, c, 1f);
            Sfx.PlayAtLocal(Sfx.KickHit, c, 1f);
        }

        private void End()
        {
            Playing = false;
            ship.SetPositionAndRotation(rest, restRot);
            SetPodTilt(0f);
            ReleaseRiders();
            Physics.SyncTransforms();
            foreach (ParticleSystem ps in exhaust) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            engine.Stop();
            cam.gameObject.SetActive(false);

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Player != null)
            {
                gm.Player.GetComponent<CharacterController>().enabled = true;
                foreach (Behaviour b in paused) if (b != null) b.enabled = true;
                playerCam.enabled = true;
            }
            Hud.FadeFromBlack(0.5f);
            Hud.Replay();
            Action done = onDone;
            onDone = null;
            done?.Invoke();
        }

        /// <summary>Drawn by the HUD instead of itself while playing: letterbox bars and a quiet skip hint.</summary>
        public static void DrawOverlay(float w, float h)
        {
            float bar = h * 0.11f;
            UiKit.Rect(new Rect(0, 0, w, bar), Color.black);
            UiKit.Rect(new Rect(0, h - bar, w, bar), Color.black);
            if (Instance == null || Time.time - Instance.start < 0.6f) return;
            GUI.Label(new Rect(w - 260f, h - bar * 0.5f - 12f, 230f, 24f), "<color=#8C96A0>Space: skip</color>", UiKit.SmallRight);
        }
    }
}
