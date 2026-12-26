using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The vat aboard the ship (T9), a placeholder: a round copper vat with a brass lid and a hopper. Hold E opens the mix
    /// panel (UI/VatScreen); the organs go in, it bubbles for 3 s and out comes a product (onto the organ tray), a fuel can
    /// or a lure. The host owns the stock and does the mixing; crewmates ask it (NetGame.VatMixRpc).
    /// </summary>
    public class Vat : Interactable
    {
        public const float MixSeconds = 3f;
        public static Vat Instance { get; private set; }

        private struct Job
        {
            public MixResult Result;
            public float Done;
        }

        private Job? job;
        private float bubbleUntil, nextHiss;
        private ParticleSystem steam;

        public bool Busy => job.HasValue || Time.time < bubbleUntil;
        /// <summary>Tests: what the last finished mix made.</summary>
        public static MixResult? LastMade;
        public static int OpenedFrame { get; private set; }

        protected override void OnEnable() { base.OnEnable(); Instance = this; }

        private Vector3 OutputSpot => transform.position + transform.forward * 1.15f + Vector3.up * 0.8f;

        // ---------- building ----------

        /// <summary>Builds the vat in the hold (ship-local candidates, first one with free space).</summary>
        public static Vat Build(Transform shipRoot, float floor)
        {
            Vector3[] spots = { new Vector3(-3.6f, floor, -3.6f), new Vector3(3.6f, floor, -3.6f), new Vector3(-2.2f, floor, -7.8f), new Vector3(3.4f, floor, -8.0f) };
            int pick = 0;
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 centre = shipRoot.TransformPoint(spots[i]) + Vector3.up * 0.8f;
                // Room for the vat itself and for someone to stand at its mouth.
                Vector3 front = centre + shipRoot.TransformDirection(spots[i].x < 0f ? Vector3.right : Vector3.left) * 1.0f;
                if (!Physics.CheckBox(centre, new Vector3(0.62f, 0.6f, 0.62f), shipRoot.rotation, ~0, QueryTriggerInteraction.Ignore)
                    && !Physics.CheckBox(front, new Vector3(0.4f, 0.55f, 0.4f), shipRoot.rotation, ~(1 << 2), QueryTriggerInteraction.Ignore)) { pick = i; break; }
            }

            var root = new GameObject("Vat").transform;
            root.SetParent(shipRoot, false);
            root.localPosition = spots[pick];
            root.localRotation = Quaternion.Euler(0f, spots[pick].x < 0f ? 90f : -90f, 0f); // its mouth faces the middle of the hold
            WorldPalette pal = WorldPalette.Instance;
            Material copper = pal.Get(new Color(0.72f, 0.42f, 0.24f), Surface.Metal), brass = pal.Get(new Color(0.62f, 0.48f, 0.2f), Surface.Metal),
                     dark = pal.Get(new Color(0.24f, 0.2f, 0.18f), Surface.Metal);
            Round(root, "Foot", new Vector3(0f, 0.08f, 0f), 0.8f, 0.16f, dark);
            Round(root, "Belly", new Vector3(0f, 0.6f, 0f), 1.0f, 0.88f, copper);
            Round(root, "Band", new Vector3(0f, 0.38f, 0f), 1.04f, 0.07f, brass);
            Round(root, "Band", new Vector3(0f, 0.84f, 0f), 1.04f, 0.07f, brass);
            Round(root, "Lid", new Vector3(0f, 1.08f, 0f), 0.86f, 0.08f, brass);
            Round(root, "Knob", new Vector3(0f, 1.16f, 0f), 0.14f, 0.08f, dark);
            Cube(root, "Hopper", new Vector3(0f, 1.22f, -0.26f), new Vector3(0.34f, 0.22f, 0.26f), dark);
            Cube(root, "HopperMouth", new Vector3(0f, 1.35f, -0.26f), new Vector3(0.44f, 0.05f, 0.34f), brass);
            Cube(root, "Tap", new Vector3(0f, 0.42f, 0.55f), new Vector3(0.1f, 0.1f, 0.14f), brass);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.6f, 0f);
            box.size = new Vector3(1.0f, 1.2f, 1.0f);
            return root.gameObject.AddComponent<Vat>();
        }

        private static void Round(Transform parent, string name, Vector3 pos, float diameter, float height, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Place(g, parent, name, pos, new Vector3(diameter, height * 0.5f, diameter), m);
        }

        private static void Cube(Transform parent, string name, Vector3 pos, Vector3 size, Material m) =>
            Place(GameObject.CreatePrimitive(PrimitiveType.Cube), parent, name, pos, size, m);

        private static void Place(GameObject g, Transform parent, string name, Vector3 pos, Vector3 scale, Material m)
        {
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        // ---------- interaction ----------

        public override string TaskName => "Mix";

        private static int MixableCount()
        {
            int n = 0;
            foreach (OrganInstance o in ShipStock.Items) if (Recipes.Mixable(o)) n++;
            return n;
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            bool enough = MixableCount() >= 2;
            return new InteractionInfo
            {
                Title = "The Vat",
                Details = Busy ? "Bubbling..." : "",
                Action = "Hold E: Mix",
                HoldSeconds = 0.6f,
                Allowed = enough && !Busy,
                Reason = Busy ? "Bubbling..." : "Cut organs out of a carcass first"
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            if (!Describe(player).Allowed || UIState.AnyMenuOpen) return false;
            UIState.BagOpen = false;
            UIState.VatOpen = true;
            OpenedFrame = Time.frameCount;
            Sfx.Play2D(Sfx.Pickup);
            return true;
        }

        // ---------- mixing ----------

        /// <summary>The local player pressed Mix: the host does it (a crewmate asks).</summary>
        public bool TryMix(List<OrganInstance> picks)
        {
            if (Busy || !Recipes.CountAllowed(picks)) return false;
            if (!Net.IsClientOnly) return ServerMix(picks);
            if (NetGame.Instance == null) return false;
            NetGame.Instance.VatMixRpc(Organs.Encode(picks));
            return true;
        }

        /// <summary>Host: the stock entries a crewmate's request names (null if any of them has gone).</summary>
        public static List<OrganInstance> Match(List<OrganInstance> wanted)
        {
            var found = new List<OrganInstance>();
            foreach (OrganInstance w in wanted)
            {
                OrganInstance o = ShipStock.Items.Find(s => !found.Contains(s) && s.Def.Id == w.Def.Id && s.Condition == w.Condition
                                                            && s.Value == w.Value && Mathf.Abs(s.Size - w.Size) < 0.001f);
                if (o == null) return null;
                found.Add(o);
            }
            return found;
        }

        /// <summary>Host / solo: takes the organs out of the stock and starts bubbling.</summary>
        public bool ServerMix(List<OrganInstance> picks)
        {
            if (job.HasValue || picks == null || !Recipes.CountAllowed(picks)) return false;
            foreach (OrganInstance o in picks) if (!ShipStock.Items.Contains(o)) return false;
            job = new Job { Result = Recipes.Resolve(picks), Done = Time.time + MixSeconds };
            ShipStock.Remove(picks);
            Bubble();
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.VatBubbleRpc();
            return true;
        }

        /// <summary>Steam and hiss for the length of a mix (every machine).</summary>
        public void Bubble()
        {
            bubbleUntil = Time.time + MixSeconds;
            if (steam == null) steam = Particles.SteamLoop(transform, new Vector3(0f, 1.25f, 0f), Vector3.up, 0f);
            var emission = steam.emission;
            emission.rateOverTime = 14f;
            nextHiss = 0f;
        }

        private void Update()
        {
            if (Time.time < bubbleUntil)
            {
                if (Time.time >= nextHiss)
                {
                    nextHiss = Time.time + 0.6f;
                    Sfx.PlayAtLocal(Sfx.Hiss, transform.position + Vector3.up, 0.5f);
                }
            }
            else if (steam != null)
            {
                var emission = steam.emission;
                emission.rateOverTime = 0f;
            }
            if (job.HasValue && Time.time >= job.Value.Done) Finish();
        }

        /// <summary>Host: a save is being written; the mix finishes at once so nothing is lost.</summary>
        public void FinishNow()
        {
            if (job.HasValue) Finish();
        }

        /// <summary>A new run or a loaded one: whatever was bubbling is gone.</summary>
        public void Cancel()
        {
            job = null;
            bubbleUntil = 0f;
            UIState.VatOpen = false;
        }

        private void Finish()
        {
            Job j = job.Value;
            job = null;
            MixResult r = j.Result;
            LastMade = r;
            bool isNew = Recipes.Discover(r.Recipe);
            switch (r.Recipe)
            {
                case Recipe.FuelCan:
                    Vehicles.JerryCan.Spawn(OutputSpot);
                    break;
                case Recipe.RegionLure:
                case Recipe.PrimeLure:
                    LureSac.Spawn(OutputSpot, r.Region, r.Recipe == Recipe.PrimeLure);
                    break;
                default:
                    ShipStock.AddProduct(Recipes.Product(r.Recipe, r.Value));
                    break;
            }
            string line = (isNew ? "New recipe: " : "The vat made: ") + Recipes.Name(r.Recipe);
            Hud.Toast(line, 3f);
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.AnnounceRpc(line, 3f);
        }
    }
}
