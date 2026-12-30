using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>Shares a tomato with all PCs. The Host drops it, knows whom it hits and takes it away again.</summary>
    [RequireComponent(typeof(Tomato))]
    public sealed partial class NetworkTomato : GhostBehaviour
    {
        GhostField<float> droppedAt;
        GhostField<int> thrower;
        Tomato tomato;

        public override void Awake()
        {
            base.Awake();
            tomato = GetComponent<Tomato>();
        }

        void Start() => Share();

        void Update() => Share();

        void Share()
        {
            if (IsServer) (droppedAt.Value, thrower.Value) = (tomato.DroppedAt, tomato.Thrower);
            else tomato.Accept(droppedAt.Value, thrower.Value);
        }
    }
}
