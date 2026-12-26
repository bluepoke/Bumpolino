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
    }
}
