using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Presentation
{
    /// <summary>A pennant on a pole at the back of a Vehicle. It always turns its side to the camera and flies against the way that the Vehicle drives.</summary>
    sealed class TeamPennant
    {
        // All in m, for a Vehicle of the usual size.
        const float Length = 2.6f;
        const float Width = 1.5f;
        const float HeightOfPole = 4.2f;
        const float WidthOfPole = 0.14f;
        const float Waving = 0.22f;
        static readonly Vector3 FootOfPole = new Vector3(0f, 0.2f, -1.2f);

        // m
        const float RepeatAlong = 0.85f;
        const float RepeatAcross = 0.72f;

        const int Pieces = 10;

        // m/s to the side from which on it flies the other way, and how often per second it could do so.
        const float SlowestToTurn = 2f;
        const float TurnsPerSecond = 3f;

        static readonly int ColourId = Shader.PropertyToID("_BaseColor");
        static readonly int PatternColourId = Shader.PropertyToID("_PatternColor");
        static readonly int SizeId = Shader.PropertyToID("_Size");
        static readonly int RepeatId = Shader.PropertyToID("_Repeat");
        static readonly int EdgeId = Shader.PropertyToID("_Edge");
        static readonly int WavingId = Shader.PropertyToID("_Waving");
        static readonly Color ColourOfPole = new Color(0.92f, 0.93f, 0.96f);

        readonly Transform pole;
        readonly Transform cloth;
        readonly Renderer clothRenderer;
        readonly Mesh square;
        readonly Mesh triangle;
        readonly Renderer poleRenderer;

        // 1 if it flies to the right.
        float side = 1f;
        float wantedSide = 1f;

        public TeamPennant(Transform parent)
        {
            square = Strip("Pole", 1, 1f, 1f);
            triangle = Strip("Pennant", Pieces, 1f, 0.04f);
            (pole, poleRenderer) = Part("Pole", parent, square);
            (cloth, clothRenderer) = Part("Pennant", pole, triangle);
            var plain = new MaterialPropertyBlock();
            plain.SetColor(ColourId, ColourOfPole);
            plain.SetColor(PatternColourId, ColourOfPole);
            plain.SetFloat(EdgeId, 0f);
            poleRenderer.SetPropertyBlock(plain);
            var waving = new MaterialPropertyBlock();
            waving.SetVector(SizeId, new Vector2(Length, Width));
            waving.SetVector(RepeatId, new Vector2(RepeatAlong, RepeatAcross));
            waving.SetFloat(EdgeId, 0f);
            waving.SetFloat(WavingId, Waving / Width);
            clothRenderer.SetPropertyBlock(waving);
        }

        /// <summary>For a camera that is so close that it would hide everything else.</summary>
        public void Hide() => pole.gameObject.SetActive(false);

        public void Show(RecordedVehicle vehicle, Material team, Camera view)
        {
            pole.gameObject.SetActive(true);
            var toTheRight = Vector3.Dot(vehicle.Velocity, view.transform.right);
            if (Mathf.Abs(toTheRight) > SlowestToTurn) wantedSide = -Mathf.Sign(toTheRight);
            side = Mathf.MoveTowards(side, wantedSide, 2f * TurnsPerSecond * Time.deltaTime);

            var size = vehicle.Size;
            var foot = FootOf(vehicle.Place, vehicle.Rotation, size);
            var up = UpFor(view);
            pole.SetPositionAndRotation(foot + up * (HeightOfPole * size / 2f), Quaternion.LookRotation(Vector3.Cross(view.transform.right, up), up));
            pole.localScale = new Vector3(WidthOfPole, HeightOfPole, 1f) * size;
            cloth.localPosition = new Vector3(side * Length / 2f / WidthOfPole, 0.5f - Width / 2f / HeightOfPole, 0f);
            cloth.localScale = new Vector3(side * Length / WidthOfPole, Width / HeightOfPole, 1f);
            poleRenderer.sharedMaterial = clothRenderer.sharedMaterial = team;
        }

        /// <summary>The upper end of the pole.</summary>
        public static Vector3 TopOf(Vehicle vehicle, Camera view) => FootOf(vehicle.transform.position, vehicle.transform.rotation, vehicle.Size) + UpFor(view) * (HeightOfPole * vehicle.Size);

        static Vector3 FootOf(Vector3 place, Quaternion rotation, float size) => place + rotation * FootOfPole * (size * size);

        /// <summary>Upright, but leaning back a little for a camera that looks down on it.</summary>
        static Vector3 UpFor(Camera view) => (Vector3.up + view.transform.up).normalized;

        public void Remove()
        {
            Object.Destroy(square);
            Object.Destroy(triangle);
        }

        static (Transform, Renderer) Part(string name, Transform parent, Mesh mesh)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return (part.transform, renderer);
        }

        /// <summary>One long and one wide, around its middle, and maybe narrower at the right end. u leads along and v across it.</summary>
        static Mesh Strip(string name, int pieces, float left, float right)
        {
            var (vertices, places, triangles) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
            for (var i = 0; i <= pieces; i++)
            {
                var along = i / (float)pieces;
                var half = Mathf.Lerp(left, right, along) / 2f;
                foreach (var across in new[] { -half, half })
                {
                    vertices.Add(new Vector3(along - 0.5f, across, 0f));
                    places.Add(new Vector2(along, across + 0.5f));
                }
                if (i == pieces) continue;
                var first = 2 * i;
                triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }
            var strip = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            strip.SetVertices(vertices);
            strip.SetUVs(0, places);
            strip.SetTriangles(triangles, 0);
            strip.RecalculateBounds();
            return strip;
        }
    }
}
