using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>Walking to an Animal Call: a calm walk to a new home, dropped the moment it flees or fights.</summary>
    public partial class Creature
    {
        private const float CallSeconds = 120f, CallPace = 0.8f, CallArrived = 2.5f;
        /// <summary>After arriving, this long before your scent counts again (it came to the call knowing someone was there).</summary>
        private const float SettleSeconds = 20f;
        private float calledUntil, settledUntil;

        /// <summary>Walking to a call, or just arrived: scent doesn't alarm it (sight, noise and wounds still do).</summary>
        public bool IgnoresScent => Time.time < settledUntil;

        /// <summary>The day this animal last came to a call (AnimalCall).</summary>
        public int CalledDay { get; set; }
        /// <summary>Where it is walking to, while <see cref="Called"/>.</summary>
        public Vector3 CallSpot { get; private set; }
        public bool Called => Time.time < calledUntil;
        public Vector3 HomeCentre => home;

        public void CallTo(Vector3 homeCentre, Vector3 spot, float radius, bool trusting = true)
        {
            SetHome(homeCentre, radius);
            CallSpot = spot;
            calledUntil = Time.time + CallSeconds;
            settledUntil = trusting ? calledUntil : 0f;
            nextPath = 0f;
        }

        /// <summary>True while the walk has the legs (from the Brain's Wander state).</summary>
        private bool CallWalk(float speed)
        {
            if (!Called || brain.HoldStill) return false;
            if (FlatDistance(CallSpot) < CallArrived)
            {
                calledUntil = 0f;
                if (settledUntil > 0f) settledUntil = Time.time + SettleSeconds;
                return false;
            }
            agent.speed = speed * CallPace;
            MoveTo(CallSpot);
            return true;
        }

        private void EndCall() => calledUntil = settledUntil = 0f;
    }
}
