using Microsoft.Xna.Framework;
using Core.Data;
using Point = Core.Data.Point;

namespace Nodulus.View
{
    /// <summary>
    /// Tunable constants, taken from the original GameDef component.
    /// </summary>
    public static class GameDef
    {
        // Board scaling
        public const float Scaling = 2f;
        public const float NodeSize = 1f;
        public const float ArcThickness = 0.34f;
        public const float FieldThickness = 0.3f;

        // The board is tilted to show the cubes in 3D (the original used 24, 12 with its own camera;
        // a little more tilt makes standing rods easier to read on small screens)
        public const float TiltX = 48f;
        public const float TiltY = 14f;

        // Item colours
        public static readonly Color NodeColor = new Color(85, 134, 171);
        public static readonly Color NodeFinalColor = new Color(119, 231, 115);
        public static readonly Color ArcColor = new Color(155, 182, 181);
        public static readonly Color FieldColor = new Color(150, 214, 232);
        public const float FieldAlpha = 0.42f;

        // Colorizer
        public const float DarkBrightnessScale = 0.5f;
        public const float ColorTransitionTime = 0.275f;

        // Moves
        public const float NodeRotateTime = 0.275f;
        public const float ArcMoveTime = 0.2f;

        // Board animations
        public const float LevelDelay = 0.2f;

        public const float WaveInTravel = 10f;
        public const float WaveInAudioDelay = 0.1f;
        public const float WaveInMoveDelayStart = 1.25f;
        public const float WaveInMoveDelayOffsetScale = 0.1f;
        public const float WaveInTime = 1f;

        public const float WaveOutTravel = 10f;
        public const float WaveOutMoveDelayOffsetScale = 0.05f;
        public const float WaveOutTime = 0.75f;

        /// <summary>Unit vector in board space (z points at the camera).</summary>
        public static Vector3 Vec(this Direction d)
        {
            switch (d) {
                case Direction.Up: return Vector3.Up;
                case Direction.Down: return Vector3.Down;
                case Direction.Left: return Vector3.Left;
                case Direction.Right: return Vector3.Right;
                default: return Vector3.Zero;
            }
        }

        /// <summary>
        /// Axis to rotate a cube around so that it rolls towards d: its camera-facing side ends up facing d,
        /// and the side facing away from d ends up facing the camera.
        /// </summary>
        public static Vector3 RollAxis(this Direction d) => Vector3.Cross(Vector3.Backward, d.Vec());

        /// <summary>Rotation in the board plane that points +X along d.</summary>
        public static Matrix PlaneRotation(this Direction d)
        {
            switch (d) {
                case Direction.Up: return Matrix.CreateRotationZ(MathHelper.PiOver2);
                case Direction.Left: return Matrix.CreateRotationZ(MathHelper.Pi);
                case Direction.Down: return Matrix.CreateRotationZ(-MathHelper.PiOver2);
                default: return Matrix.Identity;
            }
        }

        public static Vector3 ToBoard(this Point p) => new Vector3(p.x * Scaling, p.y * Scaling, 0f);
    }
}
