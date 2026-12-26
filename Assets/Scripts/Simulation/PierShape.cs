using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Simulation
{
    /// <summary>The planks, posts and railings of all Piers of a Track. The edges painted on them belong to the road.</summary>
    public sealed class PierShape : TrackShape
    {
        const float RailingWidth = 0.3f;
        const float RailingHeight = 1f;
        const float RailThickness = 0.16f;
        const int PlanksPerMetre = 2;
        const float GapBetweenPlanks = 0.07f;
        const float PlanksAboveRoad = 0.03f;
        const float DeckThickness = 0.35f;
        const int MetresBetweenPosts = 4;
        const float PostWidth = 0.34f;
        const float PostAboveRailing = 0.2f;

        // m
        const float PostBelowGround = 1f;

        readonly Track track;
        readonly List<int> barriers = new List<int>();

        /// <summary>Corners of triangles, for the planks in one shade and for those in the other.</summary>
        public readonly List<int>[] Planks = { new List<int>(), new List<int>() };

        /// <summary>Corners of triangles. Posts, railings, and the beams that show between the planks.</summary>
        public readonly List<int> Timber = new List<int>();

        /// <summary>Without gaps, unlike what can be seen, so that nobody gets caught in the railings or beneath the deck.</summary>
        public override IEnumerable<int> Solid => barriers;

        public PierShape(Track track)
        {
            this.track = track;
            var count = track.CentreLine.Count;
            for (var i = 0; i < count; i++)
            {
                if (!track.IsPier(i)) continue;
                var isFirst = !track.IsPier((i + count - 1) % count);
                var isLast = !track.IsPier((i + 1) % count);
                AddDeck(i);
                AddBarriers(i, isFirst, isLast);
                AddRailings(i);
                if (i % MetresBetweenPosts == 0 || isFirst) AddPosts(i);
                if (isLast) AddPosts((i + 1) % count);
            }
        }

        float Edge => track.RoadWidth / 2f;

        void AddDeck(int point)
        {
            AddFace(Timber, Vector3.up, On(point, 0f, -Edge), On(point, 1f, -Edge), On(point, 0f, Edge), On(point, 1f, Edge));
            for (var i = 0; i < PlanksPerMetre; i++)
            {
                var from = (i + GapBetweenPlanks) / PlanksPerMetre;
                var to = (i + 1f) / PlanksPerMetre;
                // Irregular, as if somebody had laid them as they came.
                var shade = Planks[(point * 7 + i * 3) % 5 % 2];
                AddFace(shade, Vector3.up, On(point, from, -Edge, PlanksAboveRoad), On(point, to, -Edge, PlanksAboveRoad), On(point, from, Edge, PlanksAboveRoad), On(point, to, Edge, PlanksAboveRoad));
            }
        }

        void AddBarriers(int point, bool isFirst, bool isLast)
        {
            var outside = Edge + RailingWidth;
            foreach (var side in new[] { -1f, 1f })
            {
                var right = track.RightAt(point) * side;
                Vector3 Inside(float share, float height) => On(point, share, side * Edge, height);
                Vector3 Outside(float share, float height) => On(point, share, side * outside, height);
                AddFace(barriers, -right, Inside(0f, RailingHeight), Inside(1f, RailingHeight), Inside(0f, 0f), Inside(1f, 0f));
                AddFace(barriers, Vector3.up, Inside(0f, RailingHeight), Inside(1f, RailingHeight), Outside(0f, RailingHeight), Outside(1f, RailingHeight));
                AddFace(barriers, right, Outside(0f, RailingHeight), Outside(1f, RailingHeight), Outside(0f, -DepthOfWalls), Outside(1f, -DepthOfWalls));
                if (isFirst) AddFace(barriers, -track.ForwardAt(point), Inside(0f, RailingHeight), Outside(0f, RailingHeight), Inside(0f, -DepthOfWalls), Outside(0f, -DepthOfWalls));
                if (isLast) AddFace(barriers, track.ForwardAt(point), Inside(1f, RailingHeight), Outside(1f, RailingHeight), Inside(1f, -DepthOfWalls), Outside(1f, -DepthOfWalls));
            }
        }

        void AddRailings(int point)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                AddBeam(point, side, RailingHeight - RailThickness, RailingHeight, RailingWidth);
                AddBeam(point, side, RailingHeight / 2f - RailThickness, RailingHeight / 2f, RailThickness);
                AddBeam(point, side, -DeckThickness, PlanksAboveRoad, RailingWidth);
            }
        }

        /// <summary>One metre of it along an edge.</summary>
        void AddBeam(int point, float side, float bottom, float top, float width)
        {
            var right = track.RightAt(point) * side;
            Vector3 Corner(float share, bool isOutside, float height) => On(point, share, side * (isOutside ? Edge + width : Edge), height);
            AddFace(Timber, Vector3.up, Corner(0f, false, top), Corner(1f, false, top), Corner(0f, true, top), Corner(1f, true, top));
            AddFace(Timber, -right, Corner(0f, false, top), Corner(1f, false, top), Corner(0f, false, bottom), Corner(1f, false, bottom));
            AddFace(Timber, right, Corner(0f, true, top), Corner(1f, true, top), Corner(0f, true, bottom), Corner(1f, true, bottom));
        }

        void AddPosts(int point)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var middle = track.PointBeside(point, side * (Edge + RailingWidth / 2f));
                var across = track.RightAt(point) * PostWidth / 2f;
                var along = track.ForwardAt(point) * PostWidth / 2f;
                var top = middle + Vector3.up * (RailingHeight + PostAboveRailing);
                var foot = middle + Vector3.down * (middle.y - track.LandHeightAt(middle) + PostBelowGround);
                foreach (var (face, edge) in new[] { (across, along), (-across, along), (along, across), (-along, across) })
                    AddFace(Timber, face, top + face - edge, top + face + edge, foot + face - edge, foot + face + edge);
                AddFace(Timber, Vector3.up, top - across - along, top - across + along, top + across - along, top + across + along);
            }
        }

        /// <param name="share">0 at the point, 1 at the next one.</param>
        Vector3 On(int point, float share, float beside, float height = 0f) =>
            Vector3.Lerp(track.PointBeside(point, beside), track.PointBeside((point + 1) % track.CentreLine.Count, beside), share) + Vector3.up * height;
    }
}
