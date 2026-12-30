namespace Bumpolino.Rules
{
    /// <summary>What a Race or a Derby takes place in. It does not change before the end. The numbers are sent to other PCs.</summary>
    public enum Weather
    {
        Sun = 0,
        Rain = 1,

        /// <summary>A bright moonlit one. Only for the eye.</summary>
        Night = 2
    }
}
