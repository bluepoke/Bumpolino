using Bumpolino.Presentation;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Drives a Vehicle in a network game. The Host decides where it is. Every other PC predicts all
    /// Vehicles, because a Bump can only be predicted if both of them are.
    /// </summary>
    [RequireComponent(typeof(Vehicle))]
    public sealed partial class NetworkVehicle : GhostBehaviour
    {
        GhostField<int> place;
        GhostField<int> localPlayer;

        // The other PCs don't get the commands of this Vehicle. They assume that it keeps doing what
        // it did last.
        GhostField<float> lastThrottle;
        GhostField<float> lastSteer;
        GhostField<bool> lastHandbrake;

        GhostInput<VehicleCommand> command;
        Vehicle vehicle;

        /// <summary>Counts up from 0 through all Vehicles in the game. Assigned by the Host.</summary>
        public int Place => place.Value;

        /// <summary>Counts from 0 through the Players on the PC that drives this Vehicle.</summary>
        public int LocalPlayer => localPlayer.Value;

        /// <summary>Whether a Player on this PC drives this Vehicle.</summary>
        public bool IsDrivenHere => Ghost.OwnerNetworkId.Value == Netcode.LocalConnection.NetworkId.Value;

        public override void Awake()
        {
            base.Awake();
            vehicle = GetComponent<Vehicle>();
        }

        void Start() => GetComponent<VehiclePaint>().Paint(Place);

        /// <param name="newLocalPlayer">Counts from 0 through the Players on the PC that drives it.</param>
        public void Assign(int newPlace, NetworkId owner, int newLocalPlayer)
        {
            Ghost.OwnerNetworkId = owner;
            place.Value = newPlace;
            localPlayer.Value = newLocalPlayer;
        }

        public override void PredictionGatherInput(PredictionGatherInputContext context) =>
            command.Capture(VehicleCommand.From(NetworkGame.Current.ReadInput(localPlayer.Value)));

        public override void PredictionPhysicsUpdate(PredictionPhysicsUpdateContext context)
        {
            if (IsServer || IsDrivenHere)
            {
                var input = command.GetForCurrentTick();
                lastThrottle.Value = input.Throttle;
                lastSteer.Value = input.Steer;
                lastHandbrake.Value = input.Handbrake;
            }
            vehicle.Step(new VehicleInput
            {
                Throttle = lastThrottle.Value,
                Steer = lastSteer.Value,
                Handbrake = lastHandbrake.Value
            }, context.TickedDeltaTime);
        }
    }
}
