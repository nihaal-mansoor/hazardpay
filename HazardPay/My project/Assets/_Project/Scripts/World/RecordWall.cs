using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>The Record Wall aboard (T8 item 4): the biggest of each species ever brought down from this PC, and who did it (a crew sees the host's).</summary>
    public class RecordWall : MonoBehaviour
    {
        public const int Rows = 6;
        public const string Empty = "No records yet.\nGo and make one.";

        public TextMesh Text;
        /// <summary>Crewmates: what the host's wall says (NetGame sends it). Null alone or as host: this PC's own records.</summary>
        public static string HostBoard;
        private string shown;
        private int shownVersion = -1;

        private void Update()
        {
            if (Text == null) return;
            if (HostBoard == null && shown != null && shownVersion == HuntRecords.Version) return;
            string board = HostBoard ?? Board();
            shownVersion = HostBoard == null ? HuntRecords.Version : -1;
            if (board == shown) return;
            shown = board;
            Text.text = board;
            TextFit.Refit(Text);
        }

        /// <summary>One line per species, biggest first. <paramref name="you"/> replaces "You" on records made alone, for other people's screens.</summary>
        public static string Board(string you = null)
        {
            List<SpeciesRecord> rows = HuntRecords.All.Where(r => r.kills > 0).OrderByDescending(r => r.biggest).Take(Rows).ToList();
            if (rows.Count == 0) return Empty;
            var sb = new StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (SpeciesRecord r in rows)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(r.species.ToUpperInvariant()).Append("   x").Append(r.biggest.ToString("0.00", inv)).Append("   ").Append(you != null && r.biggestBy == "You" ? you : r.biggestBy);
            }
            return sb.ToString();
        }
    }
}
