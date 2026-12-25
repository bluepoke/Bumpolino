using Bumpolino.Simulation;
using Unity.Netcode;

namespace Bumpolino.Networking
{
    /// <summary>The input for one Vehicle and tick on its way to the Host.</summary>
    public struct VehicleCommand : IInputComponentData
    {
        public float Throttle;
        public float Steer;
        public bool Handbrake;
        public bool UsePowerUp;

        /// <summary>When the Player gave this input. The Host keeps using the last one that arrived.</summary>
        public NetworkTick GivenAt;

        public static VehicleCommand From(VehicleInput input, NetworkTick givenAt) => new VehicleCommand
        {
            Throttle = input.Throttle,
            Steer = input.Steer,
            Handbrake = input.Handbrake,
            UsePowerUp = input.UsePowerUp,
            GivenAt = givenAt
        };

        public VehicleInput ToInput() => new VehicleInput
        {
            Throttle = Throttle,
            Steer = Steer,
            Handbrake = Handbrake,
            UsePowerUp = UsePowerUp
        };
    }
}
