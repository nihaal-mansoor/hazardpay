using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>What the cutter reads: a list on the right of what came out and what it pays, and how to stop.</summary>
    public class CutTally
    {
        private const float Wide = 600f, FromTop = 250f, TextSize = 25f;

        private readonly VisualElement list, keys;
        private readonly Label total;
        private int sum;

        public CutTally()
        {
            VisualElement layer = UiRoot.Instance != null ? UiRoot.Instance.HudLayer : null;
            list = Ui.El(layer);
            list.style.position = Position.Absolute;
            list.style.right = 60f;
            list.style.top = FromTop;
            list.style.width = Wide;
            total = Row(list, "On the tray", "", Ui.Hi, 0.72f);
            list.Show(false);
            keys = Ui.Prompts(layer);
            Ui.SetPrompts(keys, (Keys.Label(GameKey.Interact), "Stop cutting"));
        }

        /// <summary>One line: name and condition on the left, credits on the right. Returns the label with the credits.</summary>
        private static Label Row(VisualElement parent, string left, string right, Color colour, float dark)
        {
            VisualElement row = Ui.El(parent);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4f;
            row.style.paddingLeft = row.style.paddingRight = 16f;
            row.style.paddingTop = row.style.paddingBottom = 5f;
            row.style.backgroundColor = new Color(0.016f, 0.024f, 0.024f, dark);
            row.style.borderLeftWidth = 4f;
            row.style.borderLeftColor = colour;
            Label name = Ui.Text(row, left);
            name.style.fontSize = TextSize;
            name.style.color = Ui.Hi;
            name.style.flexShrink = 1f;
            name.style.whiteSpace = WhiteSpace.Normal;
            Label price = Ui.Text(row, right);
            price.style.fontSize = TextSize;
            price.style.color = Ui.Hi;
            price.style.marginLeft = 18f;
            price.style.whiteSpace = WhiteSpace.NoWrap;
            return price;
        }

        public void Add(OrganInstance o)
        {
            sum += o.Value;
            Row(list, o.StampText, Names.Scrip(o.Value), OrganShapes.Tone(o.Def), 0.5f);
            total.SetText(Names.Scrip(sum));
            list.Show(true);
        }

        public void Remove()
        {
            list.RemoveFromHierarchy();
            keys.RemoveFromHierarchy();
        }
    }
}
