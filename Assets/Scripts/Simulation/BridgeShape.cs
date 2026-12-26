using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The walls, the underside and the parapets of all Bridges of a Track. The road on top does not belong to it.</summary>
    public sealed class BridgeShape
    {
        const float ParapetWidth = 0.4f;
        const float ParapetHeight = 1f;
        const float RiseWithFullParapet = 0.6f;
        const float DeckThickness = 0.6f;
        const float DepthOfWalls = 2f;
        const int MetresPerStripe = 2;

        readonly Track track;

        public readonly List<Vector3> Vertices = new List<Vector3>();

        /// <summary>Corners of triangles.</summary>
        public readonly List<int> Walls = new List<int>();

        /// <summary>Corners of triangles, for the stripes in one colour and for those in the other.</summary>
        public readonly List<int>[] Parapets = { new List<int>(), new List<int>() };

        /// <summary>Corners of triangles. All that Vehicles can hit.</summary>
        public IEnumerable<int> Solid => Walls.Concat(Parapets[0]).Concat(Parapets[1]);

        /// <summary>Corners of triangles. What the road covers, from one parapet to the other.</summary>
        public readonly List<int> Deck = new List<int>();

        public BridgeShape(Track track)
        {
            this.track = track;
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
                if (IsThere(i)) AddPiece(i, (i + 1) % count);
        }

        bool IsThere(int point) => track.RiseAt(point) > 0f || track.RiseAt((point + 1) % track.CentreLine.Count) > 0f;

        bool IsOpen(int point) => track.IsOpenBelow(point) && track.IsOpenBelow((point + 1) % track.CentreLine.Count);

        void AddPiece(int from, int to)
        {
            var isOpen = IsOpen(from);
            var inside = track.RoadWidth / 2f;
            var outside = inside + ParapetWidth;
            var stripe = Parapets[from / MetresPerStripe % 2];
            foreach (var side in new[] { -1f, 1f })
            {
                var right = track.RightAt(from) * side;
                AddFace(stripe, -right, Above(from, side * inside), Above(to, side * inside), At(from, side * inside), At(to, side * inside));
                AddFace(stripe, Vector3.up, Above(from, side * inside), Above(to, side * inside), Above(from, side * outside), Above(to, side * outside));
                AddFace(stripe, right, Above(from, side * outside), Above(to, side * outside), At(from, side * outside), At(to, side * outside));
                AddFace(Walls, right, At(from, side * outside), At(to, side * outside), Below(from, side * outside, isOpen), Below(to, side * outside, isOpen));
            }
            AddFace(Deck, Vector3.up, At(from, -outside), At(to, -outside), At(from, outside), At(to, outside));
            if (isOpen) AddFace(Walls, Vector3.down, Below(from, -outside, true), Below(to, -outside, true), Below(from, outside, true), Below(to, outside, true));
            // The end of the ramp, which the deck lies on.
            var before = (from + track.CentreLine.Count - 1) % track.CentreLine.Count;
            if (isOpen && !IsOpen(before)) AddEnd(from, track.ForwardAt(from));
            if (!isOpen && IsOpen(before)) AddEnd(from, -track.ForwardAt(from));

            void AddEnd(int point, Vector3 facing) =>
                AddFace(Walls, facing, Below(point, -outside, true), Below(point, outside, true), Below(point, -outside, false), Below(point, outside, false));
        }

        Vector3 At(int point, float beside) => track.PointBeside(point, beside);

        /// <summary>The top of the parapet, which grows out of the ground at the foot of the ramp.</summary>
        Vector3 Above(int point, float beside) => At(point, beside) + Vector3.up * (ParapetHeight * Mathf.Clamp01(track.RiseAt(point) / RiseWithFullParapet));

        /// <summary>The bottom of the deck or of the walls, which reach into the ground.</summary>
        Vector3 Below(int point, float beside, bool isOpen) =>
            At(point, beside) + Vector3.down * (isOpen ? DeckThickness : track.RiseAt(point) + DepthOfWalls);

        /// <param name="facing">Roughly where it can be seen from.</param>
        void AddFace(List<int> triangles, Vector3 facing, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var first = Vertices.Count;
            Vertices.AddRange(new[] { a, b, c, d });
            // At the foot of a ramp one side has no length.
            var normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(d - b, c - b);
            triangles.AddRange(Vector3.Dot(normal, facing) > 0f
                ? new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 }
                : new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }
    }
}
