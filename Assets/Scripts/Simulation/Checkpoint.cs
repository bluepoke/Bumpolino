using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Reaches across the road. It is a little wider than the road, but ends before the next road begins.</summary>
    public readonly struct Checkpoint
    {
        const float RoomBesideRoad = 2f;
        const float Height = 4f;

        public readonly Vector3 Position;

        /// <summary>The direction of the Race.</summary>
        public readonly Vector3 Forward;

        /// <summary>Across the road, leaning where the road does.</summary>
        public readonly Vector3 Right;

        public Vector3 Up => Vector3.Cross(Forward, Right).normalized;

        readonly float halfWidth;

        public Checkpoint(Vector3 position, Vector3 forward, Vector3 right, float roadWidth)
        {
            Position = position;
            Forward = forward;
            Right = right;
            halfWidth = roadWidth / 2f + RoomBesideRoad;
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
            return Mathf.Abs(offset.y) < Height && Vector3.ProjectOnPlane(offset, Vector3.up).magnitude < halfWidth;
        }
    }
}
