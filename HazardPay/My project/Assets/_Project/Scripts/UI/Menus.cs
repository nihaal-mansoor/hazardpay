using HazardPay.Core;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Full-screen menus, drawn by the HUD: main menu, pause, settings (tabbed), and the end-of-run report.
    /// Rules: no walls of text (instructions live on the ship's notice board and in the objective list),
    /// buttons on the left or centred, the hovered row turns olive with a white outline.
    /// </summary>
    public static class Menus
    {
        private const string Version = "v0.3 prototype";

        private static GUIStyle buttonLeft, logoSub, endTitle;

        private static GUIStyle ButtonLeft => buttonLeft != null && buttonLeft.font == UiKit.LabelBold.font
            ? buttonLeft
            : buttonLeft = new GUIStyle(UiKit.LabelBold) { alignment = TextAnchor.MiddleLeft, wordWrap = false };

        private static GUIStyle LogoSub => logoSub != null && logoSub.font == UiKit.SmallBold.font
            ? logoSub
            : logoSub = new GUIStyle(UiKit.SmallBold) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };

        private static GUIStyle EndTitle => endTitle != null && endTitle.font == UiKit.Big.font
            ? endTitle
            : endTitle = new GUIStyle(UiKit.Big) { alignment = TextAnchor.MiddleLeft, fontSize = 50 };

        // ---------- Main menu ----------

        public static void DrawMainMenu(GameManager gm, Hud hud)
        {
            float w = UiKit.Width, h = UiKit.Height;

            // Darken the live scene behind, more on the left where the buttons are.
            UiKit.Rect(new Rect(0, 0, w, h), new Color(0.03f, 0.02f, 0.08f, 0.35f));
            for (int i = 0; i < 12; i++)
                UiKit.Rect(new Rect(0, 0, 60f * (12 - i), h), new Color(0.02f, 0.02f, 0.06f, 0.05f));

            // Logo.
            UiKit.Shadow(new Rect(0, 130f, w, 150f), "HAZARD PAY", UiKit.Logo, Color.white);
            var stripe = new Rect(w / 2f - 380f, 282f, 760f, 12f);
            UiKit.Stripes(stripe);
            UiKit.Border(stripe, new Color(0f, 0f, 0f, 0.6f), 1f);
            UiKit.Shadow(new Rect(0, 302f, w, 30f), $"A  {Names.CorpUpper}  CONTRACT", LogoSub, UiKit.Dim);

            // Profile (top right), version (top left).
            Progression.GetLevel(gm.Balance, out int level, out _, out _);
            var profile = new Rect(w - 420f, 56f, 360f, 44f);
            UiKit.Rect(profile, new Color(0f, 0f, 0f, 0.55f));
            UiKit.Border(profile, Color.white, 2f);
            UiKit.Shadow(profile, $"{Progression.Rank(level)}  ·  Lv {level}", UiKit.CenterBold, Color.white);
            UiKit.Shadow(new Rect(32f, 28f, 300f, 22f), Version, UiKit.Tiny, UiKit.Dim);

            // Buttons.
            float x = 96f, y = 560f;
            string hint = $"Begin a new contract on {Names.Planet1}.";
            var start = new Rect(x, y, 330f, 46f);
            if (UiKit.Button(start, "Start Contract", false, ButtonLeft)) gm.BeginRun();
            y += 52f;
            var settings = new Rect(x, y, 330f, 46f);
            if (UiKit.Button(settings, "Settings", false, ButtonLeft)) hud.ShowSettings = true;
            if (UiKit.Hover(settings)) hint = "Controls, audio and video.";
            y += 52f;
            var quit = new Rect(x, y, 330f, 46f);
            if (UiKit.Button(quit, "Quit to Desktop", false, ButtonLeft)) Quit();
            if (UiKit.Hover(quit)) hint = "See you next shift.";
            y += 76f;
            UiKit.Shadow(new Rect(x + 4f, y, 600f, 30f), hint, UiKit.Label, Color.white);
        }

        // ---------- Pause ----------

        public static void DrawPause(GameManager gm, Hud hud)
        {
            float w = UiKit.Width, h = UiKit.Height;
            UiKit.Darken(0.7f);

            const float bw = 320f, bh = 48f, gap = 8f;
            float x = w / 2f - bw / 2f, y = h / 2f - (5 * bh + 4 * gap) / 2f;
            UiKit.Shadow(new Rect(0, y - 70f, w, 40f), "PAUSED", UiKit.BigCenter, UiKit.Dim);

            if (UiKit.Button(new Rect(x, y, bw, bh), "Resume")) hud.TogglePause();
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Settings")) hud.ShowSettings = true;
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Unstuck"))
            {
                gm.Unstuck();
                hud.TogglePause();
            }
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Restart Contract")) gm.Restart();
            y += bh + gap;
            if (UiKit.Button(new Rect(x, y, bw, bh), "Quit to Desktop")) Quit();
        }

        // ---------- Settings ----------

        private enum Tab { Gameplay, Audio, Video, Controls }

        private static Tab tab;
        private static string description;

        private static readonly (string action, string keys)[] ControlList =
        {
            ("Interact: tap to use, hold to harvest / land / launch", "E"),
            ("Move", "W A S D"),
            ("Jump", "Space"),
            ("Sprint", "Shift"),
            ("Crouch", "C"),
            ("Attack", "Left click"),
            ("Reload", "R"),
            ("Kick", "V"),
            ("Heal (patch kit)", "Q"),
            ("Bag", "Tab"),
            ("Drop selected (hold: drop all loot)", "G"),
            ("Hotbar", "1 - 4"),
            ("Helmet lamp", "F"),
            ("Pause", "Esc"),
        };

        private const string TestKeys =
            "Prototype test keys:  F5 next time of day  ·  F6 +100 scrip  ·  F7 god mode  ·  F8 rare creature  ·  F9 free Brood Lure  ·  F10 art style";

        public static void DrawSettings(Hud hud)
        {
            float w = UiKit.Width, h = UiKit.Height;
            UiKit.Darken(0.75f);
            description = null;

            // Tabs across the top.
            string[] names = { "GAMEPLAY", "AUDIO", "VIDEO", "CONTROLS" };
            float tx = 120f, tw = (w - 240f - 3 * 18f) / 4f;
            for (int i = 0; i < names.Length; i++)
            {
                if (UiKit.Button(new Rect(tx, 76f, tw, 46f), names[i], (int)tab == i)) tab = (Tab)i;
                tx += tw + 18f;
            }

            var panel = new Rect(150f, 160f, 780f, 740f);
            UiKit.Panel(panel);
            float rx = panel.x + 10f, ry = panel.y + 10f, rw = panel.width - 20f;

            switch (tab)
            {
                case Tab.Gameplay:
                    Settings.MouseSensitivity = Slider(rx, ref ry, rw, "Mouse sensitivity", Settings.MouseSensitivity, 0.02f, 0.6f, "0.00",
                        "How fast the camera turns. You can also nudge it in game with [ and ].");
                    Settings.FieldOfView = Slider(rx, ref ry, rw, "Field of view", Settings.FieldOfView, 60f, 110f, "0",
                        "How wide you see. Higher shows more, but things look further away.");
                    Settings.InvertY = Toggle(rx, ref ry, rw, "Invert mouse Y", Settings.InvertY, "Moving the mouse up looks down.");
                    Settings.ScreenShake = Toggle(rx, ref ry, rw, "Screen shake", Settings.ScreenShake, "Camera shake from hits, kicks and the boss.");
                    break;
                case Tab.Audio:
                    Settings.MasterVolume = Slider(rx, ref ry, rw, "Master volume", Settings.MasterVolume, 0f, 1f, "%", "The volume of everything.");
                    Settings.EffectsVolume = Slider(rx, ref ry, rw, "Effects volume", Settings.EffectsVolume, 0f, 1f, "%",
                        "Weapons, creatures, footsteps and stations.");
                    break;
                case Tab.Video:
                    Settings.Fullscreen = Toggle(rx, ref ry, rw, "Fullscreen", Settings.Fullscreen, "Fill the whole screen, or play in a window.");
                    string[] q = QualitySettings.names;
                    int level = QualitySettings.GetQualityLevel();
                    int picked = Choice(rx, ref ry, rw, "Graphics quality", q.Length > 0 ? q[Mathf.Clamp(level, 0, q.Length - 1)] : "-",
                        "Lower it if the game stutters.");
                    if (picked != 0) Settings.Quality = (level + picked + q.Length) % Mathf.Max(1, q.Length);
                    string[] styles = { "Cel-shaded", "Plain", "Toon, no outlines" };
                    int style = (int)ArtStyle.Current;
                    int s = Choice(rx, ref ry, rw, "Art style", styles[Mathf.Clamp(style, 0, styles.Length - 1)],
                        "Cel-shaded is the game's look. The others are kept for comparison (F10).");
                    if (s != 0) ArtStyle.Set((style + s + styles.Length) % styles.Length);
                    break;
                case Tab.Controls:
                    foreach ((string action, string keys) in ControlList)
                    {
                        var row = new Rect(rx, ry, rw, 44f);
                        UiKit.Bevel(row, UiKit.Hover(row));
                        UiKit.Shadow(new Rect(row.x + 16f, row.y, row.width - 200f, row.height), action, RowLabel, Color.white);
                        float kw = Mathf.Max(44f, UiKit.Chip.CalcSize(new GUIContent(keys)).x + 22f);
                        UiKit.KeyChip(new Rect(row.xMax - kw - 12f, row.y + 8f, kw, 28f), keys);
                        ry += 50f;
                    }
                    description = TestKeys;
                    break;
            }

            // Description of the hovered setting (right).
            var desc = new Rect(panel.xMax + 30f, panel.y, w - panel.xMax - 30f - 150f, 0f);
            if (!string.IsNullOrEmpty(description))
            {
                desc.height = Mathf.Max(56f, UiKit.Label.CalcHeight(new GUIContent(description), desc.width - 32f) + 28f);
                UiKit.Rect(desc, new Color(0.13f, 0.12f, 0.28f, 0.85f));
                UiKit.Shadow(new Rect(desc.x + 16f, desc.y + 14f, desc.width - 32f, desc.height - 20f), description, UiKit.Label, Color.white);
            }

            var back = new Rect(100f, h - 96f, 200f, 46f);
            bool hot = UiKit.Hover(back);
            UiKit.Rect(back, hot ? UiKit.Olive : new Color(0.08f, 0.08f, 0.08f, 0.9f));
            UiKit.Border(back, Color.white, 2f);
            UiKit.Shadow(back, "Back", UiKit.CenterBold, Color.white);
            if (GUI.Button(back, GUIContent.none, GUIStyle.none)) hud.CloseSettings();
            UiKit.Shadow(new Rect(w - 520f, h - 92f, 420f, 40f), "SETTINGS", EndTitleRight, Color.white);
        }

        private static GUIStyle rowLabel, endTitleRight, slider, thumb;

        private static GUIStyle RowLabel => rowLabel != null && rowLabel.font == UiKit.LabelBold.font
            ? rowLabel
            : rowLabel = new GUIStyle(UiKit.LabelBold) { alignment = TextAnchor.MiddleLeft, wordWrap = false };

        private static GUIStyle EndTitleRight => endTitleRight != null && endTitleRight.font == UiKit.Big.font
            ? endTitleRight
            : endTitleRight = new GUIStyle(UiKit.Big) { alignment = TextAnchor.MiddleRight };

        private static Rect Row(float x, ref float y, float w, string label, string help)
        {
            var row = new Rect(x, y, w, 58f);
            bool hot = UiKit.Hover(row);
            if (hot) description = help;
            UiKit.Bevel(row, hot);
            UiKit.Shadow(new Rect(row.x + 16f, row.y, 360f, row.height), label + ":", RowLabel, Color.white);
            y += 64f;
            return row;
        }

        private static float Slider(float x, ref float y, float w, string label, float value, float min, float max, string format, string help)
        {
            Rect row = Row(x, ref y, w, label, help);
            var track = new Rect(row.x + 380f, row.y + row.height / 2f - 4f, 260f, 8f);
            UiKit.Rect(track, new Color(0.85f, 0.85f, 0.85f));
            UiKit.Rect(new Rect(track.x, track.y + track.height - 2f, track.width, 2f), new Color(0.55f, 0.55f, 0.55f));

            slider ??= new GUIStyle();
            thumb ??= new GUIStyle { fixedWidth = 24f, fixedHeight = 24f };
            float result = GUI.HorizontalSlider(new Rect(track.x - 12f, row.y + 17f, track.width + 24f, 24f), value, min, max, slider, thumb);

            float t = Mathf.InverseLerp(min, max, result);
            UiKit.Diamond(new Vector2(track.x + track.width * t, track.y + 4f), 18f, Color.white, new Color(0.3f, 0.3f, 0.3f));

            var box = new Rect(row.xMax - 84f, row.y + 9f, 72f, 40f);
            UiKit.Rect(box, new Color(0.2f, 0.27f, 0.32f, 0.95f));
            string shown = format == "%" ? $"{result * 100f:0}%" : result.ToString(format);
            UiKit.Shadow(box, shown, UiKit.SmallCenter, Color.white);
            return result;
        }

        private static bool Toggle(float x, ref float y, float w, string label, bool value, string help)
        {
            Rect row = Row(x, ref y, w, label, help);
            UiKit.Rect(new Rect(row.xMax - 62f, row.y + 15f, 28f, 28f), new Color(0f, 0f, 0f, 0.25f));
            UiKit.Checkbox(new Rect(row.xMax - 62f, row.y + 15f, 28f, 28f), value);
            return GUI.Button(row, GUIContent.none, GUIStyle.none) ? !value : value;
        }

        /// <summary>A row with "&lt; value &gt;"; returns -1, 0 or +1.</summary>
        private static int Choice(float x, ref float y, float w, string label, string value, string help)
        {
            Rect row = Row(x, ref y, w, label, help);
            var left = new Rect(row.x + 380f, row.y + 9f, 40f, 40f);
            var right = new Rect(row.xMax - 52f, row.y + 9f, 40f, 40f);
            int result = 0;
            if (UiKit.Button(left, "<")) result = -1;
            if (UiKit.Button(right, ">")) result = 1;
            UiKit.Shadow(new Rect(left.xMax, row.y, right.x - left.xMax, row.height), value, UiKit.CenterBold, UiKit.Yellow);
            return result;
        }

        // ---------- End of run ----------

        public static void DrawEndScreen(GameManager gm, bool victory)
        {
            float w = UiKit.Width, h = UiKit.Height;
            UiKit.Darken(0.6f);

            // Header band with a badge.
            var band = new Rect(90f, 50f, w - 180f, 76f);
            UiKit.Rect(band, victory ? new Color(0.1f, 0.2f, 0.12f, 0.88f) : new Color(0.25f, 0.13f, 0.12f, 0.88f));
            Color badge = victory ? UiKit.Green : UiKit.Red;
            UiKit.Diamond(new Vector2(band.x + 62f, band.center.y), 74f, badge, new Color(0.08f, 0.05f, 0.05f));
            if (victory) UiKit.Coin(new Rect(band.x + 47f, band.center.y - 15f, 30f, 30f));
            else UiKit.Shadow(new Rect(band.x + 22f, band.y, 80f, band.height), "!", UiKit.BigCenter, Color.white);
            UiKit.Shadow(new Rect(band.x + 130f, band.y, 700f, band.height), victory ? "Contract Complete" : "Terminated", EndTitle, Color.white);
            UiKit.Shadow(new Rect(band.x, band.y, band.width - 24f, band.height),
                victory ? $"Passage to {Names.Planet2} paid." : gm.GameOverReason, EndTitleRightSmall, UiKit.Dim);

            float pw = (w - 180f - 40f) / 2f;
            var left = new Rect(90f, 160f, pw, 660f);
            var right = new Rect(left.xMax + 40f, 160f, pw, 560f);

            // Left: the report.
            UiKit.Panel(left);
            UiKit.Header(new Rect(left.x + 8f, left.y + 8f, left.width - 16f, 56f), "Report");
            Progression.GetLevel(gm.Balance, out int level, out int into, out int next);
            (string label, string value)[] rows =
            {
                ("Planet", Names.Planet1),
                ("Days survived", gm.DaysSurvived.ToString()),
                ("Pay periods met", (gm.Cycle - 1).ToString()),
                ("Creatures killed", gm.Kills.ToString()),
                ("Scrip earned", gm.TotalEarned.ToString("N0")),
                ("XP earned", gm.XpThisRun.ToString("N0")),
            };
            float ry = left.y + 84f;
            foreach ((string label, string value) in rows)
            {
                var row = new Rect(left.x + 16f, ry, left.width - 32f, 44f);
                if (UiKit.Hover(row)) UiKit.Rect(row, new Color(0.24f, 0.24f, 0.32f, 0.9f));
                UiKit.Shadow(new Rect(row.x + 14f, row.y, row.width, row.height), $"{label}:  <color={UiKit.Tag(UiKit.Yellow)}>{value}</color>", RowLabel, Color.white);
                ry += 48f;
            }
            var total = new Rect(left.x + 16f, left.yMax - 76f, left.width - 32f, 56f);
            UiKit.Rect(total, new Color(1f, 1f, 1f, 0.05f));
            UiKit.Shadow(new Rect(total.x + 14f, total.y, 300f, total.height), "Rank", RowLabel, Color.white);
            UiKit.Shadow(new Rect(total.x, total.y, total.width - 14f, total.height), $"{Progression.Rank(level)}  ·  Lv {level}", EndValueRight, UiKit.Yellow);

            // Right: the contractor.
            UiKit.Panel(right);
            UiKit.Header(new Rect(right.x + 8f, right.y + 8f, right.width - 16f, 56f), "Contractor");
            float iy = right.y + 90f;
            UiKit.Shadow(new Rect(right.x + 30f, iy, right.width - 60f, 30f), $"Rank:  <color={UiKit.Tag(UiKit.Yellow)}>{Progression.Rank(level)}</color>", UiKit.LabelBold, Color.white);
            UiKit.Shadow(new Rect(right.x + 30f, iy, right.width - 60f, 30f), $"Lv {level}", UiKit.RightBold, Color.white);
            iy += 40f;
            UiKit.BigBar(new Rect(right.x + 30f, iy, right.width - 60f, 30f), into / (float)next, UiKit.Teal, $"{into} / {next} XP");
            iy += 60f;
            string cause = victory ? "Burrow Mother killed. Coordinates received." : gm.GameOverReason;
            UiKit.Shadow(new Rect(right.x + 30f, iy, right.width - 60f, 60f), $"{(victory ? "Result" : "Cause")}:  <color={UiKit.Tag(victory ? UiKit.GreenText : UiKit.Red)}>{cause}</color>",
                UiKit.LabelBold, Color.white);
            iy += 70f;
            if (victory)
                UiKit.Shadow(new Rect(right.x + 30f, iy, right.width - 60f, 90f),
                    $"{Names.Planet2} isn't built yet: this is where the prototype ends. Keep playing to farm XP, or start a new contract.", UiKit.Label, UiKit.Dim);
            UiKit.Shadow(new Rect(right.x + 30f, right.yMax - 60f, right.width - 60f, 40f), $"\"{Names.Corp} thanks you for your service.\"", UiKit.Center, UiKit.Dim);

            // Buttons.
            var cont = new Rect(right.xMax - 300f, right.yMax + 40f, 300f, 56f);
            if (WhiteButton(cont, "New Contract")) gm.Restart();
            if (victory && WhiteButton(new Rect(cont.x - 320f, cont.y, 300f, 56f), "Keep Playing")) gm.ContinueAfterVictory();
            UiKit.Shadow(new Rect(cont.x, cont.yMax + 6f, cont.width, 24f), victory ? "" : "Enter", UiKit.SmallCenter, UiKit.Dim);
        }

        private static GUIStyle endValueRight, endTitleRightSmall;

        private static GUIStyle EndValueRight => endValueRight != null && endValueRight.font == UiKit.LabelBold.font
            ? endValueRight
            : endValueRight = new GUIStyle(UiKit.LabelBold) { alignment = TextAnchor.MiddleRight, wordWrap = false };

        private static GUIStyle EndTitleRightSmall => endTitleRightSmall != null && endTitleRightSmall.font == UiKit.LabelBold.font
            ? endTitleRightSmall
            : endTitleRightSmall = new GUIStyle(UiKit.LabelBold) { alignment = TextAnchor.MiddleRight, wordWrap = false };

        /// <summary>The dark button with a white frame (Back, Continue).</summary>
        private static bool WhiteButton(Rect r, string label)
        {
            bool hot = UiKit.Hover(r);
            UiKit.Rect(r, hot ? UiKit.Olive : new Color(0.12f, 0.11f, 0.1f, 0.92f));
            UiKit.Border(r, Color.white, 3f);
            UiKit.Shadow(r, label, UiKit.CenterBold, Color.white);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
