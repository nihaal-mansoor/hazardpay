using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// The UI Toolkit panel settings must be a saved asset: only then does the editor assign the text-shaping data
    /// (ICU) that standalone builds need. A PanelSettings made with CreateInstance at runtime has none, and in a build
    /// every UI text throws ("ICU Data not available") and the game breaks. UiRoot loads this asset from Resources.
    /// Run: exec HazardPay.EditorTools.PanelSettingsMaker.Make
    /// </summary>
    public static class PanelSettingsMaker
    {
        public const string AssetPath = "Assets/_Project/UI/Resources/HazardPayUI/PanelSettings.asset";

        public static string Make()
        {
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(AssetPath);
            bool created = ps == null;
            if (created) ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = "PanelSettings";
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/_Project/UI/Resources/HazardPayUI/Theme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 1f;
            ps.sortingOrder = 0;
            ps.clearColor = false;
            if (created) AssetDatabase.CreateAsset(ps, AssetPath);
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"ok: {(created ? "created" : "updated")} {AssetPath} (theme {(ps.themeStyleSheet != null ? "set" : "MISSING")})";
        }
    }
}
