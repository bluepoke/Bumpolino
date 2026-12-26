using System.Linq;
using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// Shows the Bridges of a Track, apart from the road on them. Needs three materials: one for the walls and two for
    /// the stripes of the parapets. Marks where they are on the screen, so that hidden Vehicles can show through there.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BridgeLook : TrackLook
    {
        // m. Just above the road and the paint on it.
        const float MarkAboveDeck = 0.08f;

        [SerializeField, Tooltip("Gets the same shape. Its material marks the screen and shows nothing")] MeshFilter mark;

        protected override void Build()
        {
            var shape = new BridgeShape(Track);
            Show(GetComponent<MeshFilter>(), "Bridges", shape.Vertices, shape.Walls, shape.Parapets[0], shape.Parapets[1]);

            var vertices = shape.Vertices.ToArray();
            foreach (var corner in shape.Deck) vertices[corner] = shape.Vertices[corner] + Vector3.up * MarkAboveDeck;
            Show(mark, "Mark of Bridges", vertices, shape.Solid.Concat(shape.Deck));
        }
    }
}
