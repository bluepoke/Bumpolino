using System.Collections.Generic;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the puddles of a Track or an Arena. They mirror what is above them, seen by a second camera from below, and carry
    /// waves that run out in rings. Moves on after the cameras of the Players did, each of which sees mirror images of its own.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Venue)), DefaultExecutionOrder(100)]
    public sealed class PuddleSurfaces : MonoBehaviour
    {
        const float HeightAboveRoad = 0.08f;
        const int Corners = 48;
        const int Rings = 5;
        const int MostWaves = 64;
        const float SecondsOfWave = 3f;
        const int MirrorResolution = 512;
        const float MirroredDistance = 150f;
        const float MetresToMirror = 1.2f;
        // More would cost too much where many puddles are in the picture.
        const int MostCalmPerFrame = 2;

        static readonly int WavesId = Shader.PropertyToID("_PuddleWaves");
        static readonly int WaveCountId = Shader.PropertyToID("_PuddleWaveCount");
        static readonly int MirrorId = Shader.PropertyToID("_Mirror");
        static readonly int MirrorMatrixId = Shader.PropertyToID("_MirrorMatrix");
        static readonly int HasMirrorId = Shader.PropertyToID("_HasMirror");

        [SerializeField] Material water;

        readonly List<Surface> surfaces = new List<Surface>();
        readonly List<Vector4> waves = new List<Vector4>();
        readonly Collider[] near = new Collider[32];
        readonly List<Surface> calm = new List<Surface>();
        readonly Vector4[] wavesForShader = new Vector4[MostWaves];
        Venue venue;
        IReadOnlyList<PlayerView> views;
        Camera mirrorCamera;

        /// <summary>How many rings are running out at the moment.</summary>
        public int WaveCount => waves.Count;

        void OnEnable()
        {
            venue = GetComponent<Venue>();
            Spline.Changed += FollowCurve;
            venue.WeatherChanged += Build;
            Build();
        }

        void OnDisable()
        {
            Spline.Changed -= FollowCurve;
            venue.WeatherChanged -= Build;
            Clear();
            if (mirrorCamera) Remove(mirrorCamera.gameObject);
            waves.Clear();
            ShowWaves();
        }

        void FollowCurve(Spline changed, int knot, SplineModification modification)
        {
            if (venue is not Track track || changed != GetComponent<SplineContainer>().Spline) return;
            track.Refresh();
            Build();
        }

        /// <summary>Lets a ring run out from a place.</summary>
        /// <param name="strength">1 for a high wave.</param>
        public void AddWave(Vector3 place, float strength)
        {
            if (waves.Count == MostWaves) waves.RemoveAt(0);
            waves.Add(new Vector4(place.x, place.z, 0f, strength));
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            for (var i = waves.Count - 1; i >= 0; i--)
            {
                var wave = waves[i];
                wave.z += Time.deltaTime;
                if (wave.z > SecondsOfWave) waves.RemoveAt(i);
                else waves[i] = wave;
            }
            ShowWaves();

            if (views != SplitScreen.Views) Build();
            if (!Camera.main || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            calm.Clear();
            foreach (var view in views)
            {
                var visible = GeometryUtility.CalculateFrustumPlanes(view.Camera);
                foreach (var surface in surfaces)
                {
                    if (surface.View != view) continue;
                    var wasVisible = surface.IsVisible;
                    surface.IsVisible = GeometryUtility.TestPlanesAABB(visible, surface.Renderer.bounds);
                    if (!surface.IsVisible) continue;
                    if (!wasVisible || IsAnythingNear(surface)) Mirror(surface);
                    else calm.Add(surface);
                }
            }
            // The others take turns.
            calm.Sort((one, other) => one.MirroredInFrame.CompareTo(other.MirroredInFrame));
            for (var i = 0; i < calm.Count && i < MostCalmPerFrame; i++) Mirror(calm[i]);
        }

        /// <summary>Otherwise nothing moves in the mirror image, so that nobody notices if it is a few frames old.</summary>
        bool IsAnythingNear(Surface surface)
        {
            var count = Physics.OverlapSphereNonAlloc(surface.Middle, surface.Radius + MetresToMirror, near);
            for (var i = 0; i < count; i++)
                if (near[i].attachedRigidbody) return true;
            return false;
        }

        void ShowWaves()
        {
            for (var i = 0; i < waves.Count; i++) wavesForShader[i] = waves[i];
            Shader.SetGlobalVectorArray(WavesId, wavesForShader);
            Shader.SetGlobalInteger(WaveCountId, waves.Count);
        }

        /// <summary>
        /// Looks at the puddle from where the viewer would be behind the mirror. The picture shows no more than the
        /// puddle, so that it can be small.
        /// </summary>
        void Mirror(Surface surface)
        {
            var viewer = surface.View.Camera.transform.position;
            var height = Vector3.Dot(viewer - surface.Middle, surface.Up);
            if (!mirrorCamera) mirrorCamera = MakeCamera();
            if (!surface.Image) surface.Image = new RenderTexture(MirrorResolution, MirrorResolution, 24) { name = "Puddle", hideFlags = HideFlags.HideAndDontSave };

            var from = viewer - 2f * height * surface.Up;
            var distance = Vector3.Distance(from, surface.Middle);
            var place = mirrorCamera.transform;
            place.position = from;
            place.LookAt(surface.Middle, Mathf.Abs(Vector3.Dot(surface.Up, (surface.Middle - from) / distance)) > 0.99f ? transform.forward : surface.Up);
            mirrorCamera.ResetProjectionMatrix();
            mirrorCamera.fieldOfView = 2f * Mathf.Atan(surface.Radius / distance) * Mathf.Rad2Deg;
            mirrorCamera.nearClipPlane = 1f;
            mirrorCamera.farClipPlane = distance + MirroredDistance;

            // Leaves out everything below the water.
            var toCamera = mirrorCamera.worldToCameraMatrix;
            var up = toCamera.MultiplyVector(surface.Up).normalized;
            var middle = toCamera.MultiplyPoint(surface.Middle);
            mirrorCamera.projectionMatrix = mirrorCamera.CalculateObliqueMatrix(new Vector4(up.x, up.y, up.z, -Vector3.Dot(middle, up)));
            mirrorCamera.targetTexture = surface.Image;
            // Shows what the viewer sees, but keeps the puddles out of their own mirror image.
            mirrorCamera.cullingMask = surface.View.Camera.cullingMask & ~SplitScreen.AllPuddles;
            mirrorCamera.Render();

            surface.Properties.SetTexture(MirrorId, surface.Image);
            surface.Properties.SetMatrix(MirrorMatrixId, mirrorCamera.projectionMatrix * toCamera);
            surface.Properties.SetFloat(HasMirrorId, 1f);
            surface.Renderer.SetPropertyBlock(surface.Properties);
            surface.MirroredInFrame = Time.frameCount;
        }

        Camera MakeCamera()
        {
            var made = new GameObject("Puddle Mirror") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            made.enabled = false;
            made.aspect = 1f;
            made.allowHDR = false;
            made.allowMSAA = false;
            // Where nothing was drawn the shader shows the sky.
            made.clearFlags = CameraClearFlags.SolidColor;
            made.backgroundColor = Color.clear;
            var data = made.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorTexture = false;
            data.requiresDepthTexture = false;
            return made;
        }

        void Build()
        {
            Clear();
            views = SplitScreen.Views;
            foreach (var view in views)
                foreach (var puddle in venue.Puddles) surfaces.Add(MakeSurface(puddle, view));
        }

        Surface MakeSurface(Puddle puddle, PlayerView view)
        {
            var part = new GameObject("Puddle", typeof(MeshFilter), typeof(MeshRenderer)) { layer = view.LayerOfPuddles, hideFlags = HideFlags.HideAndDontSave };
            part.transform.SetParent(transform, false);
            var pose = venue.MiddleOf(puddle);
            var mesh = MakeMesh(puddle, pose.up);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var shown = part.GetComponent<MeshRenderer>();
            shown.sharedMaterial = water;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            return new Surface
            {
                View = view,
                Mesh = mesh,
                Renderer = shown,
                Middle = pose.position + Vector3.up * HeightAboveRoad,
                Up = pose.up,
                Radius = Mathf.Max(puddle.length, puddle.width) / 2f
            };
        }

        /// <summary>Rings around its middle, so that it follows the road up and down. The texture coordinate is 1 at the edge.</summary>
        Mesh MakeMesh(Puddle puddle, Vector3 up)
        {
            var vertices = new List<Vector3>();
            var shares = new List<Vector2>();
            var triangles = new List<int>();
            for (var ring = 0; ring <= Rings; ring++)
                for (var corner = 0; corner < Corners; corner++)
                {
                    var share = ring / (float)Rings;
                    vertices.Add(transform.InverseTransformPoint(venue.PointIn(puddle, corner * 2f * Mathf.PI / Corners, share) + Vector3.up * HeightAboveRoad));
                    shares.Add(new Vector2(share, 0f));
                    if (ring == Rings) continue;
                    var (inner, nextInner) = (ring * Corners + corner, ring * Corners + (corner + 1) % Corners);
                    triangles.AddRange(new[] { inner, nextInner, inner + Corners, nextInner, nextInner + Corners, inner + Corners });
                }

            var mesh = new Mesh { name = "Puddle", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, shares);
            mesh.SetTriangles(triangles, 0);
            // Water stays level, whatever the road below it does.
            mesh.SetNormals(vertices.ConvertAll(_ => transform.InverseTransformDirection(up)));
            mesh.RecalculateBounds();
            return mesh;
        }

        void Clear()
        {
            foreach (var surface in surfaces)
            {
                if (surface.Renderer) Remove(surface.Renderer.gameObject);
                Remove(surface.Mesh);
                if (surface.Image) Remove(surface.Image);
            }
            surfaces.Clear();
        }

        static void Remove(Object thing)
        {
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }

        sealed class Surface
        {
            public readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
            public PlayerView View;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public RenderTexture Image;
            public Vector3 Middle;
            public Vector3 Up;
            public float Radius;
            public bool IsVisible;
            public int MirroredInFrame;
        }
    }
}
