using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Core.Data;

namespace Nodulus.Engine
{
    public enum Btn
    {
        Up, Down, Left, Right,
        A, B, X, Y,
        Start, Select,
        L1, R1,
        Count
    }

    /// <summary>
    /// Merges keyboard and the first connected gamepad (SDL2 GameController via FNA) into one set of buttons,
    /// with key repeat for the directions. Also turns right stick flicks into swipes.
    /// </summary>
    public class InputState
    {
        private const float RepeatDelay = 0.35f;
        private const float RepeatRate = 0.11f;
        private const float StickThreshold = 0.5f;
        private const float FlickThreshold = 0.65f;
        private const float FlickRelease = 0.3f;

        private readonly bool[] _held = new bool[(int) Btn.Count];
        private readonly bool[] _prev = new bool[(int) Btn.Count];
        private readonly float[] _heldTime = new float[(int) Btn.Count];
        private readonly bool[] _repeat = new bool[(int) Btn.Count];

        private bool _flickArmed = true;

        /// <summary>A swipe made with the right stick this frame, if any.</summary>
        public Direction Flick { get; private set; } = Direction.None;

        public bool AnyPressed { get; private set; }

        // Scripted input for automated tests (--script): buttons held between two times
        private readonly System.Collections.Generic.List<Tuple<float, float, Btn[]>> _script =
            new System.Collections.Generic.List<Tuple<float, float, Btn[]>>();
        private float _clock;

        /// <summary>
        /// Parses "time:BTN+BTN,time:BTN" — each entry holds the buttons for 0.08 s starting at the given time
        /// (seconds since start). Used by --script for headless testing.
        /// </summary>
        public void LoadScript(string script)
        {
            foreach (var entry in script.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)) {
                var parts = entry.Split(':');
                var t = float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                var btns = Array.ConvertAll(parts[1].Split('+'), b => (Btn) Enum.Parse(typeof(Btn), b.Trim(), true));
                _script.Add(Tuple.Create(t, t + 0.08f, btns));
            }
        }

