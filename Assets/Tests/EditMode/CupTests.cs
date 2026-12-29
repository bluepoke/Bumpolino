using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Points, ties and the grid in a Cup.</summary>
    public class CupTests
    {
        static readonly string[] Eight = { "a", "b", "c", "d", "e", "f", "g", "h" };

        [Test]
        public void Points_depend_on_the_position()
        {
            Assert.That(Enumerable.Range(1, 9).Select(Cup.PointsFor), Is.EqualTo(new[] { 10, 8, 6, 5, 4, 3, 2, 1, 0 }));
        }

        [Test]
        public void Points_of_all_Races_add_up()
        {
            var cup = NewCup(races: 3);
            cup.CountRace(new[] { "a", "b", "c" });
            cup.CountRace(new[] { "c", "a", "b" });
            Assert.That(cup.LineUp(new[] { "a", "b", "c", "d" }).Select(entrant => entrant.Points), Is.EqualTo(new[] { 18, 14, 16, 0 }));
        }

        [Test]
        public void There_is_a_Race_on_every_Track([Values(1, 2, 5)] int races)
        {
            var cup = NewCup(races);
            for (var race = 1; race <= races; race++)
            {
                Assert.That(cup.IsOver, Is.False);
                Assert.That(cup.Track, Is.EqualTo($"Track {race}"));
                Assert.That((cup.Stage.Race, cup.Stage.Races, cup.Stage.IsLastRace), Is.EqualTo((race, races, race == races)));
                cup.CountRace(Eight);
            }
            Assert.That(cup.IsOver, Is.True);
        }

        [Test]
        public void Whoever_has_more_points_is_ahead_in_the_overall_standings()
        {
            // 10 + 5, 8 + 8 and 0 + 10.
            Assert.That(Cup.Order(new[] { (10, 4), (8, 2), (0, 1) }), Is.EqualTo(new[] { (1, 16), (0, 15), (2, 10) }));
        }

        [Test]
        public void The_last_Race_decides_a_tie()
        {
            // Both have 18 afterwards, and the other two 10.
            Assert.That(Cup.Order(new[] { (10, 2), (8, 1), (4, 3), (5, 4) }), Is.EqualTo(new[] { (1, 18), (0, 18), (2, 10), (3, 10) }));
        }

        [Test]
        public void The_grid_is_random_in_the_first_Race()
        {
            var grids = Enumerable.Range(0, 40).Select(lot => StartPlaces(new Cup(new[] { "Track" }, lot), Eight)).ToArray();
            foreach (var grid in grids) Assert.That(grid, Is.EquivalentTo(Enumerable.Range(0, 8)));
            for (var racer = 0; racer < 8; racer++)
                Assert.That(grids.Select(grid => grid[racer]).Distinct().Count(), Is.GreaterThan(5), "can start anywhere");
        }

        [Test]
        public void Asking_twice_for_the_first_grid_changes_nothing()
        {
            var cup = NewCup(races: 2);
            Assert.That(StartPlaces(cup, Eight), Is.EqualTo(StartPlaces(cup, Eight)));
        }

        [Test]
        public void Whoever_is_last_in_the_overall_standings_starts_at_the_front_afterwards()
        {
            var cup = NewCup(races: 3);
            cup.CountRace(new[] { "a", "b", "c", "d" });
            Assert.That(StartPlaces(cup, "a", "b", "c", "d"), Is.EqualTo(new[] { 3, 2, 1, 0 }));
            // 15, 14, 14 and 15.
            cup.CountRace(new[] { "d", "c", "b", "a" });
            Assert.That(StartPlaces(cup, "a", "b", "c", "d"), Is.EqualTo(new[] { 2, 0, 1, 3 }), "the last Race decides ties here as well");
        }

        [Test]
        public void Whoever_returns_still_has_their_points()
        {
            var cup = NewCup(races: 3);
            cup.CountRace(new[] { "a", "b", "c" });
            cup.CountRace(new[] { "b", "Bot" });
            var back = cup.LineUp(new[] { "b", "c", "a" });
            Assert.That(back.Select(entrant => entrant.Points), Is.EqualTo(new[] { 18, 6, 10 }));
            Assert.That(back.Select(entrant => entrant.StartPlace), Is.EqualTo(new[] { 2, 0, 1 }));
        }

        [Test]
        public void Whoever_was_not_in_the_last_Race_starts_ahead_of_others_with_as_many_points()
        {
            var cup = NewCup(races: 3);
            cup.CountRace(new[] { "a", "b" });
            cup.CountRace(new[] { "c", "b" });
            // All but b have 10.
            Assert.That(StartPlaces(cup, "c", "a", "b"), Is.EqualTo(new[] { 1, 0, 2 }));
        }

        [Test]
        public void Whoever_was_away_keeps_what_was_counted_for_the_Awards()
        {
            var cup = NewCup(races: 3);
            cup.CountRace(new[] { "a", "b" }, new[] { new AwardCounts { BumpsCaused = 4, SecondsInWater = 2.5f }, new AwardCounts { BumpsCaused = 1 } });
            cup.CountRace(new[] { "b", "c" }, new[] { new AwardCounts { BumpsCaused = 3 }, new AwardCounts { Ejections = 2 } });
            var back = cup.LineUp(new[] { "a", "b", "c", "d" });
            Assert.That(back.Select(entrant => entrant.Counts), Is.EqualTo(new[]
            {
                new AwardCounts { BumpsCaused = 4, SecondsInWater = 2.5f }, new AwardCounts { BumpsCaused = 3 }, new AwardCounts { Ejections = 2 }, new AwardCounts()
            }));
        }

        static int[] StartPlaces(Cup cup, params string[] racers) => cup.LineUp(racers).Select(entrant => entrant.StartPlace).ToArray();

        static Cup NewCup(int races) => new Cup(Enumerable.Range(1, races).Select(number => $"Track {number}").ToArray(), lot: 1);
    }
}
