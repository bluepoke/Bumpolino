namespace Bumpolino.Rules
{
    /// <summary>The Weather that was set in the menu. The numbers are saved and sent to other PCs.</summary>
    public enum WeatherChoice
    {
        Sun = 0,
        Rain = 1,

        /// <summary>Anew for every Race and every Derby.</summary>
        Random = 2,
        Night = 3
    }
}
