using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Core.Data;
using Point = Core.Data.Point;
using Core.Game;
using Nodulus.Engine;
using Nodulus.View;

namespace Nodulus.Screens
{
    /// <summary>
    /// "nodulus" spelled in nodes and arcs, like the original's artwork, over the main menu.
    /// </summary>
    public class TitleScreen : Screen
    {
        private readonly List<NodeVis> _nodes = new List<NodeVis>();
        private readonly List<ArcVis> _arcs = new List<ArcVis>();
        private Point _min, _max;
        private float _time;
        private int _selected;
        private readonly object _spinKey = new object();
        private float _spinTimer;

        public TitleScreen(NodulusGame game) : base(game)
        {
            BuildLogo();
        }

        private void BuildLogo()
        {
            // Letters on a grid: each letter is 1 unit wide with 1 unit between letters
            var x = 0;

            NodeVis N(int px, int py, bool final = false)
            {
                var n = new NodeVis(new Point(x + px, py), final);
                _nodes.Add(n);
                return n;
            }

            void A(NodeVis from, int len, Direction d) => _arcs.Add(new ArcVis(len, d, from));

            // n
            { var a = N(0, 0); var b = N(0, 1); N(1, 1); var d = N(1, 0); A(a, 1, Direction.Up); A(b, 1, Direction.Right); A(d, 1, Direction.Up); x += 2; }
            // o
            { var a = N(0, 0); var b = N(0, 1); N(1, 1); var d = N(1, 0); A(a, 1, Direction.Up); A(b, 1, Direction.Right); A(d, 1, Direction.Up); A(a, 1, Direction.Right); x += 2; }
            // d
            { var a = N(0, 0); var b = N(0, 1); var c = N(1, 1); var d = N(1, 0); N(1, 2); A(a, 1, Direction.Up); A(b, 1, Direction.Right); A(d, 1, Direction.Up); A(a, 1, Direction.Right); A(c, 1, Direction.Up); x += 2; }
            // u
            { var a = N(0, 0); N(0, 1); N(1, 1); var d = N(1, 0); A(a, 1, Direction.Up); A(a, 1, Direction.Right); A(d, 1, Direction.Up); x += 2; }
            // l
            { var a = N(0, 0); N(0, 2); A(a, 2, Direction.Up); x += 1; }
            // u
            { var a = N(0, 0); N(0, 1); N(1, 1); var d = N(1, 0); A(a, 1, Direction.Up); A(a, 1, Direction.Right); A(d, 1, Direction.Up); x += 2; }
            // s
            { var a = N(0, 0); var b = N(1, 0); N(1, 1); var c = N(0, 1); var e = N(0, 2); N(1, 2, true);
              A(a, 1, Direction.Right); A(b, 1, Direction.Up); A(c, 1, Direction.Right); A(c, 1, Direction.Up); A(e, 1, Direction.Right); x += 2; }

            _min = new Point(0, 0);
            _max = new Point(x - 1, 2);

            foreach (var n in _nodes) {
                if (n.Final) n.PulseScale();
            }
        }

        public override void Enter()
        {
            _time = 0f;
            for (var i = 0; i < _nodes.Count; i++) {
                _nodes[i].CancelAll();
                _nodes[i].Rotor = Quaternion.Identity;
                _nodes[i].RotorOffset = Vector3.Zero;
                _nodes[i].WaveIn(i, _nodes.Count, null, null, 0.25f);
                if (_nodes[i].Final) _nodes[i].PulseScale();
            }
            Game.Audio.StartMusic();
            _spinTimer = 3f;
        }

        private List<string> Items()
        {
            var items = new List<string>();
            var level = Levels.CurrentLevelNum;
            var started = level > 0 || Levels.All[0].WinCount > 0 || Levels.All[0].Moves > 0;
            items.Add(started ? $"Continue  ·  Level {level + 1}" : "Play");
            items.Add("Select level");
            items.Add($"Music: {(Game.Settings.Music ? "On" : "Off")}");
            items.Add($"Sound: {(Game.Settings.Sfx ? "On" : "Off")}");
            items.Add("Quit");
            return items;
        }

        public override void Update(float dt)
        {
            _time += dt;

            // Every few seconds a random letter node does a little roll
            _spinTimer -= dt;
            if (_spinTimer <= 0f) {
                _spinTimer = 2.5f + (float) Game.Random.NextDouble() * 2f;
                var n = _nodes[Game.Random.Next(_nodes.Count)];
                if (!Tweens.IsTweening(n.RotorKey)) {
                    var dir = Directions.All[Game.Random.Next(4)];
                    n.Shake(dir, null);
                }
            }

            var count = Items().Count;
            var dirn = Input.RepeatDirection();
            if (dirn == Direction.Up) { _selected = (_selected + count - 1) % count; Audio.Play(GameClip.NodeRotate90, 0f, 0.5f); }
            if (dirn == Direction.Down) { _selected = (_selected + 1) % count; Audio.Play(GameClip.NodeRotate90, 0f, 0.5f); }

            var toggle = dirn == Direction.Left || dirn == Direction.Right || Input.Pressed(Btn.A);
            if (Input.Pressed(Btn.Start) && _selected == 0) toggle = true;

            if (!toggle) return;

            switch (_selected) {
                case 0:
                    if (dirn != Direction.None) break;
                    Audio.Play(GameClip.MenuSelect, 0f, 0.6f);
                    Game.Play(Levels.CurrentLevelNum);
                    break;
                case 1:
                    if (dirn != Direction.None) break;
                    Audio.Play(GameClip.MenuSelect, 0f, 0.6f);
                    Game.ShowLevelSelect(Levels.CurrentLevelNum);
                    break;
                case 2:
                    Game.Audio.SetMusic(!Game.Settings.Music);
                    Game.Settings.Save();
                    break;
                case 3:
                    Game.Settings.Sfx = !Game.Settings.Sfx;
                    Game.Settings.Save();
                    Audio.Play(GameClip.NodeRotate90);
                    break;
                case 4:
                    if (dirn != Direction.None) break;
                    Game.Exit();
                    break;
            }
        }

        public override void Draw()
        {
            var r = R;
            var ui = r.Ui;

            // Logo in the upper part of the screen
            var area = new Rectangle((int) (r.Width * 0.08f), (int) (r.Height * 0.06f), (int) (r.Width * 0.84f), (int) (r.Height * 0.36f));
            var wobbleX = 14f + 4f * (float) Math.Sin(_time * 0.5f);
            var wobbleY = 6f * (float) Math.Sin(_time * 0.37f);
            var board = BoardRenderer.BoardMatrix(BoardRenderer.Centre(_min, _max), Vector3.Zero, wobbleX, wobbleY);
            var scale = BoardRenderer.FitScale(r, _min, _max, board, area, 0f);
            BoardRenderer.SetCamera(r, scale, area, Vector2.Zero);

            r.Begin3D();
            foreach (var n in _nodes) BoardRenderer.DrawNode(r, n, board);
            foreach (var a in _arcs) BoardRenderer.DrawArc(r, a, board);

            r.Begin2D();
            var items = Items();
            var spacing = 30f * ui;
            Ui.Menu(r, Fonts, items, _selected, new Vector2(r.Width / 2f, r.Height * 0.69f), 20f * ui, spacing);

            Fonts.Draw(r.Batch, "A puzzle game by Hyperparticle  ·  FNA port", new Vector2(r.Width / 2f, r.Height - 10f * ui),
                12f * ui, Ui.Soft, new Vector2(0.5f, 1f));
            r.End2D();
        }
    }
}
