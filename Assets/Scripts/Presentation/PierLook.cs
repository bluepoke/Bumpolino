using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>Shows the Piers of a Track. Needs three materials: one for posts and railings and two shades for the planks.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PierLook : TrackLook
    {
        protected override void Build()
        {
            var shape = new PierShape(Track);
            Show(GetComponent<MeshFilter>(), "Piers", shape.Vertices, shape.Timber, shape.Planks[0], shape.Planks[1]);
        }
    }
}
