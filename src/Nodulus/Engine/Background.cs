using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Nodulus.Engine
{
    /// <summary>
    /// The soft low-poly backdrop with drifting dust, in the spirit of the original's background.
    /// </summary>
    public class Background
    {
        private struct Mote
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Size;
            public float Phase;
        }

        private readonly Random _random = new Random(7);
        private VertexPositionColor[] _tris;
        private int _width, _height;
        private readonly Mote[] _motes = new Mote[28];
        private float _time;

        public void Update(Renderer r, float dt)
        {
            _time += dt;
            if (_tris == null || r.Width != _width || r.Height != _height) Build(r.Width, r.Height);

            for (var i = 0; i < _motes.Length; i++) {
                var m = _motes[i];
                m.Pos += m.Vel * dt * r.Ui;
                if (m.Pos.Y < -10) m.Pos = new Vector2((float) _random.NextDouble() * _width, _height + 10);
                if (m.Pos.X < -10) m.Pos.X = _width + 10;
                if (m.Pos.X > _width + 10) m.Pos.X = -10;
                _motes[i] = m;
            }
        }

        private void Build(int w, int h)
        {
            _width = w;
            _height = h;

            const int cols = 5;
            const int rows = 4;
            var pts = new Vector2[cols + 1, rows + 1];
            for (var y = 0; y <= rows; y++) {
                for (var x = 0; x <= cols; x++) {
                    var jx = x == 0 || x == cols ? 0f : ((float) _random.NextDouble() - 0.5f) * 0.7f;
                    var jy = y == 0 || y == rows ? 0f : ((float) _random.NextDouble() - 0.5f) * 0.7f;
                    pts[x, y] = new Vector2((x + jx) * w / cols, (y + jy) * h / rows);
                }
            }

            _tris = new VertexPositionColor[cols * rows * 6];
            var n = 0;
            var centre = new Vector2(w / 2f, h / 2f);
            var maxD = centre.Length();

            Color Shade(Vector2 a, Vector2 b, Vector2 c)
            {
                var mid = (a + b + c) / 3f;
                var vignette = 1f - 0.16f * (float) Math.Pow((mid - centre).Length() / maxD, 1.8);
                var tint = (float) _random.NextDouble();
                var lum = 0.74f + 0.045f * (float) _random.NextDouble();
                var col = Vector3.Lerp(new Vector3(0.96f, 0.98f, 0.86f), new Vector3(0.9f, 0.93f, 0.92f), tint) * lum * vignette;
                return new Color(col);
            }

            for (var y = 0; y < rows; y++) {
                for (var x = 0; x < cols; x++) {
                    var a = pts[x, y];
                    var b = pts[x + 1, y];
                    var c = pts[x + 1, y + 1];
                    var d = pts[x, y + 1];
                    if (_random.Next(2) == 0) {
                        var c1 = Shade(a, b, c);
                        var c2 = Shade(a, c, d);
                        _tris[n++] = V(a, c1); _tris[n++] = V(b, c1); _tris[n++] = V(c, c1);
                        _tris[n++] = V(a, c2); _tris[n++] = V(c, c2); _tris[n++] = V(d, c2);
                    } else {
                        var c1 = Shade(a, b, d);
                        var c2 = Shade(b, c, d);
                        _tris[n++] = V(a, c1); _tris[n++] = V(b, c1); _tris[n++] = V(d, c1);
                        _tris[n++] = V(b, c2); _tris[n++] = V(c, c2); _tris[n++] = V(d, c2);
                    }
                }
            }

            for (var i = 0; i < _motes.Length; i++) {
                _motes[i] = new Mote {
                    Pos = new Vector2((float) _random.NextDouble() * w, (float) _random.NextDouble() * h),
                    Vel = new Vector2(((float) _random.NextDouble() - 0.5f) * 6f, -3f - (float) _random.NextDouble() * 8f),
                    Size = 1.5f + (float) _random.NextDouble() * 2.5f,
                    Phase = (float) _random.NextDouble() * 6.28f
                };
            }
        }

        private static VertexPositionColor V(Vector2 p, Color c) => new VertexPositionColor(new Vector3(p, 0f), c);

        public void Draw(Renderer r)
        {
            if (_tris == null) Build(r.Width, r.Height);
            r.DrawScreenTriangles(_tris, _tris.Length / 3);

            r.Begin2D();
            foreach (var m in _motes) {
                var a = 0.25f + 0.2f * (float) Math.Sin(_time * 0.8f + m.Phase);
                var size = m.Size * r.Ui;
                r.Rect(m.Pos.X - size / 2, m.Pos.Y - size / 2, size, size, Color.White * a);
            }
            r.End2D();
        }
    }
}
