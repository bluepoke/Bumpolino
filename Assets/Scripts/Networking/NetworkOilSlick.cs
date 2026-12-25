using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Shares an oil slick with all PCs. The Host drops it and lets it dry up.</summary>
    [RequireComponent(typeof(OilSlick))]
    public sealed partial class NetworkOilSlick : GhostBehaviour
    {
        void Start() => GetComponent<OilSlick>().IsDecidedByHost = !IsServer;
    }
}
