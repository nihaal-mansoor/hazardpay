using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The Benefits Package (docs/MECHANICS-PROPOSALS.md 2): after a quota is met Mr. Wick offers three employee benefits as
    /// cards. 1, 2, 3 (or the arrows or the mouse) choose, Enter confirms; in co-op the crew votes and the
    /// majority wins when everyone has voted or the clock runs out. The state lives in <see cref="Benefits"/>.
    /// </summary>
    public class BenefitsScreen : UiScreen
    {
        public override bool DimsGame => true;

        private Label lead, timer, desc;
        private VisualElement row, prompts;
        private readonly List<VisualElement> cards = new List<VisualElement>();
        private readonly List<Label> status = new List<Label>();
        private int index;
        private string builtFor;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            Ui.PageHeader(root, "EMPLOYEE BENEFITS", null);
            lead = Ui.Text(root, "", "bn-lead");
            timer = Ui.Text(root, "", "bn-timer");
            row = Ui.El(root, "bn-row");
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        protected override void OnShow()
        {
            Rebuild();
        }

        private void Rebuild()
        {
            BenefitId[] choices = Benefits.Choices;
            builtFor = Sig(choices);
            row.Clear();
            cards.Clear();
            status.Clear();
            index = Mathf.Clamp(index, 0, Mathf.Max(0, choices.Length - 1));
            for (int i = 0; i < choices.Length; i++)
            {
                Benefit b = Benefits.Get(choices[i]);
                int k = i;
                VisualElement card = Ui.El(row, "bn-card");
                VisualElement top = Ui.El(card, "bn-top");
                Ui.Chip(top, (i + 1).ToString());
                Label rarity = Ui.Text(top, b.RarityLabel, "bn-rarity");
                if (b.Rarity == BenefitRarity.Executive) rarity.AddToClassList("exec");
                Ui.Text(card, b.Name, "bn-name");
                Ui.El(card, "bn-rule");
                Ui.Text(card, $"\"{b.Quip}\"", "bn-quip", "f-type");
                Ui.El(card, "bn-gap");
                Ui.Text(card, "EFFECT", "bn-effect-head");
                Ui.Text(card, b.Effect, "bn-effect");
                status.Add(Ui.Text(card, "", "bn-status"));
                card.Clickable(() => { if (index != k) { index = k; Ui.Tick(); } }, () => { index = k; Confirm(); });
                cards.Add(card);
            }
        }

        private static string Sig(BenefitId[] c)
        {
            string s = "";
            foreach (BenefitId b in c) s += (int)b + ",";
            return s;
        }

        private void Confirm()
        {
            if (Time.unscaledTime - ShownAt < 0.5f) return;
            Ui.Confirm();
            Benefits.Vote(index);
        }

        public override void Tick()
        {
            if (Sig(Benefits.Choices) != builtFor) Rebuild();
            Keyboard kb = Keyboard.current;
            int n = cards.Count;
            if (kb != null && n > 0 && Time.unscaledTime - ShownAt > 0.25f)
            {
                int before = index;
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) index = 0;
                if ((kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) && n > 1) index = 1;
                if ((kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) && n > 2) index = 2;
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) index = Mathf.Max(0, index - 1);
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) index = Mathf.Min(n - 1, index + 1);
                if (index != before) Ui.Tick();
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Confirm();
            }

            bool online = Networking.Net.IsOnline;
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].Set("sel", i == index);
                cards[i].Set("mine", i == Benefits.MyVote);
                status[i].SetText(i == Benefits.MyVote ? (online ? "YOUR VOTE" : "CHOSEN") : "");
            }

            lead.SetText(online ? "Quota met. The crew votes: the majority wins." : "Quota met. Choose one benefit for the run.");
            if (online)
            {
                float left = Mathf.Max(0f, Benefits.Seconds - (Time.unscaledTime - Benefits.ShownAt));
                timer.SetText($"{Mathf.FloorToInt(left / 60f)}:{Mathf.CeilToInt(left) % 60:00}");
                timer.Set("warn", left < 6f);
                timer.Show(true);
            }
            else timer.Show(false);

            desc.SetText(Benefits.MyVote >= 0 && online
                ? $"{Names.Mascot}: Vote received! Waiting for the rest of the family."
                : $"{Names.Mascot}: The family is so proud! Please pick one. They all come with a smile.");
            Ui.SetPrompts(prompts, ("1/2/3", "Choose"), ("Enter", online && Benefits.MyVote >= 0 ? "Change vote" : "Confirm"));
        }

        /// <summary>Screenshots: opens a sample offer.</summary>
        public static void Test(string arg)
        {
            Benefits.OpenLocal(new[] { BenefitId.FamilyDiscount, BenefitId.BulkHauler, BenefitId.NightManager });
        }
    }
}
