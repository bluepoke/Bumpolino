namespace Bumpolino.Rules
{
    /// <summary>What a Track is driven in. It does not change during a Race. The numbers are sent to other PCs.</summary>
    public enum Weather
    {
        Sun = 0,
        Rain = 1,

        /// <summary>A bright moonlit one. Only for the eye.</summary>
        Night = 2
    }
}
