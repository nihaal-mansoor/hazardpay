using System;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// Options (reference: OPTIONS, Controls / Graphics): a category list on the left, rows on the right
    /// ("Label ... &lt; Value &gt;", sliders as tick marks), the selected row outlined, a one-line description at the
    /// bottom. Same settings as before: Gameplay, Controls (rebinding), Accessibility, Video (with the brightness
    /// calibration), Audio, Voice.
    /// Keyboard: up/down pick, Enter or right goes into the rows, left/right change a value, Enter rebinds or opens,
    /// Esc steps back. Mouse: hover picks, click changes (the chevrons, or the row).
    /// </summary>
    public class OptionsScreen : UiScreen
    {
        private enum Cat { Gameplay, Controls, Accessibility, Video, Audio, Voice }
        private static readonly string[] CatNames = { "Gameplay", "Controls", "Accessibility", "Video", "Audio", "Voice" };
        private static readonly string[] CatDescs =
        {
            "Mouse, field of view, reloading, crouch and sprint.",
            "Change the keys.",
            "Colourblind mode, subtitles, screen shake and hold times.",
            "Screen mode, quality, art style and brightness.",
            "Volume.",
            "Voice chat with your crew.",
        };

        private const string TestKeys =
            "Test keys: F5 next time of day · F6 +100 credits · F7 god mode · F8 rare creature · F9 test menu · F10 art style";

        public override bool DimsGame => GameManager.Instance != null && GameManager.Instance.State != RunState.Briefing;
        private VisualElement scrim;
        private static OptionsScreen instance;
        private MenuList cats;
        private VisualElement body, rowsBox, rowsScroll, normalPage, calibPage, prompts;
        private Label desc, note;
        private readonly List<Row> rows = new List<Row>();
        private int rowIndex;
        private bool inRows;
        private Cat built = (Cat)(-1);

        // Rebinding and calibration state.
        private static GameKey? capturingKey;
        private static int capturingAction = -1;
        private static bool calibrating, calibrationFirstRun;
        private static string bindNote;
        private static float bindNoteUntil;
        private CalibrationView calib;

        public static bool CapturingInput => capturingKey.HasValue || ActionBindings.Rebinding;

        // =====================================================================
        // Rows
        // =====================================================================

        private abstract class Row
        {
            public string Label, Desc;
            public VisualElement El;
            public bool Selectable = true;
            public virtual void Build(VisualElement parent)
            {
                El = Ui.El(parent, "row");
                Ui.Text(El, Label, "row-label");
            }
            public virtual void Refresh(bool selected) => El.Set("sel", selected);
            public virtual void Change(int dir) { }
            public virtual void Confirm() => Change(1);
        }

        private class Header : Row
        {
            public Header(string text) { Label = text; Selectable = false; }
            public override void Build(VisualElement parent) => El = Ui.Text(parent, Label, "row-head");
            public override void Refresh(bool selected) { }
        }

        private class Note : Row
        {
            public Note(string text) { Label = text; Selectable = false; }
            public override void Build(VisualElement parent)
            {
                El = Ui.Text(parent, Label, "grey");
                El.style.fontSize = 17f;
                El.style.marginTop = 18f;
                El.style.paddingLeft = 30f;
                El.style.whiteSpace = WhiteSpace.Normal;
            }
            public override void Refresh(bool selected) { }
        }

        private class Choice : Row
        {
            private readonly Func<string> value;
            private readonly Action<int> change;
            private Label valueLabel;
            public Choice(string label, string desc, Func<string> value, Action<int> change) { Label = label; Desc = desc; this.value = value; this.change = change; }
            public override void Build(VisualElement parent)
            {
                base.Build(parent);
                VisualElement c = Ui.El(El, "choice");
                Ui.Text(c, "‹", "chev").Clickable(null, () => Change(-1));
                valueLabel = Ui.Text(c, "", "choice-value");
                Ui.Text(c, "›", "chev").Clickable(null, () => Change(1));
            }
            public override void Refresh(bool selected)
            {
                base.Refresh(selected);
                valueLabel.SetText(value());
            }
            public override void Change(int dir) { change(dir); Ui.Tick(); }
        }

        private class Toggle : Choice
        {
            public Toggle(string label, string desc, Func<bool> get, Action<bool> set)
                : base(label, desc, () => get() ? "On" : "Off", _ => set(!get())) { }
        }

        private class Slider : Row
        {
            private readonly Func<float> get;
            private readonly Action<float> set;
            private readonly float min, max, step;
            private readonly Func<float, string> format;
            private TickSlider ticks;
            private Label valueLabel;
            public Slider(string label, string desc, Func<float> get, Action<float> set, float min, float max, float step, Func<float, string> format)
            {
                Label = label; Desc = desc; this.get = get; this.set = set; this.min = min; this.max = max; this.step = step; this.format = format;
            }
            public override void Build(VisualElement parent)
            {
                base.Build(parent);
                VisualElement c = Ui.El(El, "choice");
                Ui.Text(c, "‹", "chev").Clickable(null, () => Change(-1));
                ticks = new TickSlider();
                c.Add(ticks);
                ticks.pickingMode = PickingMode.Position;
                ticks.RegisterCallback<PointerDownEvent>(ev =>
                {
                    float t = Mathf.Clamp01(ev.localPosition.x / Mathf.Max(1f, ticks.contentRect.width));
                    set(Snap(Mathf.Lerp(min, max, t)));
                    ev.StopPropagation();
                });
                Ui.Text(c, "›", "chev").Clickable(null, () => Change(1));
                valueLabel = Ui.Text(c, "", "tick-value");
            }
            private float Snap(float v) => Mathf.Clamp(Mathf.Round(v / step) * step, min, max);
            public override void Refresh(bool selected)
            {
                base.Refresh(selected);
                float v = get();
                ticks.SetValue(Mathf.InverseLerp(min, max, v), selected);
                valueLabel.SetText(format(v));
            }
            public override void Change(int dir)
            {
                set(Snap(get() + dir * step));
                Ui.Tick();
            }
            public override void Confirm() { }
        }

        private class Bind : Row
        {
            private readonly Func<string> chip;
            private readonly Func<bool> capturing;
            private readonly Func<string> conflict;
            private readonly Action start;
            private Label chipLabel, warn;
            public Bind(string label, string desc, Func<string> chip, Func<bool> capturing, Func<string> conflict, Action start)
            {
                Label = label; Desc = desc; this.chip = chip; this.capturing = capturing; this.conflict = conflict; this.start = start;
            }
            public override void Build(VisualElement parent)
            {
                base.Build(parent);
                El.AddToClassList("compact");
                VisualElement b = Ui.El(El, "bind");
                warn = Ui.Text(b, "!", "red");
                warn.style.marginRight = 14f;
                chipLabel = Ui.Chip(b, "");
                if (start == null) El.AddToClassList("disabled");
            }
            public override void Refresh(bool selected)
            {
                base.Refresh(selected);
                bool cap = capturing != null && capturing();
                chipLabel.SetText(cap ? "PRESS A KEY" : chip());
                chipLabel.Set("dim", start == null);
                string c = conflict?.Invoke();
                warn.Show(c != null && !cap);
            }
            public override void Confirm()
            {
                if (start == null) { Ui.Deny(); return; }
                start();
                Ui.Confirm();
            }
            public override void Change(int dir) { }
            public string ConflictText => conflict?.Invoke();
        }

        private class Act : Row
        {
            private readonly string verb;
            private readonly Action act;
            public Act(string label, string desc, string verb, Action act) { Label = label; Desc = desc; this.verb = verb; this.act = act; }
            public override void Build(VisualElement parent)
            {
                base.Build(parent);
                VisualElement b = Ui.El(El, "bind");
                Ui.Text(b, verb, "choice-value");
            }
            public override void Confirm() { act(); Ui.Confirm(); }
            public override void Change(int dir) { }
        }

        private class MicLevel : Row
        {
            private VisualElement bar, fill, mark;
            private Label problem;
            public MicLevel(string desc) { Label = "Input level"; Desc = desc; }
            public override void Build(VisualElement parent)
            {
                base.Build(parent);
                VisualElement c = Ui.El(El, "choice");
                bar = Ui.El(c);
                bar.style.flexGrow = 1f;
                bar.style.height = 6f;
                bar.style.backgroundColor = new Color(1f, 1f, 1f, 0.1f);
                fill = Ui.El(bar);
                fill.style.height = 6f;
                mark = Ui.El(bar);
                mark.style.position = Position.Absolute;
                mark.style.width = 2f;
                mark.style.height = 18f;
                mark.style.top = -6f;
                mark.style.backgroundColor = Ui.Hi;
                problem = Ui.Text(c, "", "amber");
                problem.style.position = Position.Absolute;
                problem.style.fontSize = 18f;
            }
            public override void Refresh(bool selected)
            {
                base.Refresh(selected);
                MicMeter.Touch(); // records only while this row is on screen
                problem.SetText(MicMeter.Problem ?? "");
                const float max = 0.3f;
                float level = MicMeter.Level, threshold = VoiceSettings.ActivationLevel;
                fill.style.width = Length.Percent(Mathf.Clamp01(level / max) * 100f);
                int tone = VoiceSettings.CreaturesHear ? VoiceNoise.ToneFor(Mathf.Clamp01(level * 5f)) : 0;
                fill.style.backgroundColor = level < threshold ? Ui.Grey : tone >= 2 ? new Color(0.95f, 0.25f, 0.2f) : tone == 1 ? new Color(1f, 0.7f, 0.15f) : Ui.Green;
                mark.style.left = Length.Percent(Mathf.Clamp01(threshold / max) * 100f);
            }
        }

        // =====================================================================
        // Building
        // =====================================================================

        protected override void Build(VisualElement root)
        {
            instance = this;
            scrim = Ui.Scrim(root, false);
            normalPage = Ui.El(root, "fill");
            Ui.PageHeader(normalPage, "OPTIONS", () => Close());
            cats = new MenuList(normalPage);
            var entries = new List<MenuList.Entry>();
            for (int i = 0; i < CatNames.Length; i++)
            {
                int k = i;
                entries.Add(new MenuList.Entry(CatNames[i], CatDescs[i], () => EnterRows()));
            }
            cats.Set(entries.ToArray());
            cats.OnChanged = () => { inRows = false; };
            body = Ui.El(normalPage, "page-body");
            body.style.overflow = Overflow.Hidden;
            rowsScroll = Ui.El(body);
            rowsBox = rowsScroll;
            note = Ui.Text(normalPage, "", "grey");
            note.style.position = Position.Absolute;
            note.style.left = 650f;
            note.style.bottom = 130f;
            note.style.fontSize = 20f;

            calibPage = Ui.El(root, "fill");
            calib = new CalibrationView(calibPage);
            calibPage.Show(false);

            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        private Cat Current => (Cat)Mathf.Clamp(cats.Index, 0, CatNames.Length - 1);

        private void EnterRows()
        {
            if (rows.Count == 0) return;
            inRows = true;
            cats.Focused = false;
            rowIndex = FirstSelectable(0, 1);
        }

        private int FirstSelectable(int from, int dir)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                int k = ((from + i * dir) % rows.Count + rows.Count) % rows.Count;
                if (rows[k].Selectable) return k;
            }
            return 0;
        }

        private void BuildRows(Cat cat)
        {
            built = cat;
            rows.Clear();
            rowsBox.Clear();
            rowsScrollY = 0f;
            rowsBox.style.translate = new Translate(0, 0);
            switch (cat)
            {
                case Cat.Gameplay:
                    rows.Add(new Slider("Mouse sensitivity", "How fast the camera turns. You can also nudge it in game with [ and ].",
                        () => Settings.MouseSensitivity, v => Settings.MouseSensitivity = v, 0.02f, 0.6f, 0.01f, v => v.ToString("0.00")));
                    rows.Add(new Slider("Field of view", "How wide you see. Higher shows more, but things look further away.",
                        () => Settings.FieldOfView, v => Settings.FieldOfView = v, 60f, 110f, 1f, v => v.ToString("0")));
                    rows.Add(new Toggle("Invert mouse Y", "Moving the mouse up looks down.", () => Settings.InvertY, v => Settings.InvertY = v));
                    rows.Add(new Toggle("Auto-reload", "Reload by itself when the magazine runs dry, if you have rounds.", () => Settings.AutoReload, v => Settings.AutoReload = v));
                    rows.Add(new Toggle("Blood", "Blood spray and stains when you hit creatures. Off: dust puffs instead.", () => Settings.Blood, v => Settings.Blood = v));
                    rows.Add(new Choice("Crouch", "Hold: crouch while the key is down. Toggle: press once to crouch, again to stand.",
                        () => Settings.ToggleCrouch ? "Toggle" : "Hold", _ => Settings.ToggleCrouch = !Settings.ToggleCrouch));
                    rows.Add(new Choice("Sprint", "Hold: run while the key is down. Toggle: press once to run until you stop.",
                        () => Settings.ToggleSprint ? "Toggle" : "Hold", _ => Settings.ToggleSprint = !Settings.ToggleSprint));
                    break;

                case Cat.Controls:
                    rows.Add(new Header("MOVEMENT & COMBAT"));
                    for (int i = 0; i < ActionBindings.Entries.Length; i++)
                    {
                        int k = i;
                        ActionBindings.Entry e = ActionBindings.Entries[i];
                        rows.Add(new Bind(e.Label, e.Action == "Player/Attack" ? "Fire, swing or use what's in your hands." : $"Change the key for {e.Label.ToLower()}.",
                            () => ActionBindings.Label(e), () => ActionBindings.Rebinding && capturingAction == k,
                            () => Conflict(ActionBindings.Path(e), e.Label),
                            () =>
                            {
                                capturingKey = null;
                                capturingAction = k;
                                ActionBindings.StartRebind(e, bound => { if (bound) NoteConflict(e.Label, ActionBindings.Path(e), ActionBindings.Label(e)); });
                            }));
                    }
                    foreach (var (key, label, help) in CombatKeys) rows.Add(KeyRow(key, label, help));
                    rows.Add(new Bind("Quick slots", "Pick a quick slot. The mouse wheel works too.", () => "1 - 4", null, null, null));
                    rows.Add(new Bind("Scope", "Hold it with the Sniper Rifle to look through the scope. The mouse wheel changes the zoom.", () => "Right mouse", null, null, null));
                    rows.Add(new Header("INTERACTION & CREW"));
                    foreach (var (key, label, help) in CrewKeys) rows.Add(KeyRow(key, label, help));
                    rows.Add(new Bind("Pause", "Pause, and close any open screen.", () => "Esc", null, null, null));
                    rows.Add(new Act("Reset controls", "Every key back to its default.", "Reset", () =>
                    {
                        capturingKey = null;
                        Keys.ResetAll();
                        ActionBindings.ResetAll();
                        PlayerPrefs.Save();
                        bindNote = "All controls are back to their defaults.";
                        bindNoteUntil = Time.unscaledTime + 4f;
                    }));
                    if (DevMode.Enabled) rows.Add(new Note(TestKeys));
                    break;

                case Cat.Accessibility:
                    rows.Add(new Choice("Colourblind mode", "Changes the weak-point colour (glowing spots on creatures, and the hitmarker) to one that stands out for your eyes.",
                        () => Settings.ColourblindNames[(int)Settings.Colourblind], d => Settings.Colourblind = (ColourblindMode)(((int)Settings.Colourblind + d + 4) % 4)));
                    rows.Add(new Toggle("Subtitles", "Captions for announcements, crewmates' quick chat and sounds you can't see.", () => Settings.ShowSubtitles, v => Settings.ShowSubtitles = v));
                    rows.Add(new Slider("Screen shake", "Camera shake and kicks from hits, shots, landings and the boss. 0% turns it off.",
                        () => Settings.ShakeIntensity, v => Settings.ShakeIntensity = v, 0f, 1.5f, 0.05f, Pct));
                    rows.Add(new Slider("Head bob", "How much the view bobs and sways while you walk. 0% keeps the camera steady.",
                        () => Settings.HeadBob, v => Settings.HeadBob = v, 0f, 1.5f, 0.05f, Pct));
                    rows.Add(new Slider("Hold time", "How long you hold the interact key to harvest, pull levers or launch. 50% is twice as fast.",
                        () => Settings.HoldTimeScale, v => Settings.HoldTimeScale = v, 0.5f, 1.5f, 0.05f, Pct));
                    break;

                case Cat.Video:
                    rows.Add(new Toggle("Fullscreen", "Fill the whole screen, or play in a window.", () => Settings.Fullscreen, v => Settings.Fullscreen = v));
                    rows.Add(new Choice("Graphics quality", "Lower it if the game stutters.", () =>
                        {
                            string[] q = QualitySettings.names;
                            return q.Length > 0 ? q[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, q.Length - 1)] : "-";
                        },
                        d =>
                        {
                            int n = Mathf.Max(1, QualitySettings.names.Length);
                            Settings.Quality = (QualitySettings.GetQualityLevel() + d + n) % n;
                        }));
                    string[] styles = { "Cel-shaded", "Plain", "Toon, no outlines" };
                    rows.Add(new Choice("Art style", "Cel-shaded is the game's look. The others are kept for comparison.",
                        () => styles[Mathf.Clamp((int)ArtStyle.Current, 0, styles.Length - 1)], d => ArtStyle.Set(((int)ArtStyle.Current + d + styles.Length) % styles.Length)));
                    rows.Add(new Toggle("Film grain", "A little film grain over the picture.", () => Settings.FilmGrain, v => Settings.FilmGrain = v));
                    rows.Add(new Slider("Brightness", "Brighter helps you see in the dark, but the night is meant to be dark. 0 is how the game was designed.",
                        () => Settings.Brightness, v => Settings.Brightness = v, -1f, 1f, 0.05f, v => v.ToString("+0.00;-0.00;0.00")));
                    rows.Add(new Act("Calibrate brightness", "The brightness test: adjust until the dark symbol is barely visible.", "Open", () => OpenCalibration(false)));
                    break;

                case Cat.Audio:
                    rows.Add(new Slider("Master volume", "The volume of everything.", () => Settings.MasterVolume, v => Settings.MasterVolume = v, 0f, 1f, 0.05f, Pct));
                    rows.Add(new Slider("Effects volume", "Weapons, creatures, footsteps and stations.", () => Settings.EffectsVolume, v => Settings.EffectsVolume = v, 0f, 1f, 0.05f, Pct));
                    rows.Add(new Toggle("Subtitles", "Captions for announcements, crewmates' quick chat and sounds you can't see.", () => Settings.ShowSubtitles, v => Settings.ShowSubtitles = v));
                    break;

                case Cat.Voice:
                    rows.Add(new Toggle("Voice chat", "Talk to your crew with a microphone in co-op. Off: you don't send or hear voices.", () => VoiceSettings.Enabled, v => VoiceSettings.Enabled = v));
                    rows.Add(new Toggle("Creatures hear voice chat", "Your real voice makes noise: whispers are safe, talking carries about 7 m, shouting 20 m or more. The meter turns amber, then red. Off: creatures never react to your voice.", () => VoiceSettings.CreaturesHear, v => VoiceSettings.CreaturesHear = v));
                    rows.Add(new Choice("Talk mode", "Push to talk: heard only while holding the key. Open mic: heard whenever you're louder than the threshold.",
                        () => VoiceSettings.PushToTalk ? $"Push to talk ({Keys.Label(GameKey.PushToTalk)})" : "Open mic", _ => VoiceSettings.PushToTalk = !VoiceSettings.PushToTalk));
                    rows.Add(new Choice("Microphone", "Which microphone to use. System default follows your Windows sound settings.",
                        () => MicMeter.Device ?? "System default", d =>
                        {
                            var options = new List<string> { null };
                            options.AddRange(Microphone.devices);
                            int i = Mathf.Max(0, options.IndexOf(MicMeter.Device));
                            i = (i + d + options.Count) % options.Count;
                            VoiceSettings.MicDevice = options[i] ?? "";
                        }));
                    rows.Add(new Slider("Mic volume", "Boosts or lowers your microphone before it's sent.", () => VoiceSettings.MicGain, v => VoiceSettings.MicGain = v, 0.25f, 3f, 0.05f, v => v.ToString("0.0") + "x"));
                    rows.Add(new Slider("Crew voices", "How loud your crewmates are.", () => VoiceSettings.OutputVolume, v => VoiceSettings.OutputVolume = v, 0f, 1f, 0.05f, Pct));
                    rows.Add(new Slider("Open mic threshold", "In open-mic mode, sounds quieter than this aren't sent. Raise it if your keyboard or fan keeps opening the mic.",
                        () => VoiceSettings.ActivationLevel, v => VoiceSettings.ActivationLevel = v, 0.005f, 0.3f, 0.005f, v => v.ToString("0.000")));
                    rows.Add(new MicLevel("Speak normally. The bar turns green when you're loud enough to be sent in open-mic mode; the white mark is the threshold."));
                    break;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i;
                rows[i].Build(rowsBox);
                if (!rows[i].Selectable) continue;
                rows[i].El.Clickable(() =>
                {
                    if (CapturingInput) return;
                    if (!inRows || rowIndex != k) { inRows = true; cats.Focused = false; rowIndex = k; Ui.Tick(); }
                }, () =>
                {
                    if (CapturingInput) return;
                    inRows = true; cats.Focused = false; rowIndex = k;
                    rows[k].Confirm();
                });
            }
        }

        private static string Pct(float v) => $"{v * 100f:0}%";

        private static readonly (GameKey key, string label, string help)[] CombatKeys =
        {
            (GameKey.Reload, "Reload", "Reload your gun. Also: re-issue when you're down."),
            (GameKey.Kick, "Kick", "Shove a creature back. Costs stamina."),
            (GameKey.Heal, "Heal", "Use a patch kit."),
            (GameKey.LastWeapon, "Last weapon", "Swap back to the quick slot you had before."),
        };

        private static readonly (GameKey key, string label, string help)[] CrewKeys =
        {
            (GameKey.Interact, "Interact", "Tap to use. Hold to harvest, land or launch."),
            (GameKey.Drop, "Drop", "Drop the selected item. Hold: drop all loot."),
            (GameKey.Bag, "Inventory", "Open your inventory."),
            (GameKey.Lamp, "Light", "Turn your light on or off."),
            (GameKey.Ping, "Ping", "Mark what you're looking at for your crew. The middle mouse button always pings too."),
            (GameKey.QuickChat, "Quick chat", "Hold for the quick-chat wheel."),
            (GameKey.PushToTalk, "Push to talk", "Hold to talk, when voice chat is set to push to talk."),
            (GameKey.CrewPanel, "Crew panel", "Hold to see how your crew is doing."),
        };

        private Row KeyRow(GameKey key, string label, string help) =>
            new Bind(label, help, () => Keys.Label(key), () => capturingKey == key,
                () => Conflict(ActionBindings.KeyPath(Keys.Get(key)), label),
                () =>
                {
                    if (ActionBindings.Rebinding) ActionBindings.Cancel();
                    capturingKey = key;
                });

        // =====================================================================
        // Every frame
        // =====================================================================

        /// <summary>Screenshots: a category index, and optionally into its rows.</summary>
        public void Test(string category, bool rowsFocused)
        {
            pendingTest = (category, rowsFocused);
        }

        private (string cat, bool rows)? pendingTest;

        protected override void OnShow()
        {
            scrim.Set("scrim-game", DimsGame);
            inRows = false;
            cats.Focused = true;
            built = (Cat)(-1);
            ResetTransient(false);
        }

        protected override void OnHide()
        {
            ResetTransient(true);
            Settings.Save();
        }

        public override void Tick()
        {
            calibPage.Show(calibrating);
            normalPage.Show(!calibrating);
            if (calibrating)
            {
                if (calibrationFirstRun && GameManager.Instance != null && GameManager.Instance.State != RunState.Briefing)
                {
                    calibrating = calibrationFirstRun = false; // a run started under it (an automated test): get out of the way
                    Hud.Instance?.CloseSettings();
                    return;
                }
                calib.Tick(calibrationFirstRun, desc, prompts);
                return;
            }

            if (pendingTest.HasValue)
            {
                if (int.TryParse(pendingTest.Value.cat, out int c)) cats.Index = Mathf.Clamp(c, 0, CatNames.Length - 1);
                bool r = pendingTest.Value.rows;
                pendingTest = null;
                if (Current != built) BuildRows(Current);
                if (r) EnterRows();
            }
            if (Current != built) BuildRows(Current);
            Keyboard kb = Keyboard.current;
            if (capturingKey.HasValue) PollKeyCapture();
            else if (kb != null && !ActionBindings.Rebinding && ActionBindings.CancelledFrame != Time.frameCount) HandleKeys(kb);

            cats.Refresh();
            for (int i = 0; i < rows.Count; i++) rows[i].Refresh(inRows && i == rowIndex);
            KeepVisible();

            // Description: the row (or category), a conflict warning, or the capture hint.
            string d = inRows && rowIndex < rows.Count ? rows[rowIndex].Desc : cats.Description;
            if (inRows && rowIndex < rows.Count && rows[rowIndex] is Bind b && b.ConflictText != null)
                d = $"{rows[rowIndex].Label} shares its key with {b.ConflictText}: both happen when you press it.";
            if (CapturingInput) d = "Press the new key.  Esc cancels.";
            desc.SetText(d ?? "");
            note.SetText(bindNote != null && Time.unscaledTime < bindNoteUntil ? bindNote : "");

            if (CapturingInput) Ui.SetPrompts(prompts, ("Esc", "Cancel"));
            else if (inRows && Current == Cat.Controls) Ui.SetPrompts(prompts, ("Enter", "Change Key"), ("Esc", "Return"));
            else if (inRows) Ui.SetPrompts(prompts, ("←/→", "Change"), ("Enter", "Confirm"), ("Esc", "Return"));
            else Ui.SetPrompts(prompts, ("Enter", "Confirm"), ("Esc", "Return"));
        }

        private void HandleKeys(Keyboard kb)
        {
            if (!inRows)
            {
                int before = cats.Index;
                cats.HandleKeys(kb);
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) EnterRows();
                return;
            }
            int dir = 0;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) dir = -1;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) dir = 1;
            if (dir != 0)
            {
                rowIndex = FirstSelectable(rowIndex + dir, dir);
                Ui.Tick();
            }
            if (rowIndex >= rows.Count) return;
            Row r = rows[rowIndex];
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
            {
                if (r is Bind || r is Act) { BackToCats(); return; }
                r.Change(-1);
            }
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) r.Change(1);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) r.Confirm();
        }

        private void BackToCats()
        {
            inRows = false;
            cats.Focused = true;
            Ui.Tick();
        }

        /// <summary>Scrolls the rows so the selected one is on screen.</summary>
        private float rowsScrollY;

        private void KeepVisible()
        {
            if (!inRows || rowIndex >= rows.Count) return;
            float viewH = body.resolvedStyle.height;
            VisualElement el = rows[rowIndex].El;
            float top = el.layout.y, bottom = top + el.layout.height;
            float scroll = rowsScrollY;
            if (float.IsNaN(viewH) || viewH < 10f) return;
            if (bottom - scroll > viewH) scroll = bottom - viewH + 10f;
            if (top - scroll < 0f) scroll = Mathf.Max(0f, top - 40f);
            rowsScrollY = scroll;
            rowsBox.style.translate = new Translate(0, -scroll);
        }

        private void Close()
        {
            ResetTransient(true);
            Hud.Instance?.CloseSettings();
        }

        // =====================================================================
        // Esc, rebinding, calibration
        // =====================================================================

        /// <summary>Esc while Options is open: cancel a rebind, leave the calibration, step back to the categories.
        /// False = close Options.</summary>
        public static bool ConsumeEscape()
        {
            if (ActionBindings.CancelledFrame == Time.frameCount) return true;
            if (capturingKey.HasValue) { capturingKey = null; return true; }
            if (ActionBindings.Rebinding) { ActionBindings.Cancel(); return true; }
            if (calibrating && !calibrationFirstRun) { calibrating = false; return true; }
            if (calibrating) return true;
            if (instance != null && instance.inRows) { instance.BackToCats(); return true; }
            return false;
        }

        /// <summary>Opens the brightness screen (first launch, or from Options &gt; Video).</summary>
        public static void OpenCalibration(bool firstRun)
        {
            calibrating = true;
            calibrationFirstRun = firstRun;
            if (firstRun) Settings.BrightnessCalibrated = true; // shown once
            if (Hud.Instance != null) Hud.Instance.ShowSettings = true;
        }

        public static void FinishCalibration()
        {
            Settings.BrightnessCalibrated = true;
            Settings.Save();
            bool first = calibrationFirstRun;
            calibrating = false;
            calibrationFirstRun = false;
            if (first) Hud.Instance?.CloseSettings();
        }

        private static void ResetTransient(bool all)
        {
            capturingKey = null;
            capturingAction = -1;
            if (ActionBindings.Rebinding) ActionBindings.Cancel();
            if (all && !calibrationFirstRun) calibrating = false;
        }

        private static void PollKeyCapture()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !capturingKey.HasValue) { capturingKey = null; return; }
            if (kb.escapeKey.wasPressedThisFrame) { capturingKey = null; Hud.UseEscape(); return; }
            foreach (KeyControl k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame) continue;
                Key key = k.keyCode;
                if (key == Key.None || key == Key.Escape) continue;
                GameKey g = capturingKey.Value;
                capturingKey = null;
                Keys.Set(g, key);
                PlayerPrefs.Save();
                NoteConflict(KeyName(g), ActionBindings.KeyPath(key), Keys.Label(g));
                return;
            }
        }

        private static string KeyName(GameKey g)
        {
            foreach (var row in CombatKeys) if (row.key == g) return row.label;
            foreach (var row in CrewKeys) if (row.key == g) return row.label;
            return g.ToString();
        }

        private static List<(string path, string name)> bindingsCache;
        private static int bindingsCacheFrame = -1;

        private static List<(string path, string name)> AllBindings()
        {
            var list = new List<(string, string)>();
            foreach (ActionBindings.Entry e in ActionBindings.Entries) list.Add((ActionBindings.Path(e), e.Label));
            foreach (var row in CombatKeys) list.Add((ActionBindings.KeyPath(Keys.Get(row.key)), row.label));
            foreach (var row in CrewKeys) list.Add((ActionBindings.KeyPath(Keys.Get(row.key)), row.label));
            for (int i = 1; i <= 4; i++) list.Add(($"<keyboard>/{i}", "Quick slots"));
            list.Add(("<keyboard>/escape", "Pause"));
            return list;
        }

        /// <summary>The name of another control on the same key, or null.</summary>
        private static string Conflict(string path, string self)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (bindingsCacheFrame != Time.frameCount || bindingsCache == null)
            {
                bindingsCache = AllBindings();
                bindingsCacheFrame = Time.frameCount;
            }
            foreach ((string p, string name) in bindingsCache)
                if (name != self && p == path) return name;
            return null;
        }

        private static void NoteConflict(string name, string path, string keyLabel)
        {
            bindingsCacheFrame = -1;
            string other = Conflict(path, name);
            bindNote = other != null ? $"{keyLabel} is also used by {other}. Pick another key, or both happen at once." : $"{name}: {keyLabel}";
            bindNoteUntil = Time.unscaledTime + (other != null ? 8f : 3f);
        }

        // =====================================================================
        // Brightness calibration
        // =====================================================================

        /// <summary>
        /// The brightness test: a dark hazard symbol on near-black and a light one on near-white, drawn as they'd look
        /// with the current exposure. Too dark: the left one vanishes. Too bright: the right one washes out.
        /// </summary>
        private class CalibrationView
        {
            private readonly Mark left, right;
            private readonly Slider slider;
            private readonly MenuList list;
            private bool onSlider = true;

            public CalibrationView(VisualElement root)
            {
                VisualElement black = Ui.El(root, "fill");
                black.style.backgroundColor = new Color(0.006f, 0.006f, 0.008f, 1f);
                Ui.PageHeader(root, "BRIGHTNESS", null);
                Label l1 = Ui.Text(root, "Adjust until the symbol on the left is barely visible. The one on the right should stay clearly visible.", "hi");
                l1.style.position = Position.Absolute;
                l1.style.left = 200f;
                l1.style.top = 206f;
                l1.style.fontSize = 24f;

                left = new Mark(root, 400f, true);
                right = new Mark(root, 1020f, false);
                Cap(root, "Barely visible", 400f);
                Cap(root, "Clearly visible", 1020f);

                VisualElement holder = Ui.El(root);
                holder.style.position = Position.Absolute;
                holder.style.left = 400f;
                holder.style.width = 1120f;
                holder.style.top = 720f;
                slider = new Slider("Brightness", "", () => Settings.Brightness, v => Settings.Brightness = v, -1f, 1f, 0.05f, v => v.ToString("+0.00;-0.00;0.00"));
                slider.Build(holder);
                slider.El.Clickable(() => onSlider = true, null);

                list = new MenuList(root, "menu-list");
                list.Root.style.left = 400f;
                list.Root.style.top = 800f;
                list.Set(
                    new MenuList.Entry("Continue", "Save this brightness.", FinishCalibration),
                    new MenuList.Entry("Reset", "Back to how the game was designed (0).", () => Settings.Brightness = 0f));
                list.OnChanged = () => onSlider = false;
            }

            private static void Cap(VisualElement root, string text, float x)
            {
                Label l = Ui.Text(root, text, "calib-caption");
                l.style.left = x;
                l.style.top = 650f;
            }

            public void Tick(bool firstRun, Label desc, VisualElement prompts)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (onSlider)
                    {
                        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) slider.Change(-1);
                        if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) slider.Change(1);
                        if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) { onSlider = false; list.Index = 0; Ui.Tick(); }
                    }
                    else
                    {
                        if ((kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) && list.Index == 0) { onSlider = true; Ui.Tick(); }
                        else list.HandleKeys(kb);
                    }
                }
                list.Focused = !onSlider;
                list.Rename(0, firstRun ? "Continue" : "Done");
                list.Refresh();
                slider.Refresh(onSlider);
                float ev = Settings.Brightness;
                left.Paint(Exposed(0.012f, ev), Exposed(0.05f, ev));
                right.Paint(Exposed(0.97f, ev), Exposed(0.86f, ev));
                desc.SetText(firstRun ? "You can change this later in Options > Video." : "Esc: back to the options.");
                Ui.SetPrompts(prompts, ("←/→", "Adjust"), ("Enter", "Confirm"));
            }

            private static Color Exposed(float srgb, float ev)
            {
                float linear = Mathf.GammaToLinearSpace(srgb) * Mathf.Pow(2f, ev);
                float s = Mathf.LinearToGammaSpace(Mathf.Clamp01(linear));
                return new Color(s, s, s, 1f);
            }

            /// <summary>A panel with a hazard diamond and a "!" in one flat colour.</summary>
            private class Mark : VisualElement
            {
                private Color bg, mark;

                public Mark(VisualElement root, float x, bool dark)
                {
                    pickingMode = PickingMode.Ignore;
                    AddToClassList("calib-panel");
                    style.left = x;
                    style.top = 270f;
                    root.Add(this);
                    generateVisualContent += mgc =>
                    {
                        Painter2D p = mgc.painter2D;
                        Rect r = contentRect;
                        Vector2 c = r.center;
                        p.fillColor = bg;
                        p.BeginPath();
                        p.MoveTo(Vector2.zero); p.LineTo(new Vector2(r.width, 0)); p.LineTo(new Vector2(r.width, r.height)); p.LineTo(new Vector2(0, r.height));
                        p.ClosePath();
                        p.Fill();
                        p.strokeColor = mark;
                        p.lineWidth = 18f;
                        p.lineJoin = LineJoin.Miter;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(0, -120)); p.LineTo(c + new Vector2(120, 0)); p.LineTo(c + new Vector2(0, 120)); p.LineTo(c + new Vector2(-120, 0));
                        p.ClosePath();
                        p.Stroke();
                        p.fillColor = mark;
                        p.BeginPath();
                        p.MoveTo(c + new Vector2(-9, -55)); p.LineTo(c + new Vector2(9, -55)); p.LineTo(c + new Vector2(6, 20)); p.LineTo(c + new Vector2(-6, 20));
                        p.ClosePath();
                        p.Fill();
                        p.BeginPath();
                        p.Arc(c + new Vector2(0, 44), 10f, 0f, 360f);
                        p.Fill();
                    };
                }

                public void Paint(Color background, Color symbol)
                {
                    if (background == bg && symbol == mark) return;
                    bg = background;
                    mark = symbol;
                    MarkDirtyRepaint();
                }
            }
        }
    }
}
