using System.Collections.Generic;
using HazardPay.Data;

namespace HazardPay.Core
{
    /// <summary>Which Blender model shows each item (tools/blender/items.py, models named item_&lt;slug&gt;).</summary>
    public static class ItemModels
    {
        private static readonly Dictionary<string, string> slugs = new Dictionary<string, string>
        {
            { "Scuttler Carapace", "item_carapace" }, { "Gilded Carapace", "item_gilded_carapace" },
            { "Rustback Shell", "item_rustback_shell" }, { "Gilded Rustback Shell", "item_gilded_rustback_shell" },
            { "Lurker Gland", "item_lurker_gland" }, { "Gilded Lurker Gland", "item_gilded_lurker_gland" },
            { ".38 Rounds", "item_pistol_rounds" }, { "Patch Kit", "item_patch_kit" }, { "Brood Lure", "item_brood_lure" },
            { "Burrow Mother Trophy", "item_burrow_mother_trophy" }, { "Copper Coil", "item_copper_coil" },
            { "Battery Pack", "item_battery_pack" }, { "Gauge Cluster", "item_gauge_cluster" }, { "Flight Recorder", "item_flight_recorder" },
            { "Tallow Brick", "item_tallow_brick" }, { "Siphon Pouch", "item_siphon_pouch" }, { "Rendering Ledger", "item_rendering_ledger" },
            { "Walkie-Talkie", "item_walkie_talkie" }, { "Brood Sac", "item_brood_sac" }, { "Flashlight", "item_flashlight" },
            { "Survey Tablet", "item_survey_tablet" }, { "Glow Sticks", "item_glow_sticks" }, { "Glow Stick", "item_glow_stick" },
            { "Signal Flares", "item_signal_flares" }, { "Burning Flare", "item_burning_flare" }, { "Vat Valve", "item_vat_valve" },
            { "Night Shift Tags", "item_night_shift_tags" }, { "Tallow Reserve Drum", "item_tallow_reserve_drum" },
        };

        /// <summary>The Animal Call (a placeholder): a flared wooden horn with brass bands, mouthpiece toward -z.</summary>
        public static void BuildCall(UnityEngine.Transform parent, UnityEngine.Vector3 at)
        {
            var wood = new UnityEngine.Color(0.45f, 0.27f, 0.14f);
            var brass = new UnityEngine.Color(0.79f, 0.6f, 0.2f);
            var along = new UnityEngine.Vector3(90f, 0f, 0f);
            UnityEngine.Mesh round = LowPoly.Prism(8);
            World.PropKit.Piece(parent, round, at + new UnityEngine.Vector3(0f, 0f, -0.085f), new UnityEngine.Vector3(0.026f, 0.05f, 0.026f), brass, along);
            World.PropKit.Piece(parent, round, at + new UnityEngine.Vector3(0f, 0f, -0.02f), new UnityEngine.Vector3(0.05f, 0.08f, 0.05f), wood, along);
            World.PropKit.Piece(parent, round, at + new UnityEngine.Vector3(0f, 0f, 0.028f), new UnityEngine.Vector3(0.062f, 0.016f, 0.062f), brass, along);
            World.PropKit.Piece(parent, round, at + new UnityEngine.Vector3(0f, 0f, 0.07f), new UnityEngine.Vector3(0.078f, 0.068f, 0.078f), wood, along);
            World.PropKit.Piece(parent, round, at + new UnityEngine.Vector3(0f, 0f, 0.115f), new UnityEngine.Vector3(0.11f, 0.022f, 0.11f), brass, along);
        }

        /// <summary>The model name for an item, or null when it has none (or the model isn't in the library).</summary>
        public static string SlugFor(ItemData item)
        {
            if (item == null) return null;
            string slug = null;
            if (item == Content.PistolPickup) slug = "notary";
            else slugs.TryGetValue(item.displayName, out slug);
            return slug != null && Models.Has(slug) ? slug : null;
        }
    }
}
