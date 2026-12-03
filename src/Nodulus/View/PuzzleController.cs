using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Core.Data;
using Point = Core.Data.Point;
using Core.Game;
using Core.Items;
using Nodulus.Engine;

namespace Nodulus.View
{
    /// <summary>
    /// One level on screen: the puzzle model plus its node/arc/field visuals, and the rules for turning a swipe
    /// into model changes and animations. A port of the original PuzzleSpawner, PuzzleState, BoardAction and
    /// PuzzleView components.
    /// </summary>
    public class PuzzleController
    {
        private const int MaxMovesInQueue = 2;

        private readonly Audio _audio;
        private readonly object _shakeKey = new object();
        private readonly object _latticeKey = new object();

        private readonly Dictionary<Point, NodeVis> _nodeMap = new Dictionary<Point, NodeVis>();
        private readonly Dictionary<PointDir, ArcVis> _arcMap = new Dictionary<PointDir, ArcVis>();
        private readonly Dictionary<PointDir, FieldVis> _fieldMap = new Dictionary<PointDir, FieldVis>();
        private readonly List<ArcVis> _arcs = new List<ArcVis>();
        private readonly List<FieldVis> _fields = new List<FieldVis>();

        private readonly Queue<Tuple<NodeVis, Direction>> _moveQueue = new Queue<Tuple<NodeVis, Direction>>();

        private Puzzle _puzzle;
        private PlayerState _playerState;
        private NodeVis _lastNodePulled;
        private List<NodeVis> _pushNodePath;
        private bool _viewUpdating;
        private int _numActions;

        public int LevelNum { get; }
        public Level Metadata => _puzzle.Metadata;
        public long NumMoves => _puzzle.NumMoves;
        public long MovesBestScore => _puzzle.MovesBestScore;
        public double TimeElapsed { get; private set; }
        public bool Win => _puzzle.Win;
        public bool IsPulled => _puzzle.IsPulled;
        public Point PullPosition => _playerState.PullPosition;
        public ArcVis PulledArcView { get; private set; }
        public bool FinishedSpawn { get; private set; }
        public bool Destroyed { get; private set; }
        public bool Busy => _viewUpdating;

        public IEnumerable<NodeVis> Nodes => _nodeMap.Values;
        public IEnumerable<ArcVis> Arcs => _arcs;
        public IEnumerable<FieldVis> Fields => _fields;

        public Vector3 ShakeOffset;
        public float LatticeAlpha;

        /// <summary>Board bounds in grid units.</summary>
        public Point Min { get; }
        public Point Max { get; }

        public event Action ViewUpdated;
        public event Action<PuzzleController> PuzzleWin;
        public event Action<Level, bool> LevelStateChanged;

        private int TutorialNum => (int) NumMoves * 2 + Convert.ToInt32(IsPulled);
        private List<PointDir> Tutorial => _puzzle.Metadata.Tutorial;
        public bool IsTutorial => Tutorial != null && Metadata.WinCount <= 0 && TutorialNum < Tutorial.Count;
        public PointDir TutorialMove => Tutorial[TutorialNum];

        public IEnumerable<NodeVis> PlayerNodes => _playerState.PlayerNodes.Select(node => _nodeMap[node.Position]);
        public IEnumerable<NodeVis> NonPlayerNodes => _playerState.NonPlayerNodes.Select(node => _nodeMap[node.Position]);

        private IEnumerable<ArcVis> PlayerArcs =>
            _playerState.PlayerArcs.Where(arc => !arc.IsPulled).Select(arc => _arcMap[new PointDir(arc.Position, arc.Direction)]);

        private IEnumerable<ArcVis> NonPlayerArcs =>
            _playerState.NonPlayerArcs.Where(arc => !arc.IsPulled).Select(arc => _arcMap[new PointDir(arc.Position, arc.Direction)]);

        private IEnumerable<FieldVis> PushFields =>
            _playerState.PushFields.Select(field => _fieldMap[new PointDir(field.Position, field.Direction)]);

        private IEnumerable<FieldVis> NonPushFields =>
            _playerState.NonPushFields.Select(field => _fieldMap[new PointDir(field.Position, field.Direction)]);

        public bool IsPlayerNode(NodeVis node) => _playerState.Contains(node.Node);

        public NodeVis NodeAt(Point p) => _nodeMap.TryGetValue(p, out var n) ? n : null;

        public static PuzzleController Spawn(int level, Audio audio, bool restart = false, float delayScale = 1f)
        {
            var board = Levels.BuildLevel(level, restart);
            if (board == null) {
                Console.Error.WriteLine($"The game board for level {level} is in an invalid format");
                return null;
            }
            return new PuzzleController(level, board, audio, delayScale);
        }

