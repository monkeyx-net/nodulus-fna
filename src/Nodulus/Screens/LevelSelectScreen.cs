using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Core.Data;
using Point = Core.Data.Point;
using Core.Game;
using Nodulus.Engine;
using Nodulus.View;

namespace Nodulus.Screens
{
    /// <summary>
    /// A grid of all levels with a preview of the selected one. Every level is open, as in the original.
    /// </summary>
    public class LevelSelectScreen : Screen
    {
        private const int Cols = 7;
        private int _selected;
        private float _time;

        public LevelSelectScreen(NodulusGame game) : base(game) { }

        public void Select(int level)
        {
            _selected = Math.Max(0, Math.Min(Levels.LevelCount - 1, level));
        }

        public override void Enter()
        {
            _time = 0f;
            Game.Audio.StartMusic();
        }

        public override void Update(float dt)
        {
            _time += dt;
            var count = Levels.LevelCount;
            var rows = (count + Cols - 1) / Cols;
            var col = _selected % Cols;
            var row = _selected / Cols;

            var moved = true;
            switch (Input.RepeatDirection()) {
                case Direction.Left:
                    _selected = _selected == 0 ? count - 1 : _selected - 1;
                    break;
                case Direction.Right:
                    _selected = (_selected + 1) % count;
                    break;
                case Direction.Up:
                    row = (row + rows - 1) % rows;
                    _selected = Math.Min(count - 1, row * Cols + col);
                    break;
                case Direction.Down:
                    row = (row + 1) % rows;
                    _selected = Math.Min(count - 1, row * Cols + col);
                    break;
                default:
                    moved = false;
                    break;
            }

            if (Input.Repeat(Btn.L1)) { _selected = Math.Max(0, _selected - Cols); moved = true; }
            if (Input.Repeat(Btn.R1)) { _selected = Math.Min(count - 1, _selected + Cols); moved = true; }

            if (moved) Audio.Play(GameClip.NodeRotate90, 0f, 0.5f);

            if (Input.Pressed(Btn.A) || Input.Pressed(Btn.Start)) {
                Audio.Play(GameClip.MenuSelect, 0f, 0.6f);
                Game.Play(_selected);
            } else if (Input.Pressed(Btn.B)) {
                Game.ShowTitle();
            }
        }

