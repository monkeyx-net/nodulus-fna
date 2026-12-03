using System;
using Microsoft.Xna.Framework;
using Core.Data;
using Point = Core.Data.Point;
using Core.Items;
using Nodulus.Engine;

namespace Nodulus.View
{
    /// <summary>
    /// A node cube. The "rotor" is the part that rolls; arcs attach to it so they roll along.
    /// (Port of NodeView + NodeTransit.)
    /// </summary>
    public class NodeVis
    {
        // Tween keys, so animations on different properties can be cancelled separately
        public readonly object Body = new object();
        public readonly object RotorKey = new object();
        public readonly object OffsetKey = new object();
        public readonly object PulseKey = new object();
        public readonly object ColorKey = new object();

        public Node Node { get; }
        public Point Pos { get; }
        public bool Final { get; }
        public bool Completed { get; set; }

        public Vector3 Base;
        public Vector3 Travel;
        public Quaternion Rotor = Quaternion.Identity;
        public Vector3 RotorOffset;
        public float Pulse = 1f;

        public Color Color;
        public float Bright = 1f;
        public float Alpha = 1f;

        public NodeVis(Node node) : this(node.Position, node.Final)
        {
            Node = node;
        }

        public NodeVis(Point pos, bool final)
        {
            Pos = pos;
            Final = final;
            Base = pos.ToBoard();
            Color = final ? GameDef.NodeFinalColor : GameDef.NodeColor;
        }

        /// <summary>Transform of the rotor (without the pulse scale), which attached arcs follow.</summary>
        public Matrix Frame => Matrix.CreateFromQuaternion(Rotor) * Matrix.CreateTranslation(Base + Travel + RotorOffset);

        public Matrix World => Matrix.CreateScale(GameDef.NodeSize * Pulse) * Frame;

        public Color DrawColor => Color * Bright;

        public void RotateAround(Vector3 axis, float degrees)
        {
            var q = Quaternion.CreateFromAxisAngle(axis, MathHelper.ToRadians(degrees));
            Rotor = Quaternion.Normalize(Quaternion.Concatenate(Rotor, q));
        }

        /// <summary>Removes rounding drift once a roll has finished (all rolls are multiples of 90 degrees).</summary>
        private void Snap()
        {
            var m = Matrix.CreateFromQuaternion(Rotor);
            float R(float v) => (float) Math.Round(v);
            var snapped = new Matrix(
                R(m.M11), R(m.M12), R(m.M13), 0,
                R(m.M21), R(m.M22), R(m.M23), 0,
                R(m.M31), R(m.M32), R(m.M33), 0,
                0, 0, 0, 1);
            Rotor = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(snapped));
        }

        public void Rotate90(Direction dir, Action onComplete)
        {
            Tweens.Delta(RotorKey, GameDef.NodeRotateTime, 90f, d => RotateAround(dir.RollAxis(), d))
                .SetEase(Ease.OutBack)
                .OnComplete(() => {
                    if (!Tweens.IsTweening(RotorKey)) Snap();
                    onComplete?.Invoke();
                });
            SlightPush(dir);
        }

        public void Shake(Direction dir, Action onComplete)
        {
            Tweens.Delta(RotorKey, GameDef.NodeRotateTime, 30f, d => RotateAround(dir.RollAxis(), d))
                .SetEase(Ease.Shake)
                .OnComplete(() => {
                    if (!Tweens.IsTweening(RotorKey)) Snap();
                    onComplete?.Invoke();
                });
            SlightPush(dir);
        }

        private void SlightPush(Direction dir)
        {
            const float pushAmount = 0.05f;
            var v = dir.Vec();
            Tweens.Delta(OffsetKey, GameDef.NodeRotateTime / 2f, pushAmount, d => RotorOffset += v * d)
                .SetEase(Ease.Spring)
                .PingPong(1)
                .OnComplete(() => { if (!Tweens.IsTweening(OffsetKey)) RotorOffset = Vector3.Zero; });
        }

        public void SlightRotate(Direction dir, int arcLength)
        {
            var angle = 7.5f / Math.Max(1, arcLength);
            Tweens.Delta(RotorKey, GameDef.NodeRotateTime / 2f, angle, d => RotateAround(dir.RollAxis(), d))
                .SetEase(Ease.InOutSine)
                .PingPong(1)
                .OnComplete(() => { if (!Tweens.IsTweening(RotorKey)) Snap(); });
        }

        public void RotateFast(Direction dir)
        {
            Tweens.Cancel(RotorKey);
            var axis = dir.Rotated(1).RollAxis();
            Tweens.Delta(RotorKey, GameDef.NodeRotateTime * 3f, 900f, d => RotateAround(axis, d))
                .SetEase(Ease.InOutSine);
        }

