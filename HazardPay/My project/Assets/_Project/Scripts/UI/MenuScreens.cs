using System;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// A short list of plain words (the reference's menus): the selected one is brighter and nudged 16 px right.
    /// Up/down (or W/S) and the mouse select; Enter, Space or a click confirms.
    /// </summary>
    public class MenuList
    {
        public struct Entry
        {
            public string Label, Desc;
            public Func<bool> Enabled;
            public Action Act;
            public Entry(string label, string desc, Action act, Func<bool> enabled = null)
            {
                Label = label; Desc = desc; Act = act; Enabled = enabled;
            }
        }

        public readonly VisualElement Root;
        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Label> labels = new List<Label>();
        public int Index;
        public bool Focused = true;
        public Action OnChanged;

        public MenuList(VisualElement parent, string cls = "side-list")
        {
            Root = Ui.El(parent, cls);
        }

        public int Count => entries.Count;
        public string Description => Index >= 0 && Index < entries.Count ? entries[Index].Desc : "";

        public void Set(params Entry[] list)
        {
            entries.Clear();
            entries.AddRange(list);
            Root.Clear();
            labels.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                int k = i;
                Label l = Ui.Text(Root, entries[i].Label, "li");
                l.Clickable(() => { if (Index != k && IsEnabled(k)) { Index = k; Focused = true; Ui.Tick(); OnChanged?.Invoke(); } },
                    () => { Index = k; Focused = true; Activate(); });
                labels.Add(l);
            }
            Index = Mathf.Clamp(Index, 0, Mathf.Max(0, entries.Count - 1));
            Refresh();
        }

        public void Rename(int i, string label)
        {
            if (i >= 0 && i < labels.Count)
            {
                labels[i].SetText(label);
                entries[i] = new Entry(label, entries[i].Desc, entries[i].Act, entries[i].Enabled);
            }
        }

        /// <summary>Test hook: "Label" (or "Label!" when disabled), "|"-separated.</summary>
        public string Dump()
        {
            var parts = new List<string>();
            for (int i = 0; i < entries.Count; i++) parts.Add(entries[i].Label + (IsEnabled(i) ? "" : "!"));
            return string.Join("|", parts);
        }

        public string DescriptionOf(int i) => i >= 0 && i < entries.Count ? entries[i].Desc : "";

        private bool IsEnabled(int i) => entries[i].Enabled == null || entries[i].Enabled();

        public void Refresh()
        {
            // The selected word is brighter and nudged; an unfocused list keeps it brighter but not nudged.
            for (int i = 0; i < labels.Count; i++)
            {
                labels[i].Set("sel", Focused && i == Index);
                labels[i].Set("disabled", !IsEnabled(i));
                labels[i].style.color = !Focused && i == Index ? new StyleColor(Ui.Hi) : new StyleColor(StyleKeyword.Null);
            }
        }

        public void Activate()
        {
            if (Index < 0 || Index >= entries.Count) return;
            if (!IsEnabled(Index)) { Ui.Deny(); return; }
            Ui.Confirm();
            entries[Index].Act?.Invoke();
        }

        /// <summary>Keyboard: returns true if it used a key.</summary>
        public bool HandleKeys(Keyboard kb)
        {
            if (!Focused || entries.Count == 0) return false;
            int dir = 0;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) dir = -1;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) dir = 1;
            if (dir != 0)
            {
                int n = Index;
                for (int s = 0; s < entries.Count; s++)
                {
                    n = (n + dir + entries.Count) % entries.Count;
                    if (IsEnabled(n)) break;
                }
                if (n != Index) { Index = n; Ui.Tick(); OnChanged?.Invoke(); }
                Refresh();
                return true;
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                Activate();
                return true;
            }
            Refresh();
            return false;
        }
    }

    /// <summary>
    /// The main menu (reference: the rainy skyline): the Due Diligence on its pad at dusk behind (MenuScene), a short
    /// left-aligned list (Play, Options, Quit; Play opens Solo / Host / Join), one line of description at the bottom
    /// centre, key prompts bottom right. Hosting or joined: the crew lobby (a table of crew rows).
    /// </summary>
    public class MainMenuScreen : UiScreen
    {
        private const string Version = "v0.4 prototype";
        private MenuList main, play, lobby;
        private VisualElement mainPage, lobbyPage, joinBox, crewTable, prompts;
        private Label desc, codeLabel, profile, joinCode, lobbyStatus;
        private bool inPlay, joining;
        private string code = "";
        private bool textHooked;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, false);
            mainPage = Ui.El(root, "fill");
            Label title = Ui.Text(mainPage, "HAZARD PAY", "page-title");
            title.style.position = Position.Absolute;
            title.style.left = 200f;
            title.style.top = 112f;
            title.style.letterSpacing = 8f;
            Label sub = Ui.Text(mainPage, $"A {Names.Corp} contract", "grey");
            sub.style.position = Position.Absolute;
            sub.style.left = 204f;
            sub.style.top = 180f;
            sub.style.fontSize = 20f;

            main = new MenuList(mainPage, "menu-list");
            main.Root.style.top = 250f;
            main.Set(
                new MenuList.Entry("Play", "Take a contract: alone, or with up to three other contractors.", () => { inPlay = true; main.Focused = false; play.Focused = true; play.Index = 0; }),
                new MenuList.Entry("Options", "Controls, audio, video and voice.", () => Hud.Instance.ShowSettings = true),
                new MenuList.Entry("Quit", "See you next shift.", Quit));

            play = new MenuList(mainPage, "menu-sub");
            play.Root.style.top = 250f;
            play.OnChanged = ResetConfirm;
            RebuildPlay();

            joinBox = Ui.El(mainPage);
            joinBox.style.position = Position.Absolute;
            joinBox.style.left = 470f;
            joinBox.style.top = 420f;
            Ui.Text(joinBox, "CREW CODE", "row-head").style.paddingLeft = 0f;
            VisualElement wrap = Ui.El(joinBox, "code-field-wrap");
            joinCode = Ui.Text(wrap, "", "code-box");
            joinBox.Show(false);

            Label version = Ui.Text(root, Version, "menu-version");
            profile = Ui.Text(root, "", "menu-profile");

            // ---- Co-op lobby ----
            lobbyPage = Ui.El(root, "fill");
            Ui.PageHeader(lobbyPage, "CREW", () => Menus.LeaveCoop(NetSession.Instance));
            lobby = new MenuList(lobbyPage);
            lobbyStatus = Ui.Text(lobbyPage, "", "grey");
            lobbyStatus.style.position = Position.Absolute;
            lobbyStatus.style.left = 200f;
            lobbyStatus.style.top = 430f;
            lobbyStatus.style.width = 380f;
            lobbyStatus.style.whiteSpace = WhiteSpace.Normal;
            VisualElement body = Ui.El(lobbyPage, "page-body");
            VisualElement codeRow = Ui.El(body, "row-dir");
            codeRow.style.height = 70f;
            codeRow.style.alignItems = Align.Center;
            Ui.Text(codeRow, "CREW CODE", "th-cell").style.width = 200f;
            codeLabel = Ui.Text(codeRow, "", "td-big");
            codeLabel.style.fontSize = 40f;
            codeLabel.style.letterSpacing = 8f;
            VisualElement th = Ui.El(body, "th");
            Cell(th, "CONTRACTOR", 360f, "th-cell");
            Cell(th, "RANK", 260f, "th-cell");
            Cell(th, "STATUS", 200f, "th-cell");
            crewTable = Ui.El(body);

            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        private int soloIndex = -1;
        private bool confirmNew, confirmStart;

        /// <summary>The Play list: Continue (when a run is saved), Solo, Host, Join.</summary>
        private void RebuildPlay()
        {
            RunSave.Refresh();
            var entries = new List<MenuList.Entry>();
            bool saved = RunSave.State == RunSave.Status.Valid;
            if (saved)
                entries.Add(new MenuList.Entry("Continue", $"Resume your saved contract: {RunSave.Summary}.", ContinueSaved));
            else if (RunSave.State == RunSave.Status.Rejected)
                entries.Add(new MenuList.Entry("Continue", $"{RunSave.Problem} Starting a new contract replaces it.", () => { }, () => false));
            soloIndex = entries.Count;
            entries.Add(new MenuList.Entry("Solo", saved
                    ? "Begin a new contract, alone. This replaces your saved run: choose it again to confirm."
                    : $"Begin a new contract on {Names.Planet1}, alone.", StartSolo));
            entries.Add(new MenuList.Entry("Host", "Up to 4 contractors. You get a crew code to send your friends.", () => NetSession.Instance?.HostOnline()));
            entries.Add(new MenuList.Entry("Join", "Type the crew code your host sent you.", () => { joining = true; code = ""; }));
            confirmNew = false;
            play.Set(entries.ToArray());
        }

        private void ContinueSaved()
        {
            if (!GameManager.Instance.ContinueRun(out string error)) { Hud.Toast(error ?? "Couldn't continue.", 4f); RebuildPlay(); }
        }

        private void StartSolo()
        {
            if (RunSave.State == RunSave.Status.Valid && !confirmNew)
            {
                confirmNew = true;
                play.Rename(soloIndex, "Solo: replace saved run?");
                return;
            }
            confirmNew = false;
            GameManager.Instance.BeginRun();
        }

        // ---- test hooks (Editor/SaveCommands) ----
        public string TestPlayList() { RebuildPlay(); return play.Dump(); }
        public string TestPlayDesc(int i) => play.DescriptionOf(i);
        public string TestPressSolo() { StartSolo(); return play.Dump(); }
        public void TestPressContinue() { ContinueSaved(); }

        /// <summary>The cursor moved: a half-confirmed "replace saved run?" goes back to its plain label.</summary>
        private void ResetConfirm()
        {
            if (confirmNew) { confirmNew = false; play.Rename(soloIndex, "Solo"); }
        }

        private static Label Cell(VisualElement row, string text, float width, params string[] cls)
        {
            Label l = Ui.Text(row, text, cls);
            l.style.width = width;
            return l;
        }

        /// <summary>Screenshots: "play" opens the Play sub-list, "join" the crew-code box.</summary>
        public void Test(string arg)
        {
            testArg = arg;
        }

        private string testArg;

        protected override void OnShow()
        {
            inPlay = false;
            joining = false;
            main.Focused = true;
            RebuildPlay(); // the saved run may have changed since the menu was last up
            if (!textHooked && Keyboard.current != null)
            {
                Keyboard.current.onTextInput += OnText;
                textHooked = true;
            }
        }

        protected override void OnHide()
        {
            if (textHooked && Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
            textHooked = false;
        }

        private void OnText(char c)
        {
            if (!joining || !Visible) return;
            if (char.IsLetterOrDigit(c) && code.Length < 12) code += char.ToUpperInvariant(c);
        }

        public override void Tick()
        {
            GameManager gm = GameManager.Instance;
            // First launch: the brightness screen comes before the menu (once).
            if (!Settings.BrightnessCalibrated)
            {
                OptionsScreen.OpenCalibration(true);
                return;
            }
            if (testArg != null)
            {
                inPlay = testArg == "play" || testArg == "join";
                joining = testArg == "join";
                if (inPlay) { main.Index = 0; main.Focused = false; play.Focused = true; play.Index = joining ? play.Count - 1 : 0; }
                if (joining) code = "K7Q2";
                testArg = null;
            }
            Progression.GetLevel(gm.Balance, out int level, out _, out _);
            profile.SetText($"{Progression.Rank(level)}   ·   Lv {level}");

            NetSession session = NetSession.Instance;
            bool coop = session != null && session.State != NetSession.Status.Offline;
            mainPage.Show(!coop);
            lobbyPage.Show(coop);
            Keyboard kb = Keyboard.current;
            if (coop) { TickLobby(gm, session, kb); return; }

            play.Root.Show(inPlay);
            joinBox.Show(inPlay && joining);
            if (kb != null)
            {
                if (joining) TickJoin(kb, session);
                else if (inPlay)
                {
                    if (kb.escapeKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                    {
                        inPlay = false;
                        main.Focused = true;
                        Ui.Tick();
                    }
                    else play.HandleKeys(kb);
                }
                else
                {
                    main.HandleKeys(kb);
                    if (kb.rightArrowKey.wasPressedThisFrame && main.Index == 0) main.Activate();
                }
            }
            // A click on the top-level list while the sub-list is open goes back to it.
            if (inPlay && main.Focused) { inPlay = false; joining = false; }
            main.Refresh();
            play.Refresh();

            if (joining)
            {
                joinCode.SetText(code.Length > 0 ? code + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : " ") : (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : ""));
                desc.SetText("Type or paste (Ctrl+V) the crew code, then press Enter.");
                Ui.SetPrompts(prompts, ("Enter", "Join"), ("Esc", "Return"));
            }
            else
            {
                desc.SetText(inPlay ? play.Description : main.Description);
                if (inPlay) Ui.SetPrompts(prompts, ("Enter", "Confirm"), ("Esc", "Return"));
                else Ui.SetPrompts(prompts, ("Enter", "Confirm"));
            }
        }

        private void TickJoin(Keyboard kb, NetSession session)
        {
            if (kb.escapeKey.wasPressedThisFrame) { joining = false; Ui.Tick(); return; }
            if (kb.backspaceKey.wasPressedThisFrame && code.Length > 0) code = code.Substring(0, code.Length - 1);
            if ((kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && kb.vKey.wasPressedThisFrame)
            {
                string pasted = GUIUtility.systemCopyBuffer ?? "";
                code = "";
                foreach (char c in pasted.ToUpperInvariant()) if (char.IsLetterOrDigit(c) && code.Length < 12) code += c;
            }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && code.Length >= 4 && session != null)
            {
                Ui.Confirm();
                session.JoinOnline(code);
                joining = false;
            }
        }

        private int crewSig = -1;

        private void TickLobby(GameManager gm, NetSession session, Keyboard kb)
        {
            bool host = session.State == NetSession.Status.Hosting;
            string want = session.State + "|" + host + "|" + RunSave.State;
            if (lobby.Root.userData as string != want)
            {
                lobby.Root.userData = want;
                var entries = new List<MenuList.Entry>();
                bool saved = RunSave.State == RunSave.Status.Valid;
                confirmStart = false;
                if (host && saved)
                    entries.Add(new MenuList.Entry("Continue", $"Resume the saved contract with this crew: {RunSave.Summary}.", () =>
                    {
                        if (!gm.ContinueRun(out string error)) Hud.Toast(error ?? "Couldn't continue.", 4f);
                    }));
                if (host)
                    entries.Add(new MenuList.Entry("Start Contract", saved
                        ? "A new contract replaces the saved run: choose it again to confirm."
                        : $"Everyone aboard lands on {Names.Planet1} together.", () =>
                    {
                        if (saved && !confirmStart)
                        {
                            confirmStart = true;
                            lobby.Rename(lobby.Index, "Start Contract: replace saved run?");
                            return;
                        }
                        confirmStart = false;
                        gm.BeginRun();
                    }));
                if (session.State == NetSession.Status.Hosting || session.State == NetSession.Status.Joined)
                    entries.Add(new MenuList.Entry("Copy Code", "Copy the crew code to send to your friends.", () =>
                    {
                        GUIUtility.systemCopyBuffer = session.JoinCode;
                        Hud.Toast("Crew code copied.", 2f);
                    }, () => !session.IsLocal));
                if (session.State == NetSession.Status.Failed)
                    entries.Add(new MenuList.Entry("Back", "Back to the main menu.", () => session.ClearError()));
                else entries.Add(new MenuList.Entry("Leave", "Leave the crew and go back to the main menu.", () => Menus.LeaveCoop(session)));
                lobby.Set(entries.ToArray());
            }
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (session.State == NetSession.Status.Failed) session.ClearError();
                    else Menus.LeaveCoop(session);
                }
                else lobby.HandleKeys(kb);
            }

            switch (session.State)
            {
                case NetSession.Status.Connecting:
                    codeLabel.SetText("· · ·");
                    lobbyStatus.SetText("Signing in and reaching the relay.");
                    break;
                case NetSession.Status.Failed:
                    codeLabel.SetText("—");
                    lobbyStatus.SetText("Couldn't connect.  " + session.Error);
                    break;
                default:
                    codeLabel.SetText(session.JoinCode);
                    lobbyStatus.SetText(host ? "" : "Waiting for the host to start.");
                    break;
            }

            // Crew rows.
            int sig = NetPlayer.All.Count * 31 + (host ? 1 : 0);
            if (sig != crewSig || Time.frameCount % 30 == 0)
            {
                crewSig = sig;
                crewTable.Clear();
                Progression.GetLevel(gm.Balance, out int myLevel, out _, out _);
                int shown = 0;
                foreach (NetPlayer p in NetPlayer.All)
                {
                    if (p == null) continue;
                    VisualElement tr = Ui.El(crewTable, "tr");
                    tr.Set("sel", p.IsOwner);
                    Cell(tr, p.DisplayName + (p.IsOwner ? "  (you)" : ""), 360f, "td");
                    Cell(tr, p.IsOwner ? $"{Progression.Rank(myLevel)}  ·  Lv {myLevel}" : "Contractor", 260f, "td");
                    Cell(tr, p.OwnerClientId == 0 ? "Host" : "Aboard", 200f, "td");
                    shown++;
                }
                for (int i = shown; i < NetSession.MaxCrew; i++)
                {
                    VisualElement tr = Ui.El(crewTable, "tr");
                    Cell(tr, "NO DATA", 360f, "td", "nodata");
                }
            }
            desc.SetText(lobby.Description);
            Ui.SetPrompts(prompts, ("Enter", "Confirm"), ("Esc", "Return"));
        }

        public static void Quit()
        {
            GameManager.Instance?.SaveOnLeaving(); // before the network shuts down
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>Pause: the main menu's layout over the darkened game.</summary>
    public class PauseScreen : UiScreen
    {
        public override bool DimsGame => true;
        private MenuList list;
        private Label desc, crew;
        private VisualElement prompts;
        private bool online;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            Ui.PageHeader(root, "PAUSED", () => Hud.Instance.TogglePause());
            list = new MenuList(root, "menu-list");
            crew = Ui.Text(root, "", "menu-profile");
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        protected override void OnShow()
        {
            online = Net.IsOnline && NetSession.Instance != null;
            GameManager gm = GameManager.Instance;
            var entries = new List<MenuList.Entry>
            {
                new MenuList.Entry("Resume", "Back to work.", () => Hud.Instance.TogglePause()),
                new MenuList.Entry("Options", "Controls, audio, video and voice.", () => Hud.Instance.ShowSettings = true),
                new MenuList.Entry("Unstuck", "Moves you to the nearest open ground.", () => { gm.Unstuck(); Hud.Instance.TogglePause(); }),
            };
            if (online)
                entries.Add(new MenuList.Entry(Net.IsServer ? "End Co-op" : "Leave Crew",
                    Net.IsServer ? "Ends the contract for everyone and goes back to the main menu." : "Leave the crew and go back to the main menu.",
                    () => Menus.LeaveCoop(NetSession.Instance)));
            else if (!FightTest.On) entries.Add(new MenuList.Entry("Main Menu", gm.State == RunState.Landed
                ? "Back to the title screen. Continue resumes this contract in orbit, with today spent."
                : "Back to the title screen. Continue resumes this contract.", () => gm.Restart()));
            entries.Add(new MenuList.Entry("Quit to Desktop", "See you next shift.", MainMenuScreen.Quit));
            list.Index = 0;
            list.Set(entries.ToArray());
        }

        public override void Tick()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null) list.HandleKeys(kb);
            list.Refresh();
            crew.SetText(online ? $"Crew code  {NetSession.Instance.JoinCode}   ·   {Net.CrewCount} aboard" : "");
            desc.SetText(list.Description);
            Ui.SetPrompts(prompts, ("Enter", "Confirm"), ("Esc", "Resume"));
        }
    }

    /// <summary>A plain message screen (connection lost) with one action.</summary>
    public class MessageScreen : UiScreen
    {
        private Label title, body, desc;
        private MenuList list;
        private VisualElement prompts;
        private NetSession session;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            title = Ui.PageHeader(root, "CONNECTION LOST", null);
            body = Ui.Text(root, "", "hi");
            body.style.position = Position.Absolute;
            body.style.left = 200f;
            body.style.top = 214f;
            body.style.fontSize = 26f;
            list = new MenuList(root, "menu-list");
            list.Root.style.top = 290f;
            list.Set(new MenuList.Entry("Back to the menu", "Leave and return to the main menu.", () => Menus.LeaveCoop(session)));
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        public void ShowConnectionLost(NetSession s)
        {
            session = s;
            body.SetText(s.Error);
        }

        public override void Tick()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null) list.HandleKeys(kb);
            desc.SetText(list.Description);
            Ui.SetPrompts(prompts, ("Enter", "Confirm"));
        }
    }

    /// <summary>Co-op helpers kept from the old IMGUI menus.</summary>
    public static class Menus
    {
        /// <summary>Leaves the session and goes back to a fresh main menu.</summary>
        public static void LeaveCoop(NetSession session)
        {
            GameManager.Instance?.SaveOnLeaving();
            session?.Leave();
            UIState.Reset();
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }
}
