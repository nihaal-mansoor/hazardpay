using System.Collections.Generic;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>Who lives at a site: a creature type and how many the site keeps topped up.</summary>
    public struct Resident
    {
        public CreatureData Data;
        public int Count;
        /// <summary>Spawned as a pack (3 with a crested leader) instead of singles.</summary>
        public bool Pack;
        /// <summary>Buried at an ambush point (Pipe Lurkers).</summary>
        public bool Ambush;
        /// <summary>Hunts the player on sight.</summary>
        public bool Aggressive;

        public Resident(CreatureData data, int count, bool pack = false, bool ambush = false, bool aggressive = false)
        {
            Data = data;
            Count = count;
            Pack = pack;
            Ambush = ambush;
            Aggressive = aggressive;
        }
    }

    /// <summary>
    /// A named place on a planet (docs/LEVEL-DESIGN.md, 3.1): a landmark, an area, and the creatures that live there.
    /// The spawner keeps each site populated (refilling after a while when you clear it), and creatures stay near home.
    /// </summary>
    public class SiteInfo
    {
        public string Name;
        /// <summary>One line shown under the name when you arrive ("Scuttler nests").</summary>
        public string Blurb;
        public Vector3 Centre;
        public float Radius;
        public readonly List<Vector3> SpawnPoints = new List<Vector3>();
        public readonly List<Vector3> AmbushPoints = new List<Vector3>();
        public Resident[] Day = new Resident[0];
        public Resident[] Night = new Resident[0];
        /// <summary>Salvage lying around the site, rolled fresh each landing: (item, min, max).</summary>
        public (ItemData Item, int Min, int Max)[] Salvage = new (ItemData, int, int)[0];
        /// <summary>The open land between sites: never announced, residents roam anywhere.</summary>
        public bool Hidden;
        /// <summary>When the site may next refill one creature (set by the spawner).</summary>
        public float NextRefill;

        public bool Contains(Vector3 p)
        {
            Vector3 d = p - Centre;
            d.y = 0f;
            return d.magnitude <= Radius;
        }
    }

    /// <summary>All the sites on the current planet.</summary>
    public static class Sites
    {
        public static readonly List<SiteInfo> All = new List<SiteInfo>();

        public static SiteInfo At(Vector3 p)
        {
            foreach (SiteInfo s in All)
                if (!s.Hidden && s.Contains(p)) return s;
            return null;
        }

        public static SiteInfo Add(string name, string blurb, Vector3 centre, float radius)
        {
            var s = new SiteInfo { Name = name, Blurb = blurb, Centre = centre, Radius = radius };
            All.Add(s);
            return s;
        }
    }
}
