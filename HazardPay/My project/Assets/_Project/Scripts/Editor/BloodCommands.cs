using System.Globalization;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>Bridge commands for checking blood and the knife swing (exec HazardPay.EditorTools.BloodCommands.Spray "scuttler 3").</summary>
    public static class BloodCommands
    {
        private static Creature last;

        /// <summary>Spawns a frozen creature 1.7 m ahead and hits it N times with the knife: "scuttler 3", "rustback 2 weak", "lurker 4 kill".</summary>
        public static string Spray(string spec)
        {
            string[] p = spec.Split(' ');
            var player = GameManager.Instance.Player;
            CreatureData data = p[0] switch
            {
                "rustback" => Content.Rustback,
                "lurker" => Content.PipeLurker,
                "siphon" => Content.Siphon,
                "boss" => Content.BurrowMother,
                _ => Content.Scuttler,
            };
            int hits = p.Length > 1 ? int.Parse(p[1], CultureInfo.InvariantCulture) : 1;
            bool weak = spec.Contains("weak"), kill = spec.Contains("kill");
            if (last == null || last.IsDead || last.Data != data)
            {
                Vector3 flat = player.transform.forward;
                flat.y = 0f;
                Vector3 pos = player.transform.position + flat.normalized * (data == Content.BurrowMother ? 6f : 1.7f);
                if (UnityEngine.AI.NavMesh.SamplePosition(pos, out UnityEngine.AI.NavMeshHit nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) pos = nh.position;
                last = Creature.Build(data, pos, false, false, false, CreatureVariant.Normal, player, false);
                last.enabled = false;
                last.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            }
            Collider body = null;
            foreach (Collider c in last.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (weak ? c.GetComponent<WeakPoint>() != null : c.GetComponent<WeakPoint>() == null && c.GetComponent<ArmorPlate>() == null) { body = c; break; }
            }
            if (body == null) body = last.GetComponentInChildren<Collider>();
            Vector3 dir = player.transform.forward;
            int landed = 0;
            for (int i = 0; i < hits; i++)
            {
                if (last.IsDead) break;
                HitResult r = last.TakeHit(new HitInfo
                {
                    Damage = kill && i == hits - 1 ? 9999f : 8f, WeakMultiplier = 2f, Collider = body,
                    Point = body.bounds.center + Random.insideUnitSphere * 0.1f, Direction = dir, Melee = true
                });
                if (r.Landed) landed++;
            }
            return $"{data.displayName}: {landed}/{hits} hits, dead={last.IsDead}";
        }

        /// <summary>One-shot setup (other agents move the player): teleports to a flat spot facing +Z, then Sprays. "scuttler 3 [weak|kill]".</summary>
        public static string Scene(string spec)
        {
            last = null;
            PlaytestCommands.ClearCreatures();
            PlaytestCommands.TeleportTo("12,0.2,-20");
            PlaytestCommands.LookAt("12,0.35,-18.3");
            string r = Spray(spec);
            PlaytestCommands.LookAt("12,0.7,-18.3");
            return r;
        }

        /// <summary>Fires the selected gun once (optionally in slow motion: arg = time scale).</summary>
        public static string Fire(string scale)
        {
            Time.timeScale = string.IsNullOrEmpty(scale) ? 1f : float.Parse(scale, CultureInfo.InvariantCulture);
            GameManager.Instance.Player.GetComponent<HazardPay.Player.WeaponController>().DebugFire();
            return $"timeScale={Time.timeScale}";
        }

        /// <summary>Forgets the test creature so the next Spray spawns a new one.</summary>
        public static string Reset()
        {
            last = null;
            return "ok";
        }
    }
}
