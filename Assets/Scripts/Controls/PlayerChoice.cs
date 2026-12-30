using Bumpolino.Rules;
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

        /// <summary>For which they play Autoball.</summary>
        public Team Team { get; internal set; }

        /// <summary>Null as long as they were only given one. Then it can be another one in the next network game.</summary>
        public Team? WantedTeam { get; private set; }

        /// <summary>Null unless they are just choosing a name.</summary>
        public NameChoice Naming { get; internal set; }

        public bool IsReady { get; internal set; }

        public void ChangeTeam() => WantedTeam = Team = Team == Team.Stripes ? Team.Dots : Team.Stripes;

        /// <summary>The same Player before the next Race, not ready yet.</summary>
        internal PlayerChoice Again() => new PlayerChoice(Share) { Model = Model, Marker = Marker, Name = Name, Team = Team, WantedTeam = WantedTeam };
    }
}
