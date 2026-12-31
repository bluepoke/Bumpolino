namespace Bumpolino.Controls
{
    /// <summary>How much a PC draws. It only changes how the game looks, so that every PC can choose its own.</summary>
    public enum GraphicsQuality
    {
        High,
        Medium,

        /// <summary>For weak PCs. Everything that somebody has to react to can still be seen.</summary>
        Low
    }
}