        private PuzzleController(int level, GameBoard board, Audio audio, float delayScale)
        {
            LevelNum = level;
            _audio = audio;

            var levelCompleted = board.Metadata.WinCount > 0;
            var startIsland = board.StartIsland;

            Min = new Point(board.Nodes.Min(n => n.Position.x), board.Nodes.Min(n => n.Position.y));
            Max = new Point(board.Nodes.Max(n => n.Position.x), board.Nodes.Max(n => n.Position.y));

            // Nodes
            foreach (var node in board.Nodes) {
                var view = new NodeVis(node) { Completed = node.Final && levelCompleted };
                if (!startIsland.Contains(node) && !node.Final) view.Bright = GameDef.DarkBrightnessScale;
                if (node.Final) view.PulseScale();
                _nodeMap.Add(node.Position, view);
            }

            // Fields (undirected, so mapped from both ends)
            foreach (var field in board.Fields) {
                var view = new FieldVis(field, _nodeMap[field.Position]);
                _fields.Add(view);
                _fieldMap[new PointDir(field.Position, field.Direction)] = view;
                _fieldMap[new PointDir(field.ConnectedPosition, field.Direction.Opposite())] = view;
            }

            // Arcs
            foreach (var arc in board.Arcs) {
                var view = new ArcVis(arc, _nodeMap[arc.Position]);
                if (!startIsland.Contains(arc.ParentNode)) view.Bright = GameDef.DarkBrightnessScale;
                _arcs.Add(view);
                _arcMap[new PointDir(arc.Position, arc.Direction)] = view;
                _arcMap[new PointDir(arc.ConnectedPosition, arc.Direction.Opposite())] = view;
            }

            _puzzle = new Puzzle(board);
            _playerState = _puzzle.PlayerState;
            TimeElapsed = Metadata.TimeElapsed;

            StartAnimations(delayScale);

            // Start with a pulled arc if the level says so
            if (Metadata.StartPull != Direction.None) {
                var startNode = _nodeMap[_puzzle.StartNode.Position];
                if (StatePlay(startNode, Metadata.StartPull)) {
                    Rotate(startNode, PulledArcView, Metadata.StartPull, true);
                    HighlightAll(true);
                }
            }

            OnViewUpdated();
        }

        private void StartAnimations(float delayScale)
        {
            const float delay = 1.1f;
            const float volume = 0.4f;
            _audio.Play(GameClip.GameStart, delay * delayScale, volume);

            Tweens.Value(_latticeKey, 0f, 1f, 1f, v => LatticeAlpha = v).SetDelay(0.6f * delayScale).SetEase(Ease.InOutSine);

            var nodes = _nodeMap.Values.ToList();
            for (var i = 0; i < nodes.Count; i++) {
                var last = i == nodes.Count - 1;
                nodes[i].WaveIn(i, nodes.Count, _audio, last ? (Action) (() => FinishedSpawn = true) : null, delayScale);
            }
        }

        public void Update(float dt)
        {
            if (!Destroyed && !Win) TimeElapsed += dt;
        }

        public bool HasArcAt(Point pos, Direction dir) => _arcMap.ContainsKey(new PointDir(pos, dir));

        private Dictionary<Direction, ArcVis> GetArcs(Point pos)
        {
            var result = new Dictionary<Direction, ArcVis>();
            foreach (var dir in Directions.All) {
                if (_arcMap.TryGetValue(new PointDir(pos, dir), out var arc)) result[dir] = arc;
            }
            return result;
        }

        /// <summary>
        /// Handles a swipe on a node (BoardAction.Play). Moves made while animations run are queued (at most 2).
        /// </summary>
        public void Play(NodeVis nodeView, Direction dir)
        {
            if (Destroyed || Win || !FinishedSpawn || dir == Direction.None) return;

            if (_viewUpdating || Tweens.IsTweening(nodeView.Body)) {
                if (_moveQueue.Count < MaxMovesInQueue) {
                    _moveQueue.Enqueue(Tuple.Create(nodeView, dir));
                }
                return;
            }

            // If this level has a tutorial, only the expected move may be played
            if (IsTutorial) {
                var move = TutorialMove;
                if (!nodeView.Pos.Equals(move.Point) || move.Direction != dir) {
                    _audio.Play(GameClip.InvalidRotate, 0f, 0.5f);
                    nodeView.Shake(dir, null);
                    return;
                }
            }

            _viewUpdating = true;

            var movePlayed = StatePlay(nodeView, dir);

            if (!movePlayed) {
                // No move, but nodes with no arcs along the swipe can spin for effect
                var canRotate = !HasArcAt(nodeView.Pos, dir) && !HasArcAt(nodeView.Pos, dir.Opposite());
                var pushMove = IsPulled && nodeView.Pos.Equals(PullPosition);

                if (pushMove || !canRotate) {
                    Shake(nodeView, dir);
                    _audio.Play(GameClip.InvalidRotate);
                } else {
                    Rotate(nodeView, dir, true);
                    _audio.Play(GameClip.NodeRotate90);
                }
            } else if (IsPulled) {
                // Pull move: the arc stands up on the node
                Rotate(nodeView, PulledArcView, dir, true);
                PulledArcView.PullSound(_audio);
                ShakeBoard(dir);
                HighlightAll();
            } else {
                // Push move: slide the arc to the node, then lay it down into the field
                var arc = PulledArcView;
                var path = _pushNodePath;
                arc.MoveTo(path, _audio, () => {
                    arc.PushSound(_audio);
                    Rotate(path[path.Count - 1], arc, dir, false);
                });
                ShakeBoard(dir);
                HighlightAll();
            }

            _numActions++;
        }

