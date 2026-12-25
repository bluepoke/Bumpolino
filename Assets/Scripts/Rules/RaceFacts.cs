namespace Bumpolino.Rules
{
    /// <summary>What the clock of a Race depends on during one simulation step.</summary>
    public struct RaceFacts
    {
        public int Vehicles;

        public int Finished;

        /// <summary>Since the last step a Vehicle has entered or was given another Vehicle Model.</summary>
        public bool SomebodyJoinedOrChose;
    }
}
