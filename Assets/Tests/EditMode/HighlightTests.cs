using System;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Which moments of a contest are shown again as its Highlights.</summary>
    public class HighlightTests
    {
        [Test]
        public void There_are_none_if_nothing_worth_it_has_happened()
        {
            Assert.That(ChosenOf(), Is.Empty);
            Assert.That(HighlightRules.SecondsToShow(0), Is.Zero);
        }

        [Test]
        public void The_three_most_violent_Crashes_are_shown_as_they_followed_each_other()
        {
            Assert.That(ChosenOf(Crash(10f, 20f), Crash(20f, 15f), Crash(30f, 30f), Crash(40f, 16f), Crash(50f, 14f)).Select(chosen => chosen.Seconds),
                Is.EqualTo(new[] { 10f, 30f, 40f }));
        }

        [Test]
        public void A_Crash_with_a_Player_comes_before_a_more_violent_one_of_Bots_only()
        {
            Assert.That(ChosenOf(Crash(10f, 40f, hasPlayer: false), Crash(20f, 15f), Crash(30f, 30f, hasPlayer: false), Crash(40f, 14f), Crash(50f, 35f, hasPlayer: false))
                .Select(chosen => chosen.Seconds), Is.EqualTo(new[] { 10f, 20f, 40f }));
        }

        [Test]
        public void In_Autoball_Goals_come_first_and_then_Crashes()
        {
            Assert.That(ChosenOf(Crash(10f, 40f), Goal(20f), Crash(30f, 20f), Goal(40f)).Select(chosen => (chosen.Kind, chosen.Seconds)),
                Is.EqualTo(new[] { (HighlightKind.Goal, 20f), (HighlightKind.Goal, 40f), (HighlightKind.Crash, 10f) }));
        }

        [Test]
        public void Of_many_Goals_those_with_a_Player_are_shown_and_the_latest_as_they_have_decided_it()
        {
            Assert.That(ChosenOf(Goal(10f), Goal(20f, hasPlayer: false), Goal(30f), Goal(40f), Goal(50f, hasPlayer: false)).Select(chosen => chosen.Seconds),
                Is.EqualTo(new[] { 10f, 30f, 40f }));
            Assert.That(ChosenOf(Goal(10f), Goal(20f), Goal(30f), Goal(40f)).Select(chosen => chosen.Seconds), Is.EqualTo(new[] { 20f, 30f, 40f }));
        }

        [Test]
        public void In_a_Knockout_only_the_last_ejector_seat_is_shown_at_the_end_whoever_sits_in_it()
        {
            Assert.That(ChosenOf(Crash(10f, 20f), EjectorSeat(20f), Crash(30f, 30f), Crash(35f, 14f), EjectorSeat(40f, hasPlayer: false)).Select(chosen => (chosen.Kind, chosen.Seconds)),
                Is.EqualTo(new[] { (HighlightKind.Crash, 10f), (HighlightKind.Crash, 30f), (HighlightKind.EjectorSeat, 40f) }));
        }

        [Test]
        public void The_Drivers_who_are_ejected_by_the_same_Crash_are_seen_together()
        {
            var chosen = ChosenOf(Crash(10f, 20f, hasPlayer: false), Crash(10.2f, 25f, hasPlayer: false, at: 3f), Crash(10.4f, 15f, at: 5f));
            Assert.That(chosen.Select(one => (one.Seconds, one.Violence, one.HasPlayer)), Is.EqualTo(new[] { (10.2f, 25f, true) }));

            Assert.That(ChosenOf(Crash(10f, 20f), Crash(10.2f, 25f, at: 100f)).Count, Is.EqualTo(2), "somewhere else");
            Assert.That(ChosenOf(Crash(10f, 20f), Crash(15f, 25f)).Count, Is.EqualTo(2), "later");
        }

        [Test]
        public void A_Crash_in_front_of_the_goal_belongs_to_the_Goal([Values] bool isGoalFirst)
        {
            var (goal, crash) = (Goal(10f, hasPlayer: false), Crash(10.5f, 20f, at: 4f));
            var chosen = isGoalFirst ? ChosenOf(goal, crash) : ChosenOf(crash, goal);
            Assert.That(chosen.Select(one => (one.Kind, one.Seconds)), Is.EqualTo(new[] { (HighlightKind.Goal, 10f) }));
        }

        [Test]
        public void Each_takes_about_four_seconds_at_half_speed_and_all_together_less_than_fifteen()
        {
            Assert.That(HighlightRules.Speed, Is.EqualTo(0.5f));
            foreach (HighlightKind kind in Enum.GetValues(typeof(HighlightKind)))
            {
                Assert.That((HighlightRules.SecondsBefore(kind) + HighlightRules.SecondsAfter(kind)) / HighlightRules.Speed, Is.EqualTo(4f).Within(0.5f), kind.ToString());
                Assert.That(HighlightRules.SecondsBefore(kind), Is.GreaterThan(0.3f), "how it came to it");
            }
            Assert.That(HighlightRules.SecondsToShow(3), Is.InRange(12f, 15f).And.LessThan(15f));
        }

        [Test]
        public void Each_is_shown_as_long_as_it_lasts([Values] HighlightKind kind)
        {
            var secondsOnScreen = HighlightRules.SecondsToShow(1) - 2f * HighlightRules.SecondsBetween;
            Assert.That((HighlightRules.SecondsBefore(kind) + HighlightRules.SecondsAfter(kind)) / HighlightRules.Speed, Is.EqualTo(secondsOnScreen).Within(0.001f));
        }

        /// <summary>Tells the rules of one after the other, as they happen.</summary>
        static IReadOnlyList<Highlight> ChosenOf(params Highlight[] happened) =>
            happened.Aggregate((IReadOnlyList<Highlight>)new Highlight[0], HighlightRules.Choose);

        static Highlight Crash(float seconds, float violence, bool hasPlayer = true, float at = 0f) =>
            new Highlight(HighlightKind.Crash, seconds, (at, 0f, 0f), hasPlayer, violence);

        static Highlight Goal(float seconds, bool hasPlayer = true) => new Highlight(HighlightKind.Goal, seconds, (0f, 0f, 0f), hasPlayer);

        static Highlight EjectorSeat(float seconds, bool hasPlayer = true) => new Highlight(HighlightKind.EjectorSeat, seconds, (0f, 0f, 0f), hasPlayer);
    }
}
