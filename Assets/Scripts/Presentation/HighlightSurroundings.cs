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
    sealed class HighlightSurroundings
    {
        // m around a moment.
        const float Radius = 32f;

        // m. Whatever is larger is the ground, the Sea or the marks on the road.
        const float LargestThing = 150f;

        const int FirstTransparentQueue = 3000;
        const float FarAway = 100f;

        static readonly Collider[] Found = new Collider[8];
        static readonly RaycastHit[] Hits = new RaycastHit[16];

        readonly Venue venue;
        readonly HashSet<Renderer> known;
        readonly Scene scene;
        readonly PhysicsScene physics;

        /// <param name="moving">Are not looked at, because they are somewhere else in a Highlight.</param>
        public HighlightSurroundings(Venue venue, IEnumerable<Renderer> moving)
        {
            this.venue = venue;
            known = new HashSet<Renderer>(moving);
            scene = SceneManager.CreateScene($"Surroundings {Time.frameCount}", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            foreach (var shown in Object.FindObjectsByType<MeshRenderer>())
            {
                if (known.Contains(shown) || !shown.enabled || !shown.bounds.Intersects(near) || Mathf.Max(shown.bounds.size.x, shown.bounds.size.z) > LargestThing) continue;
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
                if (!Hits[i].rigidbody && (Hits[i].collider is MeshCollider || Hits[i].collider.TryGetComponent<TrackSurface>(out _))) return true;
            return false;
        }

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
