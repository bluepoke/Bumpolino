namespace Bumpolino.Rules
{
    /// <summary>What the clock of a Race depends on during one simulation step.</summary>
    public struct RaceFacts
    {
        /// <summary>Without those who are out of a Knockout.</summary>
        public int Vehicles;

        /// <summary>How many of them have finished.</summary>
        public int Finished;

        /// <summary>Since the last step.</summary>
        public bool SomebodyEntered;
    }
}