        /// <summary>Applies a move to the model (PuzzleState.Play).</summary>
        private bool StatePlay(NodeVis nodeView, Direction dir)
        {
            if (IsPulled) {
                if (!_fieldMap.TryGetValue(new PointDir(nodeView.Pos, dir), out var fieldView) || !PushArc(nodeView, fieldView)) {
                    return false;
                }

                _pushNodePath = _playerState.PushPath(_lastNodePulled.Node, nodeView.Node)
                    .Select(node => _nodeMap[node.Position])
                    .ToList();
                if (_pushNodePath.Count == 0) _pushNodePath.Add(nodeView);

                LevelStateChanged?.Invoke(LevelState(), Win);
                return true;
            }

            var pullMove = _arcMap.TryGetValue(new PointDir(nodeView.Pos, dir.Opposite()), out var arcView) && PullArc(arcView, dir);
            _lastNodePulled = nodeView;

            if (pullMove) {
                LevelStateChanged?.Invoke(LevelState(), Win);
            }

            return pullMove;
        }

        private bool PushArc(NodeVis nodeView, FieldVis fieldView)
        {
            if (!_playerState.Contains(nodeView.Node)) return false;
            if (!_puzzle.PushArc(fieldView.Field)) return false;

            var arc = PulledArcView.Arc;
            _arcMap[new PointDir(arc.Position, arc.Direction)] = PulledArcView;
            _arcMap[new PointDir(arc.ConnectedPosition, arc.Direction.Opposite())] = PulledArcView;
            return true;
        }

        private bool PullArc(ArcVis arcView, Direction dir)
        {
            var arcPos = arcView.Arc.Position;
            var arcConnPos = arcView.Arc.ConnectedPosition;
            var arcDir = arcView.Arc.Direction;

            if (!_puzzle.PullArc(arcView.Arc, dir)) return false;

            PulledArcView = arcView;
            _arcMap.Remove(new PointDir(arcPos, arcDir));
            _arcMap.Remove(new PointDir(arcConnPos, arcDir.Opposite()));
            return true;
        }

        private void Rotate(NodeVis nodeView, ArcVis arcView, Direction dir, bool pull)
        {
            arcView.SetParent(nodeView);
            Rotate(nodeView, dir, pull);
        }

        /// <summary>Rolls a node; arcs on it roll along, except the one that would go into the board.</summary>
        private void Rotate(NodeVis nodeView, Direction dir, bool pull)
        {
            var arcViews = GetArcs(nodeView.Pos);

            NodeVis stayNodeView = null;
            ArcVis stayArcView = null;

            var stay = pull ? dir : dir.Opposite();
            foreach (var pair in arcViews) {
                if (pair.Key == stay) {
                    // This arc stays with the node at its other end
                    var arc = pair.Value.Arc;
                    var stayNode = arc.ParentNode.Equals(nodeView.Node) ? arc.ConnectedNode : arc.ParentNode;
                    stayNodeView = _nodeMap[stayNode.Position];
                    stayArcView = pair.Value;
                } else {
                    pair.Value.SetParent(nodeView);
                }
            }

            // A small nudge on the node holding the arc that stays put
            if (stayNodeView != null && !Tweens.IsTweening(stayNodeView.RotorKey)) {
                stayArcView.SetParent(stayNodeView);
                stayNodeView.SlightRotate(dir.Opposite(), stayArcView.Length);
            }

            if (!pull && arcViews.TryGetValue(dir, out var moveArcView)) {
                // Push the newly connected node down
                var moveArc = moveArcView.Arc;
                var moveNode = moveArc.ParentNode.Equals(nodeView.Node) ? moveArc.ConnectedNode : moveArc.ParentNode;
                NodeAt(moveNode.Position)?.PushDown();
            }

            nodeView.Rotate90(dir, OnViewUpdated);
        }

        private void Shake(NodeVis nodeView, Direction dir)
        {
            foreach (var pair in GetArcs(nodeView.Pos)) {
                pair.Value.SetParent(nodeView);
            }
            nodeView.Shake(dir, OnViewUpdated);
        }

