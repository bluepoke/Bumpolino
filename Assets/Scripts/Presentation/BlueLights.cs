using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Lets the blue lights of a Vehicle that has some flash in turn, like those on the roof of the road sweeper.</summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed class BlueLights : MonoBehaviour
    {
        [SerializeField, Tooltip("On the left, on the right")] Renderer[] sides;
        [SerializeField, Tooltip("Shines as strongly as its colour says")] Material lit;
        [SerializeField] Material unlit;
        [SerializeField, Range(0.34f, 1f), Tooltip("Of each side. More than three flashes a second can cause seizures")] float secondsLit = 0.4f;

        Vehicle vehicle;

        void Awake() => vehicle = GetComponent<Vehicle>();

        void LateUpdate()
        {
            if (!vehicle.Model.HasBlueLights) return;
            var now = (int)(Time.time / secondsLit) % sides.Length;
            for (var i = 0; i < sides.Length; i++) sides[i].sharedMaterial = i == now ? lit : unlit;
        }
    }
}
