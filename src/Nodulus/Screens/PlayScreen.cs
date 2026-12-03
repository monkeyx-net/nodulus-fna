using System;
using System.Collections.Generic;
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
    /// Plays a level. The touch swipes of the original become: move a cursor between the cubes you can reach with
    /// the D-pad, and hold A while pressing a direction to swipe that cube (or flick the right stick).
    /// </summary>
    public class PlayScreen : Screen
    {
        private class Dying
        {
            public PuzzleController Puzzle;
            public float Ttl;
            public float Scale;
        }

        private readonly object _key = new object();
        private readonly List<Dying> _dying = new List<Dying>();

        private PuzzleController _puzzle;
        private Point _cursor;
        private Vector3 _cursorPos;
        private bool _cursorSnap = true;
        private float _scale = -1f;
        private float _time;

        private bool _paused;
        private int _pauseSel;

        private string _banner;
        private string _subBanner;
        private float _bannerAlpha;
        private bool _winning;

        public PlayScreen(NodulusGame game) : base(game) { }

        public override void Enter()
        {
            _paused = false;
            Game.Audio.StartMusic();
        }

        public override void Leave()
        {
            Tweens.Cancel(_key);
            if (_puzzle != null) {
                _puzzle.CancelTweens();
                _puzzle = null;
            }
            foreach (var d in _dying) d.Puzzle.CancelTweens();
            _dying.Clear();
            _banner = null;
            _winning = false;
            _scale = -1f;
        }

        public void LoadLevel(int level, bool restart = false, float delayScale = 1f)
        {
            Tweens.Cancel(_key);
            _banner = null;
            _bannerAlpha = 0f;
            _winning = false;

            if (_puzzle != null) {
                _puzzle.Destroy();
                _dying.Add(new Dying { Puzzle = _puzzle, Ttl = 2.2f, Scale = _scale });
            }

            var puzzle = PuzzleController.Spawn(level, Audio, restart, delayScale);
            if (puzzle == null) {
                Game.ShowLevelSelect(level);
                return;
            }

            _puzzle = puzzle;
            _puzzle.LevelStateChanged += (state, win) => Levels.SaveLevel(state, win);
            _puzzle.PuzzleWin += OnWin;

            if (restart) {
                Levels.SaveLevel(_puzzle.LevelState());
            } else {
                Levels.SetCurrentLevel(level);
            }

            _cursor = _puzzle.PullPosition;
            _cursorSnap = true;
        }

        private void OnWin(PuzzleController puzzle)
        {
            _winning = true;
            var moves = puzzle.NumMoves;
            _banner = "Solved!";
            _subBanner = moves == 1 ? "in 1 move" : $"in {moves} moves";
            if (puzzle.MovesBestScore > 0 && moves <= puzzle.MovesBestScore) _subBanner += "  ·  best";
            Tweens.Value(_key, 0f, 1f, 0.4f, v => _bannerAlpha = v).SetDelay(0.3f).SetEase(Ease.OutSine);

            Tweens.Delay(_key, 1.6f, () => {
                Tweens.Value(_key, 1f, 0f, 0.4f, v => _bannerAlpha = v);
                var next = puzzle.LevelNum + 1;
                if (next < Levels.LevelCount) {
                    LoadLevel(next);
                } else {
                    _puzzle?.Destroy();
                    Tweens.Delay(_key, 1.2f, () => Game.ShowLevelSelect(puzzle.LevelNum));
                }
            });
        }

        public override void Update(float dt)
        {
            _time += dt;

            for (var i = _dying.Count - 1; i >= 0; i--) {
                _dying[i].Ttl -= dt;
                if (_dying[i].Ttl <= 0f) {
                    _dying[i].Puzzle.CancelTweens();
                    _dying.RemoveAt(i);
                }
            }

            if (_puzzle == null) return;
            _puzzle.Update(dt);

            if (_paused) {
                UpdatePause();
                return;
            }

            if (Input.Pressed(Btn.Start)) {
                _paused = true;
                _pauseSel = 0;
                Audio.Play(GameClip.MenuSelect, 0f, 0.4f);
                return;
            }

            if (_winning) return;

            if (Input.Pressed(Btn.B)) {
                Game.ShowLevelSelect(_puzzle.LevelNum);
                return;
            }
            if (Input.Pressed(Btn.Select)) {
                LoadLevel(_puzzle.LevelNum, restart: true, delayScale: 0.4f);
                return;
            }
            if (Input.Pressed(Btn.L1) && _puzzle.LevelNum > 0) {
                LoadLevel(_puzzle.LevelNum - 1, delayScale: 0.4f);
                return;
            }
            if (Input.Pressed(Btn.R1) && _puzzle.LevelNum < Levels.LevelCount - 1) {
                LoadLevel(_puzzle.LevelNum + 1, delayScale: 0.4f);
                return;
            }

            // The tutorial levels lead the cursor to the next expected move
            if (_puzzle.IsTutorial && !_puzzle.Busy) {
                _cursor = _puzzle.TutorialMove.Point;
            }

            // Swipe: hold A and press a direction, or flick the right stick
            var swipe = Input.Flick;
            if (swipe == Direction.None && Input.Held(Btn.A)) swipe = Input.PressedDirection();

            if (swipe != Direction.None) {
                var node = _puzzle.NodeAt(_cursor);
                if (node != null) _puzzle.Play(node, swipe);
            } else if (!Input.Held(Btn.A)) {
                var move = Input.RepeatDirection();
                if (move != Direction.None && !_puzzle.IsTutorial) MoveCursor(move);
            }

            KeepCursorOnIsland();
        }

        private void UpdatePause()
        {
            var items = PauseItems();
            var dir = Input.RepeatDirection();
            if (dir == Direction.Up) _pauseSel = (_pauseSel + items.Count - 1) % items.Count;
            if (dir == Direction.Down) _pauseSel = (_pauseSel + 1) % items.Count;

            if (Input.Pressed(Btn.B) || Input.Pressed(Btn.Start)) {
                _paused = false;
                return;
            }

            var toggle = Input.Pressed(Btn.A) || dir == Direction.Left || dir == Direction.Right;
            if (!toggle) return;
            var isDir = dir == Direction.Left || dir == Direction.Right;

            switch (_pauseSel) {
                case 0:
                    if (!isDir) _paused = false;
                    break;
                case 1:
                    if (isDir) break;
                    _paused = false;
                    if (!_winning) LoadLevel(_puzzle.LevelNum, restart: true, delayScale: 0.4f);
                    break;
                case 2:
                    if (isDir) break;
                    Game.ShowLevelSelect(_puzzle.LevelNum);
                    break;
                case 3:
                    Game.Audio.SetMusic(!Game.Settings.Music);
                    Game.Settings.Save();
                    break;
                case 4:
                    Game.Settings.Sfx = !Game.Settings.Sfx;
                    Game.Settings.Save();
                    Audio.Play(GameClip.NodeRotate90);
                    break;
                case 5:
                    Game.Settings.Hints = !Game.Settings.Hints;
                    Game.Settings.Save();
                    break;
                case 6:
                    if (isDir) break;
                    Game.ShowTitle();
                    break;
            }
        }

        private List<string> PauseItems()
        {
            return new List<string> {
                "Resume",
                "Restart level",
                "Select level",
                $"Music: {(Game.Settings.Music ? "On" : "Off")}",
                $"Sound: {(Game.Settings.Sfx ? "On" : "Off")}",
                $"Button hints: {(Game.Settings.Hints ? "On" : "Off")}",
                "Title screen",
            };
        }

        /// <summary>Moves the cursor to the closest reachable cube in the given direction.</summary>
        private void MoveCursor(Direction dir)
        {
            var d = dir.ToPoint();
            NodeVis best = null;
            var bestScore = float.MaxValue;

            foreach (var node in _puzzle.PlayerNodes) {
                var dx = node.Pos.x - _cursor.x;
                var dy = node.Pos.y - _cursor.y;
                var along = dx * d.x + dy * d.y;
                if (along <= 0) continue;
                var perp = Math.Abs(dx * d.y - dy * d.x);
                var score = along + perp * 2.5f;
                if (score < bestScore) {
                    bestScore = score;
                    best = node;
                }
            }

            if (best != null) {
                _cursor = best.Pos;
                Audio.Play(GameClip.NodeEnter, 0f, 0.35f);
            }
        }

        private void KeepCursorOnIsland()
        {
            var current = _puzzle.NodeAt(_cursor);
            if (current != null && _puzzle.IsPlayerNode(current)) return;

            NodeVis best = null;
            var bestDist = int.MaxValue;
            foreach (var node in _puzzle.PlayerNodes) {
                var dist = Math.Abs(node.Pos.x - _cursor.x) + Math.Abs(node.Pos.y - _cursor.y);
                if (dist < bestDist) {
                    bestDist = dist;
                    best = node;
                }
            }
            if (best != null) _cursor = best.Pos;
        }

        private Rectangle BoardArea()
        {
            var ui = R.Ui;
            var top = (int) (52f * ui);
            var bottom = (int) ((Game.Settings.Hints ? 30f : 10f) * ui);
            var side = (int) (12f * ui);
            return new Rectangle(side, top, R.Width - side * 2, R.Height - top - bottom);
        }

        public override void Draw()
        {
            var r = R;
            var ui = r.Ui;
            var dt = (float) Game.LastDelta;
            var area = BoardArea();

            Matrix board = Matrix.Identity;
            if (_puzzle != null) {
                board = BoardRenderer.BoardMatrix(BoardRenderer.Centre(_puzzle.Min, _puzzle.Max), _puzzle.ShakeOffset);
                var target = BoardRenderer.FitScale(r, _puzzle.Min, _puzzle.Max, board, area, GameDef.Scaling * 0.8f);
                _scale = _scale < 0f ? target : MathHelper.Lerp(_scale, target, Math.Min(1f, dt * 2.5f));
            }

            BoardRenderer.SetCamera(r, Math.Max(_scale, 0.001f), area, Vector2.Zero);
            r.Begin3D();

            foreach (var d in _dying) {
                var m = BoardRenderer.BoardMatrix(BoardRenderer.Centre(d.Puzzle.Min, d.Puzzle.Max), d.Puzzle.ShakeOffset);
                BoardRenderer.DrawPuzzle(r, d.Puzzle, m);
            }

            if (_puzzle != null) {
                BoardRenderer.DrawPuzzle(r, _puzzle, board);
                DrawCursor3D(board);
            }

            r.Begin2D();

            if (_puzzle != null) {
                DrawTutorialHint();
                DrawHud();
            }

            if (_banner != null && _bannerAlpha > 0.01f) {
                var w = 260f * ui;
                var h = 78f * ui;
                var cy = area.Y + h / 2f + 4f * ui;
                r.Panel(r.Width / 2f - w / 2f, cy - h / 2f, w, h, new Color(240, 243, 241) * (0.95f * _bannerAlpha), 14f * ui);
                Fonts.Draw(r.Batch, _banner, new Vector2(r.Width / 2f, cy - 12f * ui), 30f * ui, Ui.Good * _bannerAlpha, new Vector2(0.5f, 0.5f));
                Fonts.Draw(r.Batch, _subBanner, new Vector2(r.Width / 2f, cy + 20f * ui), 16f * ui, Ui.Soft * _bannerAlpha, new Vector2(0.5f, 0.5f));
            }

            if (_paused) DrawPause();

            r.End2D();
        }

        /// <summary>
        /// The cursor is a glowing frame on the board around the selected cube, drawn in 3D so cubes and standing
        /// rods stay in front of it. Holding A shows the four swipe directions.
        /// </summary>
        private void DrawCursor3D(Matrix board)
        {
            var r = R;
            var node = _puzzle.NodeAt(_cursor);
            if (node == null || !_puzzle.FinishedSpawn || _winning || _paused) return;

            var held = Input.Held(Btn.A);
            var target = node.Base + node.Travel;
            _cursorPos = _cursorSnap ? target : Vector3.Lerp(_cursorPos, target, Math.Min(1f, (float) Game.LastDelta * 18f));
            _cursorSnap = false;

            var pulse = 1f + 0.05f * (float) Math.Sin(_time * 6f);
            var h = 0.82f * pulse;
            var t = 0.12f;
            var z = -0.42f;
            var color = held ? GameDef.NodeFinalColor : Color.White;
            var at = Matrix.CreateTranslation(_cursorPos) * board;

            void Bar(float cx, float cy, float sx, float sy, float rot = 0f)
            {
                r.DrawBox(Matrix.CreateScale(sx, sy, t) * Matrix.CreateRotationZ(rot) * Matrix.CreateTranslation(cx, cy, z) * at, color, 0.95f, 0.7f);
            }

            Bar(0f, h, 2 * h + t, t);
            Bar(0f, -h, 2 * h + t, t);
            Bar(-h, 0f, t, 2 * h - t);
            Bar(h, 0f, t, 2 * h - t);

            if (held) {
                foreach (var dir in Directions.All) {
                    DrawArrow3D(at, dir, h + 0.22f, 0.55f, z, color, 0.9f);
                }
            }

            if (_puzzle.IsTutorial && !_puzzle.Busy) {
                var move = _puzzle.TutorialMove;
                var tnode = _puzzle.NodeAt(move.Point);
                if (tnode != null) {
                    var cycle = (_time * 1.2f) % 1f;
                    var alpha = (float) Math.Sin(cycle * Math.PI);
                    var tat = Matrix.CreateTranslation(tnode.Base + tnode.Travel) * board;
                    DrawArrow3D(tat, move.Direction, 0.62f + cycle * 0.2f, 0.62f, 0.62f, Color.White, alpha);
                }
            }
        }

        /// <summary>An arrow lying on the board, starting dist from the origin of at and pointing along dir.</summary>
        private void DrawArrow3D(Matrix at, Direction dir, float dist, float length, float z, Color color, float alpha)
        {
            var r = R;
            var rot = dir.PlaneRotation();
            const float t = 0.11f;
            var shaft = length - 0.16f;
            r.DrawBox(Matrix.CreateScale(shaft, t, t) * Matrix.CreateTranslation(dist + shaft / 2f, 0f, z) * rot * at, color, alpha, 0.7f);
            var tip = dist + length;
            foreach (var side in new[] { -1f, 1f }) {
                r.DrawBox(Matrix.CreateScale(0.3f, t, t) * Matrix.CreateTranslation(-0.15f, 0f, 0f) *
                          Matrix.CreateRotationZ(side * MathHelper.ToRadians(38f)) *
                          Matrix.CreateTranslation(tip, 0f, z) * rot * at, color, alpha, 0.7f);
            }
        }

        private void DrawTutorialHint()
        {
            var r = R;
            var ui = r.Ui;
            if (!_puzzle.IsTutorial || _puzzle.Busy || !_puzzle.FinishedSpawn || _winning || _paused) return;

            var name = DirName(_puzzle.TutorialMove.Direction);
            var hint = _puzzle.IsPulled ? $"Hold A and press {name} to push the rod" : $"Hold A and press {name} to pull the rod";
            var hy = r.Height - (Game.Settings.Hints ? 40f : 16f) * ui;
            var size = Fonts.Measure(hint, 16f * ui);
            r.Panel(r.Width / 2f - size.X / 2f - 12f * ui, hy - size.Y - 6f * ui, size.X + 24f * ui, size.Y + 10f * ui, Ui.Ink * 0.75f, 8f * ui);
            Fonts.Draw(r.Batch, hint, new Vector2(r.Width / 2f, hy - 1f * ui), 16f * ui, Color.White, new Vector2(0.5f, 1f));
        }

        private static string DirName(Direction d)
        {
            switch (d) {
                case Direction.Up: return "Up";
                case Direction.Down: return "Down";
                case Direction.Left: return "Left";
                default: return "Right";
            }
        }

        private void DrawHud()
        {
            var r = R;
            var ui = r.Ui;

            // Move counter (the original's digital display)
            var segH = 22f * ui;
            var cells = 4;
            var segW = Ui.SevenSegWidth(cells, segH);
            var px = 10f * ui;
            var py = 8f * ui;
            var pw = segW + 24f * ui;
            var ph = segH + 20f * ui;
            r.Panel(px, py, pw, ph, Ui.PanelFill, 8f * ui);
            var moves = Math.Min(_puzzle.NumMoves, 9999).ToString();
            Ui.SevenSeg(r, moves, cells, px + 12f * ui, py + 10f * ui, segH, Ui.Ink, Ui.Ink * 0.08f);

            var best = _puzzle.MovesBestScore;
            var bx = px + pw + 8f * ui;
            if (best > 0) {
                var label = $"best {Math.Min(best, 9999)}";
                var size = Fonts.Measure(label, 15f * ui);
                r.Panel(bx, py + ph / 2f - size.Y / 2f - 4f * ui, size.X + 16f * ui, size.Y + 8f * ui, Ui.PanelFill, 6f * ui);
                Fonts.Draw(r.Batch, label, new Vector2(bx + 8f * ui, py + ph / 2f), 15f * ui, Ui.Soft, new Vector2(0f, 0.5f));
            }

            // Level name
            var meta = _puzzle.Metadata;
            var title = meta.Name?.Trim() ?? "";
            var num = $"Level {_puzzle.LevelNum + 1} / {Levels.LevelCount}";
            Fonts.Draw(r.Batch, title, new Vector2(r.Width - 12f * ui, py + 2f * ui), 20f * ui, Ui.Ink, new Vector2(1f, 0f));
            Fonts.Draw(r.Batch, num, new Vector2(r.Width - 12f * ui, py + 26f * ui), 13f * ui, Ui.Soft, new Vector2(1f, 0f));

            if (Game.Settings.Hints) {
                const string hints = "D-Pad  select     Hold A + D-Pad  move     Select  restart     Start  menu";
                var hy = r.Height - 6f * ui;
                Fonts.Draw(r.Batch, hints, new Vector2(r.Width / 2f, hy), 13f * ui, Ui.Ink * 0.75f, new Vector2(0.5f, 1f));
            }
        }

        private void DrawPause()
        {
            var r = R;
            var ui = r.Ui;
            r.Rect(0, 0, r.Width, r.Height, new Color(20, 28, 32) * 0.45f);

            var items = PauseItems();
            var spacing = 30f * ui;
            var w = 300f * ui;
            var h = items.Count * spacing + 70f * ui;
            var x = r.Width / 2f - w / 2f;
            var y = r.Height / 2f - h / 2f;
            r.Panel(x, y, w, h, new Color(240, 243, 241) * 0.96f, 14f * ui);
            Fonts.Draw(r.Batch, "Paused", new Vector2(r.Width / 2f, y + 14f * ui), 22f * ui, Ui.Ink, new Vector2(0.5f, 0f));
            Ui.Menu(r, Fonts, items, _pauseSel, new Vector2(r.Width / 2f, y + 50f * ui + items.Count * spacing / 2f), 18f * ui, spacing);
        }
    }
}
