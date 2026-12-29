using System.Collections.Generic;
using System.Linq;

namespace Bumpolino.Rules
{
    /// <summary>Decides in which Weather a Race takes place.</summary>
    public static class WeatherRules
    {
        /// <summary>Every kind there is.</summary>
        public static readonly IReadOnlyList<Weather> All = new[] { Weather.Sun, Weather.Rain, Weather.Night };

        /// <param name="possible">The kinds that there are at the place of the Race. Sun has to be one of them.</param>
        /// <param name="lot">Decides at random. Not negative.</param>
        /// <returns>What was chosen, or sun where there is no such Weather.</returns>
        public static Weather Draw(WeatherChoice choice, IReadOnlyList<Weather> possible, int lot)
        {
            var wanted = choice switch
            {
                WeatherChoice.Random => possible[lot % possible.Count],
                WeatherChoice.Rain => Weather.Rain,
                WeatherChoice.Night => Weather.Night,
                _ => Weather.Sun
            };
            return possible.Contains(wanted) ? wanted : Weather.Sun;
        }
    }
}
