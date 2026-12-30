namespace Bumpolino.Rules
{
    /// <summary>The ways to play. The numbers are saved and sent to other PCs.</summary>
    public enum ContestKind
    {
        Race = 0,
        Derby = 1,

        /// <summary>On a Track like a Race. 2 belongs to Autoball.</summary>
        Knockout = 3
    }
}
