using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets the tyres leave rubber on the road where a Vehicle drifts, and ruts wherever it drives on soft ground beside the
    /// road. An unpaved road is scraped open instead. An Arena is like the land around a road. The marks stay until so many new ones were made that the oldest have to go, which fade out before.
    /// </summary>
    [RequireComponent(typeof(Venue))]
    public sealed class TyreMarks : MonoBehaviour
    {
        const int MostPieces = 12000;
        const float LengthOfPiece = 0.45f;
        const float Width = 0.34f;
        const float WidthOfFurrows = 0.62f;
        const float HeightAboveGround = 0.08f;

        // m/s that a wheel slides to the side.
        const float SlideToMark = 2.5f;
        const float SlideForDarkest = 7f;
        const float SpeedForRuts = 0.5f;
        const float LeastStrength = 0.35f;
        const float StrengthOfRuts = 0.75f;

        // Farther than any Vehicle drives in a frame, so it was put somewhere else.
        const float LongestPiece = 3f;
        const float SecondsBetweenSearches = 0.5f;
        const int Wheels = 4;

        static readonly int OldestId = Shader.PropertyToID("_Oldest");

        [SerializeField, Tooltip("Colours what is below")] Material material;
        [SerializeField, Tooltip("The land around the road, or the ground of an Arena, is paved, so that no ruts are left there")] bool isLandPaved;
        [SerializeField, Tooltip("Ruts are furrows with a bank on either side, which takes a material that shows them")] bool hasFurrows;

        readonly List<Trail> trails = new List<Trail>();
        readonly Corner[] corners = new Corner[MostPieces * 4];
        Venue venue;
        // None in an Arena.
        Track track;
        GameObject surface;
        Mesh mesh;
        MaterialPropertyBlock properties;
        int made;
        int shown;
        float secondsToSearch;

        /// <summary>How many pieces lie on the ground.</summary>
        public int Count => Mathf.Min(made, MostPieces);

        void Awake()
        {
            venue = GetComponent<Venue>();
            track = venue as Track;
            properties = new MaterialPropertyBlock();
            mesh = new Mesh { name = "Tyre Marks", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 1));
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            var triangles = new int[MostPieces * 6];
            for (var i = 0; i < MostPieces; i++)
            {
                var first = i * 4;
                var from = i * 6;
                triangles[from] = first;
                triangles[from + 1] = triangles[from + 4] = first + 2;
                triangles[from + 2] = triangles[from + 3] = first + 1;
                triangles[from + 5] = first + 3;
            }
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetTriangles(triangles, 0, calculateBounds: false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);

            surface = new GameObject("Tyre Marks");
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = surface.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            Destroy(surface);
            Destroy(mesh);
        }

        void LateUpdate()
        {
            secondsToSearch -= Time.deltaTime;
            if (secondsToSearch <= 0f) FindVehicles();
            foreach (var trail in trails)
                if (trail.Vehicle && trail.Vehicle.gameObject.activeInHierarchy) Draw(trail);
            Show();
        }

        /// <summary>Vehicles join and leave at any time.</summary>
        void FindVehicles()
        {
            secondsToSearch = SecondsBetweenSearches;
            trails.RemoveAll(trail => !trail.Vehicle);
            foreach (var vehicle in FindObjectsByType<Vehicle>())
            {
                if (trails.Exists(trail => trail.Vehicle == vehicle)) continue;
                for (var i = 0; i < Wheels; i++) trails.Add(new Trail { Vehicle = vehicle, Body = vehicle.GetComponent<Rigidbody>(), Wheel = i });
            }
        }

        void Draw(Trail trail)
        {
            var place = trail.Vehicle.transform.TransformPoint(trail.Vehicle.WheelContactPoint(trail.Wheel));
            var isSoft = !isLandPaved && (!track || track.IsBesideRoad(place));
            var isRut = isSoft || track && track.IsUnpaved && !track.IsPlanked(track.NearestPoint(place));
            var strength = trail.Vehicle.IsGrounded ? StrengthAt(trail, place, isSoft) : 0f;
            var step = place - trail.Last;
            if (strength <= 0f || trail.IsRut != isRut || step.magnitude > LongestPiece) trail.IsDrawing = false;
            if (strength <= 0f) return;
            if (trail.IsDrawing && step.magnitude < LengthOfPiece) return;

            var up = trail.Vehicle.transform.up;
            var along = trail.IsDrawing ? step : trail.Body.GetPointVelocity(place);
            var side = Vector3.Cross(up, along).normalized * ((isRut && hasFurrows ? WidthOfFurrows : Width) * trail.Vehicle.Size / 2f);
            var end = new Edge { Left = place - side + up * HeightAboveGround, Right = place + side + up * HeightAboveGround, Strength = strength, Along = trail.IsDrawing ? trail.End.Along + step.magnitude : 0f };
            if (trail.IsDrawing) Add(trail.End, end, isRut);
            trail.End = end;
            trail.Last = place;
            trail.IsRut = isRut;
            trail.IsDrawing = true;
        }

        /// <returns>0 for no mark at all.</returns>
        float StrengthAt(Trail trail, Vector3 place, bool isSoft)
        {
            var velocity = trail.Body.GetPointVelocity(place);
            if (isSoft) return velocity.magnitude > SpeedForRuts ? StrengthOfRuts : 0f;
            var slide = Mathf.Abs(Vector3.Dot(velocity, trail.Vehicle.transform.right));
            if (slide < SlideToMark || venue.IsWet(place)) return 0f;
            return Mathf.Lerp(LeastStrength, 1f, Mathf.InverseLerp(SlideToMark, SlideForDarkest, slide));
        }

        void Add(Edge from, Edge to, bool isRut)
        {
            var first = made % MostPieces * 4;
            corners[first] = CornerOf(from, from.Left, 0f, isRut);
            corners[first + 1] = CornerOf(from, from.Right, 1f, isRut);
            corners[first + 2] = CornerOf(to, to.Left, 0f, isRut);
            corners[first + 3] = CornerOf(to, to.Right, 1f, isRut);
            made++;
        }

        Corner CornerOf(Edge edge, Vector3 place, float across, bool isRut) =>
            new Corner { Place = place, Across = across, Strength = edge.Strength, Rut = isRut ? 1f : 0f, Number = made, Along = edge.Along };

        /// <summary>Hands over only what is new.</summary>
        void Show()
        {
            while (shown < made)
            {
                var first = shown % MostPieces;
                var count = Mathf.Min(made - shown, MostPieces - first);
                mesh.SetVertexBufferData(corners, first * 4, first * 4, count * 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                shown += count;
            }
            properties.SetFloat(OldestId, made - MostPieces);
            surface.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }

        /// <summary>What one wheel draws.</summary>
        sealed class Trail
        {
            public Vehicle Vehicle;
            public Rigidbody Body;
            public int Wheel;
            public bool IsDrawing;
            public bool IsRut;
            public Vector3 Last;
            public Edge End;
        }

        struct Edge
        {
            public Vector3 Left, Right;
            public float Strength;

            /// <summary>m since the mark began.</summary>
            public float Along;
        }

        /// <summary>As the shader reads it.</summary>
        struct Corner
        {
            public Vector3 Place;
            public float Across, Strength, Rut, Number, Along;
        }
    }
}
