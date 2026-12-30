using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// The people on the steps around the bumper car rink. Those close to a Bump cheer, and all of them at a Crash. They are a
    /// single mesh that the shader moves, and each PC has its own, because they are only for the eye.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Spectators : MonoBehaviour
    {
        // As many at a time, as the shader knows too.
        const int MostCheers = 4;

        // m
        const float FirstRow = 1.25f;
        const float SecondRow = 2.3f;
        const float BetweenNeighbours = 0.82f;
        const float MostAstray = 0.16f;

        const float ShareOfGaps = 0.1f;
        const float ShareOfChildren = 0.2f;
        const float ShareWithBalloon = 0.07f;
        const float ShareWithHat = 0.25f;

        // m around a Bump, and how much they cheer there. All cheer at a Crash.
        const float MetresAroundBump = 16f;
        const float CheerAtBump = 0.55f;
        const float SecondsAtBump = 1.3f;
        const float SecondsAtCrash = 3f;

        // Bumps come too often to hear them at each of them.
        const float SecondsBetweenCheers = 1.6f;

        static readonly int CheersId = Shader.PropertyToID("_Cheers");

        static readonly Color32[] Clothes =
        {
            new Color32(222, 62, 58, 255), new Color32(245, 180, 40, 255), new Color32(60, 130, 215, 255), new Color32(75, 175, 95, 255), new Color32(240, 240, 235, 255),
            new Color32(235, 120, 165, 255), new Color32(130, 85, 180, 255), new Color32(65, 185, 190, 255), new Color32(245, 135, 50, 255)
        };

        static readonly Color32[] Trousers = { new Color32(48, 62, 98, 255), new Color32(70, 66, 70, 255), new Color32(120, 100, 78, 255), new Color32(86, 110, 146, 255) };
        static readonly Color32[] Skin = { new Color32(245, 205, 175, 255), new Color32(228, 178, 140, 255), new Color32(176, 122, 84, 255), new Color32(112, 74, 52, 255) };
        static readonly Color32[] Hair = { new Color32(50, 36, 28, 255), new Color32(110, 70, 40, 255), new Color32(222, 180, 95, 255), new Color32(165, 75, 35, 255), new Color32(185, 185, 185, 255) };

        [SerializeField] Arena arena;
        [SerializeField, Tooltip("What they watch")] Contest race;

        readonly Cheer[] cheers = new Cheer[MostCheers];
        readonly Vector4[] forShader = new Vector4[MostCheers];
        readonly Dictionary<Vehicle, (int bumps, bool isDriverOut)> seen = new Dictionary<Vehicle, (int, bool)>();
        readonly List<Vector3> places = new List<Vector3>();
        IReadOnlyList<Vector3> outline;
        MaterialPropertyBlock properties;
        Loudspeaker loudspeaker;
        Mesh mesh;
        float nextCheerFrom;

        /// <summary>Where each of them stands.</summary>
        public IReadOnlyList<Vector3> Places => places;

        /// <summary>How much those cheer who cheer the most, from 0 to 1.</summary>
        public float Cheering => cheers.Max(cheer => cheer.Now);

        void OnEnable()
        {
            properties = new MaterialPropertyBlock();
            loudspeaker = FindAnyObjectByType<Loudspeaker>();
            Build();
        }

        void OnDisable() => Clear();

        void LateUpdate()
        {
            // It has another one as soon as its size has changed.
            if (outline != arena.Outline) Build();
            if (!Application.isPlaying) return;
            foreach (var vehicle in race.Standings)
                if (vehicle) Watch(vehicle);
            for (var i = 0; i < cheers.Length; i++) forShader[i] = new Vector4(cheers[i].Place.x, cheers[i].Place.z, cheers[i].Metres, cheers[i].Now);
            properties.SetVectorArray(CheersId, forShader);
            GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }

        /// <summary>Compares it with the last frame, because a network game repeats steps to correct a prediction.</summary>
        void Watch(Vehicle vehicle)
        {
            var now = (bumps: vehicle.GetComponent<BumpCounter>().BumpsSeenHere, isDriverOut: vehicle.GetComponent<Ejection>().State.IsDriverOut);
            // What has happened before is over.
            var before = seen.TryGetValue(vehicle, out var known) ? known : now;
            seen[vehicle] = now;
            var place = vehicle.transform.position;
            if (now.isDriverOut && !before.isDriverOut)
            {
                Begin(new Cheer(place, arena.Size.magnitude * 2f, 1f, SecondsAtCrash));
                Shout(Sound.LoudCheer);
            }
            else if (now.bumps > before.bumps)
            {
                Begin(new Cheer(place, MetresAroundBump, CheerAtBump, SecondsAtBump));
                if (Time.time >= nextCheerFrom) Shout(Sound.Cheer);
            }
        }

        /// <summary>In place of the one that is over, or the weakest.</summary>
        void Begin(Cheer cheer)
        {
            var weakest = 0;
            for (var i = 1; i < cheers.Length; i++)
                if (cheers[i].Now < cheers[weakest].Now) weakest = i;
            cheers[weakest] = cheer;
        }

        void Shout(Sound sound)
        {
            nextCheerFrom = Time.time + SecondsBetweenCheers;
            if (loudspeaker) loudspeaker.Play(sound);
        }

        void Build()
        {
            Clear();
            outline = arena.Outline;
            var builder = new Builder();
            // Always the same people. That of Unity decides about the Race.
            var random = new System.Random(51);
            foreach (var (metresOut, height) in new[] { (FirstRow, RinkLook.HeightOfFirstStep), (SecondRow, RinkLook.HeightOfSecondStep) })
            {
                var row = outline.Select(edge => edge + RinkLook.WayOut(arena, edge) * metresOut + Vector3.up * height).ToArray();
                for (var i = 0; i < row.Length; i++)
                {
                    var (from, to) = (row[i], row[(i + 1) % row.Length]);
                    var count = Mathf.RoundToInt(Vector3.Distance(from, to) / BetweenNeighbours);
                    var wayIn = Vector3.Cross(Vector3.up, to - from).normalized;
                    for (var person = 0; person < count; person++)
                        if (Next() >= ShareOfGaps) AddPerson(Vector3.Lerp(from, to, (person + 0.5f) / count) + new Vector3(Astray(), 0f, Astray()), wayIn);
                }
            }
            mesh = builder.ToMesh();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            float Next() => (float)random.NextDouble();
            float Astray() => (Next() - 0.5f) * 2f * MostAstray;
            Color32 OneOf(Color32[] colours) => colours[random.Next(colours.Length)];

            void AddPerson(Vector3 place, Vector3 wayIn)
            {
                places.Add(place);
                var facing = Mathf.Atan2(wayIn.x, wayIn.z) + (Next() - 0.5f) * 0.7f;
                var size = Next() < ShareOfChildren ? Mathf.Lerp(0.62f, 0.75f, Next()) : Mathf.Lerp(0.93f, 1.1f, Next());
                builder.Begin(place, facing, Next() * 100f, size);
                var (top, skin) = (OneOf(Clothes), OneOf(Skin));
                builder.AddBody(top, OneOf(Trousers), skin, Next() < ShareWithHat ? OneOf(Clothes) : OneOf(Hair));
                var hasBalloon = Next() < ShareWithBalloon;
                builder.AddArm(-1f, top, skin);
                builder.AddArm(1f, top, skin);
                if (hasBalloon) builder.AddBalloon(OneOf(Clothes));
            }
        }

        void Clear()
        {
            outline = null;
            places.Clear();
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        /// <summary>Lasts for a while and dies down.</summary>
        readonly struct Cheer
        {
            public readonly Vector3 Place;

            /// <summary>So far around it they cheer.</summary>
            public readonly float Metres;

            readonly float most;
            readonly float seconds;
            readonly float until;

            public Cheer(Vector3 place, float metres, float most, float seconds) =>
                (Place, Metres, this.most, this.seconds, until) = (place, metres, most, seconds, Time.time + seconds);

            /// <summary>From 0 to 1.</summary>
            public float Now => seconds > 0f ? most * Mathf.SmoothStep(0f, 1f, (until - Time.time) / seconds * 2f) : 0f;
        }

        /// <summary>
        /// Puts the people together. Each corner says where it is in its person, who stands at the origin and looks along the
        /// z axis, and where that person is, so that the shader can move them.
        /// </summary>
        sealed class Builder
        {
            const float HeightOfShoulders = 1.3f;
            const float HeightOfBalloon = 2.75f;

            readonly List<Vector3> corners = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Color32> colours = new List<Color32>();
            readonly List<Vector4> people = new List<Vector4>();
            readonly List<Vector4> parts = new List<Vector4>();
            readonly List<int> triangles = new List<int>();
            Vector4 person;
            float mood;
            float size;

            /// <param name="mood">Lets each of them move on their own.</param>
            public void Begin(Vector3 place, float facing, float mood, float size)
            {
                person = new Vector4(place.x, place.y, place.z, facing);
                (this.mood, this.size) = (mood, size);
            }

            public void AddBody(Color32 top, Color32 trousers, Color32 skin, Color32 onHead)
            {
                AddBox(new Vector3(0f, 0.36f, 0f), new Vector3(0.36f, 0.72f, 0.22f), 1f, trousers, 0f);
                AddBox(new Vector3(0f, 1.03f, 0f), new Vector3(0.38f, 0.66f, 0.25f), 1.25f, top, 0f);
                AddBall(new Vector3(0f, 1.6f, 0f), 0.2f, skin, around: 6, up: 3);
                AddBall(new Vector3(0f, 1.66f, -0.035f), 0.215f, onHead, around: 6, up: 3);
            }

            /// <param name="side">1 is the right one and -1 the left one.</param>
            public void AddArm(float side, Color32 sleeve, Color32 skin)
            {
                AddBox(new Vector3(side * 0.29f, HeightOfShoulders - 0.17f, 0f), new Vector3(0.13f, 0.34f, 0.14f), 1f, sleeve, side);
                AddBox(new Vector3(side * 0.29f, HeightOfShoulders - 0.48f, 0f), new Vector3(0.1f, 0.3f, 0.11f), 1f, skin, side);
            }

            public void AddBalloon(Color32 colour)
            {
                AddBox(new Vector3(0.3f, 1.75f, 0.1f), new Vector3(0.02f, 1.5f, 0.02f), 1f, new Color32(235, 235, 235, 255), 0f);
                AddBall(new Vector3(0.3f, HeightOfBalloon, 0.1f), 0.32f, colour, around: 8, up: 5);
            }

            /// <param name="wider">How much wider it is at the top.</param>
            void AddBox(Vector3 middle, Vector3 dimensions, float wider, Color32 colour, float side)
            {
                var half = dimensions / 2f;
                foreach (var out1 in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left, Vector3.up })
                {
                    var across = out1 == Vector3.up ? Vector3.right : Vector3.Cross(Vector3.up, out1);
                    var up = Vector3.Cross(out1, across);
                    foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                    {
                        var corner = Vector3.Scale(out1 + across * x + up * y, half);
                        if (corner.y > 0f) corner.x *= wider;
                        Add(middle + corner, out1, colour, side);
                    }
                    AddTriangle(4, 2, 3);
                    AddTriangle(4, 1, 2);
                }
            }

            void AddBall(Vector3 middle, float radius, Color32 colour, int around, int up)
            {
                for (var y = 0; y <= up; y++)
                    for (var x = 0; x <= around; x++)
                    {
                        var normal = Quaternion.Euler(90f - 180f * y / up, 360f * x / around, 0f) * Vector3.forward;
                        Add(middle + normal * radius, normal, colour, 0f);
                        if (x == 0 || y == 0) continue;
                        AddTriangle(1, 2, around + 2);
                        AddTriangle(2, around + 3, around + 2);
                    }
            }

            void Add(Vector3 corner, Vector3 normal, Color32 colour, float side)
            {
                corners.Add(corner);
                normals.Add(normal);
                colours.Add(colour);
                people.Add(person);
                parts.Add(new Vector4(mood, size, side, HeightOfShoulders));
            }

            /// <summary>Counted back from the last corner, which is 1.</summary>
            void AddTriangle(int a, int b, int c)
            {
                foreach (var back in new[] { a, b, c }) triangles.Add(corners.Count - back);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { name = "Spectators", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(corners);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetUVs(0, people);
                mesh.SetUVs(1, parts);
                mesh.SetTriangles(triangles, 0, calculateBounds: false);
                // The corners are not where they are drawn.
                var bounds = new Bounds(people[0], Vector3.zero);
                foreach (var one in people) bounds.Encapsulate(one);
                bounds.Expand(8f);
                mesh.bounds = bounds;
                mesh.UploadMeshData(markNoLongerReadable: true);
                return mesh;
            }
        }
    }
}
