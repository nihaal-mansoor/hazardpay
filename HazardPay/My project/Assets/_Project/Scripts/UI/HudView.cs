using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The in-play HUD, as little as possible (docs/DESIGN-V2.md 13.3): "if the world or a sound can tell you, the HUD
    /// doesn't". Objective line (6 s when it changes), a small clock, ammo only with a gun out, quick slots for 2 s after a
    /// switch, the ECG vitals for 4 s after a hit or a heal, an OVERWEIGHT tag, captions, and the interaction prompt.
    /// No money, no health bar, no weight numbers. (The crosshair and hitmarkers are drawn by Hud, in IMGUI.)
    /// </summary>
    public class HudView
    {
        private readonly VisualElement root;
        private readonly VisualElement objective, ammo, vitals, prompt, captions, banner, down, downBlack, holdFill, pinned;
        private readonly Label objText, clock, clockSub, ammoMag, ammoRes, ammoNote, vitalsWord, overweight, pwTitle, pwReason, pwDetail, bannerTitle,
            bannerLine, alarm, hands, downWord, downLine, pinnedLine, godMode;
        private readonly VisualElement pwLine, pwHold;
        private readonly Label pwChip, pwAction;
        private readonly ScopeView scope;
        private readonly QuickCross cross;
        private readonly Ecg ecg;
        private readonly VisualElement downPrompts;

        private string lastObjective;
        private float objectiveUntil, quickUntil, vitalsUntil, bannerUntil;
        private int lastSelected = -1;
        private float lastHealth = -1f;
        private SiteInfo site;
        private float nextSiteCheck, nextObjectiveCheck;

        // Captions: toasts, PA, subtitles (bottom centre, one line each, newest last).
        private struct Caption { public string Text; public float Until; public Label Label; }
        private static readonly List<Caption> pending = new List<Caption>();
        private readonly List<Caption> shown = new List<Caption>();

        public HudView(VisualElement layer)
        {
            root = Ui.El(layer, "hud");
            scope = new ScopeView(root); // first, so everything else stays on top of it

            objective = Ui.El(root, "objective");
            objective.style.backgroundImage = UiTextures.ObjectiveBand;
            Ui.Text(objective, "›", "obj-mark");
            objText = Ui.Text(objective, "", "obj-text");
            objective.AddToClassList("gone");

            clock = Ui.Text(root, "", "clock");
            clockSub = Ui.Text(root, "", "clock-sub");
            alarm = Ui.Text(root, "", "alarm");

            ammo = Ui.El(root, "ammo");
            ammoMag = Ui.Text(ammo, "", "ammo-mag");
            ammoRes = Ui.Text(ammo, "", "ammo-res");
            ammoNote = Ui.Text(root, "", "ammo-note");

            cross = new QuickCross(root);
            cross.Root.AddToClassList("hud-mode");
            cross.Root.AddToClassList("gone");

            vitals = Ui.El(root, "vitals");
            ecg = new Ecg();
            vitals.Add(ecg);
            vitalsWord = Ui.Text(vitals, "FIT", "vitals-word", "fit");
            vitals.AddToClassList("gone");
            overweight = Ui.Text(root, "OVERWEIGHT", "overweight");
            overweight.style.left = 98f;
            overweight.style.bottom = 120f;

            prompt = Ui.El(root, "prompt-world");
            pwTitle = Ui.Text(prompt, "", "pw-title");
            pwLine = Ui.El(prompt, "pw-line");
            pwChip = Ui.Chip(pwLine, "E");
            pwAction = Ui.Text(pwLine, "", "pw-action");
            pwReason = Ui.Text(prompt, "", "pw-reason");
            pwDetail = Ui.Text(prompt, "", "pw-detail");
            pwHold = Ui.El(prompt, "pw-hold");
            holdFill = Ui.El(pwHold, "pw-hold-fill");

            hands = Ui.Text(root, "", "hands");
            pinned = Ui.El(root, "pinned");
            Ui.Text(pinned, "PINNED", "pinned-title");
            pinnedLine = Ui.Text(pinned, "", "banner-line");

            banner = Ui.El(root, "banner");
            bannerTitle = Ui.Text(banner, "", "banner-title");
            Ui.El(banner, "banner-rule");
            bannerLine = Ui.Text(banner, "", "banner-line");

            captions = Ui.El(root, "captions");

            down = Ui.El(root, "down");
            downBlack = Ui.El(down, "down-black");
            downWord = Ui.Text(down, "", "down-word");
            downLine = Ui.Text(down, "", "down-line");
            downPrompts = Ui.Prompts(down);
            down.Show(false);

            godMode = Ui.Text(root, "[TEST] GOD MODE", "amber");
            godMode.style.position = Position.Absolute;
            godMode.style.left = 40f;
            godMode.style.top = 24f;
            godMode.style.fontSize = 16f;
        }

        // ---------- Captions API (Hud.Toast, Subtitles.Say) ----------

        private static bool clearShownNext;

        /// <summary>Drops every caption now on screen or queued (e.g. the orbit hint once the ship has landed).</summary>
        public static void ClearCaptions() { pending.Clear(); clearShownNext = true; }

        /// <summary>Tests: the last line shown to this player.</summary>
        public static string LastCaption { get; private set; } = "";

        /// <summary>Tests: the lines a player can read right now.</summary>
        public static string CaptionsShown => current != null && current.captions.Shown() ? string.Join(" | ", current.shown.Select(c => c.Text)) : "";

        public static void AddCaption(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastCaption = text;
            pending.Add(new Caption { Text = Ui.Plain(text), Until = seconds });
        }

        /// <summary>Shows the quick-slot cross for 2 s (switching slots).</summary>
        public void PulseQuickSlots() => quickUntil = Time.unscaledTime + 2f;

        // ---------- Every frame ----------

        public void Tick(UiScreen screen)
        {
            GameManager gm = GameManager.Instance;
            PumpCaptions(screen);
            bool inPlay = gm != null && gm.Player != null && (gm.State == RunState.Orbit || gm.State == RunState.Landed) && !ShipCinematic.Playing;
            bool fullScreen = screen != null;
            // Captions stay over the inventory and the store (a "no room" or "bought" message), not over the menus.
            captions.Show(inPlay && (!fullScreen || screen is InventoryScreen || screen is StoreScreen));
            captions.style.bottom = screen is StoreScreen ? 176f : fullScreen ? 112f : 150f; // over a screen: just above its own lines

            bool show = inPlay && !fullScreen;
            scope.Tick(show && !gm.PlayerDeadThisDay);
            SetAllPlay(show);
            if (!show)
            {
                down.Show(inPlay && gm.PlayerDeadThisDay && !fullScreen && !FightTest.On);
                return;
            }

            PlayerRefs p = gm.Player;
            if (FightTest.On)
            {
                TickFight(p);
                return;
            }
            if (gm.PlayerDeadThisDay)
            {
                SetAllPlay(false);
                captions.Show(true);
                TickDown(gm);
                return;
            }
            down.Show(false);

            TickObjective(gm, p);
            TickClock(gm, p);
            TickAmmo(p);
            TickQuick(p);
            TickVitals(p);
            TickPrompt(p);
            TickBanner(gm, p);

            PlayerInventory inv = p.Inventory;
            hands.Show(inv.HandsFull);
            if (inv.HandsFull) hands.SetText($"Both hands: {inv.Hands.Item.displayName}     [{Keys.Label(GameKey.Drop)}] Put down");
            bool stalked = StalkerVictim.Active;
            bool isPinned = p.Movement.Pinned && Creature.Grabbing != null;
            pinned.Show(isPinned || stalked);
            if (stalked) pinnedLine.SetText(StalkerVictim.HasFlare ? $"Hold [{Keys.Label(GameKey.Interact)}]: Flare" : "");
            else if (isPinned) pinnedLine.SetText($"Mash [{Keys.Label(GameKey.Interact)}] to break free ({Creature.Grabbing.MashesLeft})     or kick [{Keys.Label(GameKey.Kick)}]");
            godMode.Show(gm.GodMode);
        }

        /// <summary>The fight test: how you are, your bolts, and after a fight how it went.</summary>
        private void TickFight(PlayerRefs p)
        {
            FightTest fight = FightTest.Instance;
            bool card = fight.CardTitle != null;
            SetAllPlay(false);
            captions.Show(!card);
            down.Show(card);
            if (card)
            {
                float since = fight.CardAge;
                downBlack.style.opacity = Mathf.Clamp01((since - 0.5f) / 0.8f) * 0.55f;
                downWord.SetText(since > 0.7f ? fight.CardTitle : "");
                downLine.SetText(since > 0.7f ? fight.CardText : "");
                if (fight.CardReady) Ui.SetPrompts(downPrompts, (Keys.Label(GameKey.Interact), fight.CardAction));
                else Ui.SetPrompts(downPrompts);
                return;
            }
            ammo.Show(true);
            ammoNote.Show(true);
            cross.Root.Show(true);
            vitals.Show(true);
            prompt.Show(true);
            TickAmmo(p);
            TickQuick(p);
            TickVitals(p);
            vitals.Set("gone", false);
            overweight.Show(false);
            TickPrompt(p);
        }

        private void SetAllPlay(bool on)
        {
            objective.Show(on);
            clock.Show(on);
            clockSub.Show(on);
            alarm.Show(on);
            ammo.Show(on);
            ammoNote.Show(on);
            cross.Root.Show(on);
            vitals.Show(on);
            overweight.Show(on);
            prompt.Show(on);
            hands.Show(on);
            pinned.Show(on);
            banner.Show(on);
            godMode.Show(on);
        }

        // ---- Objective: shown for 6 s whenever it changes ----
        private void TickObjective(GameManager gm, PlayerRefs p)
        {
            if (Time.unscaledTime >= nextObjectiveCheck)
            {
                nextObjectiveCheck = Time.unscaledTime + 0.4f;
                string now = Objective(gm, p);
                if (now != lastObjective)
                {
                    lastObjective = now;
                    objText.SetText(now);
                    objectiveUntil = Time.unscaledTime + 6f;
                }
            }
            if (FirstHunt.Teaching(gm) && Time.unscaledTime > objectiveUntil + 20f) RemindObjective(); // a new crew is told again
            objective.Set("gone", Time.unscaledTime > objectiveUntil || string.IsNullOrEmpty(lastObjective));
        }

        /// <summary>Shows the objective again (on landing, after a menu).</summary>
        public void RemindObjective() => objectiveUntil = Time.unscaledTime + 6f;

        /// <summary>The one thing to do next, most urgent first (also shown in the inventory).</summary>
        public static string Objective(GameManager gm, PlayerRefs p)
        {
            if (gm == null || p == null) return "";
            string due = gm.DaysLeft <= 1 ? "today" : $"in {gm.DaysLeft} days";
            if (gm.State == RunState.Orbit)
            {
                return $"Land on {Names.Planet1}: the launch lever";
            }
            bool aboard = gm.Ship != null && gm.Ship.Contains(p.transform.position);
            float hour = gm.DayCycle.Hour % 24f;
            if (p.Inventory.HandsFull && p.Inventory.Hands.Item == Content.CrewBody && !aboard) return Networking.Net.IsOnline ? "Carry them aboard the ship" : "Carry them to the Intake Chute";
            if (p.Inventory.HandsFull && p.Inventory.Hands.Item == Content.CrewBody) return Networking.Net.IsOnline ? "They get up soon, or hold E at the Intake Chute" : "Hold E at the Intake Chute";
            if (!aboard && hour >= 3.5f && hour < 5f) return "Get back to the ship";
            if (gm.ActiveBoss != null) return $"Kill the {gm.ActiveBoss.Data.displayName}";
            string step = FirstHunt.Step(gm, p, aboard);
            if (step != null) return step;
            if (Sites.At(p.transform.position) == WorldBuilder.InteriorSite && p.Inventory.SellableValue > 0) return "Find the way back out";
            if (p.Inventory.SellableValue > 0) return $"Sell your haul at the {Names.Chute}";
            if (Features.LurePad && gm.DayCycle.IsNight && p.Inventory.CountItem(Content.BossLure) > 0 && !gm.BossDefeated) return "Place the Brood Lure on the lure pad";
            if (gm.Credits < gm.Quota) return $"Meet the quota {due}";
            return "Be aboard by 04:00";
        }

        // ---- Clock: top centre, small; "--:--" with static indoors ----
        private void TickClock(GameManager gm, PlayerRefs p)
        {
            bool landed = gm.State == RunState.Landed;
            clock.Show(landed);
            clockSub.Show(landed);
            alarm.Show(false);
            if (!landed) return;
            bool noSignal = p.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
            clock.SetText(noSignal ? (Mathf.PerlinNoise(Time.time * 6f, 0f) > 0.75f ? "-#:-#" : "--:--") : gm.DayCycle.ClockText);
            clock.Set("static", noSignal);

            string sub = "";
            bool warn = false;
            if (gm.LaunchCountdown >= 0f) { sub = $"LAUNCH VOTE  {gm.LaunchCountdown:0}"; warn = true; }
            else if (gm.DayCycle.TimeUntilLaunch < 60f) { sub = $"LAUNCH IN {gm.DayCycle.TimeUntilLaunch:0}"; warn = true; }
            else if (Conditions.Current != DayCondition.Clear && !noSignal) sub = Conditions.Name(Conditions.Current).ToUpper();
            clockSub.SetText(sub);
            clockSub.Set("warn", warn);
        }

        // ---- Ammo: bottom right, only while a gun is out ----
        private void TickAmmo(PlayerRefs p)
        {
            PlayerInventory inv = p.Inventory;
            InventoryEntry sel = inv.HandsFull ? null : inv.Selected;
            bool gun = sel != null && sel.IsWeapon && !sel.Weapon.isMelee;
            ammo.Set("gone", !gun);
            ammoNote.Show(gun);
            if (!gun) return;
            int spare = inv.CountItem(Content.AmmoFor(sel.Weapon));
            ammoMag.SetText(sel.LoadedAmmo.ToString());
            ammoMag.Set("empty", sel.LoadedAmmo == 0);
            ammoMag.Set("low", sel.LoadedAmmo > 0 && sel.LoadedAmmo <= 3);
            ammoRes.SetText("/ " + spare);
            string note = "";
            string cls = "";
            if (p.Weapons.IsReloading) { note = "RELOADING"; cls = "warn"; }
            else if (sel.LoadedAmmo == 0 && spare > 0) { note = $"[{Keys.Label(GameKey.Reload)}] RELOAD"; cls = "bad"; }
            else if (sel.LoadedAmmo == 0) { note = "NO AMMO"; cls = "bad"; }
            ammoNote.SetText(note);
            ammoNote.Set("warn", cls == "warn");
            ammoNote.Set("bad", cls == "bad");
        }

        // ---- Quick slots: fade in for 2 s on a switch ----
        private void TickQuick(PlayerRefs p)
        {
            PlayerInventory inv = p.Inventory;
            if (inv.SelectedIndex != lastSelected)
            {
                if (lastSelected >= 0) PulseQuickSlots();
                lastSelected = inv.SelectedIndex;
            }
            bool on = Time.unscaledTime < quickUntil;
            cross.Root.Set("gone", !on);
            if (on) cross.Refresh(inv);
        }

        // ---- Vitals: no health bar; the ECG fades in for 4 s when you're hurt or healed ----
        private void TickVitals(PlayerRefs p)
        {
            float hp = p.Health.Current / Mathf.Max(1f, p.Health.Max);
            if (lastHealth >= 0f && Mathf.Abs(hp - lastHealth) > 0.001f) vitalsUntil = Time.unscaledTime + 4f;
            lastHealth = hp;
            bool on = Time.unscaledTime < vitalsUntil;
            vitals.Set("gone", !on);
            ecg.Health = hp;
            vitalsWord.SetText(Ecg.WordFor(hp));
            vitalsWord.Set("fit", hp > 0.6f);
            vitalsWord.Set("hurt", hp <= 0.6f && hp > 0.3f);
            vitalsWord.Set("critical", hp <= 0.3f);
            // Weight is never a number: just the tag, when you're over what you can comfortably carry.
            overweight.Show(p.Inventory.LoadRatio > PlayerInventory.FullLoad);
        }

        // ---- What you're looking at: "[E] Pick up". No value, no weight, no shape. ----
        private void TickPrompt(PlayerRefs p)
        {
            current = this;
            Interactable target = p.Interactor.Target;
            // Carrying the pet: a fixed "[E] Put down" prompt, so there is always a visible way to let go.
            World.ShipPet carried = World.ShipPet.Instance;
            if (carried != null && carried.CarriedByMe)
            {
                prompt.Show(true);
                pwTitle.SetText(World.ShipPet.Title);
                pwLine.Show(true);
                pwReason.Show(false);
                pwChip.SetText(Keys.Label(GameKey.Interact));
                pwAction.SetText("Put down");
                pwDetail.Show(false);
                pwHold.Show(false);
                return;
            }
            // A body in your arms beside the table, the buggy or the chute: E puts it there.
            PlayerCarry carry = PlayerCarry.LocalActive ? PlayerCarry.Local : null;
            if (carry != null && carry.Place != CarryPlace.None)
            {
                prompt.Show(true);
                pwTitle.SetText(carry.Item.Label);
                pwLine.Show(true);
                pwReason.Show(false);
                pwChip.SetText(Keys.Label(GameKey.Interact));
                pwAction.SetText(carry.PlaceAction);
                pwDetail.Show(false);
                pwHold.Show(false);
                return;
            }
            prompt.Show(target != null);
            if (target == null) return;
            InteractionInfo info = p.Interactor.Info;
            pwTitle.SetText(info.Title ?? "");
            bool allowed = info.Allowed && !string.IsNullOrEmpty(info.Action);
            pwLine.Show(allowed);
            string why = !string.IsNullOrEmpty(info.Reason) ? info.Reason : info.Details; // never a bare name you can do nothing with
            pwReason.Show(!allowed && !string.IsNullOrEmpty(why));
            if (allowed)
            {
                bool hold = info.HoldSeconds > 0f;
                string key = Keys.Label(GameKey.Interact);
                pwChip.SetText(hold ? "Hold " + key : key);
                string action = info.Action;
                int colon = action.IndexOf(':');
                if (colon >= 0) action = action.Substring(colon + 1).Trim();
                pwAction.SetText(action);
            }
            else pwReason.SetText(why ?? "");

            // The chute is where prices are learned: it lists what each thing sells for.
            string detail = allowed && !string.IsNullOrEmpty(info.Hint) ? info.Hint : null;
            if (target is DepositChute && GameManager.Instance != null)
                detail = ItemText.ChutePreview(p.Inventory, WorldItem.SellableInside(GameManager.Instance.Ship));
            pwDetail.Show(detail != null);
            if (detail != null) pwDetail.SetText(detail);

            float progress = p.Interactor.HoldProgress;
            pwHold.Show(progress > 0f);
            holdFill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);
        }

        private static HudView current;

        /// <summary>Tests: the prompt as it stands on the screen (an interaction may say more than the prompt draws).</summary>
        public static string PromptShown
        {
            get
            {
                HudView h = current;
                if (h == null || !h.prompt.Shown()) return "";
                string says = h.pwTitle.text;
                if (h.pwLine.Shown()) says += $" | [{h.pwChip.text}] {h.pwAction.text}";
                if (h.pwReason.Shown()) says += " | " + h.pwReason.text;
                if (h.pwDetail.Shown()) says += " | " + h.pwDetail.text;
                return says;
            }
        }

        // ---- Site banner: the name, big, when you walk into a site ----
        private void TickBanner(GameManager gm, PlayerRefs p)
        {
            if (Time.unscaledTime >= nextSiteCheck)
            {
                nextSiteCheck = Time.unscaledTime + 0.4f;
                SiteInfo here = gm.State == RunState.Landed ? Sites.At(p.transform.position) : null;
                if (here != site)
                {
                    site = here;
                    if (here != null)
                    {
                        bannerTitle.SetText(here.Name.ToUpper());
                        bannerLine.SetText(here.Blurb ?? "");
                        bannerUntil = Time.unscaledTime + 3.4f;
                    }
                }
            }
            banner.Set("show", Time.unscaledTime < bannerUntil);
        }

        // ---- Down: a black fade, then minimal prompts bottom right ----
        private void TickDown(GameManager gm)
        {
            down.Show(true);
            float since = Time.time - gm.DiedAt;
            downBlack.style.opacity = Mathf.Clamp01(since / 0.8f) * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((since - 1.6f) / 1.5f));
            bool online = Networking.Net.IsOnline;
            downWord.SetText(since > 1.2f ? "DOWN" : "");
            string watching = Spectator.Watching != null ? $"Watching {Spectator.Watching}"
                : online ? "Nobody left standing." : "Your bag spilled where you fell.";
            if (online) watching += "   Your crew can carry you aboard.";
            downLine.SetText(since > 1.2f ? watching : "");

            var prompts = new List<(string, string)>();
            float wait = GameManager.RespawnDelay - since;
            if (wait <= 0f)
                prompts.Add((Keys.Label(GameKey.Reload), gm.RespawnFee > 0 ? $"Re-issue ({Names.Scrip(gm.RespawnFee)})" : "Re-issue (free)"));
            else if (since > 1.2f) prompts.Add(("…", $"Re-issue in {Mathf.CeilToInt(wait)}"));
            if (!online && since > 1.2f) prompts.Add(("Enter", "End the day"));
            if (Spectator.Watching != null) prompts.Add(("Space", "Next crewmate"));
            Ui.SetPrompts(downPrompts, prompts.ToArray());
        }

        // ---- Captions ----
        private void PumpCaptions(UiScreen screen)
        {
            if (clearShownNext)
            {
                clearShownNext = false;
                foreach (Caption old in shown) old.Label.RemoveFromHierarchy();
                shown.Clear();
            }
            if (ShipCinematic.Playing || DaySummary.Showing) return; // nobody can read them during the flights and the shift report: they wait
            foreach (Caption c in pending)
            {
                // The same line again just stays up longer.
                int same = shown.FindIndex(s => s.Text == c.Text);
                if (same >= 0)
                {
                    Caption s = shown[same];
                    s.Until = Time.unscaledTime + Mathf.Max(3.5f, c.Until);
                    s.Label.RemoveFromClassList("gone");
                    shown[same] = s;
                    continue;
                }
                Label l = Ui.Text(captions, c.Text, "caption");
                shown.Add(new Caption { Text = c.Text, Until = Time.unscaledTime + Mathf.Max(3.5f, c.Until), Label = l });
            }
            pending.Clear();
            while (shown.Count > 3)
            {
                shown[0].Label.RemoveFromHierarchy();
                shown.RemoveAt(0);
            }
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                Caption c = shown[i];
                float left = c.Until - Time.unscaledTime;
                if (left < 0.35f) c.Label.AddToClassList("gone");
                if (left < 0f)
                {
                    c.Label.RemoveFromHierarchy();
                    shown.RemoveAt(i);
                }
            }
        }
    }
}
