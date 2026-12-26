using System.Collections.Generic;
using HazardPay.Creatures;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// The places in Bloomfen its animals know: the glowing pools (Bellows hide in them, Stilts fish in them) and the islets, one
    /// of which is the Old Island. WorldBuilder.Bloomfen.cs fills the lists, the same on every machine.
    /// </summary>
    public static class Bloomfen
    {
        public struct Pool
        {
            public Vector3 Centre;
            public float Radius;
        }

        public static readonly List<Pool> Pools = new List<Pool>();
        public static readonly List<Islet> Islets = new List<Islet>();

        public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>The nearest pool the caller doesn't rule out, or -1.</summary>
        public static int NearestPool(Vector3 from, System.Func<int, bool> skip = null)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < Pools.Count; i++)
            {
                if (skip != null && skip(i)) continue;
                float d = Flat(Pools[i].Centre, from);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>The pool this point is in (with a margin round it), or -1.</summary>
        public static int PoolAt(Vector3 p, float margin = 0f)
        {
            for (int i = 0; i < Pools.Count; i++)
                if (Flat(Pools[i].Centre, p) < Pools[i].Radius + margin) return i;
            return -1;
        }

        /// <summary>The nearest islet that is still in its place, or -1.</summary>
        public static int NearestIslet(Vector3 from, float within)
        {
            int best = -1;
            for (int i = 0; i < Islets.Count; i++)
            {
                if (Islets[i] == null || !Islets[i].InPlace) continue;
                float d = Flat(Islets[i].transform.position, from);
                if (d < within) { within = d; best = i; }
            }
            return best;
        }
    }

    /// <summary>A small island you can walk up. When the Old Island gets up from this spot it is hidden until the ship has left.</summary>
    public class Islet : MonoBehaviour
    {
        public bool InPlace { get; private set; } = true;

        /// <summary>The boss has taken its place.</summary>
        public void Hide() => Show(false);

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (!InPlace && gm != null && gm.State != RunState.Landed) Show(true);
        }

        private void Show(bool on)
        {
            if (on == InPlace) return;
            InPlace = on;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
            foreach (NavMeshObstacle o in GetComponentsInChildren<NavMeshObstacle>(true)) o.enabled = on;
        }
    }

    /// <summary>Bloomfen's water and lanterns: a faint shine by day, a soft glow with real light from dusk to dawn.</summary>
    public class BloomfenGlow : MonoBehaviour
    {
        private const float DayShare = 0.25f, FadePerSecond = 0.25f, Breath = 0.12f;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public readonly List<(Material material, Color colour)> Materials = new List<(Material, Color)>();
        public readonly List<(Light light, float intensity)> Lights = new List<(Light, float)>();

        private float share = DayShare;

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            DayCycle day = gm != null ? gm.DayCycle : null;
            bool dark = day != null && day.Running && (day.IsNight || day.Phase == DayPhase.Dusk || day.Phase == DayPhase.Dawn);
            share = Mathf.MoveTowards(share, dark ? 1f : DayShare, FadePerSecond * Time.deltaTime);
            float shown = share * (1f + Mathf.Sin(Time.time * 0.8f) * Breath);
            foreach ((Material m, Color c) in Materials)
                if (m != null) m.SetColor(Emission, c * shown);
            bool lit = share > DayShare + 0.02f;
            foreach ((Light l, float full) in Lights)
            {
                if (l == null) continue;
                if (l.enabled != lit) l.enabled = lit;
                if (lit) l.intensity = full * Mathf.InverseLerp(DayShare, 1f, share) * (1f + Mathf.Sin(Time.time * 0.8f) * Breath);
            }
        }
    }
}
