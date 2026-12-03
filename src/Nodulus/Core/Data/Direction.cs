using System.Collections.Generic;

namespace Core.Data
{
    /// <summary>
    /// Represents the four cardinal directions (but can be extended to allow more)
    /// </summary>
    public enum Direction
    {
        None,
        Up,
        Down,
        Left,
        Right,
    }

    /// <summary>
    /// A collection of handy extension methods for the <see cref="Direction"/> enum
    /// </summary>
    public static class DirectionExtensions
    {
        private static readonly IDictionary<Direction, Direction> Opposites =
            new Dictionary<Direction, Direction>
            {
                { Direction.Up, Direction.Down },
                { Direction.Down, Direction.Up },
                { Direction.Left, Direction.Right },
                { Direction.Right, Direction.Left },
                { Direction.None, Direction.None }
            };

        private static readonly IDictionary<Direction, Point> Points =
            new Dictionary<Direction, Point>
            {
                { Direction.Up, Point.Up },
                { Direction.Down, Point.Down },
                { Direction.Left, Point.Left },
                { Direction.Right, Point.Right },
                { Direction.None, Point.Zero }
            };




        private static readonly IDictionary<Direction, Direction> RotatedDirections =
            new Dictionary<Direction, Direction>
            {
                { Direction.Up, Direction.Left },
                { Direction.Down, Direction.Right },
                { Direction.Left, Direction.Down },
                { Direction.Right, Direction.Up },
                { Direction.None, Direction.None }
            };

        /// <summary>
        /// Returns the opposite direction
        /// </summary>
        public static Direction Opposite(this Direction direction)
        {
            return Opposites[direction];
        }

        /// <summary>
        /// Rotates the direction 90 degrees counterclockwise the given number of times
        /// </summary>
        public static Direction Rotated(this Direction direction, int dir)
        {
            while (true)
            {
                if (dir == 0) return direction;
                dir = dir > 0 ? dir - 1 : dir + 1;
                direction = RotatedDirections[direction];
            }
        }

        public static Point ToPoint(this Direction direction)
        {
            return Points[direction];
        }




        public static bool IsHorizontal(this Direction direction)
        {
            return direction == Direction.Left || direction == Direction.Right;
        }

        public static bool IsVertical(this Direction direction)
        {
            return direction == Direction.Up || direction == Direction.Down;
        }

        public static bool IsDownLeft(this Direction direction)
        {
            return direction == Direction.Down || direction == Direction.Left;
        }

    }

    public static class Directions
    {
        private static readonly List<Direction> DirectionList =
            new List<Direction>
            {
                Direction.Up,
                Direction.Down,
                Direction.Left,
                Direction.Right
            };

        public static List<Direction> All => new List<Direction>(DirectionList);

        public static IEnumerable<Direction> Orthogonal(Direction direction)
        {
            return new List<Direction> { direction.Rotated(1), direction.Rotated(-1) };
        }
    }
}
