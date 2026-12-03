using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Nodulus.Engine
{
    /// <summary>
    /// A pre-baked bitmap font (tools/make_font.py), drawn with SpriteBatch. Avoids the XNA content pipeline.
    /// </summary>
    public class BitmapFont
    {
        private struct Glyph
        {
            public Rectangle Source;
            public int XOffset, YOffset, Advance;
        }

        private readonly Texture2D _texture;
        private readonly Dictionary<char, Glyph> _glyphs = new Dictionary<char, Glyph>();

        public int LineHeight { get; }
        public int Size { get; }

        public BitmapFont(GraphicsDevice device, string basePath, int size)
        {
            Size = size;
            using (var stream = File.OpenRead(basePath + ".png")) {
                _texture = Texture2D.FromStream(device, stream);
            }

            // Texture2D.FromStream gives straight alpha; SpriteBatch's default blend expects premultiplied
            var data = new Color[_texture.Width * _texture.Height];
            _texture.GetData(data);
            for (var i = 0; i < data.Length; i++) {
                var a = data[i].A;
                data[i] = new Color(a, a, a, a);
            }
            _texture.SetData(data);

            foreach (var line in File.ReadAllLines(basePath + ".fnt")) {
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                if (parts[0] == "info") {
                    LineHeight = Int(parts[1]);
                } else if (parts[0] == "char") {
                    _glyphs[(char) Int(parts[1])] = new Glyph {
                        Source = new Rectangle(Int(parts[2]), Int(parts[3]), Int(parts[4]), Int(parts[5])),
                        XOffset = Int(parts[6]),
                        YOffset = Int(parts[7]),
                        Advance = Int(parts[8])
                    };
                }
            }
        }

        private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

        public Vector2 Measure(string text, float scale = 1f)
        {
            float width = 0f, lineWidth = 0f;
            var lines = 1;
            foreach (var c in text) {
                if (c == '\n') {
                    width = Math.Max(width, lineWidth);
                    lineWidth = 0f;
                    lines++;
                    continue;
                }
                if (_glyphs.TryGetValue(c, out var g) || _glyphs.TryGetValue('?', out g)) lineWidth += g.Advance;
            }
            width = Math.Max(width, lineWidth);
            return new Vector2(width, lines * LineHeight) * scale;
        }

        public void Draw(SpriteBatch batch, string text, Vector2 position, Color color, float scale = 1f)
        {
            var x = position.X;
            var y = position.Y;
            foreach (var c in text) {
                if (c == '\n') {
                    x = position.X;
                    y += LineHeight * scale;
                    continue;
                }
                if (!_glyphs.TryGetValue(c, out var g) && !_glyphs.TryGetValue('?', out g)) continue;

                if (g.Source.Width > 0 && g.Source.Height > 0) {
                    var dest = new Vector2(x + g.XOffset * scale, y + g.YOffset * scale);
                    batch.Draw(_texture, dest, g.Source, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                }
                x += g.Advance * scale;
            }
        }
    }

    /// <summary>
    /// Picks the closest baked size for a requested pixel height and scales it.
    /// </summary>
    public class Fonts
    {
        private readonly List<BitmapFont> _fonts = new List<BitmapFont>();

        public Fonts(GraphicsDevice device, string contentDir)
        {
            foreach (var size in new[] { 18, 26, 40 }) {
                _fonts.Add(new BitmapFont(device, Path.Combine(contentDir, "Fonts", $"roboto-{size}"), size));
            }
        }

        private BitmapFont Pick(float px, out float scale)
        {
            var font = _fonts[_fonts.Count - 1];
            foreach (var f in _fonts) {
                if (f.Size >= px * 0.95f) { font = f; break; }
            }
            scale = px / font.Size;
            return font;
        }

        public Vector2 Measure(string text, float px)
        {
            var font = Pick(px, out var scale);
            return font.Measure(text, scale);
        }

        public void Draw(SpriteBatch batch, string text, Vector2 pos, float px, Color color)
        {
            var font = Pick(px, out var scale);
            // Snap to whole pixels to keep small text crisp
            font.Draw(batch, text, new Vector2((float) Math.Round(pos.X), (float) Math.Round(pos.Y)), color, scale);
        }

        /// <summary>Draws text with its anchor point at pos: (0,0) top-left, (0.5,0.5) centre, (1,1) bottom-right.</summary>
        public void Draw(SpriteBatch batch, string text, Vector2 pos, float px, Color color, Vector2 anchor)
        {
            var size = Measure(text, px);
            Draw(batch, text, pos - size * anchor, px, color);
        }
    }
}
