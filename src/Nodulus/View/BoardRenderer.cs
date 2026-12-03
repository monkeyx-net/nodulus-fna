using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Core.Data;
using Point = Core.Data.Point;
using Nodulus.Engine;

namespace Nodulus.View
{
    /// <summary>
    /// Draws nodes, arcs, fields and the lattice grid of a board, and fits an orthographic camera around it.
    /// </summary>
    public static class BoardRenderer
    {
        private static VertexPositionColor[] _lines = new VertexPositionColor[256];

        /// <summary>Board space to world: centre the board, then tilt it like the original.</summary>
        public static Matrix BoardMatrix(Vector3 centre, Vector3 offset, float tiltX = GameDef.TiltX, float tiltY = GameDef.TiltY)
        {
            return Matrix.CreateTranslation(-centre + offset) *
                   Matrix.CreateRotationX(MathHelper.ToRadians(-tiltX)) *
                   Matrix.CreateRotationY(MathHelper.ToRadians(tiltY));
        }

        public static Vector3 Centre(Point min, Point max)
        {
            return new Vector3((min.x + max.x) * GameDef.Scaling / 2f, (min.y + max.y) * GameDef.Scaling / 2f, 0f);
        }

        /// <summary>
        /// Sets an orthographic camera so the board's bounds fill the given screen rectangle.
        /// Returns world units per pixel.
        /// </summary>
        public static float FitScale(Renderer r, Point min, Point max, Matrix board, Rectangle area, float headroom = 1f)
        {
            var lo = new Vector3((min.x - 0.6f) * GameDef.Scaling, (min.y - 0.6f) * GameDef.Scaling, -0.6f);
            var hi = new Vector3((max.x + 0.6f) * GameDef.Scaling, (max.y + 0.6f) * GameDef.Scaling, 0.6f + headroom);

            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (var i = 0; i < 8; i++) {
                var c = new Vector3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z);
                var w = Vector3.Transform(c, board);
                x0 = Math.Min(x0, w.X); x1 = Math.Max(x1, w.X);
                y0 = Math.Min(y0, w.Y); y1 = Math.Max(y1, w.Y);
            }

            // Never zoom in further than a 4x3 grid would, so tiny levels don't look huge
            var minWidth = 7f * GameDef.Scaling;
            var minHeight = 5f * GameDef.Scaling;
            return Math.Max(Math.Max(x1 - x0, minWidth) / area.Width, Math.Max(y1 - y0, minHeight) / area.Height);
        }

        public static void SetCamera(Renderer r, float unitsPerPixel, Rectangle area, Vector2 look)
        {
            var cx = area.X + area.Width / 2f;
            var cy = area.Y + area.Height / 2f;
            var left = look.X - cx * unitsPerPixel;
            var top = look.Y + cy * unitsPerPixel;
            r.View = Matrix.CreateLookAt(new Vector3(0f, 0f, 100f), Vector3.Zero, Vector3.Up);
            r.Projection = Matrix.CreateOrthographicOffCenter(left, left + r.Width * unitsPerPixel,
                top - r.Height * unitsPerPixel, top, 1f, 200f);
        }

        public static void DrawLattice(Renderer r, Point min, Point max, Matrix board, float alpha)
        {
            if (alpha <= 0.01f) return;

            var s = GameDef.Scaling;
            const float z = -0.62f;
            const float ext = 0.75f;
            var c = Color.White * (0.32f * alpha);
            var n = 0;

            void Add(Vector3 a, Vector3 b)
            {
                if (n + 2 > _lines.Length) Array.Resize(ref _lines, _lines.Length * 2);
                _lines[n++] = new VertexPositionColor(a, c);
                _lines[n++] = new VertexPositionColor(b, c);
            }

            for (var y = min.y; y <= max.y; y++) {
                Add(new Vector3((min.x - ext) * s, y * s, z), new Vector3((max.x + ext) * s, y * s, z));
            }
            for (var x = min.x; x <= max.x; x++) {
                Add(new Vector3(x * s, (min.y - ext) * s, z), new Vector3(x * s, (max.y + ext) * s, z));
            }

            r.Device.DepthStencilState = DepthStencilState.DepthRead;
            r.DrawUser(PrimitiveType.LineList, _lines, n / 2, board);
            r.Device.DepthStencilState = DepthStencilState.Default;
        }

        public static void DrawNode(Renderer r, NodeVis n, Matrix board)
        {
            r.DrawBox(n.World * board, n.DrawColor, n.Alpha);

            if (n.Completed) {
                // A small check mark on the cube's face, rolling with it
                var face = Matrix.CreateTranslation(0f, 0f, 0.5f) * n.Frame * board;
                var c = Color.White * 0.95f;
                r.DrawBox(Matrix.CreateScale(0.2f, 0.08f, 0.06f) * Matrix.CreateRotationZ(MathHelper.ToRadians(-45f)) *
                          Matrix.CreateTranslation(-0.12f, -0.04f, 0f) * face, c, n.Alpha);
                r.DrawBox(Matrix.CreateScale(0.4f, 0.08f, 0.06f) * Matrix.CreateRotationZ(MathHelper.ToRadians(50f)) *
                          Matrix.CreateTranslation(0.06f, 0.03f, 0f) * face, c, n.Alpha);
            }
        }

        public static void DrawArc(Renderer r, ArcVis a, Matrix board)
        {
            r.DrawBox(a.World * board, a.DrawColor, a.Alpha);
        }

        public static void DrawPuzzle(Renderer r, PuzzleController p, Matrix board)
        {
            DrawLattice(r, p.Min, p.Max, board, p.LatticeAlpha);

            foreach (var n in p.Nodes) DrawNode(r, n, board);
            foreach (var a in p.Arcs) DrawArc(r, a, board);

            // Glowing fields last, without writing depth
            r.Device.DepthStencilState = DepthStencilState.DepthRead;
            foreach (var f in p.Fields) {
                var alpha = f.Alpha * f.ParentNode.Alpha;
                if (alpha > 0.01f) r.DrawBox(f.World * board, GameDef.FieldColor, alpha, 0.55f);
            }
            r.Device.DepthStencilState = DepthStencilState.Default;
        }

        /// <summary>Screen position of a node's centre.</summary>
        public static Vector2 ScreenPos(Renderer r, NodeVis n, Matrix board)
        {
            return r.Project(Vector3.Transform(n.Base + n.Travel, board));
        }

        /// <summary>Screen position of a board-space point.</summary>
        public static Vector2 ScreenPos(Renderer r, Vector3 boardPos, Matrix board)
        {
            return r.Project(Vector3.Transform(boardPos, board));
        }
    }
}
