using System.Collections.Generic;
using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Lets Vehicles that a Bridge hides show through as a silhouette in the colour of their Player Marker. Draws them
    /// a second time, after everything has moved.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class HiddenVehicles : MonoBehaviour
    {
        static readonly int ColourId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Race race;
        [SerializeField, Tooltip("Only draws where something marked is in front")] Material silhouette;

        readonly Dictionary<Vehicle, Parts> known = new Dictionary<Vehicle, Parts>();

        void LateUpdate()
        {
            foreach (var vehicle in race.Standings)
            {
                if (!vehicle) continue;
                if (!known.TryGetValue(vehicle, out var parts)) known[vehicle] = parts = new Parts(vehicle);
                parts.Draw(silhouette);
            }
        }

        /// <summary>What a Vehicle and its Driver consist of, without flames, glass and the like.</summary>
        sealed class Parts
        {
            readonly MarkerBearer bearer;
            readonly MeshRenderer[] renderers;
            readonly MeshFilter[] filters;
            readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

            public Parts(Vehicle vehicle)
            {
                bearer = vehicle.GetComponent<MarkerBearer>();
                renderers = vehicle.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(part => part.shadowCastingMode != ShadowCastingMode.Off && part.TryGetComponent<MeshFilter>(out _)).ToArray();
                filters = renderers.Select(part => part.GetComponent<MeshFilter>()).ToArray();
            }

            public void Draw(Material material)
            {
                if (bearer.Marker == null) return;
                properties.SetColor(ColourId, bearer.Marker.Colour);
                var how = new RenderParams(material) { matProps = properties };
                for (var i = 0; i < renderers.Length; i++)
                {
                    if (!renderers[i].enabled || renderers[i].forceRenderingOff || !renderers[i].gameObject.activeInHierarchy || !filters[i].sharedMesh) continue;
                    for (var submesh = 0; submesh < filters[i].sharedMesh.subMeshCount; submesh++)
                        Graphics.RenderMesh(how, filters[i].sharedMesh, submesh, renderers[i].localToWorldMatrix);
                }
            }
        }
    }
}
