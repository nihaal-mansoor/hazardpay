using System;
using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// Small helpers for building UI Toolkit trees in code (web analogy: document.createElement + classList).
    /// The look lives in Resources/HazardPayUI/Theme.uss; these only make elements and give them classes.
    /// </summary>
    public static class Ui
    {
        // The palette, for code that paints (ECG, map, tick sliders). Keep in sync with Theme.uss.
        public static readonly Color Hi = Hex(0xE6E2D8);
        public static readonly Color Grey = Hex(0x9A9E9C);
        public static readonly Color Off = Hex(0x5E6462);
        public static readonly Color Green = Hex(0x6BCB77);
        public static readonly Color Amber = Hex(0xE0A84A);
        public static readonly Color Red = Hex(0xD9534F);
        public static readonly Color RoomBlue = Hex(0x3F5F75);
        public static readonly Color RoomRed = Hex(0x7E342E);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static VisualElement El(params string[] classes)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string c in classes) if (!string.IsNullOrEmpty(c)) e.AddToClassList(c);
            return e;
        }

        public static VisualElement El(VisualElement parent, params string[] classes)
        {
            VisualElement e = El(classes);
            parent?.Add(e);
            return e;
        }

        public static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.enableRichText = true;
            foreach (string c in classes) if (!string.IsNullOrEmpty(c)) l.AddToClassList(c);
            parent?.Add(l);
            return l;
        }

        public static void Set(this VisualElement e, string cls, bool on)
        {
            if (on) e.AddToClassList(cls);
            else e.RemoveFromClassList(cls);
        }

        public static void Show(this VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        public static bool Shown(this VisualElement e) => e.style.display != DisplayStyle.None;

        public static void SetText(this Label l, string text)
        {
            if (l.text != text) l.text = text;
        }

        /// <summary>Makes an element clickable: hover calls <paramref name="hover"/>, click calls <paramref name="click"/>.</summary>
        public static T Clickable<T>(this T e, Action hover, Action click) where T : VisualElement
        {
            e.pickingMode = PickingMode.Position;
            if (hover != null) e.RegisterCallback<PointerEnterEvent>(_ => hover());
            if (click != null)
                e.RegisterCallback<PointerDownEvent>(ev =>
                {
                    if (ev.button != 0) return;
                    click();
                    ev.StopPropagation();
                });
            return e;
        }

        /// <summary>A keyboard key chip: a small rounded square with the key's name.</summary>
        public static Label Chip(VisualElement parent, string key, bool small = false)
        {
            Label l = Text(parent, key, "chip");
            if (small) l.AddToClassList("small");
            return l;
        }

        /// <summary>The prompt bar (bottom right): "[key] Action" pairs.</summary>
        public static VisualElement Prompts(VisualElement parent)
        {
            return El(parent, "prompts");
        }

        public static void SetPrompts(VisualElement bar, params (string key, string label)[] prompts)
        {
            // Rebuild only when the text changes (cheap check by a key string).
            string sig = "";
            foreach (var p in prompts) sig += p.key + "|" + p.label + ";";
            if (bar.userData as string == sig) return;
            bar.userData = sig;
            bar.Clear();
            foreach ((string key, string label) in prompts)
            {
                VisualElement p = El(bar, "prompt");
                foreach (string k in key.Split('/')) Chip(p, k);
                Text(p, label, "prompt-label");
            }
        }

        /// <summary>The darker band at the bottom of the screen and the one-line description in it.</summary>
        public static Label DescBand(VisualElement parent)
        {
            VisualElement band = El(parent, "desc-band");
            band.style.backgroundImage = UiTextures.BottomBand;
            return Text(parent, "", "desc-text");
        }

        /// <summary>A sub-screen header: "&lt; TITLE" with a thin rule under it.</summary>
        public static Label PageHeader(VisualElement parent, string title, Action back)
        {
            VisualElement head = El(parent, "page-head");
            Label chevron = Text(head, "‹", "back");
            if (back != null) chevron.Clickable(null, back);
            else chevron.style.visibility = Visibility.Hidden; // keeps the title aligned
            Label t = Text(head, title, "page-title");
            El(parent, "page-rule");
            return t;
        }

        /// <summary>The menu scrim: darkening, vignette and film grain over whatever is behind (live scene or game).</summary>
        public static VisualElement Scrim(VisualElement parent, bool inGame)
        {
            VisualElement s = El(parent, "scrim");
            if (inGame) s.AddToClassList("scrim-game");
            VisualElement v = El(s, "vignette");
            v.style.backgroundImage = UiTextures.Vignette;
            VisualElement g = El(s, "grain");
            g.style.backgroundImage = UiTextures.Grain;
            g.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.Repeat);
            g.style.backgroundSize = new BackgroundSize(256, 256);
            g.schedule.Execute(() =>
            {
                g.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left, UnityEngine.Random.Range(0, 256));
                g.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, UnityEngine.Random.Range(0, 256));
            }).Every(60);
            return s;
        }

        public static void Tick() => Sfx.Play2D(Sfx.UiTick, 0.3f);
        public static void Confirm() => Sfx.Play2D(Sfx.UiTick, 0.6f);
        public static void Deny() => Sfx.Play2D(Sfx.Deny, 0.6f);

        /// <summary>Removes rich-text colour tags (captions are one colour).</summary>
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            bool tag = false;
            foreach (char c in s)
            {
                if (c == '<') { tag = true; continue; }
                if (c == '>') { tag = false; continue; }
                if (!tag) sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>Generated textures for the look (no image files): vignette, grain, the bottom band, the objective band.</summary>
    public static class UiTextures
    {
        private static Texture2D vignette, grain, band, objective, ecgGrid;

        public static Texture2D Vignette => vignette != null ? vignette : vignette = MakeVignette();
        public static Texture2D Grain => grain != null ? grain : grain = MakeGrain();
        public static Texture2D BottomBand => band != null ? band : band = MakeBand();
        public static Texture2D ObjectiveBand => objective != null ? objective : objective = MakeObjective();

        private static Texture2D New(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = wrap, filterMode = FilterMode.Bilinear };

        private static Texture2D MakeVignette()
        {
            const int w = 256, h = 144;
            Texture2D t = New(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(u * u * 0.8f + v * v);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.35f, d)) * 0.85f;
                px[y * w + x] = new Color(0.01f, 0.015f, 0.015f, a);
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Texture2D MakeGrain()
        {
            const int s = 256;
            Texture2D t = New(s, s, TextureWrapMode.Repeat);
            t.filterMode = FilterMode.Point;
            var px = new Color[s * s];
            var rng = new System.Random(7);
            for (int i = 0; i < px.Length; i++)
            {
                float g = (float)rng.NextDouble();
                px[i] = new Color(g, g, g, Mathf.Abs(g - 0.5f) * 2f);
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Texture2D MakeBand()
        {
            const int h = 64;
            Texture2D t = New(1, h);
            for (int y = 0; y < h; y++)
            {
                float k = y / (h - 1f); // 0 = bottom
                float a = Mathf.Lerp(0.62f, 0f, Mathf.SmoothStep(0f, 1f, k));
                t.SetPixel(0, y, new Color(0.01f, 0.015f, 0.015f, a));
            }
            t.Apply();
            return t;
        }

        private static Texture2D MakeObjective()
        {
            const int w = 128;
            Texture2D t = New(w, 1);
            for (int x = 0; x < w; x++)
            {
                float k = x / (w - 1f);
                t.SetPixel(x, 0, new Color(0.02f, 0.03f, 0.03f, Mathf.Lerp(0.55f, 0f, Mathf.SmoothStep(0.3f, 1f, k))));
            }
            t.Apply();
            return t;
        }
    }
}
