using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Reaches across the road. It is a little wider than the road and the Pit Lane beside it, but ends before the next road begins.</summary>
    public readonly struct Checkpoint
    {
        const float RoomBesideRoad = 2f;

        public readonly Vector3 Position;

        /// <summary>The direction of the Race.</summary>
        public readonly Vector3 Forward;

        /// <summary>Across the road, leaning where the road does.</summary>
        public readonly Vector3 Right;

        public Vector3 Up => Vector3.Cross(Forward, Right).normalized;

        /// <summary>The leftmost place that counts, beside the road.</summary>
        public Vector3 LeftEnd => Position + Right * left;

        /// <summary>The rightmost place that counts, beside the road.</summary>
        public Vector3 RightEnd => Position + Right * right;

        readonly float left;
        readonly float right;
        readonly float depth;
        readonly float height;

        /// <param name="leftEdge">m from the middle of the road, negative.</param>
        /// <param name="rightEdge">m from the middle of the road.</param>
        /// <param name="depth">m below the road that count.</param>
        /// <param name="height">m above the road that count.</param>
        public Checkpoint(Vector3 position, Vector3 forward, Vector3 right, float leftEdge, float rightEdge, float depth, float height)
        {
            Position = position;
            Forward = forward;
            Right = right;
            left = leftEdge - RoomBesideRoad;
            this.right = rightEdge + RoomBesideRoad;
            this.depth = depth;
            this.height = height;
        }

        /// <summary>Whether a movement leads through it, in either direction.</summary>
        /// <param name="share">How much of the movement lies before it.</param>
        public bool IsPassed(Vector3 from, Vector3 to, out bool backwards, out float share)
        {
            var before = Vector3.Dot(from - Position, Forward);
            var after = Vector3.Dot(to - Position, Forward);
            backwards = after < before;
            share = 1f;
            if (before < 0f == after < 0f) return false;

            share = before / (before - after);
            var offset = Vector3.Lerp(from, to, share) - Position;
            var beside = Vector3.ProjectOnPlane(offset, Vector3.up).magnitude * Mathf.Sign(Vector3.Dot(offset, Right));
            var above = Vector3.Dot(offset, Up);
            return above < height && above > -depth && beside > left && beside < right;
        }
    }
}
