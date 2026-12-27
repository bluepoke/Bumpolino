using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What a Fuel Ring and the number on it take up on the screen, in pixels. Either of them can be missing.</summary>
    readonly struct RingOnScreen
    {
        readonly Rect ring;
        readonly Rect number;

        /// <param name="ring">The ring touches its four sides.</param>
        public RingOnScreen(Rect ring, Rect number) => (this.ring, this.number) = (ring, number);

        /// <summary>Around both of them.</summary>
        public Rect All => ring.width <= 0f ? number : number.width <= 0f ? ring : Rect.MinMaxRect(
            Mathf.Min(ring.xMin, number.xMin), Mathf.Min(ring.yMin, number.yMin), Mathf.Max(ring.xMax, number.xMax), Mathf.Max(ring.yMax, number.yMax));

        /// <summary>Whether something would cover a part of them.</summary>
        public bool Overlaps(Rect other)
        {
            if (other.Overlaps(number)) return true;
            if (ring.width <= 0f) return false;
            var nearest = new Vector2(Mathf.Clamp(ring.center.x, other.xMin, other.xMax), Mathf.Clamp(ring.center.y, other.yMin, other.yMax));
            var way = (nearest - ring.center) / (ring.size / 2f);
            return way.sqrMagnitude < 1f;
        }
    }
}