        public void Update(float dt)
        {
            Array.Copy(_held, _prev, _held.Length);
            Array.Clear(_held, 0, _held.Length);

            var kb = Keyboard.GetState();
            Set(Btn.Up, kb.IsKeyDown(Keys.Up) || kb.IsKeyDown(Keys.W));
            Set(Btn.Down, kb.IsKeyDown(Keys.Down) || kb.IsKeyDown(Keys.S));
            Set(Btn.Left, kb.IsKeyDown(Keys.Left) || kb.IsKeyDown(Keys.A));
            Set(Btn.Right, kb.IsKeyDown(Keys.Right) || kb.IsKeyDown(Keys.D));
            Set(Btn.A, kb.IsKeyDown(Keys.Z) || kb.IsKeyDown(Keys.Space) || kb.IsKeyDown(Keys.J));
            Set(Btn.B, kb.IsKeyDown(Keys.X) || kb.IsKeyDown(Keys.K) || kb.IsKeyDown(Keys.Back));
            Set(Btn.X, kb.IsKeyDown(Keys.C));
            Set(Btn.Y, kb.IsKeyDown(Keys.V));
            Set(Btn.Start, kb.IsKeyDown(Keys.Enter) || kb.IsKeyDown(Keys.Escape));
            Set(Btn.Select, kb.IsKeyDown(Keys.Tab) || kb.IsKeyDown(Keys.R));
            Set(Btn.L1, kb.IsKeyDown(Keys.Q) || kb.IsKeyDown(Keys.PageUp));
            Set(Btn.R1, kb.IsKeyDown(Keys.E) || kb.IsKeyDown(Keys.PageDown));

            _clock += dt;
            foreach (var s in _script) {
                if (_clock >= s.Item1 && _clock < s.Item2) foreach (var b in s.Item3) Set(b, true);
            }

            Flick = Direction.None;
            var right = Vector2.Zero;

            for (var i = PlayerIndex.One; i <= PlayerIndex.Four; i++) {
                var pad = GamePad.GetState(i, GamePadDeadZone.Circular);
                if (!pad.IsConnected) continue;

                var stick = pad.ThumbSticks.Left;
                Set(Btn.Up, pad.DPad.Up == ButtonState.Pressed || stick.Y > StickThreshold);
                Set(Btn.Down, pad.DPad.Down == ButtonState.Pressed || stick.Y < -StickThreshold);
                Set(Btn.Left, pad.DPad.Left == ButtonState.Pressed || stick.X < -StickThreshold);
                Set(Btn.Right, pad.DPad.Right == ButtonState.Pressed || stick.X > StickThreshold);
                Set(Btn.A, pad.Buttons.A == ButtonState.Pressed);
                Set(Btn.B, pad.Buttons.B == ButtonState.Pressed);
                Set(Btn.X, pad.Buttons.X == ButtonState.Pressed);
                Set(Btn.Y, pad.Buttons.Y == ButtonState.Pressed);
                Set(Btn.Start, pad.Buttons.Start == ButtonState.Pressed);
                Set(Btn.Select, pad.Buttons.Back == ButtonState.Pressed);
                Set(Btn.L1, pad.Buttons.LeftShoulder == ButtonState.Pressed);
                Set(Btn.R1, pad.Buttons.RightShoulder == ButtonState.Pressed);

                if (pad.ThumbSticks.Right.LengthSquared() > right.LengthSquared()) {
                    right = pad.ThumbSticks.Right;
                }
            }

            // Right stick: one swipe per flick, re-armed once the stick returns near the centre
            var mag = right.Length();
            if (_flickArmed && mag > FlickThreshold) {
                _flickArmed = false;
                Flick = Math.Abs(right.X) > Math.Abs(right.Y)
                    ? (right.X > 0 ? Direction.Right : Direction.Left)
                    : (right.Y > 0 ? Direction.Up : Direction.Down);
            } else if (mag < FlickRelease) {
                _flickArmed = true;
            }

            AnyPressed = Flick != Direction.None;
            for (var i = 0; i < _held.Length; i++) {
                _repeat[i] = false;
                if (_held[i]) {
                    if (!_prev[i]) {
                        _heldTime[i] = 0f;
                        _repeat[i] = true;
                        AnyPressed = true;
                    } else {
                        var before = _heldTime[i];
                        _heldTime[i] += dt;
                        if (_heldTime[i] >= RepeatDelay) {
                            var n0 = (int) ((before - RepeatDelay) / RepeatRate);
                            var n1 = (int) ((_heldTime[i] - RepeatDelay) / RepeatRate);
                            _repeat[i] = before < RepeatDelay || n1 > n0;
                        }
                    }
                }
            }
        }

        private void Set(Btn b, bool down)
        {
            if (down) _held[(int) b] = true;
        }

        public bool Held(Btn b) => _held[(int) b];
        public bool Pressed(Btn b) => _held[(int) b] && !_prev[(int) b];
        public bool Released(Btn b) => !_held[(int) b] && _prev[(int) b];

        /// <summary>Pressed, plus auto-repeat while held (for menus and the cursor).</summary>
        public bool Repeat(Btn b) => _repeat[(int) b];

        /// <summary>The direction pressed this frame (with repeat), or None.</summary>
        public Direction RepeatDirection()
        {
            if (Repeat(Btn.Up)) return Direction.Up;
            if (Repeat(Btn.Down)) return Direction.Down;
            if (Repeat(Btn.Left)) return Direction.Left;
            if (Repeat(Btn.Right)) return Direction.Right;
            return Direction.None;
        }

        /// <summary>The direction newly pressed this frame (no repeat), or None.</summary>
        public Direction PressedDirection()
        {
            if (Pressed(Btn.Up)) return Direction.Up;
            if (Pressed(Btn.Down)) return Direction.Down;
            if (Pressed(Btn.Left)) return Direction.Left;
            if (Pressed(Btn.Right)) return Direction.Right;
            return Direction.None;
        }
    }
}
