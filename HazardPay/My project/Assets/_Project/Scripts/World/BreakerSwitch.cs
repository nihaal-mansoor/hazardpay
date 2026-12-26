using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The plant's main breaker, in the lobby. The plant starts on dim red emergency lighting; throwing the breaker
    /// brings the work lights up in every room, one bank after another with a heavy clunk. That clunk carries:
    /// everything in the plant hears it. Light or quiet; your call. On = powered.
    /// </summary>
    public class BreakerSwitch : Switchable
    {
        /// <summary>One room light: the lamp, its glowing fitting, and its two looks.</summary>
        public class Fitting
        {
            public Light Lamp;
            public Renderer Panel;
            public Color Colour;
            public float Intensity;
            public float Delay; // banks come on one after another, by distance from the breaker
        }

        private static readonly Color Emergency = new Color(1f, 0.22f, 0.12f);
        public readonly List<Fitting> Fittings = new List<Fitting>();
        private Transform lever;
        private float leverT, poweredAt = -99f;

        public override string TaskName => "Breaker";

        public static BreakerSwitch Build(Transform parent, Vector3 localPos, Vector3 localFacing)
        {
            var root = new GameObject("MainBreaker").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.LookRotation(localFacing);
            using (PropKit.Use(Surface.Painted))
            {
                // Grey cabinet on the wall (+Z faces the room), hazard stripe, a big lever on the right.
                PropKit.Block(root, new Vector3(0f, 0f, 0.1f), new Vector3(0.7f, 0.95f, 0.2f), new Color(0.42f, 0.44f, 0.42f));
                PropKit.Block(root, new Vector3(0f, 0.36f, 0.205f), new Vector3(0.6f, 0.12f, 0.012f), PropKit.HazardYellow * 0.8f);
                PropKit.Block(root, new Vector3(-0.1f, -0.08f, 0.205f), new Vector3(0.34f, 0.5f, 0.012f), new Color(0.3f, 0.32f, 0.3f));
            }
            WorldBuilder.WorldText(root, "MAIN\nBREAKER", new Vector3(-0.1f, -0.08f, 0.214f), new Vector3(0f, 180f, 0f), 0.28f, 0.2f, PropKit.HazardYellow);
            var lever = new GameObject("Lever").transform;
            lever.SetParent(root, false);
            lever.localPosition = new Vector3(0.25f, 0f, 0.22f);
            using (PropKit.Use(Surface.Metal))
            {
                PropKit.Block(root, new Vector3(0.25f, 0f, 0.215f), new Vector3(0.1f, 0.3f, 0.03f), PropKit.DarkSteel);
                PropKit.Block(lever, new Vector3(0f, 0.16f, 0.04f), new Vector3(0.04f, 0.32f, 0.04f), PropKit.DarkSteel * 1.3f);
                PropKit.Block(lever, new Vector3(0f, 0.32f, 0.04f), new Vector3(0.14f, 0.06f, 0.06f), new Color(0.62f, 0.12f, 0.08f));
            }
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0f, 0.15f);
            col.size = new Vector3(0.75f, 1f, 0.32f);
            var breaker = root.gameObject.AddComponent<BreakerSwitch>();
            breaker.lever = lever;
            return breaker;
        }

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Main breaker",
            Details = On ? "Plant power on" : "Emergency lighting only. Throwing it will be loud.",
            Action = On ? "Hold E: Cut the power" : "Hold E: Restore power",
            HoldSeconds = 0.6f,
            Allowed = true
        };

        protected override void Apply(bool on, bool instant)
        {
            poweredAt = instant ? -99f : Time.time;
            if (instant)
            {
                leverT = on ? 1f : 0f;
                foreach (Fitting f in Fittings) Show(f, on);
            }
            else
            {
                Sfx.PlayAtLocal(Sfx.KickHit, transform.position, 1f);
                Sfx.PlayAtLocal(Sfx.Door, transform.position, 0.5f);
                if (Net.IsServer) Noise.MakeLocal(transform.position, 70f); // the whole plant hears it
                if (on) Hud.Toast("Somewhere deep in the plant, something stirs at the noise.", 3f);
            }
        }

        private void Show(Fitting f, bool powered)
        {
            if (f.Lamp != null)
            {
                f.Lamp.color = powered ? f.Colour : Emergency;
                f.Lamp.intensity = powered ? f.Intensity : f.Intensity * 0.42f;
                f.Lamp.range = powered ? 15f : 11f;
            }
            if (f.Panel != null)
                f.Panel.sharedMaterial = WorldPalette.Instance.Get(powered ? f.Colour : Emergency * 0.6f, true, powered ? 2.2f : 0.8f);
        }

        /// <summary>Registers a room light (call while building; it starts in emergency mode).</summary>
        public void Add(Light lamp, Renderer panel, Color colour)
        {
            var f = new Fitting
            {
                Lamp = lamp, Panel = panel, Colour = colour, Intensity = lamp != null ? lamp.intensity : 5f,
                Delay = lamp != null ? Vector3.Distance(lamp.transform.position, transform.position) * 0.04f : 0f
            };
            Fittings.Add(f);
            Show(f, On);
        }

        private float lastApplied = -1f;

        private void Update()
        {
            float target = On ? 1f : 0f;
            leverT = Mathf.MoveTowards(leverT, target, Time.deltaTime * 6f);
            if (lever != null) lever.localRotation = Quaternion.Euler(Mathf.Lerp(40f, -40f, leverT), 0f, 0f);

            // Banks come on (or die) one after another, rippling out from the breaker.
            if (poweredAt < 0f) return;
            float since = Time.time - poweredAt;
            foreach (Fitting f in Fittings)
                if (f.Delay > lastApplied && f.Delay <= since) Show(f, On);
            lastApplied = since;
            if (since > 3f)
            {
                poweredAt = -99f;
                lastApplied = -1f;
            }
        }
    }
}
