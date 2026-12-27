using Bumpolino.Simulation;

namespace Bumpolino.Controls
{
    /// <summary>A Player on this PC and what they have chosen in the menu.</summary>
    public sealed class PlayerChoice
    {
        public readonly DeviceShare Share;

        public PlayerChoice(DeviceShare share) => Share = share;

        public VehicleModel Model { get; internal set; }

        /// <summary>The number of their Player Marker, from 0.</summary>
        public int Marker { get; internal set; }

        /// <summary>Their Player Name. Empty if they have none.</summary>
        public string Name { get; internal set; } = "";

        /// <summary>Null unless they are just choosing a name.</summary>
        public NameChoice Naming { get; internal set; }

        public bool IsReady { get; internal set; }
    }
}