        public override void Draw()
        {
            var r = R;
            var ui = r.Ui;
            var count = Levels.LevelCount;
            var rows = (count + Cols - 1) / Cols;

            r.Begin2D();

            Fonts.Draw(r.Batch, "Select level", new Vector2(r.Width / 2f, 14f * ui), 26f * ui, Ui.Ink, new Vector2(0.5f, 0f));

            // Tile grid
            var gridW = Math.Min(r.Width - 40f * ui, 600f * ui);
            var gap = 8f * ui;
            var tile = (gridW - gap * (Cols - 1)) / Cols;
            var tileH = tile * 0.78f;
            var gx = (r.Width - gridW) / 2f;
            var gy = 56f * ui;

            for (var i = 0; i < count; i++) {
                var level = Levels.All[i];
                var x = gx + (i % Cols) * (tile + gap);
                var y = gy + (i / Cols) * (tileH + gap);
                var selected = i == _selected;
                var solved = level.WinCount > 0;

                var fill = selected ? Ui.Accent : (solved ? new Color(214, 236, 214) : new Color(240, 243, 241)) * 0.88f;
                if (selected) {
                    var pulse = 2f * ui * (1f + 0.5f * (float) Math.Sin(_time * 5f));
                    r.Panel(x - pulse, y - pulse, tile + 2 * pulse, tileH + 2 * pulse, Ui.Accent * 0.35f, 9f * ui);
                }
                r.Panel(x, y, tile, tileH, fill, 7f * ui);

                var numColor = selected ? Color.White : Ui.Ink;
                Fonts.Draw(r.Batch, (i + 1).ToString(), new Vector2(x + tile / 2f, y + tileH / 2f), 22f * ui, numColor, new Vector2(0.5f, 0.55f));

                if (solved) {
                    r.Circle(new Vector2(x + tile - 9f * ui, y + 9f * ui), 4.5f * ui, selected ? Color.White : Ui.Good);
                }
                if (i == Levels.CurrentLevelNum && !selected) {
                    r.Circle(new Vector2(x + 9f * ui, y + 9f * ui), 3.5f * ui, Ui.Accent);
                }
            }

            // Details of the selected level
            var sel = Levels.All[_selected];
            var py = gy + rows * (tileH + gap) + 10f * ui;
            var ph = r.Height - py - 34f * ui;
            var pw = gridW;
            r.Panel(gx, py, pw, ph, Ui.PanelFill, 10f * ui);

            var tx = gx + 16f * ui;
            var ty = py + 12f * ui;
            Fonts.Draw(r.Batch, $"{_selected + 1}. {sel.Name?.Trim()}", new Vector2(tx, ty), 24f * ui, Ui.Ink);
            Fonts.Draw(r.Batch, sel.Description ?? "", new Vector2(tx, ty + 32f * ui), 16f * ui, Ui.Soft);

            string status;
            if (sel.WinCount > 0) {
                status = sel.MovesBestScore > 0 ? $"Solved  ·  best {sel.MovesBestScore} moves" : "Solved";
            } else if (sel.Moves > 0) {
                status = $"In progress  ·  {sel.Moves} moves so far";
            } else {
                status = "Not solved yet";
            }
            Fonts.Draw(r.Batch, status, new Vector2(tx, ty + 58f * ui), 16f * ui, sel.WinCount > 0 ? Ui.Good : Ui.Soft);

            // Mini map of the level as saved
            var mapArea = new Rectangle((int) (gx + pw * 0.58f), (int) (py + 10f * ui), (int) (pw * 0.40f), (int) (ph - 20f * ui));
            DrawMiniMap(r, sel, mapArea);

            Fonts.Draw(r.Batch, "A  Play      B  Back      L1/R1  Row", new Vector2(r.Width / 2f, r.Height - 8f * ui), 14f * ui, Ui.Soft, new Vector2(0.5f, 1f));

            r.End2D();
        }

        private static void DrawMiniMap(Renderer r, Level level, Rectangle area)
        {
            if (level.Nodes.Count == 0) return;

            var minX = level.Nodes.Min(p => p.x);
            var maxX = level.Nodes.Max(p => p.x);
            var minY = level.Nodes.Min(p => p.y);
            var maxY = level.Nodes.Max(p => p.y);
            var cell = Math.Min(area.Width / (float) (maxX - minX + 1), area.Height / (float) (maxY - minY + 1));
            cell = Math.Min(cell, 26f * r.Ui);
            var w = (maxX - minX + 1) * cell;
            var h = (maxY - minY + 1) * cell;
            var ox = area.X + (area.Width - w) / 2f;
            var oy = area.Y + (area.Height - h) / 2f;

            Vector2 Pos(Point p) => new Vector2(ox + (p.x - minX + 0.5f) * cell, oy + (maxY - p.y + 0.5f) * cell);

            var node = cell * 0.5f;
            var arc = Math.Max(2f, cell * 0.16f);

            foreach (var a in level.Arcs) {
                var from = Pos(a.Point);
                var dir = a.Direction.ToPoint();
                // Walk to the next node in that direction to find the arc's end
                var end = a.Point;
                for (var i = 1; i < 12; i++) {
                    var next = new Point(a.Point.x + dir.x * i, a.Point.y + dir.y * i);
                    if (level.Nodes.Contains(next)) { end = next; break; }
                }
                r.Line(from, Pos(end), arc, GameDef.ArcColor);
            }

            foreach (var p in level.Nodes) {
                var c = Pos(p);
                var final = p.Equals(level.FinalNode);
                r.Rect(c.X - node / 2f, c.Y - node / 2f, node, node, final ? GameDef.NodeFinalColor : GameDef.NodeColor);
            }
        }
    }
}