        public void PushDown()
        {
            const float pushAmount = 0.1f;
            const float time = 0.08f;
            Tweens.Delta(OffsetKey, time, pushAmount, d => RotorOffset += Vector3.Forward * d)
                .SetDelay(GameDef.NodeRotateTime - 0.18f)
                .SetEase(Ease.InOutSine)
                .PingPong(1)
                .OnComplete(() => { if (!Tweens.IsTweening(OffsetKey)) RotorOffset = Vector3.Zero; });
        }

        public void PulseScale()
        {
            Tweens.Value(PulseKey, 1f, 1.15f, 1f, v => Pulse = v).SetEase(Ease.InOutSine).PingPong();
        }

        public void Highlight(bool enable, bool immediate = false)
        {
            if (Final) return;
            SetBright(enable ? 1f : GameDef.DarkBrightnessScale, immediate);
        }

        public void SetBright(float target, bool immediate)
        {
            Tweens.Cancel(ColorKey);
            if (immediate) {
                Bright = target;
                return;
            }
            var from = Bright;
            Tweens.Value(ColorKey, from, target, GameDef.ColorTransitionTime, v => Bright = v).SetEase(Ease.OutBack);
        }

        public void WaveIn(int index, int count, Audio audio, Action onComplete = null, float delayScale = 1f)
        {
            Travel = Vector3.Forward * GameDef.WaveInTravel;
            Alpha = 0f;

            var delay = GameDef.WaveInMoveDelayStart * delayScale +
                        GameDef.WaveInMoveDelayOffsetScale * index / Math.Max(1, count);

            Tweens.Value(Body, 1f, 0f, GameDef.WaveInTime, v => Travel = Vector3.Forward * GameDef.WaveInTravel * v)
                .SetDelay(delay)
                .SetEase(Ease.OutBack)
                .OnStart(() => audio?.Play(GameClip.NodeEnter, GameDef.WaveInAudioDelay, 0.6f))
                .OnComplete(onComplete);
            Tweens.Value(Body, 0f, 1f, GameDef.WaveInTime, v => Alpha = v)
                .SetDelay(delay)
                .SetEase(Ease.OutExpo);
        }

        public void WaveOut(int index, int count, Audio audio, bool playSound = true)
        {
            Tweens.Cancel(Body);
            var delay = GameDef.WaveOutMoveDelayOffsetScale * index / Math.Max(1, count);
            var start = Travel;

            Tweens.Value(Body, 0f, 1f, GameDef.WaveOutTime, v => Travel = start + Vector3.Forward * GameDef.WaveOutTravel * v)
                .SetDelay(delay)
                .SetEase(Ease.InBack)
                .OnStart(() => { if (playSound) audio?.Play(GameClip.NodeLeave, 0f, 0.6f); });
            var a0 = Alpha;
            Tweens.Value(Body, a0, 0f, GameDef.WaveOutTime, v => Alpha = v)
                .SetDelay(delay)
                .SetEase(Ease.InExpo);
        }

