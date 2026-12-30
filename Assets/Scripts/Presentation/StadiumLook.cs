using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the stadium: short grass mown in stripes, with lines on it and the area in front of each Goal painted in the colour
    /// and the pattern of its Team, boards all around, the Goals with their nets, and the stands for the Spectators with what is
    /// around them. The boards and the stands are high on the far side and low on the near one, where they would hide the field.
    /// Follows the size of its Arena in the editor.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Arena), typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class StadiumLook : MonoBehaviour, IStands
    {
        /// <summary>In the order of the materials of the renderer.</summary>
        enum Part
        {
            Grass, LightGrass, Lines, GrassOfStripes, GrassOfDots,
            Boards, BoardsOfStripes, BoardsOfDots, FirstBanner, SecondBanner, ThirdBanner,
            Frames, NetOfStripes, NetOfDots,
            Apron, Steps, Gangways, Walls, Land
        }

        static readonly Part[] Banners = { Part.FirstBanner, Part.SecondBanner, Part.ThirdBanner };

        // All in m. One lies above the other so that none flickers.
        const float DepthOfApron = 0.03f;
        const float HeightOfPaint = 0.012f;
        const float HeightOfLines = 0.02f;

        const int MownStripes = 12;
        const float WidthOfLines = 0.35f;
        const float RadiusOfCircle = 8f;
        const float RadiusOfSpot = 0.6f;
        const float RadiusOfGoalArea = 11f;
        const int CornersOfCircle = 48;

        const float HeightOfNearBoards = 0.5f;
        const float HeightOfFarBoards = 1.2f;
        const float WidthOfBoards = 0.6f;

        // Of the picture on them.
        const float LengthPerHeightOfBanner = 1024f / 192f;

        const float WidthOfPosts = 0.5f;
        const float WidthOfBars = 0.22f;

        // One repetition of the pictures, so that whole dots fit on the boards.
        const float SizeOfPattern = 1.2f;
        const float SizeOfNet = 2f;

        // Of the patterns that are painted on the grass.
        const float BetweenPaintedStripes = 4f;
        const float BetweenPaintedDots = 3.4f;
        const float RadiusOfPaintedDots = 1.05f;
        const int CornersOfDots = 20;

        // Of the stands. The first row of the near side is sunk into the ground.
        const float FromGoalToStands = 1.4f;
        const float FromBoardsToStands = 1.1f;
        const float RadiusOfStands = 12f;
        const int CountOfRows = 7;
        const float DepthOfRows = 0.95f;
        const float HeightOfFirstNearRow = -0.9f;
        const float RiseOfNearRows = 0.33f;
        const float HeightOfFirstFarRow = 0.7f;
        const float RiseOfFarRows = 0.62f;
        const float HeightOfParapet = 0.55f;
        const float WidthOfParapet = 0.2f;
        const float LengthOfSections = 12.8f;
        const float WidthOfGangways = 1.4f;
        const int PartsOfSection = 7;

        // From here on, as a share of the way from the near side to the far one, flags hide nothing.
        const float RoomForFlagsFrom = 0.3f;

        const float DepthOfLand = 1.6f;
        const float WidthOfLand = 170f;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> places = new List<Vector2>();
        List<int>[] triangles;
        Arena arena;
        IReadOnlyList<Vector3> shown;
        Mesh mesh;

        // From the middle to the lower edge of the first row.
        Vector2 HalfOfStands => new Vector2(arena.Size.x / 2f + arena.Goals.z + FromGoalToStands, arena.Size.y / 2f + WidthOfBoards + FromBoardsToStands);

        /// <summary>m once around the first row.</summary>
        float LengthOfStands => 4f * (HalfOfStands.x + HalfOfStands.y - 2f * RadiusOfStands) + 2f * Mathf.PI * RadiusOfStands;

        int Sections => Mathf.RoundToInt(LengthOfStands / LengthOfSections);

        /// <summary>Between the gangways.</summary>
        public IEnumerable<PartOfRow> Rows
        {
            get
            {
                // It may be asked for before it is enabled.
                if (!arena) arena = GetComponent<Arena>();
                for (var row = 0; row < CountOfRows; row++)
                    foreach (var (from, to, isGangway) in PartsOfStands())
                        if (!isGangway) yield return new PartOfRow(OnStep(from, row, 0.5f), OnStep(to, row, 0.5f), ShareOfWayToFarSide(StandsAt(from).edge) > RoomForFlagsFrom);
            }
        }

        void OnEnable()
        {
            arena = GetComponent<Arena>();
            Build();
        }

        void OnDisable() => Clear();

        void Update()
        {
            // It has another one as soon as its size has changed.
            if (shown != arena.Outline) Build();
        }

        void Build()
        {
            Clear();
            shown = arena.Outline;
            vertices.Clear();
            places.Clear();
            triangles = Enum.GetValues(typeof(Part)).Cast<Part>().Select(_ => new List<int>()).ToArray();
            AddField();
            AddBoards();
            for (var side = -1; side <= 1; side += 2) AddGoal(side);
            AddStands();
            var land = arena.Middle + Vector3.down * DepthOfLand;
            AddQuad(Part.Land, land + new Vector3(-1f, 0f, -1f) * WidthOfLand, land + new Vector3(-1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, 1f) * WidthOfLand, land + new Vector3(1f, 0f, -1f) * WidthOfLand);

            mesh = new Mesh { name = "Stadium", hideFlags = HideFlags.DontSave, subMeshCount = triangles.Length };
            mesh.SetVertices(vertices.Select(transform.InverseTransformPoint).ToArray());
            mesh.SetUVs(0, places);
            for (var i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>The grass and everything on it.</summary>
        void AddField()
        {
            var middle = arena.Middle;
            var (right, away) = (Vector3.right * arena.Size.x, Vector3.forward * arena.Size.y);
            for (var i = 0; i < MownStripes; i++)
            {
                var (from, to) = (right * (i / (float)MownStripes - 0.5f), right * ((i + 1f) / MownStripes - 0.5f));
                var stripe = ArenaEdge.CutOff(new[] { middle + from - away / 2f, middle + from + away / 2f, middle + to + away / 2f, middle + to - away / 2f }, shown);
                AddFlat(i % 2 == 0 ? Part.Grass : Part.LightGrass, stripe, 0f);
            }
            AddLine(middle - away / 2f, middle + away / 2f);
            AddArc(middle, RadiusOfCircle, 0f, 360f);
            for (var i = 0; i < CornersOfCircle; i++) AddTriangle(Part.Lines, middle + Vector3.up * HeightOfLines, OnCircle(i, RadiusOfSpot), OnCircle(i + 1, RadiusOfSpot));

            Vector3 OnCircle(int corner, float radius) => middle + Around(corner * 360f / CornersOfCircle) * radius + Vector3.up * HeightOfLines;
        }

        static Vector3 Around(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

        void AddArc(Vector3 middle, float radius, float from, float to)
        {
            for (var i = 0; i < CornersOfCircle; i++)
                AddLine(middle + Around(Mathf.Lerp(from, to, i / (float)CornersOfCircle)) * radius, middle + Around(Mathf.Lerp(from, to, (i + 1f) / CornersOfCircle)) * radius);
        }

        void AddLine(Vector3 from, Vector3 to)
        {
            var beside = Vector3.Cross(Vector3.up, (to - from).normalized) * (WidthOfLines / 2f);
            var up = Vector3.up * HeightOfLines;
            AddQuad(Part.Lines, from - beside + up, to - beside + up, to + beside + up, from + beside + up);
        }

        /// <summary>From the lower edge of the picture to the upper one, from 0 to 1.</summary>
        float ShareOfWayToFarSide(Vector3 place) => Mathf.InverseLerp(-arena.Size.y / 2f, arena.Size.y / 2f, place.z - arena.Middle.z);

        /// <summary>Around the field, with a gap for each Goal. Behind the Goals they show whose they are, and on the far side there are banners.</summary>
        void AddBoards()
        {
            var banner = 0;
            var metres = 0f;
            for (var i = 0; i < shown.Count; i++)
            {
                var (from, to) = (shown[i], shown[(i + 1) % shown.Count]);
                var isAtEnd = Mathf.Abs(from.x - to.x) < 0.01f && Vector3.Distance(from, to) > arena.Goals.x;
                var isLong = Vector3.Distance(from, to) > arena.Goals.x && !isAtEnd;
                var ofTeam = (from.x + to.x) / 2f < arena.Middle.x ? Part.BoardsOfStripes : Part.BoardsOfDots;
                if (isAtEnd)
                {
                    var goal = arena.MiddleOfGoal(ofTeam == Part.BoardsOfStripes ? -1 : 1);
                    var half = (to - from).normalized * (arena.Goals.x / 2f + WidthOfPosts);
                    AddBoard(ofTeam, ofTeam, from, goal - half, metres);
                    AddBoard(ofTeam, ofTeam, goal + half, to, metres);
                }
                else if (!isLong) AddBoard(ofTeam, ofTeam, from, to, metres);
                else if (ShareOfWayToFarSide(from) < 0.5f) AddBoard(Part.Boards, Part.Boards, from, to, metres);
                else
                {
                    var count = Mathf.RoundToInt(Vector3.Distance(from, to) / (HeightOfFarBoards * LengthPerHeightOfBanner));
                    for (var part = 0; part < count; part++)
                        AddBoard(Banners[banner++ % Banners.Length], Part.Boards, Vector3.Lerp(from, to, part / (float)count), Vector3.Lerp(from, to, (part + 1f) / count), metres);
                }
                metres += Vector3.Distance(from, to);
            }
        }

        /// <summary>Its front, its upper edge and its back.</summary>
        /// <param name="metres">How far it is to there along the edge, so that the pattern goes on.</param>
        void AddBoard(Part front, Part others, Vector3 from, Vector3 to, float metres)
        {
            var (upFrom, upTo) = (Vector3.up * HeightOfBoards(from), Vector3.up * HeightOfBoards(to));
            var (outFrom, outTo) = (ArenaEdge.WayOut(arena, from) * WidthOfBoards, ArenaEdge.WayOut(arena, to) * WidthOfBoards);
            var end = metres + Vector3.Distance(from, to);
            if (Banners.Contains(front)) AddQuad(front, from, from + upFrom, to + upTo, to, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            else AddWall(front, from, from + upFrom, to + upTo, to, metres, end);
            AddWall(others, from + upFrom, from + upFrom + outFrom, to + upTo + outTo, to + upTo, metres, end);
            AddWall(others, from + upFrom + outFrom, from + outFrom + Vector3.down * DepthOfApron, to + outTo + Vector3.down * DepthOfApron, to + upTo + outTo, metres, end);

            float HeightOfBoards(Vector3 place) => Mathf.Lerp(HeightOfNearBoards, HeightOfFarBoards, ShareOfWayToFarSide(place));
        }

        /// <summary>With a pattern that goes on along the way.</summary>
        /// <param name="from">m along the way where a and b are.</param>
        /// <param name="to">m along the way where c and d are.</param>
        void AddWall(Part part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float from, float to) =>
            AddQuad(part, a, b, c, d, new Vector2(from, 0f) / SizeOfPattern, new Vector2(from, Vector3.Distance(a, b)) / SizeOfPattern, new Vector2(to, Vector3.Distance(d, c)) / SizeOfPattern, new Vector2(to, 0f) / SizeOfPattern);

        void AddGoal(int side)
        {
            var isOfStripes = side < 0;
            var (net, posts) = isOfStripes ? (Part.NetOfStripes, Part.BoardsOfStripes) : (Part.NetOfDots, Part.BoardsOfDots);
            var middle = arena.MiddleOfGoal(side);
            var (half, back, up) = (Vector3.forward * (arena.Goals.x / 2f), Vector3.right * (side * arena.Goals.z), Vector3.up * arena.Goals.y);

            // The ground, from one post around the back to the other and in a half circle in front of it.
            var inside = isOfStripes ? new[] { middle - half, middle - half + back, middle + half + back, middle + half } : new[] { middle + half, middle + half + back, middle - half + back, middle - half };
            AddFlat(Part.Grass, inside, 0f);
            var first = side < 0 ? 0f : 180f;
            var inFront = Enumerable.Range(0, CornersOfCircle + 1).Select(i => middle + Around(first + 180f * i / CornersOfCircle) * RadiusOfGoalArea).ToArray();
            foreach (var area in new[] { inside, inFront })
            {
                if (isOfStripes) PaintStripes(area);
                else PaintDots(area);
            }
            AddArc(middle, RadiusOfGoalArea, first, first + 180f);
            AddLine(middle - half, middle + half);

            // The frame, thick in front and thin behind.
            var beside = Vector3.forward * (WidthOfPosts / 2f);
            foreach (var post in new[] { middle - half - beside, middle + half + beside }) AddBeam(posts, post, post + up, WidthOfPosts);
            AddBeam(posts, middle - half - 2f * beside + up + Vector3.up * (WidthOfPosts / 2f), middle + half + 2f * beside + up + Vector3.up * (WidthOfPosts / 2f), WidthOfPosts);
            foreach (var corner in new[] { middle - half, middle + half })
            {
                AddBeam(Part.Frames, corner + back, corner + back + up, WidthOfBars);
                AddBeam(Part.Frames, corner + up, corner + back + up, WidthOfBars);
                AddBeam(Part.Frames, corner, corner + back, WidthOfBars);
            }
            AddBeam(Part.Frames, middle - half + back + up, middle + half + back + up, WidthOfBars);
            AddBeam(Part.Frames, middle - half + back, middle + half + back, WidthOfBars);

            // The net, which is seen from both sides.
            var (wide, deep, high) = (arena.Goals.x / SizeOfNet, arena.Goals.z / SizeOfNet, arena.Goals.y / SizeOfNet);
            AddNet(middle - half + up, middle - half + back + up, middle + half + back + up, middle + half + up, deep, wide);
            AddNet(middle - half + back, middle - half + back + up, middle + half + back + up, middle + half + back, high, wide);
            AddNet(middle - half, middle - half + up, middle - half + back + up, middle - half + back, high, deep);
            AddNet(middle + half, middle + half + up, middle + half + back + up, middle + half + back, high, deep);

            void AddNet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float fromAToB, float fromAToD) =>
                AddQuad(net, a, b, c, d, Vector2.zero, new Vector2(0f, fromAToB), new Vector2(fromAToD, fromAToB), new Vector2(fromAToD, 0f));
        }

        /// <summary>Slanting ones on the grass.</summary>
        /// <param name="area">Clockwise as seen from above, and so for all below.</param>
        void PaintStripes(IReadOnlyList<Vector3> area)
        {
            const float Long = 60f;
            var goal = arena.MiddleOfGoal(-1);
            var (along, across) = (new Vector3(1f, 0f, 1f).normalized * Long, new Vector3(1f, 0f, -1f).normalized);
            for (var i = -10; i <= 10; i++)
            {
                var (from, to) = (goal + across * ((i - 0.25f) * BetweenPaintedStripes), goal + across * ((i + 0.25f) * BetweenPaintedStripes));
                AddFlat(Part.GrassOfStripes, ArenaEdge.CutOff(new[] { from - along, from + along, to + along, to - along }, area), HeightOfPaint);
            }
        }

        /// <summary>Each row between those of the last one.</summary>
        void PaintDots(IReadOnlyList<Vector3> area)
        {
            var goal = arena.MiddleOfGoal(1);
            for (var x = -8; x <= 8; x++)
                for (var z = -8; z <= 8; z++)
                {
                    if ((x + z) % 2 != 0) continue;
                    var dot = goal + new Vector3(x + 0.5f, 0f, z) * (BetweenPaintedDots / 2f);
                    AddFlat(Part.GrassOfDots, ArenaEdge.CutOff(Enumerable.Range(0, CornersOfDots).Select(i => dot + Around(360f * i / CornersOfDots) * RadiusOfPaintedDots).ToArray(), area), HeightOfPaint);
                }
        }

        /// <summary>On the ground.</summary>
        void AddFlat(Part part, IReadOnlyList<Vector3> area, float height)
        {
            var up = Vector3.up * height;
            for (var i = 2; i < area.Count; i++) AddTriangle(part, area[0] + up, area[i - 1] + up, area[i] + up);
        }

        /// <summary>A square one from one place to another.</summary>
        void AddBeam(Part part, Vector3 from, Vector3 to, float width)
        {
            var along = Quaternion.LookRotation(to - from, Mathf.Abs((to - from).normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            var length = Vector3.Distance(from, to) / SizeOfPattern;
            for (var side = 0; side < 4; side++)
            {
                var turned = along * Quaternion.Euler(0f, 0f, 90f * side);
                var (out1, beside) = (turned * Vector3.up * (width / 2f), turned * Vector3.right * (width / 2f));
                AddQuad(part, from + out1 - beside, to + out1 - beside, to + out1 + beside, from + out1 + beside, Vector2.zero, new Vector2(length, 0f), new Vector2(length, width / SizeOfPattern), new Vector2(0f, width / SizeOfPattern));
            }
            foreach (var (end, way) in new[] { (from, -1f), (to, 1f) })
            {
                var (up, right) = (along * Vector3.up * (width / 2f), along * Vector3.right * (width / 2f * way));
                AddQuad(part, end - right - up, end - right + up, end + right + up, end + right - up);
            }
        }

        /// <summary>A place at the lower edge of the first row and the way out there.</summary>
        /// <param name="metres">Along it, clockwise from the left end of the far side.</param>
        (Vector3 edge, Vector3 wayOut) StandsAt(float metres)
        {
            metres = Mathf.Repeat(metres, LengthOfStands);
            var (half, arc) = (HalfOfStands, RadiusOfStands * Mathf.PI / 2f);
            for (var side = 0; ; side = (side + 1) % 4)
            {
                var turned = Quaternion.Euler(0f, 90f * side, 0f);
                var (straight, distance) = side % 2 == 0 ? (half.x - RadiusOfStands, half.y) : (half.y - RadiusOfStands, half.x);
                if (metres < 2f * straight) return (arena.Middle + turned * new Vector3(metres - straight, 0f, distance), turned * Vector3.forward);
                metres -= 2f * straight;
                if (metres < arc)
                {
                    var wayOut = turned * Around(metres / RadiusOfStands * Mathf.Rad2Deg);
                    return (arena.Middle + turned * new Vector3(straight, 0f, distance - RadiusOfStands) + wayOut * RadiusOfStands, wayOut);
                }
                metres -= arc;
            }
        }

        /// <summary>From where to where each part of the stands reaches, in m along their lower edge.</summary>
        IEnumerable<(float from, float to, bool isGangway)> PartsOfStands()
        {
            var length = LengthOfStands / Sections;
            for (var section = 0; section < Sections; section++)
            {
                // Half of a gangway is at either end, so that none is in the middle of a corner.
                var from = section * length;
                yield return (from, from + WidthOfGangways, true);
                var part = (length - WidthOfGangways) / PartsOfSection;
                for (var i = 0; i < PartsOfSection; i++) yield return (from + WidthOfGangways + i * part, from + WidthOfGangways + (i + 1) * part, false);
            }
        }

        /// <summary>A place on the step of a row.</summary>
        /// <param name="share">0 at its front, 1 at its back.</param>
        Vector3 OnStep(float metres, int row, float share)
        {
            var (edge, wayOut) = StandsAt(metres);
            return edge + wayOut * ((row + share) * DepthOfRows) + Vector3.up * HeightOfRow(edge, row);
        }

        float HeightOfRow(Vector3 edge, int row)
        {
            var far = Mathf.SmoothStep(0f, 1f, ShareOfWayToFarSide(edge));
            return Mathf.Lerp(HeightOfFirstNearRow + row * RiseOfNearRows, HeightOfFirstFarRow + row * RiseOfFarRows, far);
        }

        /// <summary>The apron around the field, the steps, a parapet in front of them in the pattern of the closer Team, and the wall behind.</summary>
        void AddStands()
        {
            var below = Vector3.down * DepthOfApron;
            foreach (var (from, to, isGangway) in PartsOfStands())
            {
                var (edgeFrom, edgeTo) = (StandsAt(from), StandsAt(to));
                AddTriangle(Part.Apron, arena.Middle + below, edgeFrom.edge + below, edgeTo.edge + below);

                // On the near side it leads down behind the apron instead of up.
                var ofTeam = edgeFrom.edge.x + edgeTo.edge.x < 2f * arena.Middle.x ? Part.BoardsOfStripes : Part.BoardsOfDots;
                var (topFrom, topTo) = (TopOfParapet(edgeFrom.edge), TopOfParapet(edgeTo.edge));
                var (behindFrom, behindTo) = (edgeFrom.wayOut * WidthOfParapet, edgeTo.wayOut * WidthOfParapet);
                AddWall(ofTeam, edgeFrom.edge + below, edgeFrom.edge + topFrom, edgeTo.edge + topTo, edgeTo.edge + below, from, to);
                AddWall(ofTeam, edgeFrom.edge + topFrom, edgeFrom.edge + topFrom + behindFrom, edgeTo.edge + topTo + behindTo, edgeTo.edge + topTo, from, to);
                AddQuad(Part.Walls, edgeFrom.edge + topFrom + behindFrom, edgeFrom.edge + behindFrom + Vector3.down * DepthOfLand, edgeTo.edge + behindTo + Vector3.down * DepthOfLand, edgeTo.edge + topTo + behindTo);

                for (var row = 0; row < CountOfRows; row++)
                {
                    var step = isGangway ? Part.Gangways : Part.Steps;
                    AddQuad(step, OnStep(from, row, 0f), OnStep(from, row, 1f), OnStep(to, row, 1f), OnStep(to, row, 0f));
                    if (row > 0) AddQuad(step, OnStep(from, row - 1, 1f), OnStep(from, row, 0f), OnStep(to, row, 0f), OnStep(to, row - 1, 1f));
                }

                // So high that nobody falls down, and with its back to the outside.
                var (last, lastTo) = (OnStep(from, CountOfRows - 1, 1f), OnStep(to, CountOfRows - 1, 1f));
                var (up, thickFrom, thickTo) = (Vector3.up * HeightOfParapet, edgeFrom.wayOut * WidthOfBoards, edgeTo.wayOut * WidthOfBoards);
                AddWall(Part.Walls, last, last + up, lastTo + up, lastTo, from, to);
                AddWall(Part.Boards, last + up, last + up + thickFrom, lastTo + up + thickTo, lastTo + up, from, to);
                AddQuad(Part.Walls, last + up + thickFrom, OnLand(last + thickFrom), OnLand(lastTo + thickTo), lastTo + up + thickTo);
            }

            Vector3 TopOfParapet(Vector3 edge) => Vector3.up * Mathf.Max(HeightOfNearBoards / 2f, HeightOfRow(edge, 0) + HeightOfParapet);

            Vector3 OnLand(Vector3 place) => new Vector3(place.x, arena.Middle.y - DepthOfLand, place.z);
        }

        /// <summary>Clockwise as seen from where it can be seen.</summary>
        void AddQuad(Part part, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => AddQuad(part, a, b, c, d, default, default, default, default);

        /// <param name="onA">Where a corner is on the picture or the pattern.</param>
        void AddQuad(Part part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 onA, Vector2 onB, Vector2 onC, Vector2 onD)
        {
            AddTriangle(part, a, b, c, onA, onB, onC);
            AddTriangle(part, a, c, d, onA, onC, onD);
        }

        void AddTriangle(Part part, Vector3 a, Vector3 b, Vector3 c, Vector2 onA = default, Vector2 onB = default, Vector2 onC = default)
        {
            foreach (var (corner, on) in new[] { (a, onA), (b, onB), (c, onC) })
            {
                triangles[(int)part].Add(vertices.Count);
                vertices.Add(corner);
                places.Add(on);
            }
        }

        void Clear()
        {
            shown = null;
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
