using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Tells all PCs whether a Power-Up Crate is there. The Host decides who takes it.</summary>
    [RequireComponent(typeof(PowerUpCrate))]
    public sealed partial class NetworkPowerUpCrate : GhostBehaviour
    {
        GhostField<bool> isThere;
        PowerUpCrate crate;

        public override void Awake()
        {
            base.Awake();
            crate = GetComponent<PowerUpCrate>();
        }

        void Start() => Share();

        void Update() => Share();

        void Share()
        {
            if (IsServer) isThere.Value = crate.IsThere;
            else crate.Accept(isThere.Value);
        }
    }
}
