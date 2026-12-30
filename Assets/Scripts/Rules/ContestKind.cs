namespace Bumpolino.Rules
{
    /// <summary>The ways to play. The numbers are saved and sent to other PCs.</summary>
    public enum ContestKind
    {
        Race = 0,
        Derby = 1,
        Autoball = 2,

        /// <summary>On a Track like a Race.</summary>
        Knockout = 3
    }
}
