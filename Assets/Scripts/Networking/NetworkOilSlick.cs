using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Shares an oil slick with all PCs. The Host drops it and lets it dry up.</summary>
    [RequireComponent(typeof(OilSlick))]
    public sealed partial class NetworkOilSlick : GhostBehaviour
    {
        // Also for a PC that joins while it dries up.
        GhostField<float> age;
        OilSlick slick;

        public override void Awake()
        {
            base.Awake();
            slick = GetComponent<OilSlick>();
        }

        void Start() => Share();

        void Update() => Share();

        void Share()
        {
            if (IsServer) age.Value = slick.Age;
            else slick.Accept(age.Value);
        }
    }
}
