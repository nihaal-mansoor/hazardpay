using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// One inventory tile in the reference style: a dark square, the item's rendered icon, the count bottom-right,
    /// an "E" corner tag for what's in your hands, a thin battery/durability bar, or an X for a cell you don't have yet.
    /// </summary>
    public class ItemTile
    {
        public readonly VisualElement Root;
        private readonly VisualElement icon, bar, barFill;
        private readonly Label count, eTag, number;
        private readonly XMark x;
        public InventoryEntry Entry { get; private set; }

        public ItemTile(VisualElement parent, float w, float h)
        {
            Root = Ui.El(parent, "tile");
            Size(w, h);
            icon = Ui.El(Root, "tile-icon");
            x = new XMark();
            Root.Add(x);
            x.Show(false);
            bar = Ui.El(Root, "tile-bar");
            barFill = Ui.El(bar, "tile-bar-fill");
            count = Ui.Text(Root, "", "tile-count");
            eTag = Ui.Text(Root, "E", "tile-e");
            number = Ui.Text(Root, "", "tile-num");
            Set(null);
        }

        public void Size(float w, float h)
        {
            Root.style.width = w;
            Root.style.height = h;
        }

        public void At(float left, float top)
        {
            Root.style.left = left;
            Root.style.top = top;
        }

        public void Number(int n)
        {
            number.text = n > 0 ? n.ToString() : "";
            number.Show(n > 0);
        }

        /// <summary>A cell a bigger bag would add (an X).</summary>
        public void Locked(bool on)
        {
            x.Show(on);
            if (on) Set(null);
        }

        public void Set(InventoryEntry e, bool equipped = false, bool rotated = false)
        {
            Entry = e;
            Texture2D tex = e != null ? ItemIcons.For(e) : null;
            icon.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            icon.style.rotate = new Rotate(rotated ? 90f : 0f);
            eTag.Show(e != null && equipped);

            string c = "";
            bool ammo = false;
            if (e != null)
            {
                if (e.IsWeapon && !e.Weapon.isMelee) { c = e.LoadedAmmo.ToString(); ammo = true; }
                else if (!e.IsWeapon && e.Count > 1) c = e.Count.ToString();
            }
            count.SetText(c);
            count.Set("ammo", ammo);

            // Battery (flashlight) or nothing; the knife never wears out (no bar).
            float level = -1f;
            if (e != null && !e.IsWeapon && e.Item.kind == ItemKind.Light) level = Mathf.Clamp01(e.Charge);
            bar.Show(level >= 0f);
            if (level >= 0f)
            {
                barFill.style.width = Length.Percent(level * 100f);
                barFill.style.backgroundColor = level < 0.2f ? Ui.Red : level < 0.45f ? Ui.Amber : Ui.Green;
            }
        }
    }

    /// <summary>Two thin diagonals: a cell you don't have yet.</summary>
    public class XMark : VisualElement
    {
        public XMark()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            Painter2D p = mgc.painter2D;
            p.strokeColor = new Color(0.6f, 0.62f, 0.6f, 0.55f);
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.MoveTo(new Vector2(4f, 4f));
            p.LineTo(new Vector2(r.width - 4f, r.height - 4f));
            p.MoveTo(new Vector2(r.width - 4f, 4f));
            p.LineTo(new Vector2(4f, r.height - 4f));
            p.Stroke();
        }
    }

    /// <summary>The quick-slot cross (keys 1-4): top 1, left 2, right 3, bottom 4, with a small glyph in the middle.</summary>
    public class QuickCross
    {
        public const float Tile = 78f;
        public readonly VisualElement Root;
        public readonly ItemTile[] Slots = new ItemTile[4];
        private static readonly Vector2[] Pos =
        {
            new Vector2(111f, 2f), new Vector2(2f, 111f), new Vector2(220f, 111f), new Vector2(111f, 220f)
        };

        public QuickCross(VisualElement parent)
        {
            Root = Ui.El(parent, "quick-cross");
            var glyph = new CrossGlyph();
            glyph.style.position = Position.Absolute;
            glyph.style.left = 130f; glyph.style.top = 130f; glyph.style.width = 40f; glyph.style.height = 40f;
            Root.Add(glyph);
            for (int i = 0; i < 4; i++)
            {
                Slots[i] = new ItemTile(Root, Tile, Tile);
                Slots[i].At(Pos[i].x, Pos[i].y);
                Slots[i].Number(i + 1);
            }
        }

        public static Rect SlotRect(int i) => new Rect(Pos[i].x, Pos[i].y, Tile, Tile);

        public void Refresh(PlayerInventory inv)
        {
            for (int i = 0; i < 4 && i < inv.Hotbar.Count; i++)
            {
                InventoryEntry e = inv.Hotbar[i];
                Slots[i].Set(e, e != null && i == inv.SelectedIndex && !inv.HandsFull);
                Slots[i].Locked(false);
                Slots[i].Number(i + 1);
                Slots[i].Root.Set("sel", e != null && i == inv.SelectedIndex && !inv.HandsFull);
            }
        }

        private class CrossGlyph : VisualElement
        {
            public CrossGlyph()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += mgc =>
                {
                    Painter2D p = mgc.painter2D;
                    p.strokeColor = new Color(0.9f, 0.88f, 0.84f, 0.55f);
                    p.lineWidth = 1.5f;
                    p.BeginPath();
                    // A small four-way pad outline.
                    Vector2 c = new Vector2(20f, 20f);
                    const float a = 5f, b = 15f;
                    Vector2[] pts =
                    {
                        new Vector2(-a, -b), new Vector2(a, -b), new Vector2(a, -a), new Vector2(b, -a), new Vector2(b, a), new Vector2(a, a),
                        new Vector2(a, b), new Vector2(-a, b), new Vector2(-a, a), new Vector2(-b, a), new Vector2(-b, -a), new Vector2(-a, -a)
                    };
                    p.MoveTo(c + pts[0]);
                    for (int i = 1; i < pts.Length; i++) p.LineTo(c + pts[i]);
                    p.ClosePath();
                    p.Stroke();
                };
            }
        }
    }

    /// <summary>
    /// The vitals strip: a green ECG trace sweeping across faint scan lines, like the reference's FINE/CAUTION monitor.
    /// The pulse quickens and the colour shifts with your health (FIT / HURT / CRITICAL).
    /// </summary>
    public class Ecg : VisualElement
    {
        public float Health = 1f;
        private float sweep;

        public Ecg()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
            schedule.Execute(() =>
            {
                if (resolvedStyle.display == DisplayStyle.None) return;
                sweep += 0.033f;
                MarkDirtyRepaint();
            }).Every(33);
        }

        public static Color ColourFor(float health) => health > 0.6f ? Ui.Green : health > 0.3f ? Ui.Amber : Ui.Red;
        public static string WordFor(float health) => health > 0.6f ? "FIT" : health > 0.3f ? "HURT" : "CRITICAL";

        /// <summary>One heartbeat (0..1 of the beat): a small P bump, the sharp QRS spike, a T wave.</summary>
        private static float Beat(float t)
        {
            float y = 0f;
            y += 0.12f * Mathf.Exp(-Mathf.Pow((t - 0.18f) / 0.035f, 2f));
            y -= 0.12f * Mathf.Exp(-Mathf.Pow((t - 0.29f) / 0.012f, 2f));
            y += 1.0f * Mathf.Exp(-Mathf.Pow((t - 0.32f) / 0.012f, 2f));
            y -= 0.28f * Mathf.Exp(-Mathf.Pow((t - 0.35f) / 0.014f, 2f));
            y += 0.25f * Mathf.Exp(-Mathf.Pow((t - 0.55f) / 0.06f, 2f));
            return y;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width < 10f) return;
            Painter2D p = mgc.painter2D;
            Color c = ColourFor(Health);

            // Scan lines and the frame.
            p.lineWidth = 1f;
            for (int i = 0; i < 7; i++)
            {
                float y = r.height * (0.12f + i * 0.13f);
                p.strokeColor = new Color(c.r, c.g, c.b, 0.12f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, y));
                p.LineTo(new Vector2(r.width * 0.92f, y));
                p.Stroke();
            }

            // The trace: a head sweeping left to right, the tail fading behind it.
            float bpm = Health > 0.6f ? 66f : Health > 0.3f ? 96f : 132f;
            float amp = r.height * (Health > 0.3f ? 0.34f : 0.26f);
            float width = r.width * 0.86f, x0 = r.width * 0.04f;
            float pxPerSec = width / 2.6f;
            float head = (sweep * pxPerSec) % width;
            float baseline = r.height * 0.6f;
            const int steps = 140;
            float tail = width * 0.8f;
            Vector2 prev = Vector2.zero;
            for (int i = 0; i <= steps; i++)
            {
                float d = tail * (1f - i / (float)steps); // distance behind the head
                float x = head - d;
                float tSec = sweep - d / pxPerSec;
                float phase = Mathf.Repeat(tSec * bpm / 60f, 1f);
                float y = baseline - Beat(phase) * amp;
                if (x < 0f) x += width;
                var pt = new Vector2(x0 + x, y);
                if (i > 0 && Mathf.Abs(pt.x - prev.x) < width * 0.5f)
                {
                    float a = Mathf.Pow(i / (float)steps, 1.8f);
                    p.strokeColor = new Color(c.r, c.g, c.b, a * 0.95f);
                    p.lineWidth = 1.2f + a * 1.6f;
                    p.BeginPath();
                    p.MoveTo(prev);
                    p.LineTo(pt);
                    p.Stroke();
                }
                prev = pt;
            }
            // The bright head.
            p.fillColor = new Color(Mathf.Min(1f, c.r + 0.3f), Mathf.Min(1f, c.g + 0.3f), Mathf.Min(1f, c.b + 0.3f), 1f);
            p.BeginPath();
            p.Arc(prev, 3f, 0f, 360f);
            p.Fill();
        }
    }

    /// <summary>A slider drawn as tick marks (Options), like the reference: lit ticks up to the value.</summary>
    public class TickSlider : VisualElement
    {
        public float Value; // 0..1
        public bool Selected;
        private const int Ticks = 21;

        public TickSlider()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("ticks");
            generateVisualContent += mgc =>
            {
                Rect r = contentRect;
                Painter2D p = mgc.painter2D;
                float mid = r.height / 2f;
                p.lineWidth = 1f;
                p.strokeColor = new Color(0.6f, 0.62f, 0.6f, 0.35f);
                p.BeginPath();
                p.MoveTo(new Vector2(0f, mid));
                p.LineTo(new Vector2(r.width, mid));
                p.Stroke();
                int lit = Mathf.RoundToInt(Value * (Ticks - 1));
                for (int i = 0; i < Ticks; i++)
                {
                    float x = r.width * i / (Ticks - 1);
                    bool on = i <= lit;
                    p.strokeColor = on ? (Selected ? Ui.Hi : new Color(0.75f, 0.76f, 0.74f, 0.9f)) : new Color(0.5f, 0.52f, 0.5f, 0.5f);
                    p.lineWidth = 1.5f;
                    float h = i % 5 == 0 ? 7f : 4f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, mid - h));
                    p.LineTo(new Vector2(x, mid + h));
                    p.Stroke();
                }
                // The marker.
                float mx = r.width * Value;
                p.fillColor = Selected ? Ui.Hi : Ui.Grey;
                p.BeginPath();
                p.MoveTo(new Vector2(mx - 2f, mid - 11f));
                p.LineTo(new Vector2(mx + 2f, mid - 11f));
                p.LineTo(new Vector2(mx + 2f, mid + 11f));
                p.LineTo(new Vector2(mx - 2f, mid + 11f));
                p.ClosePath();
                p.Fill();
            };
        }

        public void SetValue(float v, bool selected)
        {
            if (Mathf.Abs(v - Value) < 0.0005f && selected == Selected) return;
            Value = Mathf.Clamp01(v);
            Selected = selected;
            MarkDirtyRepaint();
        }
    }
}
