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
        /// <summary>Legacy flag, ignored by the creature AI (temperament decides).</summary>
        public bool Aggressive;
        /// <summary>Spawns asleep: stays put and senses a quarter as well until something wakes it (the cold-store Rustback).</summary>
        public bool Sleeping;
        /// <summary>Fierce: notices you three times as fast and goes straight for you once aware (the Nest's brood at night).</summary>
        public bool Fierce;
        /// <summary>Spawned as a grazing herd of 5 to 9 (Kiters); Count is how many animals the site keeps in all.</summary>
        public bool Herd;

        public Resident(CreatureData data, int count, bool pack = false, bool ambush = false, bool aggressive = false,
            bool sleeping = false, bool fierce = false, bool herd = false)
        {
            Herd = herd;
            Sleeping = sleeping;
            Fierce = fierce;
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
        /// <summary>Region id when this is a region-wide resident entry (the spawner spreads them around the contractors), else 0.</summary>
        public int Region;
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
