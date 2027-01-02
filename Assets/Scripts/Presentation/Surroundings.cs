using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Knows what is to be seen around a place, down to the last corner, and whether that hides something. What Vehicles collide with
    /// is not enough for that: a roof has nothing to collide with, and a wall around an Arena is not to be seen. Has a
    /// world of physics of its own, so that the one of the contest does not notice.
    /// </summary>
    sealed class Surroundings
    {
        // m around a place.
        const float Radius = 32f;

        // m. Whatever is larger is the ground with the Bridges, the Sea or the marks on the road.
        const float LargestThing = 150f;

        const int FirstTransparentQueue = 3000;
        const float FarAway = 100f;

        // m that the ground may be above a place.
        const float HighestHill = 4f;

        // How level the ground is at the least, as the height of its normal. Whatever is steeper is a wall.
        const float LevelGround = 0.5f;

        static readonly Collider[] Found = new Collider[8];
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        // No two scenes may have the same name.
        static int scenes;

        readonly Venue venue;
        readonly HashSet<Renderer> known;
        readonly MeshRenderer[] all;
        readonly Scene scene;
        readonly PhysicsScene physics;

        /// <param name="moving">Are not looked at, because they are soon somewhere else, or have been in a Highlight.</param>
        public Surroundings(Venue venue, IEnumerable<Renderer> moving)
        {
            this.venue = venue;
            known = new HashSet<Renderer>(moving);
            all = Object.FindObjectsByType<MeshRenderer>();
            scene = SceneManager.CreateScene($"Surroundings {++scenes}", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = scene.GetPhysicsScene();
        }

        public void Close()
        {
            if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>Has a close look at everything around a place.</summary>
        public void LookAt(Vector3 place)
        {
            var near = new Bounds(place, Vector3.one * (2f * Radius));
            foreach (var shown in all)
            {
                if (!shown || known.Contains(shown) || !shown.enabled || !shown.bounds.Intersects(near) || Mathf.Max(shown.bounds.size.x, shown.bounds.size.z) > LargestThing) continue;
                if (!shown.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh is not { isReadable: true } mesh || mesh.vertexCount == 0) continue;
                known.Add(shown);
                if (!shown.GetComponentInParent<RoofLook>() && shown.sharedMaterials.All(material => !material || material.renderQueue >= FirstTransparentQueue)) continue;
                var copy = new GameObject(shown.name);
                SceneManager.MoveGameObjectToScene(copy, scene);
                copy.transform.SetPositionAndRotation(shown.transform.position, shown.transform.rotation);
                copy.transform.localScale = shown.transform.lossyScale;
                copy.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        /// <summary>Whether a camera there would be in the ground, in the water, or inside of something.</summary>
        /// <param name="room">m around it that have to be free.</param>
        public bool IsRoomAt(Vector3 place, float room)
        {
            if (Ground.At(place) is { } ground && place.y - ground.point.y < room || place.y - venue.WaterLevelAt(place) < room) return false;
            if (physics.OverlapSphere(place, room, Found, Physics.AllLayers, QueryTriggerInteraction.Ignore) > 0) return false;
            // The first thing above is seen from behind.
            return !(FirstHit(place, Vector3.up, FarAway, seesBehind: true) < FirstHit(place, Vector3.up, FarAway, seesBehind: false));
        }

        /// <summary>Whether something is in between, seen from in front or from behind.</summary>
        public bool IsHidden(Vector3 from, Vector3 to)
        {
            var way = to - from;
            if (FirstHit(from, way.normalized, way.magnitude, seesBehind: true) < way.magnitude) return true;
            var count = Physics.RaycastNonAlloc(from, way, Hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (IsPartOfVenue(Hits[i])) return true;
            return false;
        }

        /// <summary>How far something round gets before it touches anything but the ground.</summary>
        /// <param name="way">How far it wants to get, and where to.</param>
        /// <returns>m</returns>
        public float FreeWay(Vector3 from, Vector3 way, float radius)
        {
            var metres = way.magnitude;
            if (metres == 0f) return 0f;
            way /= metres;
            // A sphere has to have a size.
            radius = Mathf.Max(radius, 0.01f);
            if (physics.SphereCast(from, radius, way, out var hit, metres, Physics.AllLayers, QueryTriggerInteraction.Ignore)) metres = hit.distance;
            // What is too large to be looked at, such as the walls of a tunnel and a Bridge.
            var count = Physics.SphereCastNonAlloc(from, radius, way, Hits, metres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (IsPartOfVenue(Hits[i]) && Hits[i].normal.y < LevelGround) metres = Mathf.Min(metres, Hits[i].distance);
            return metres;
        }

        /// <summary>How high the ground is there, also if the place is a little below it. What is above a Roof or a Bridge there doesn't count.</summary>
        /// <returns>m. Null if there is none.</returns>
        public float? GroundAt(Vector3 place)
        {
            var from = place + Vector3.up * (FreeWay(place, Vector3.up * HighestHill, 0f) - 0.05f);
            var count = Physics.RaycastNonAlloc(from, Vector3.down, Hits, FarAway, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float? highest = null;
            for (var i = 0; i < count; i++)
                if (IsPartOfVenue(Hits[i]) && !(highest >= Hits[i].point.y)) highest = Hits[i].point.y;
            return highest;
        }

        static bool IsPartOfVenue(RaycastHit hit) => !hit.rigidbody && (hit.collider is MeshCollider || hit.collider.TryGetComponent<TrackSurface>(out _));

        /// <returns>m. Infinite if there is nothing.</returns>
        float FirstHit(Vector3 from, Vector3 way, float metres, bool seesBehind)
        {
            var before = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = seesBehind;
            var isHit = physics.Raycast(from, way, out var hit, metres, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = before;
            return isHit ? hit.distance : float.PositiveInfinity;
        }
    }
}
