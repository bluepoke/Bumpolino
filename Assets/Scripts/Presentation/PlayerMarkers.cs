using System.Collections.Generic;
using UnityEngine;

namespace Bumpolino.Presentation
{
    /// <summary>All Player Markers there are, one for each Vehicle in a Race.</summary>
    [CreateAssetMenu(menuName = "Bumpolino/Player Markers")]
    public sealed class PlayerMarkers : ScriptableObject
    {
        [SerializeField] PlayerMarker[] markers;

        public IReadOnlyList<PlayerMarker> All => markers;
    }
}
