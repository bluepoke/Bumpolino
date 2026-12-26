using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>Finds the ground below a place.</summary>
    public static class Ground
    {
        const float HighestStep = 3f;
        const float Deepest = 12f;

        // Whatever is higher above a place is a Bridge over it, unless there is nothing else.
        const float AboveGround = 1f;

        // m. Less than a parapet is high.
        const float MostUneven = 0.8f;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>The highest ground there, but not a Bridge above it. Vehicles and Obstacles don't count.</summary>
        /// <param name="place">May be a little below the ground too.</param>
        public static RaycastHit? At(Vector3 place)
        {
            var count = Physics.RaycastNonAlloc(place + Vector3.up * HighestStep, Vector3.down, Hits, HighestStep + Deepest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit? highest = null;
            RaycastHit? lowestAbove = null;
            for (var i = 0; i < count; i++)
            {
                if (Hits[i].rigidbody) continue;
                if (Hits[i].point.y > place.y + AboveGround)
                {
                    if (!(lowestAbove?.point.y <= Hits[i].point.y)) lowestAbove = Hits[i];
                }
                else if (!(highest?.point.y >= Hits[i].point.y)) highest = Hits[i];
            }
            return highest ?? lowestAbove;
        }

        /// <summary>
        /// The ground at a place beside something, for what is laid around it. Goes straight on where the ground drops off
        /// or a wall rises, as at the edge of a Bridge.
        /// </summary>
        /// <param name="middle">The ground below the thing itself, if there is any.</param>
        /// <param name="tolerance">m that the ground may be higher or lower than it would be if it went straight on.</param>
        public static (Vector3 point, Vector3 up) Beside(RaycastHit? middle, Vector3 place, float tolerance = MostUneven)
        {
            var found = At(place);
            if (middle is not { } ground) return found is { } only ? (only.point, only.normal) : (place, Vector3.up);
            var offset = place - ground.point;
            var level = place + Vector3.down * (Vector3.Dot(offset, ground.normal) / ground.normal.y);
            return found is { } hit && Mathf.Abs(hit.point.y - level.y) <= tolerance ? (hit.point, hit.normal) : (level, ground.normal);
        }
    }
}
