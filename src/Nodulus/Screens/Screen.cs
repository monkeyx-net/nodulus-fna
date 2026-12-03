using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Nodulus.Engine;

namespace Nodulus.Screens
{
    public abstract class Screen
    {
        protected readonly NodulusGame Game;

        protected Screen(NodulusGame game)
        {
            Game = game;
        }

        protected Renderer R => Game.Renderer;
        protected Fonts Fonts => Game.Fonts;
        protected InputState Input => Game.Input;
        protected Audio Audio => Game.Audio;

        public virtual void Enter() { }
        public virtual void Leave() { }
        public abstract void Update(float dt);
        public abstract void Draw();
    }

    /// <summary>Shared UI drawing helpers.</summary>
    public static class Ui
    {
        public static readonly Color Ink = new Color(38, 52, 60);
        public static readonly Color Soft = new Color(70, 88, 98);
        public static readonly Color PanelFill = new Color(236, 240, 238) * 0.82f;
        public static readonly Color Accent = new Color(85, 134, 171);
        public static readonly Color Good = new Color(84, 176, 82);

        private static readonly bool[][] Segments = {
            // a, b, c, d, e, f, g (top, top-right, bottom-right, bottom, bottom-left, top-left, middle)
            new[] { true, true, true, true, true, true, false },     // 0
            new[] { false, true, true, false, false, false, false }, // 1
            new[] { true, true, false, true, true, false, true },    // 2
            new[] { true, true, true, true, false, false, true },    // 3
            new[] { false, true, true, false, false, true, true },   // 4
            new[] { true, false, true, true, false, true, true },    // 5
            new[] { true, false, true, true, true, true, true },     // 6
            new[] { true, true, true, false, false, false, false },  // 7
            new[] { true, true, true, true, true, true, true },      // 8
            new[] { true, true, true, true, false, true, true },     // 9
        };

        /// <summary>
        /// Draws digits in seven-segment style, right-aligned in a fixed number of cells with unlit
        /// segments faintly shown, like the original's digital move counter.
        /// </summary>
        public static void SevenSeg(Renderer r, string digits, int cells, float x, float y, float height, Color on, Color off)
        {
            var w = height * 0.5f;
            var t = height * 0.12f;
            var gap = height * 0.18f;
            var pad = cells - digits.Length;

            for (var i = 0; i < cells; i++) {
                var cx = x + i * (w + gap);
                var d = i - pad;
                bool[] seg = null;
                if (d >= 0 && char.IsDigit(digits[d])) seg = Segments[digits[d] - '0'];

                void S(int idx, float sx, float sy, float sw, float sh)
                {
                    r.Rect(sx, sy, sw, sh, seg != null && seg[idx] ? on : off);
                }

                var half = height / 2f;
                S(0, cx + t, y, w - 2 * t, t);
                S(1, cx + w - t, y + t, t, half - 1.5f * t);
                S(2, cx + w - t, y + half + t / 2, t, half - 1.5f * t);
                S(3, cx + t, y + height - t, w - 2 * t, t);
                S(4, cx, y + half + t / 2, t, half - 1.5f * t);
                S(5, cx, y + t, t, half - 1.5f * t);
                S(6, cx + t, y + half - t / 2, w - 2 * t, t);
            }
        }

        public static float SevenSegWidth(int cells, float height) => cells * height * 0.5f + (cells - 1) * height * 0.18f;

        /// <summary>A vertical list of menu items; returns the rectangle of each for layout.</summary>
        public static void Menu(Renderer r, Fonts fonts, IList<string> items, int selected, Vector2 centre, float px, float spacing)
        {
            var total = items.Count * spacing;
            var y = centre.Y - total / 2f;
            for (var i = 0; i < items.Count; i++) {
                var size = fonts.Measure(items[i], px);
                var rowY = y + i * spacing;
                if (i == selected) {
                    var padX = px * 0.9f;
                    var h = spacing * 0.86f;
                    r.Panel(centre.X - size.X / 2f - padX, rowY + (spacing - h) / 2f, size.X + padX * 2, h, Accent * 0.9f, h / 2f);
                    fonts.Draw(r.Batch, items[i], new Vector2(centre.X, rowY + spacing / 2f), px, Color.White, new Vector2(0.5f, 0.55f));
                } else {
                    fonts.Draw(r.Batch, items[i], new Vector2(centre.X, rowY + spacing / 2f), px, Ink, new Vector2(0.5f, 0.55f));
                }
            }
        }
    }
}
