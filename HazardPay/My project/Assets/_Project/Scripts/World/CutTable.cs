using System.Linq;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The cutting table aboard the ship, a placeholder model: steel top, walnut legs, a tray at one end.
    /// A carcass put on it is always laid out the same way (one at a time); carcasses over 150 kg are cut where they lie within 3 m.
    /// Hold E opens the cut view. The tray shows the organs held in <see cref="ShipStock"/> (up to 20).
    /// </summary>
    public class CutTable : Interactable
    {
        public const float BigReach = 3f, TopHeight = 0.9f;
        private const int MostOnTray = 20;
        /// <summary>How big an organ is drawn on the tray (metres from its middle to its edge).</summary>
        public const float TrayRadius = 0.032f;
        public static CutTable Instance { get; private set; }
        public Carcass Seated { get; private set; }

        private int drawnVersion = -1;
        private readonly List<GameObject> trayBlobs = new List<GameObject>();
        private static readonly List<GameObject> remains = new List<GameObject>();

        protected override void OnEnable() { base.OnEnable(); Instance = this; }

        /// <summary>World point at the middle of the body area on the table top.</summary>
        public Vector3 BodySpot => transform.TransformPoint(new Vector3(-0.2f, TopHeight, 0f));
        /// <summary>Where the tray shows its organ number <paramref name="index"/>.</summary>
        public Vector3 TrayPlace(int index) => transform.TransformPoint(TrayLocal(Mathf.Clamp(index, 0, MostOnTray - 1)));
        private static Vector3 TrayLocal(int index) => new Vector3(0.58f + index % 2 * 0.17f, TopHeight + 0.04f, -0.31f + index / 2 * 0.068f);

        // ---------- building ----------

        /// <summary>Builds the table in the hold (ship-local candidates, first one with free space) and returns it.</summary>
        public static CutTable Build(Transform shipRoot, float floor)
        {
            Vector3[] spots = { new Vector3(3.0f, floor, -6.2f), new Vector3(3.0f, floor, -7.6f), new Vector3(2.6f, floor, -4.6f), new Vector3(-1.5f, floor, -7.8f), new Vector3(0f, floor, -7.6f) };
            float[] yaws = { 90f, 90f, 0f, 0f, 0f };
            int pick = spots.Length - 1;
            for (int i = 0; i < spots.Length; i++)
            {
                Quaternion rot = shipRoot.rotation * Quaternion.Euler(0f, yaws[i], 0f);
                Vector3 centre = shipRoot.TransformPoint(spots[i]) + Vector3.up * 0.75f;
                if (!Physics.CheckBox(centre, new Vector3(1.0f, 0.5f, 0.6f), rot, ~0, QueryTriggerInteraction.Ignore)) { pick = i; break; }
            }

            var root = new GameObject("CutTable").transform;
            root.SetParent(shipRoot, false);
            root.localPosition = spots[pick];
            root.localRotation = Quaternion.Euler(0f, yaws[pick], 0f);
            WorldPalette pal = WorldPalette.Instance;
            Material steel = pal.Get(new Color(0.62f, 0.65f, 0.66f), Surface.Metal), wood = pal.Get(new Color(0.35f, 0.23f, 0.14f), Surface.Painted),
                     dark = pal.Get(new Color(0.22f, 0.24f, 0.26f), Surface.Metal);
            Part(root, "Top", new Vector3(0f, TopHeight - 0.04f, 0f), new Vector3(1.7f, 0.08f, 0.9f), steel);
            // Rim and tray stop short of the edge of the top: faces in one plane flicker.
            Part(root, "Rim", new Vector3(0f, TopHeight + 0.01f, 0.415f), new Vector3(1.66f, 0.04f, 0.04f), dark);
            Part(root, "Rim", new Vector3(0f, TopHeight + 0.01f, -0.415f), new Vector3(1.66f, 0.04f, 0.04f), dark);
            Part(root, "Tray", new Vector3(0.665f, TopHeight + 0.0f, 0f), new Vector3(0.33f, 0.03f, 0.72f), dark);
            foreach (float x in new[] { -0.75f, 0.75f }) foreach (float z in new[] { -0.38f, 0.38f })
                Part(root, "Leg", new Vector3(x, (TopHeight - 0.08f) * 0.5f, z), new Vector3(0.09f, TopHeight - 0.08f, 0.09f), wood);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, TopHeight * 0.5f, 0f);
            box.size = new Vector3(1.7f, TopHeight, 0.9f);
            return root.gameObject.AddComponent<CutTable>();
        }

        private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }

        // ---------- seating and tray ----------

        private void Update()
        {
            if (!Networking.Net.IsClientOnly) { SeatStep(); ServerCutWatch(); }
            if (drawnVersion != ShipStock.Version && !(CutView.Current != null && CutView.Current.Flying)) DrawTray(); // what is still in the air lands first
        }

        /// <summary>Host: a cut whose cutter left (or never finished) frees the body again; a finished one is cleared away.</summary>
        private static void ServerCutWatch()
        {
            if (!Networking.Net.IsOnline) return;
            var connected = Networking.Net.Manager.ConnectedClientsIds;
            foreach (Carcass c in Carcass.All.ToArray())
            {
                if (c == null || c.CutBy == Networking.NetCarryable.Nobody) continue;
                bool gone = !connected.Contains(c.CutBy);
                if (gone || Time.time - c.CutStartedAt > (c.Cut ? 20f : 180f))
                {
                    if (c.Cut) Remains(c);
                    else c.CutBy = Networking.NetCarryable.Nobody;
                }
            }
        }

        /// <summary>The body on the table, on any machine (null = free).</summary>
        public Carcass Occupant
        {
            get
            {
                if (Seated != null) return Seated;
                foreach (Carcass c in Carcass.All) if (IsOn(c)) return c;
                return null;
            }
        }

        /// <summary>This body lies on the table (the host seats it; a crewmate's copy goes by where it lies).</summary>
        public bool IsOn(Carcass c)
        {
            if (c == null || c.IsCarried || c.Cut) return false;
            return Networking.Net.IsClientOnly ? !c.DragOnly && !c.Stowed && OnTop(c) : Seated == c;
        }

        /// <summary>Host or solo: lays a body on the table, straight from someone's arms. False if the table is taken.</summary>
        public bool TryPut(Carcass c)
        {
            if (Seated != null || c == null || c.IsCarried || c.Cut || c.DragOnly || c.Stowed || !c.Physical) return false;
            Seat(c);
            return true;
        }

        private void SeatStep()
        {
            if (Seated != null && (Seated.IsCarried || Seated.Cut))
            {
                if (Seated.HasAuthority) SetFrozen(Seated, false);
                Seated = null;
            }
            if (Seated != null) return;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || c.IsCarried || c.Cut || c.DragOnly || c.Stowed || !c.Physical) continue;
                if (OnTop(c))
                {
                    Seat(c);
                    return;
                }
            }
        }

        /// <summary>
        /// The body lies on the table top (any machine: a crewmate's copy follows the host's snapped body). It goes by the
        /// trunk: legs hanging over the edge would pull the middle of the whole animal off the table.
        /// </summary>
        private bool OnTop(Carcass c)
        {
            if ((c.transform.position - transform.position).sqrMagnitude > 16f) return false;
            Renderer trunk = c.Trunk;
            Vector3 local = transform.InverseTransformPoint(trunk != null ? trunk.bounds.center : BodyBounds(c).center);
            return Mathf.Abs(local.x + 0.2f) < 1.0f && Mathf.Abs(local.z) < 0.6f && local.y > TopHeight - 0.3f && local.y < TopHeight + 1.2f;
        }

        private static Bounds BodyBounds(Carcass c)
        {
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? b : new Bounds(c.transform.position, Vector3.one * 0.5f);
        }

        private void Seat(Carcass c)
        {
            Seated = c;
            SetFrozen(c, true);
            // Back to the wall, legs toward the aisle, head away from the tray.
            Vector3 aisle = transform.forward;
            if (Vector3.Dot(aisle, transform.parent.TransformPoint(new Vector3(0f, 0f, transform.localPosition.z)) - transform.position) < 0f) aisle = -aisle;
            c.LieDown(BodySpot + Vector3.up * 0.01f, -transform.right, -aisle);
            if (c.Networked) c.Net.ServerSendPose();
            Sfx.Play2D(Sfx.HeavyStep, 0.6f);
        }

        private static void SetFrozen(Carcass c, bool frozen)
        {
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>())
            {
                if (frozen) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.isKinematic = frozen;
            }
        }

        private void DrawTray()
        {
            drawnVersion = ShipStock.Version;
            foreach (GameObject g in trayBlobs) if (g != null) Destroy(g);
            trayBlobs.Clear();
            int shown = 0;
            foreach (OrganInstance o in ShipStock.Items)
            {
                if (shown >= MostOnTray) break;
                Transform b = OrganShapes.Build(o, transform, TrayLocal(shown), TrayRadius);
                b.localRotation = Quaternion.Euler(0f, 90f + shown * 53 % 60 - 30f, 0f);
                trayBlobs.Add(b.gameObject);
                shown++;
            }
        }

        // ---------- interaction ----------

        /// <summary>What a cut would open now: the carcass on the table, else a big one lying within 3 m.</summary>
        public Carcass Target()
        {
            if (Seated != null && !Seated.Cut) return Seated;
            Carcass best = null;
            float bestD = BigReach;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || c.Cut || c.IsCarried) continue;
                // A crewmate's machine doesn't seat bodies (the host does): the one lying on the top is the one.
                if (!c.DragOnly && Networking.Net.IsClientOnly && OnTop(c)) return c;
                if (!c.DragOnly) continue;
                float d = Vector3.Distance(BodyBounds(c).center, BodySpot);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        public override string TaskName => "Cut";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            Carcass t = Target();
            return new InteractionInfo
            {
                Title = "Cutting table",
                Details = t == null ? "" : t.Label,
                Hint = t != null && t == Occupant ? $"Tap {Keys.Label(GameKey.Interact)}: Lift it off" : null,
                Action = t != null && t.Opened ? "Hold E: Take out the rest" : "Hold E: Cut open",
                HoldSeconds = 0.6f,
                Allowed = t != null,
                Reason = "Put a carcass on the table"
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            Carcass t = Target();
            if (t == null || CutView.Current != null) return false;
            if (Networking.Net.IsClientOnly)
            {
                // The host checks it, rolls the organs and answers (NetGame.CutBeginRpc -> ClientBeginCut).
                var obj = t.GetComponent<Unity.Netcode.NetworkObject>();
                if (obj == null || !obj.IsSpawned) return false;
                Networking.NetGame.Instance?.CutRequestRpc(obj.NetworkObjectId);
                return true;
            }
            if (ServerBeginCut(t, Networking.Net.LocalId) == null) { Hud.Toast("Someone is already cutting it", 2f); return false; }
            CutView view = CutView.Begin(t);
            if (view == null) t.CutBy = Networking.NetCarryable.Nobody;
            return view != null;
        }

        // ---------- co-op cutting: the host rolls and decides, the cutter cuts, everyone aboard sees ----------

        /// <summary>Host: may this client cut the body now? Locks it to them, returns their bolts, and gives back the rolled organs (null = no).</summary>
        public static string ServerBeginCut(Carcass c, ulong who)
        {
            if (c == null || c.Cut || c.IsCarried || Instance == null) return null;
            if (c.CutBy != Networking.NetCarryable.Nobody && c.CutBy != who) return null;
            if (c != Instance.Target() && !(c.DragOnly && Vector3.Distance(BodyBounds(c).center, Instance.BodySpot) < BigReach + 0.5f) && !Instance.OnTop(c)) return null;
            c.CutBy = who;
            c.CutStartedAt = Time.time;
            c.ServerReturnBolts(who); // cutting it open gives the bolts back too
            if (DevActions.LegendaryNextCut)
            {
                DevActions.LegendaryNextCut = false;
                Organs.ForceLegendary(c.Organs, c.SpeciesId, c.Size, c.Pay);
            }
            return (c.Opened ? OpenedMark : "") + Organs.Encode(c.Organs);
        }

        /// <summary>Put in front of the organs sent to a crewmate when the body has been opened already.</summary>
        private const string OpenedMark = "\u0002";

        /// <summary>A crewmate's machine: the host said yes; open the cut view with the host's organs.</summary>
        public static void ClientBeginCut(Carcass c, string organs)
        {
            if (c == null) return;
            c.Opened = organs.StartsWith(OpenedMark, System.StringComparison.Ordinal);
            c.SetOrgans(Organs.Decode(c.Opened ? organs.Substring(OpenedMark.Length) : organs));
            if (CutView.Begin(c) == null)
            {
                var obj = c.GetComponent<Unity.Netcode.NetworkObject>();
                if (obj != null && obj.IsSpawned) Networking.NetGame.Instance?.CutClosedRpc(obj.NetworkObjectId, true);
            }
        }

        // How a crewmate reports a cut in one number: ten bits each for damaged, ruined and still inside (in the order of the
        // body's list as it was before this message), and one for "the hide is open".
        private const int MostOrgans = 10, OpenBit = 30;

        /// <summary>A crewmate's report: the state of what is in the body, and which one just came out (null = none).</summary>
        public static int Pack(List<OrganInstance> inside, OrganInstance cameOut, bool opened)
        {
            int mask = opened ? 1 << OpenBit : 0;
            for (int i = 0; i < inside.Count && i < MostOrgans; i++)
            {
                if (inside[i].Condition == OrganCondition.Nicked) mask |= 1 << i;
                if (inside[i].Condition == OrganCondition.Burst) mask |= 1 << (MostOrgans + i);
                if (inside[i] != cameOut) mask |= 1 << (MostOrgans * 2 + i);
            }
            return mask;
        }

        /// <summary>A boss's heart: however clumsy the cut, it is never worse than damaged.</summary>
        public static bool Promised(Carcass c, OrganInstance o) => c != null && c.IsBoss && !o.Def.IsFind && o.Def.Rarity == Rarity.Legendary;

        /// <summary>Host: a crewmate's cut got further. The damage goes onto the host's organs; what came out goes into the stock at
        /// once (the deed hooks fire here) and everyone else aboard sees it. With nothing left inside the cut is finished.</summary>
        public static void ServerFinishCut(Carcass c, ulong who, int report)
        {
            if (c == null || c.Cut || c.CutBy != who && c.CutBy != Networking.NetCarryable.Nobody) return;
            var cameOut = new List<OrganInstance>();
            for (int i = 0; i < c.Organs.Count && i < MostOrgans; i++)
            {
                OrganInstance o = c.Organs[i];
                bool ruined = (report & (1 << (MostOrgans + i))) != 0, damaged = ruined || (report & (1 << i)) != 0;
                if (damaged && o.Condition == OrganCondition.Intact) Organs.SetCondition(o, OrganCondition.Nicked);
                if (ruined && !Promised(c, o)) Organs.SetCondition(o, OrganCondition.Burst);
                if ((report & (1 << (MostOrgans * 2 + i))) == 0) cameOut.Add(o);
            }
            if ((report & (1 << OpenBit)) != 0) c.Opened = true;
            foreach (OrganInstance o in cameOut)
            {
                c.TakeOut(o);
                ShipStock.Add(o);
            }
            c.CutStartedAt = Time.time; // still at it
            if (c.Opened && c.Organs.Count == 0)
            {
                c.Cut = true;
                ShipStock.NoteCut(c.SpeciesId, c.Taken, who == Networking.Net.LocalId);
            }
            LastServerCut = $"{c.SpeciesId}: {c.Taken.Count} organs out, {c.Organs.Count} left inside";
            if (cameOut.Count > 0) BroadcastReveal(cameOut, BodyBounds(c).center, who);
        }

        /// <summary>Host: the cutter's view closed. A finished body is cleared away; a cancelled one is free again.</summary>
        public static void ServerCloseCut(Carcass c, ulong who, bool cancelled)
        {
            if (c == null || c.CutBy != who) return;
            if (c.Cut) Remains(c);
            else c.CutBy = Networking.NetCarryable.Nobody;
        }

        /// <summary>Host: the organs come out for everyone else (the cutter has the close-up).</summary>
        public static void BroadcastReveal(List<OrganInstance> organs, Vector3 at, ulong cutter)
        {
            if (!Networking.Net.IsOnline || Networking.NetGame.Instance == null) return;
            Networking.NetGame.Instance.CutRevealRpc(Organs.Encode(organs), at, cutter);
        }

        /// <summary>For tests: what the host did with the last crewmate's cut.</summary>
        public static string LastServerCut = "";

        /// <summary>After a cut: the carcass becomes a small remains mesh that shrinks away (the host removes the body for everyone).</summary>
        public static void Remains(Carcass c)
        {
            if (c == null) return;
            if (Networking.Net.IsClientOnly) return; // the host clears it away when the cutter's view closes
            Bounds b = BodyBounds(c);
            if (Instance != null && Instance.Seated == c) Instance.Seated = null;
            Vector3 bottom = new Vector3(b.center.x, b.min.y, b.center.z);
            if (Networking.Net.IsOnline) Networking.NetGame.Instance?.RemainsRpc(bottom, b.size);
            RemainsAt(bottom, b.size);
            c.CutBy = Networking.NetCarryable.Nobody;
            Carcass.All.Remove(c);
            Destroy(c.gameObject);
        }

        /// <summary>The small remains mesh that shrinks away (every machine draws its own).</summary>
        public static void RemainsAt(Vector3 bottom, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Remains";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = bottom + Vector3.up * 0.04f;
            go.transform.localScale = new Vector3(Mathf.Min(0.5f, size.x * 0.5f), 0.08f, Mathf.Min(0.4f, size.z * 0.5f));
            go.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(new Color(0.55f, 0.43f, 0.3f), Surface.Organic);
            go.AddComponent<RemainsFade>();
            remains.Add(go);
        }

        private class RemainsFade : MonoBehaviour
        {
            private float t;
            private Vector3 start;
            private void Start() => start = transform.localScale;
            private void Update()
            {
                t += Time.deltaTime;
                transform.localScale = start * Mathf.Clamp01(1f - (t - 4f) / 5f);
                if (t > 9f) Destroy(gameObject);
            }
        }
    }
}