        public void CancelAll()
        {
            Tweens.Cancel(Body);
            Tweens.Cancel(RotorKey);
            Tweens.Cancel(OffsetKey);
            Tweens.Cancel(PulseKey);
            Tweens.Cancel(ColorKey);
        }
    }

    /// <summary>
    /// An arc (rod). It is attached to a node's rotor, or free in board space while sliding between nodes.
    /// (Port of ArcView.)
    /// </summary>
    public class ArcVis
    {
        public readonly object MoveKey = new object();
        public readonly object ColorKey = new object();

        public Arc Arc { get; }
        public int Length { get; }

        /// <summary>The node whose rotor carries this arc (null while sliding).</summary>
        public NodeVis Parent { get; private set; }

        /// <summary>Transform relative to the parent's rotor (or board space when Parent is null).</summary>
        public Matrix Local;

        public float Bright = 1f;

        /// <summary>Node used for fading when the arc has no parent.</summary>
        public NodeVis Owner;

        public ArcVis(Arc arc, NodeVis parent)
        {
            Arc = arc;
            Length = arc.Length;
            Owner = parent;
            Parent = parent;
            Local = arc.Direction.PlaneRotation() * Matrix.CreateTranslation(arc.Direction.Vec() * Length * GameDef.Scaling / 2f);
        }

        /// <summary>A decorative arc (title screen).</summary>
        public ArcVis(int length, Direction dir, NodeVis parent)
        {
            Length = length;
            Owner = parent;
            Parent = parent;
            Local = dir.PlaneRotation() * Matrix.CreateTranslation(dir.Vec() * Length * GameDef.Scaling / 2f);
        }

        public Matrix Frame => Parent != null ? Local * Parent.Frame : Local;

        public Matrix World => Matrix.CreateScale(Length * GameDef.Scaling - GameDef.NodeSize, GameDef.ArcThickness, GameDef.ArcThickness) * Frame;

        public float Alpha => (Parent ?? Owner)?.Alpha ?? 1f;

        public Color DrawColor => GameDef.ArcColor * Bright;

        /// <summary>Re-parents while keeping the arc where it is (like Unity's transform.parent = x).</summary>
        public void SetParent(NodeVis parent)
        {
            var world = Frame;
            Parent = parent;
            Local = parent == null ? world : world * Matrix.Invert(parent.Frame);
            if (parent != null) Owner = parent;
        }

        public void Highlight(bool enable, bool immediate = false)
        {
            Tweens.Cancel(ColorKey);
            var target = enable ? 1f : GameDef.DarkBrightnessScale;
            if (immediate) {
                Bright = target;
                return;
            }
            var from = Bright;
            Tweens.Value(ColorKey, from, target, GameDef.ColorTransitionTime, v => Bright = v).SetEase(Ease.OutBack);
        }

        public void PushSound(Audio audio)
        {
            const float volume = 0.3f;
            audio.Play(Length == 1 ? GameClip.MovePushHigh : Length == 2 ? GameClip.MovePushMid : GameClip.MovePushLow, 0f, volume);
        }

        public void PullSound(Audio audio)
        {
            const float volume = 0.3f;
            audio.Play(Length == 1 ? GameClip.MovePullHigh : Length == 2 ? GameClip.MovePullMid : GameClip.MovePullLow, 0f, volume);
        }

        private void MoveSound(Audio audio)
        {
            audio.Play(Length == 1 ? GameClip.ArcMoveHigh : Length == 2 ? GameClip.ArcMoveMid : GameClip.ArcMoveLow, 0f, Length == 1 ? 0.5f : 1f);
        }

        /// <summary>Slides the (standing) arc to stand on the given node.</summary>
        private void MoveTo(NodeVis node, Audio audio, Action onComplete)
        {
            if (Parent == node) {
                onComplete();
                return;
            }

            // Slide in board space, keeping the current orientation
            SetParent(null);
            var start = Local.Translation;
            var end = node.Base + node.Travel + Vector3.Backward * (Length * GameDef.Scaling / 2f);

            MoveSound(audio);
            Tweens.Value(MoveKey, GameDef.ArcMoveTime, p => {
                var m = Local;
                m.Translation = Vector3.Lerp(start, end, p);
                Local = m;
            }).SetEase(Ease.InOutSine).OnComplete(() => {
                SetParent(node);
                onComplete();
            });
        }

        /// <summary>Moves this arc along a path of nodes.</summary>
        public void MoveTo(System.Collections.Generic.IList<NodeVis> path, Audio audio, Action onComplete)
        {
            void Next(int i)
            {
                if (i >= path.Count) {
                    onComplete();
                    return;
                }
                MoveTo(path[i], audio, () => Next(i + 1));
            }
            Next(0);
        }
    }

    /// <summary>
    /// A field: a slot where an arc of the right length can be pushed. Glows when the pulled arc fits.
    /// (Port of FieldView.)
    /// </summary>
    public class FieldVis
    {
        private readonly object _key = new object();

        public Field Field { get; }
        public NodeVis ParentNode { get; }

        public float Alpha;
        public float Scale = 1f;
        public bool Highlighted { get; private set; }

        private readonly Matrix _local;

        public FieldVis(Field field, NodeVis parent)
        {
            Field = field;
            ParentNode = parent;
            _local = field.Direction.PlaneRotation() *
                     Matrix.CreateTranslation(field.Direction.Vec() * field.Length * GameDef.Scaling / 2f);
        }

        public Matrix World => Matrix.CreateScale(
                                   (Field.Length * GameDef.Scaling - GameDef.NodeSize) * Scale,
                                   GameDef.FieldThickness * Scale,
                                   GameDef.FieldThickness * Scale) *
                               _local * Matrix.CreateTranslation(ParentNode.Base + ParentNode.Travel);

        public void Highlight(bool enable)
        {
            const float time = 0.6f;

            if (enable == Highlighted) return;
            Highlighted = enable;
            Tweens.Cancel(_key);

            if (enable) {
                var from = Alpha;
                Tweens.Value(_key, from, GameDef.FieldAlpha + 0.1f, time, v => Alpha = v)
                    .SetEase(Ease.InOutSine)
                    .OnComplete(() => Tweens.Value(_key, GameDef.FieldAlpha + 0.1f, GameDef.FieldAlpha - 0.08f, time, v => Alpha = v)
                        .SetEase(Ease.InOutSine)
                        .PingPong());
                Tweens.Value(_key, 1f, 1.06f, time, v => Scale = v).SetEase(Ease.InOutSine).PingPong();
            } else {
                var from = Alpha;
                Tweens.Value(_key, from, 0f, GameDef.ColorTransitionTime, v => Alpha = v)
                    .SetEase(Ease.OutSine)
                    .OnComplete(() => Scale = 1f);
            }
        }

        public void Cancel() => Tweens.Cancel(_key);
    }
}
