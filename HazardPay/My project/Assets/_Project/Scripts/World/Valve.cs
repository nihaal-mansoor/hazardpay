using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A hand wheel on a steam line. Hold E to wrench it shut (the wheel spins, the jet dies); hold again to open.
    /// On = steam flowing.
    /// </summary>
    public class Valve : Switchable
    {
        public SteamVent Vent;
        private Transform wheel;
        private float spin, spinTarget;

        public override string TaskName => "Valve";

        public static Valve Build(Transform parent, Vector3 localPos, Vector3 localFacing, SteamVent vent)
        {
            var root = new GameObject("Valve").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.LookRotation(localFacing);

            using (PropKit.Use(Surface.Metal))
            {
                // Stem out of the pipe, then a red hand wheel with four spokes, facing out along +Z.
                PropKit.Piece(root, LowPoly.Prism(8), new Vector3(0f, 0f, 0.09f), new Vector3(0.07f, 0.18f, 0.07f), PropKit.DarkSteel, new Vector3(90f, 0f, 0f));
                var wheel = new GameObject("Wheel").transform;
                wheel.SetParent(root, false);
                wheel.localPosition = new Vector3(0f, 0f, 0.2f);
                Color red = new Color(0.62f, 0.12f, 0.08f);
                const int segs = 10;
                for (int i = 0; i < segs; i++)
                {
                    float a = i * 360f / segs;
                    Vector3 at = Quaternion.Euler(0f, 0f, a) * new Vector3(0.19f, 0f, 0f);
                    PropKit.Block(wheel, at, new Vector3(0.04f, 0.125f, i % 2 == 0 ? 0.04f : 0.047f), red, new Vector3(0f, 0f, a)); // alternate depths: no coplanar overlaps
                }
                for (int i = 0; i < 2; i++)
                    PropKit.Block(wheel, Vector3.zero, new Vector3(0.35f, 0.03f, 0.02f + i * 0.01f), red * 0.8f, new Vector3(0f, 0f, 45f + i * 90f));
                PropKit.Piece(wheel, LowPoly.Prism(8), Vector3.zero, new Vector3(0.095f, 0.05f, 0.095f), red * 0.7f, new Vector3(90f, 0f, 0f)); // wider than the stem: no shared sides
                var valve = root.gameObject.AddComponent<Valve>();
                valve.wheel = wheel;
                valve.Vent = vent;
                var col = root.gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0f, 0.15f);
                col.size = new Vector3(0.46f, 0.46f, 0.3f);
                return valve;
            }
        }

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Steam valve",
            Details = On ? "Live steam. The jet scalds." : "Shut",
            Action = On ? "Hold E: Close" : "Hold E: Open",
            HoldSeconds = 0.8f,
            Allowed = true
        };

        protected override void Apply(bool on, bool instant)
        {
            if (Vent != null) Vent.SetActive(on);
            spinTarget += on ? -540f : 540f;
            if (instant) spin = spinTarget;
            else Sfx.PlayAtLocal(Sfx.Reload, transform.position, 0.7f);
        }

        private void Update()
        {
            if (wheel == null || Mathf.Approximately(spin, spinTarget)) return;
            spin = Mathf.MoveTowards(spin, spinTarget, Time.deltaTime * 900f);
            wheel.localRotation = Quaternion.Euler(0f, 0f, spin);
        }
    }
}
