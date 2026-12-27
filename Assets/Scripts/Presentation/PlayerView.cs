using Bumpolino.Simulation;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>What a single camera shows to Players on this PC: the whole screen, or one Half of the Split Screen.</summary>
    public sealed class PlayerView
    {
        readonly Camera half;

        /// <param name="half">Null for the whole screen, which the main camera shows.</param>
        internal PlayerView(Camera half, Vehicle owner, int layer, int layerOfPuddles)
        {
            this.half = half;
            Owner = owner;
            Layer = layer;
            LayerOfPuddles = layerOfPuddles;
        }

        /// <summary>None if there is no main camera.</summary>
        public Camera Camera => half ? half : Camera.main;

        /// <summary>The Vehicle of the only Player who looks at it. Null if all on this PC do.</summary>
        public Vehicle Owner { get; }

        /// <summary>For what no other view shows.</summary>
        public int Layer { get; }

        /// <summary>For Puddles as they look from here.</summary>
        public int LayerOfPuddles { get; }

        /// <summary>Hides a thing and all its parts from the other view.</summary>
        public void Claim(GameObject thing)
        {
            if (thing.layer == Layer) return;
            foreach (var part in thing.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Layer;
        }
    }
}