        /// <summary>Nudges the whole board in the swipe direction.</summary>
        private void ShakeBoard(Direction dir)
        {
            const float shakeAmount = 0.05f;
            const float shakePeriodTime = 0.1f;

            Tweens.Cancel(_shakeKey);
            var v = dir.Vec() * shakeAmount;
            var start = ShakeOffset;
            Tweens.Value(_shakeKey, shakePeriodTime, p => ShakeOffset = Vector3.Lerp(start, v, p))
                .SetEase(Ease.InSine)
                .OnComplete(() => Tweens.Value(_shakeKey, shakePeriodTime, p => ShakeOffset = Vector3.Lerp(v, Vector3.Zero, p))
                    .SetEase(Ease.OutSine));
        }

        public void HighlightAll(bool immediate = false)
        {
            foreach (var n in NonPlayerNodes) n.Highlight(false, immediate);
            foreach (var n in PlayerNodes) n.Highlight(true, immediate);

            foreach (var a in NonPlayerArcs) a.Highlight(false, immediate);
            foreach (var a in PlayerArcs) a.Highlight(true, immediate);
            PulledArcView?.Highlight(true, immediate);

            foreach (var f in NonPushFields) f.Highlight(false);
            foreach (var f in PushFields) f.Highlight(true);
        }

        private void OnViewUpdated()
        {
            if (Destroyed) return;

            _viewUpdating = false;
            ViewUpdated?.Invoke();

            if (Win) {
                _audio.Play(GameClip.WinBoard);
                Tweens.Cancel(_shakeKey);
                _moveQueue.Clear();

                foreach (var node in PlayerNodes.Where(n => n.Final)) {
                    var lastArc = ConnectArcs(node);
                    var spinDir = lastArc?.Arc?.Direction ?? Direction.Right;
                    node.RotateFast(spinDir);
                }

                PuzzleWin?.Invoke(this);
            } else if (_moveQueue.Count > 0) {
                var move = _moveQueue.Dequeue();
                Play(move.Item1, move.Item2);
            }
        }

        /// <summary>Attaches the final node's arcs to it so they spin with it.</summary>
        private ArcVis ConnectArcs(NodeVis nodeView)
        {
            ArcVis lastArc = null;
            foreach (var field in nodeView.Node.Connections.Where(f => f.HasArc)) {
                var arc = field.Arc;
                if (_arcMap.TryGetValue(new PointDir(arc.Position, arc.Direction), out var view)) {
                    view.SetParent(nodeView);
                    lastArc = view;
                }
            }
            return lastArc;
        }

        /// <summary>Plays the exit animation (PuzzleSpawner.DestroyBoard). The caller drops it when done.</summary>
        public void Destroy(bool playSound = true)
        {
            if (Destroyed) return;
            Destroyed = true;
            _moveQueue.Clear();

            Tweens.Cancel(_latticeKey);
            var la = LatticeAlpha;
            Tweens.Value(_latticeKey, la, 0f, 0.5f, v => LatticeAlpha = v);

            var i = 0;
            foreach (var node in _nodeMap.Values) {
                node.Highlight(true);
                node.WaveOut(i++, _nodeMap.Count, _audio, playSound);
            }

            foreach (var field in _fields) field.Highlight(false);

            if (playSound) _audio.Play(GameClip.GameEnd, 0f, 0.5f);
        }

        public void CancelTweens()
        {
            foreach (var n in _nodeMap.Values) n.CancelAll();
            foreach (var a in _arcs) {
                Tweens.Cancel(a.MoveKey);
                Tweens.Cancel(a.ColorKey);
            }
            foreach (var f in _fields) f.Cancel();
            Tweens.Cancel(_shakeKey);
            Tweens.Cancel(_latticeKey);
        }

        /// <summary>The level as it stands now, for saving mid-level progress (PuzzleState.LevelState).</summary>
        public Level LevelState()
        {
            var nodes = _nodeMap.Values.Select(node => node.Pos);
            var arcs = _arcMap.Values
                .Where(view => view.Arc.Field != null)
                .Select(view => view.Arc.Field.PointDir)
                .Distinct()
                .ToList();

            if (IsPulled) {
                arcs.Add(PulledArcView.Arc.PrevField.PointDir);
            }

            var startNode = _lastNodePulled?.Pos ?? _puzzle.StartNode.Position;
            var finalNode = _nodeMap.Values.Where(node => node.Final).Select(node => node.Pos).FirstOrDefault();
            var startPull = IsPulled ? _puzzle.PulledDirection : Direction.None;

            return new Level(Metadata.Name, Metadata.Description, LevelNum, nodes, arcs,
                startNode, finalNode, startPull, NumMoves, MovesBestScore, TimeElapsed, Metadata.WinCount, Metadata.Tutorial);
        }
    }
}
