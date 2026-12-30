namespace Bumpolino.Rules
{
    /// <summary>What happens at the moment in Autoball between the green light and the end.</summary>
    public enum AutoballStage
    {
        Playing,

        /// <summary>Somebody has just scored a Goal.</summary>
        Cheering,

        /// <summary>All Vehicles and the Ball are back at their start places and wait.</summary>
        KickOff
    }
}
