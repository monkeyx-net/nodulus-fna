using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Nodulus.Engine
{
    /// <summary>
    /// Draws the game's few primitives: lit bevelled boxes (nodes, arcs, fields), lines (the lattice), screen-space
    /// triangles (the background) and SpriteBatch rectangles/text for the UI. Only BasicEffect is used, so no
    /// custom shaders need compiling for GLES.
    /// </summary>
    public class Renderer
    {
        public GraphicsDevice Device { get; }
        public SpriteBatch Batch { get; }
        public Texture2D Pixel { get; }
        public Texture2D Disc { get; }
        public Texture2D Ring { get; }

        public Matrix View = Matrix.Identity;
        public Matrix Projection = Matrix.Identity;

        private readonly BasicEffect _lit;
        private readonly BasicEffect _flat;
        private readonly VertexBuffer _box;
        private readonly int _boxPrimitives;

        private static readonly RasterizerState Cull = new RasterizerState { CullMode = CullMode.CullClockwiseFace };

        public int Width => Device.PresentationParameters.BackBufferWidth;
        public int Height => Device.PresentationParameters.BackBufferHeight;

        /// <summary>UI scale relative to a 640x480 screen.</summary>
        public float Ui => Math.Min(Width / 640f, Height / 480f);

        public Renderer(GraphicsDevice device)
        {
            Device = device;
            Batch = new SpriteBatch(device);

            Pixel = new Texture2D(device, 1, 1);
            Pixel.SetData(new[] { Color.White });
            Disc = MakeDisc(device, 64, false);
            Ring = MakeDisc(device, 64, true);

            _lit = new BasicEffect(device) {
                LightingEnabled = true,
                PreferPerPixelLighting = false,
                AmbientLightColor = new Vector3(0.58f),
                SpecularColor = new Vector3(0.08f),
                SpecularPower = 12f,
            };
            _lit.DirectionalLight0.Enabled = true;
            _lit.DirectionalLight0.DiffuseColor = new Vector3(0.48f);
            _lit.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(0.45f, -0.7f, -0.8f));
            _lit.DirectionalLight0.SpecularColor = new Vector3(0.25f);
            _lit.DirectionalLight1.Enabled = true;
            _lit.DirectionalLight1.DiffuseColor = new Vector3(0.12f);
            _lit.DirectionalLight1.Direction = Vector3.Normalize(new Vector3(-0.6f, 0.4f, -0.5f));
            _lit.DirectionalLight2.Enabled = false;

            _flat = new BasicEffect(device) {
                LightingEnabled = false,
                VertexColorEnabled = true,
                TextureEnabled = false,
            };

            var verts = BuildChamferBox(0.14f);
            _boxPrimitives = verts.Length / 3;
            _box = new VertexBuffer(device, typeof(VertexPositionNormalTexture), verts.Length, BufferUsage.WriteOnly);
            _box.SetData(verts);
        }

        public void Begin3D()
        {
            Device.DepthStencilState = DepthStencilState.Default;
            Device.BlendState = BlendState.AlphaBlend;
            Device.RasterizerState = Cull;
        }

        /// <summary>Draws a unit box (centred, size 1) transformed by world.</summary>
        public void DrawBox(Matrix world, Color color, float alpha = 1f, float emissive = 0f)
        {
            if (alpha <= 0.003f) return;

            _lit.World = world;
            _lit.View = View;
            _lit.Projection = Projection;
            var c = color.ToVector3();
            _lit.DiffuseColor = c;
            _lit.EmissiveColor = c * emissive;
            _lit.Alpha = MathHelper.Clamp(alpha, 0f, 1f);

            Device.SetVertexBuffer(_box);
            foreach (var pass in _lit.CurrentTechnique.Passes) {
                pass.Apply();
                Device.DrawPrimitives(PrimitiveType.TriangleList, 0, _boxPrimitives);
            }
        }

        /// <summary>Draws vertex-coloured primitives in world space (colours must be premultiplied).</summary>
        public void DrawUser<T>(PrimitiveType type, T[] verts, int count, Matrix world) where T : struct, IVertexType
        {
            if (count <= 0) return;
            _flat.World = world;
            _flat.View = View;
            _flat.Projection = Projection;
            _flat.Alpha = 1f;
            foreach (var pass in _flat.CurrentTechnique.Passes) {
                pass.Apply();
                Device.DrawUserPrimitives(type, verts, 0, count);
            }
        }

        /// <summary>Draws vertex-coloured triangles in screen pixels (no depth).</summary>
        public void DrawScreenTriangles(VertexPositionColor[] verts, int count)
        {
            if (count <= 0) return;
            Device.DepthStencilState = DepthStencilState.None;
            Device.BlendState = BlendState.AlphaBlend;
            Device.RasterizerState = RasterizerState.CullNone;
            _flat.World = Matrix.Identity;
            _flat.View = Matrix.Identity;
            _flat.Projection = Matrix.CreateOrthographicOffCenter(0, Width, Height, 0, -1, 1);
            _flat.Alpha = 1f;
            foreach (var pass in _flat.CurrentTechnique.Passes) {
                pass.Apply();
                Device.DrawUserPrimitives(PrimitiveType.TriangleList, verts, 0, count);
            }
        }

        public void Begin2D()
        {
            Batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
        }

        public void End2D() => Batch.End();

        public void Rect(Rectangle r, Color c) => Batch.Draw(Pixel, r, c);

        public void Rect(float x, float y, float w, float h, Color c)
        {
            Batch.Draw(Pixel, new Vector2(x, y), null, c, 0f, Vector2.Zero, new Vector2(w, h), SpriteEffects.None, 0f);
        }

        public void Outline(float x, float y, float w, float h, float t, Color c)
        {
            Rect(x, y, w, t, c);
            Rect(x, y + h - t, w, t, c);
            Rect(x, y + t, t, h - 2 * t, c);
            Rect(x + w - t, y + t, t, h - 2 * t, c);
        }

        /// <summary>A panel with softly rounded corners.</summary>
        public void Panel(float x, float y, float w, float h, Color fill, float radius)
        {
            radius = Math.Min(radius, Math.Min(w, h) / 2f);
            Rect(x + radius, y, w - 2 * radius, h, fill);
            Rect(x, y + radius, radius, h - 2 * radius, fill);
            Rect(x + w - radius, y + radius, radius, h - 2 * radius, fill);
            var d = radius * 2f;
            var src = new Rectangle(0, 0, 32, 32);
            var s = new Vector2(d / 64f);
            Batch.Draw(Disc, new Vector2(x, y), src, fill, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
            Batch.Draw(Disc, new Vector2(x + w - radius, y), new Rectangle(32, 0, 32, 32), fill, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
            Batch.Draw(Disc, new Vector2(x, y + h - radius), new Rectangle(0, 32, 32, 32), fill, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
            Batch.Draw(Disc, new Vector2(x + w - radius, y + h - radius), new Rectangle(32, 32, 32, 32), fill, 0f, Vector2.Zero, s, SpriteEffects.None, 0f);
        }

        public void Circle(Vector2 centre, float radius, Color c, bool ring = false)
        {
            var tex = ring ? Ring : Disc;
            Batch.Draw(tex, centre, null, c, 0f, new Vector2(32f), radius / 32f, SpriteEffects.None, 0f);
        }

        public void Line(Vector2 a, Vector2 b, float thickness, Color c)
        {
            var d = b - a;
            var angle = (float) Math.Atan2(d.Y, d.X);
            Batch.Draw(Pixel, a, null, c, angle, new Vector2(0f, 0.5f), new Vector2(d.Length(), thickness), SpriteEffects.None, 0f);
        }

        /// <summary>A filled arrow head pointing along dir, tip at tip.</summary>
        public void Arrow(Vector2 tip, Vector2 dir, float size, Color c)
        {
            dir.Normalize();
            var side = new Vector2(-dir.Y, dir.X);
            var steps = (int) Math.Max(2, size);
            for (var i = 0; i < steps; i++) {
                var t = i / (float) steps;
                var centre = tip - dir * size * t;
                var half = size * 0.6f * t;
                Line(centre - side * half, centre + side * half, 1.6f, c);
            }
        }

        /// <summary>Projects a world point to screen pixels.</summary>
        public Vector2 Project(Vector3 world)
        {
            var v = Device.Viewport.Project(world, Projection, View, Matrix.Identity);
            return new Vector2(v.X, v.Y);
        }

        private static Texture2D MakeDisc(GraphicsDevice device, int size, bool ring)
        {
            var tex = new Texture2D(device, size, size);
            var data = new Color[size * size];
            var r = size / 2f;
            for (var y = 0; y < size; y++) {
                for (var x = 0; x < size; x++) {
                    var d = (float) Math.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    float a;
                    if (ring) {
                        var w = size * 0.07f;
                        var inner = r - 1.5f - w;
                        a = MathHelper.Clamp(Math.Min(r - 0.5f - d, d - inner) + 0.5f, 0f, 1f);
                    } else {
                        a = MathHelper.Clamp(r - 0.5f - d + 0.5f, 0f, 1f);
                    }
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }
            tex.SetData(data);
            return tex;
        }

        /// <summary>
        /// A unit box with chamfered edges and corners, flat shaded, wound counter-clockwise seen from outside.
        /// </summary>
        private static VertexPositionNormalTexture[] BuildChamferBox(float bevel)
        {
            var list = new List<VertexPositionNormalTexture>();
            const float h = 0.5f;
            var i = h - bevel;

            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) {
                    var t = b; b = c; c = t;
                }
                list.Add(new VertexPositionNormalTexture(a, n, Vector2.Zero));
                list.Add(new VertexPositionNormalTexture(b, n, Vector2.Zero));
                list.Add(new VertexPositionNormalTexture(c, n, Vector2.Zero));
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                // a-b-c-d in order around the quad
                Tri(a, b, c, n);
                Tri(a, c, d, n);
            }

            // Point on face (axis, sign) at the corner given by signs of the other two axes
            Vector3 F(int axis, float s, float s1, float s2)
            {
                var v = Vector3.Zero;
                switch (axis) {
                    case 0: v = new Vector3(s * h, s1 * i, s2 * i); break;
                    case 1: v = new Vector3(s1 * i, s * h, s2 * i); break;
                    default: v = new Vector3(s1 * i, s2 * i, s * h); break;
                }
                return v;
            }

            Vector3 Axis(int axis, float s) => axis == 0 ? new Vector3(s, 0, 0) : axis == 1 ? new Vector3(0, s, 0) : new Vector3(0, 0, s);

            // Faces
            for (var axis = 0; axis < 3; axis++) {
                foreach (var s in new[] { -1f, 1f }) {
                    Quad(F(axis, s, -1, -1), F(axis, s, 1, -1), F(axis, s, 1, 1), F(axis, s, -1, 1), Axis(axis, s));
                }
            }

            // Converts a corner (sx, sy, sz) into the point on a given face
            Vector3 P(int axis, float sx, float sy, float sz)
            {
                switch (axis) {
                    case 0: return F(0, sx, sy, sz);
                    case 1: return F(1, sy, sx, sz);
                    default: return F(2, sz, sx, sy);
                }
            }

            // Edges: between faces a and b, along the third axis c
            for (var a = 0; a < 3; a++) {
                for (var b = a + 1; b < 3; b++) {
                    var c = 3 - a - b;
                    foreach (var sa in new[] { -1f, 1f }) {
                        foreach (var sb in new[] { -1f, 1f }) {
                            var corner = new float[3];
                            corner[a] = sa;
                            corner[b] = sb;
                            corner[c] = -1f;
                            var p0 = P(a, corner[0], corner[1], corner[2]);
                            var p1 = P(b, corner[0], corner[1], corner[2]);
                            corner[c] = 1f;
                            var p2 = P(b, corner[0], corner[1], corner[2]);
                            var p3 = P(a, corner[0], corner[1], corner[2]);
                            var n = Vector3.Normalize(Axis(a, sa) + Axis(b, sb));
                            Quad(p0, p1, p2, p3, n);
                        }
                    }
                }
            }

            // Corners
            foreach (var sx in new[] { -1f, 1f }) {
                foreach (var sy in new[] { -1f, 1f }) {
                    foreach (var sz in new[] { -1f, 1f }) {
                        var n = Vector3.Normalize(new Vector3(sx, sy, sz));
                        Tri(P(0, sx, sy, sz), P(1, sx, sy, sz), P(2, sx, sy, sz), n);
                    }
                }
            }

            return list.ToArray();
        }
    }
}
