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

        public static VehicleCommand From(VehicleInput input) => new VehicleCommand
        {
            Throttle = input.Throttle,
            Steer = input.Steer,
            Handbrake = input.Handbrake
        };

        public VehicleInput ToInput() => new VehicleInput
        {
            Throttle = Throttle,
            Steer = Steer,
            Handbrake = Handbrake
        };
    }
}
