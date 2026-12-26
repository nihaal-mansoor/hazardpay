using HazardPay.Core;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>Where the body in your arms goes when you press E.</summary>
    public enum CarryPlace { None, Table, Buggy, Chute }

    /// <summary>
    /// With a body in your arms next to the cutting table, the buggy or the Intake Chute, E puts it exactly where it belongs: laid
    /// on the table, strapped into the bed, or sold. No aiming and no balancing.
    /// </summary>
    public partial class PlayerCarry
    {
        private const float PlaceReach = 2.6f, PlaceAngle = 65f;
        /// <summary>Once offered, a place stays offered this much further out: the buggy settling on its springs must not take the prompt away under your finger.</summary>
        private const float KeepReach = 0.5f, KeepAngle = 15f;

        /// <summary>What E does with the body right now.</summary>
        public CarryPlace Place { get; private set; }

        /// <summary>The prompt while carrying: "Put on the table".</summary>
        public string PlaceAction
        {
            get
            {
                switch (Place)
                {
                    case CarryPlace.Table: return "Put on the table";
                    case CarryPlace.Buggy: return "Load onto the buggy";
                    case CarryPlace.Chute: return $"Sell it whole ({Names.Scrip(((Carcass)Item).ChuteValue)})";
                    default: return "Put down";
                }
            }
        }

        private CarryPlace FindPlace()
        {
            if (!(Item is Carcass c) || c.DragOnly || Together) return CarryPlace.None;
            CarryPlace best = CarryPlace.None;
            float bestScore = float.MaxValue;
            CutTable table = CutTable.Instance;
            if (table != null && table.Occupant == null) Consider(CarryPlace.Table, table.GetComponent<Collider>(), ref best, ref bestScore);
            // Anywhere round the buggy: whoever walks up to it with a body in their arms wants it loaded, also at the cab or the hood.
            Buggy buggy = Buggy.Instance;
            if (buggy != null && buggy.Bed != null && buggy.Bed.SeemsToHaveRoomFor(c))
                Consider(CarryPlace.Buggy, buggy.ClosestPoint(refs.Camera.transform.position), ref best, ref bestScore);
            DepositChute chute = DepositChute.Instance;
            if (chute != null) Consider(CarryPlace.Chute, chute.GetComponentInChildren<Collider>(), ref best, ref bestScore);
            return best;
        }

        private void Consider(CarryPlace place, Collider at, ref CarryPlace best, ref float bestScore)
        {
            if (at != null) Consider(place, at.bounds.ClosestPoint(refs.Camera.transform.position), ref best, ref bestScore);
        }

        private void Consider(CarryPlace place, Vector3 at, ref CarryPlace best, ref float bestScore)
        {
            Transform cam = refs.Camera.transform;
            Vector3 gap = Flat(at - cam.position);
            float distance = gap.magnitude;
            bool offered = place == Place;
            if (distance > PlaceReach + (offered ? KeepReach : 0f)) return;
            float angle = gap.magnitude < 0.6f ? 0f : Vector3.Angle(Flat(cam.forward), gap);
            if (angle > PlaceAngle + (offered ? KeepAngle : 0f)) return;
            float score = distance + angle * 0.03f;
            if (score >= bestScore) return;
            best = place;
            bestScore = score;
        }

        /// <summary>E while carrying: into its place if there is one here, else on the ground.</summary>
        public void PutDown()
        {
            CarryPlace where = Place;
            Carryable item = Item;
            Place = CarryPlace.None;
            Drop();
            if (refs.Interactor != null) refs.Interactor.WaitForRelease(); // the same press must not pick it straight up again
            if (where == CarryPlace.None || !(item is Carcass c)) return;
            if (Networking.Net.IsClientOnly) { if (item.Networked) item.Net.PlaceRpc((byte)where); }
            else if (!ServerPlace(c, where)) Sfx.Play2D(Sfx.Deny);
        }

        /// <summary>Host or solo: puts a body that was just let go where it belongs. False if there is no room (it stays where it fell).</summary>
        public static bool ServerPlace(Carcass c, CarryPlace where)
        {
            if (c == null || c.IsCarried || c.Cut || c.DragOnly) return false;
            switch (where)
            {
                case CarryPlace.Table: return CutTable.Instance != null && Near(c, CutTable.Instance.BodySpot) && CutTable.Instance.TryPut(c);
                case CarryPlace.Buggy: return Buggy.Instance != null && Near(c, Buggy.Instance.transform.position) && Buggy.Instance.Bed.TryStrap(c);
                case CarryPlace.Chute: return DepositChute.Instance != null && Near(c, DepositChute.Instance.transform.position) && c.Sell(handedIn: true);
                default: return false;
            }
        }

        private static bool Near(Carcass c, Vector3 spot) => Flat(c.transform.position - spot).magnitude < 7f;
    }
}
