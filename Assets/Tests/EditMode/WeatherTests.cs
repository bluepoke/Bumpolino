using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Which Weather a Race gets.</summary>
    public class WeatherTests
    {
        static readonly int[] Lots = Enumerable.Range(0, 100).ToArray();

        [TestCase(WeatherChoice.Sun, Weather.Sun)]
        [TestCase(WeatherChoice.Rain, Weather.Rain)]
        [TestCase(WeatherChoice.Night, Weather.Night)]
        public void Whatever_was_chosen_is_not_left_to_chance(WeatherChoice choice, Weather expected)
        {
            Assert.That(Lots.Select(lot => WeatherRules.Draw(choice, WeatherRules.All, lot)), Is.All.EqualTo(expected));
        }

        [Test]
        public void Random_draws_every_kind_about_equally_often()
        {
            var drawn = Lots.Select(lot => WeatherRules.Draw(WeatherChoice.Random, WeatherRules.All, lot)).ToArray();
            foreach (var weather in WeatherRules.All)
                Assert.That(drawn.Count(one => one == weather), Is.EqualTo(Lots.Length / WeatherRules.All.Count).Within(1));
        }

        [Test]
        public void Random_draws_anew_for_every_Race_of_a_Cup()
        {
            var cup = new Cup(Lots.Select(lot => $"Track {lot}").ToArray(), 1);
            var races = Lots.Select(_ => new RaceSetup(new PlayerChoice[0], new GameOptions { IsCup = true, Weather = WeatherChoice.Random }, cup)).ToArray();
            Assert.That(races.Select(race => race.Weather).Distinct(), Is.EquivalentTo(WeatherRules.All));
        }

        [Test]
        public void It_never_rains_in_the_Arena_with_a_roof([Values] WeatherChoice choice)
        {
            var races = Lots.Select(_ => new RaceSetup(new PlayerChoice[0], new GameOptions { Track = "RectangularArena", Weather = choice }));
            Assert.That(races.Select(race => race.Weather), Has.None.EqualTo(Weather.Rain));
        }

        [Test]
        public void The_Arena_with_a_roof_has_the_sun_and_the_night()
        {
            Assert.That(DrawnUnderRoof(WeatherChoice.Night), Is.EqualTo(new[] { Weather.Night }));
            Assert.That(DrawnUnderRoof(WeatherChoice.Random), Is.EquivalentTo(new[] { Weather.Sun, Weather.Night }));

            static Weather[] DrawnUnderRoof(WeatherChoice choice) =>
                Lots.Select(_ => new RaceSetup(new PlayerChoice[0], new GameOptions { Track = "RectangularArena", Weather = choice }).Weather).Distinct().ToArray();
        }

        [Test]
        public void Where_it_never_rains_it_is_driven_in_the_sun([Values(WeatherChoice.Rain, WeatherChoice.Random)] WeatherChoice choice)
        {
            Assert.That(Lots.Select(lot => WeatherRules.Draw(choice, new[] { Weather.Sun }, lot)), Is.All.EqualTo(Weather.Sun));
        }
    }
}
