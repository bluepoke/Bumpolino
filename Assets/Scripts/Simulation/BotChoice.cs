namespace Bumpolino.Simulation
{
    /// <summary>How well the Bots of a game drive: all alike, or some of each level. The numbers are saved and sent to other PCs.</summary>
    public enum BotChoice
    {
        Easy = BotLevel.Easy,
        Medium = BotLevel.Medium,
        Hard = BotLevel.Hard,
        Mixed = 3
    }
}
