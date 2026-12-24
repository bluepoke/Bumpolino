using Bumpolino.Simulation;

namespace Bumpolino.Tests
{
    /// <summary>A Player who does what a test says.</summary>
    sealed class ScriptedControls : IVehicleControls
    {
        public VehicleInput Input;

        public VehicleInput ReadInput() => Input;
    }
}
