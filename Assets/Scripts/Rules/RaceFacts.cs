namespace Bumpolino.Rules
{
    /// <summary>What the clock of a Race depends on during one simulation step.</summary>
    public struct RaceFacts
    {
        public int Vehicles;

        public int Finished;

        /// <summary>A Vehicle has entered or was exchanged since the last step.</summary>
        public bool SomebodyPrepares;
    }
}
