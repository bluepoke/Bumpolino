using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows one Roof of a Track. What hides the road turns transparent while a Vehicle or its Driver is beneath it, also the
    /// mountain above a tunnel. The walls that can be seen from the inside stay.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class RoofLook : TrackLook
    {
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [SerializeField] Race race;
        [SerializeField, Min(0), Tooltip("Which Roof of the Track, counted from 0")] int number;
        [SerializeField, Tooltip("Hides the road from above. Its material can turn transparent")] MeshFilter cover;
        [SerializeField, Tooltip("The mountain above it. Only needed for a tunnel")] MeshFilter mountain;
        [SerializeField, Tooltip("Replaces the material of the mountain while that is transparent")] Material transparentMountain;
        [SerializeField, Range(0f, 1f), Tooltip("How much is left of it while a Vehicle is beneath it")] float leastOpacity = 0.12f;
        [SerializeField, Min(0.01f)] float secondsToFade = 0.25f;

        MaterialPropertyBlock properties;
        Material solidMountain;

        /// <summary>1 when it hides everything beneath it.</summary>
        public float Opacity { get; private set; } = 1f;

        protected override void Build()
        {
            if (number >= Track.Roofs.Count) return;
            var shape = new RoofShape(Track, Track.Roofs[number]);
            Show(GetComponent<MeshFilter>(), "Inside of the Roof", shape.Vertices, shape.Inside);
            Show(cover, "Roof", shape.Vertices, shape.Outside);
            if (mountain) Show(mountain, "Mountain", shape.Vertices, shape.Mountain);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var isAnyoneBeneath = race.Standings.Any(IsBeneath);
            Opacity = Mathf.MoveTowards(Opacity, isAnyoneBeneath ? leastOpacity : 1f, (1f - leastOpacity) * Time.deltaTime / secondsToFade);
            properties ??= new MaterialPropertyBlock();
            properties.SetFloat(OpacityId, Opacity);
            cover.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
            if (mountain) FadeMountain(mountain.GetComponent<MeshRenderer>());
        }

        void FadeMountain(MeshRenderer renderer)
        {
            // Someone can drive on it. While it is solid, it must not be drawn over the marks and rings on the ground.
            if (!solidMountain) solidMountain = renderer.sharedMaterial;
            renderer.sharedMaterial = Opacity < 1f ? transparentMountain : solidMountain;
            renderer.SetPropertyBlock(properties);
        }

        /// <summary>Whether the Vehicle is, or its Driver after a Crash.</summary>
        bool IsBeneath(Vehicle vehicle)
        {
            if (!vehicle) return false;
            var ejection = vehicle.GetComponent<Ejection>();
            return Track.IsBeneathRoof(number, vehicle.transform.position)
                || ejection.State.IsDriverOut && Track.IsBeneathRoof(number, ejection.DriverPlace);
        }
    }
}
