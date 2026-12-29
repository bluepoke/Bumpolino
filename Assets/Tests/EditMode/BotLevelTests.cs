using System;
using System.Linq;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Which Bot drives how well.</summary>
    public class BotLevelTests
    {
        const int MostBots = Race.StartPlaces - 1;

        [TestCase(BotChoice.Easy, BotLevel.Easy)]
        [TestCase(BotChoice.Medium, BotLevel.Medium)]
        [TestCase(BotChoice.Hard, BotLevel.Hard)]
        public void All_Bots_are_alike_unless_they_are_mixed(BotChoice choice, BotLevel level)
        {
            Assert.That(Levels(choice, MostBots, 1), Is.All.EqualTo(level));
        }

        [Test]
        public void Mixed_Bots_are_spread_evenly_over_the_levels([Range(1, MostBots)] int bots)
        {
            for (var lot = 0; lot < 50; lot++)
            {
                var levels = Levels(BotChoice.Mixed, bots, lot);
                var counts = Enum.GetValues(typeof(BotLevel)).Cast<BotLevel>().Select(level => levels.Count(other => other == level)).ToArray();
                Assert.That(counts.Max() - counts.Min(), Is.LessThanOrEqualTo(1));
            }
        }

        [Test]
        public void Any_mixed_Bot_can_get_any_level([Range(0, MostBots - 1)] int number)
        {
            Assert.That(Enumerable.Range(0, 100).Select(lot => new BotLevels(BotChoice.Mixed, lot).Of(number)).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Mixed_Bots_keep_their_level_as_long_as_the_lot_is_the_same_even_if_there_are_fewer()
        {
            Assert.That(Levels(BotChoice.Mixed, 5, 42), Is.EqualTo(Levels(BotChoice.Mixed, MostBots, 42).Take(5)));
        }

        [Test]
        public void The_place_on_the_grid_of_a_Cup_does_not_give_away_the_level([Range(0, Race.StartPlaces - 1)] int place)
        {
            const int lots = 3000;
            var racers = Enumerable.Range(0, Race.StartPlaces).Select(number => $"{number}").ToArray();
            // The first one is a Player.
            var levels = Enumerable.Range(0, lots)
                .Select(lot => (lot, bot: new Cup(new[] { "City" }, lot).LineUp(racers).ToList().FindIndex(entrant => entrant.StartPlace == place) - 1))
                .Where(start => start.bot >= 0)
                .Select(start => new BotLevels(BotChoice.Mixed, start.lot).Of(start.bot)).ToArray();
            foreach (var group in levels.GroupBy(level => level)) Assert.That(group.Count() / (float)levels.Length, Is.EqualTo(1f / 3f).Within(0.05f), $"{group.Key}");
        }

        [Test]
        public void Whoever_takes_over_from_a_Player_drives_like_the_Bots_or_with_medium_strength()
        {
            Assert.That(BotLevels.OfStandIn(BotChoice.Hard), Is.EqualTo(BotLevel.Hard));
            Assert.That(BotLevels.OfStandIn(BotChoice.Mixed), Is.EqualTo(BotLevel.Medium));
            Assert.That(BotLevels.OfStandIn(null), Is.EqualTo(BotLevel.Medium));
        }

        static BotLevel[] Levels(BotChoice choice, int bots, int lot)
        {
            var levels = new BotLevels(choice, lot);
            return Enumerable.Range(0, bots).Select(levels.Of).ToArray();
        }
    }
}
