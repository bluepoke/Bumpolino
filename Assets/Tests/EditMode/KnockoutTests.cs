using System.Collections.Generic;
using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Who is out of a Knockout and who wins, on a Track with six Checkpoints, 0 being the start and finish line.</summary>
    public class KnockoutTests
    {
        const int Checkpoints = 6;

        static readonly RaceClock Underway = new RaceClock { Phase = RacePhase.Underway, SecondsInPhase = 60f };

        RaceProgress[] vehicles;
        RaceConfiguration configuration;
        float now;

        [Test]
        public void It_takes_one_lap_less_than_there_are_Vehicles([Range(2, 8)] int count) => Assert.That(KnockoutRules.LapsFor(count), Is.EqualTo(count - 1));

        [Test]
        public void Nobody_can_start_one_alone_but_with_a_Bot_or_another_Player()
        {
            Assert.That(ContestRules.ProblemWith(ContestKind.Knockout, new Team[1], hasBots: false), Is.EqualTo(StartProblem.TooFewVehicles));
            Assert.That(ContestRules.ProblemWith(ContestKind.Knockout, new Team[1], hasBots: true), Is.Null);
            Assert.That(ContestRules.ProblemWith(ContestKind.Knockout, new Team[2], hasBots: false), Is.Null);
            Assert.That(ContestRules.ProblemWith(ContestKind.Race, new Team[1], hasBots: false), Is.Null, "a Race against nobody is possible");
        }

        [Test]
        public void The_last_one_of_every_lap_is_out_until_one_is_left([Range(2, 8)] int count)
        {
            LineUp(count);
            for (var lap = 1; lap < count; lap++)
            {
                var stillIn = count - lap + 1;
                // The one with the highest number is always the last one.
                for (var vehicle = 0; vehicle < stillIn - 1; vehicle++)
                {
                    Assert.That(Out(), Is.EqualTo(Enumerable.Range(stillIn, lap - 1)), "nobody before the last but one is there");
                    DriveLap(vehicle);
                }
                Assert.That(Out(), Is.EqualTo(Enumerable.Range(stillIn - 1, lap)));
                Assert.That(vehicles[stillIn - 1].OutAtPosition, Is.EqualTo(stillIn));
            }
            Assert.That(vehicles[0].HasFinished, Is.True);
            Assert.That(vehicles[0].FinishPosition, Is.EqualTo(1));
            Assert.That(Order(), Is.EqualTo(Enumerable.Range(0, count)), "the reverse order of going out");
        }

        [Test]
        public void Of_several_who_finish_a_lap_in_the_same_step_the_last_one_is_out([Range(2, 8)] int count)
        {
            LineUp(count);
            for (var vehicle = 0; vehicle < count; vehicle++) Pass(vehicle, 1, 2, 3, 4, 5);
            // In the order in which they pass the line, as the contest tells the rules.
            var order = Enumerable.Range(0, count).Reverse().ToArray();
            foreach (var vehicle in order) Pass(vehicle, 0);
            Assert.That(Out(), Is.EqualTo(new[] { 0 }));
            Assert.That(vehicles[0].OutAtPosition, Is.EqualTo(count));
            Assert.That(vehicles.Count(progress => progress.HasFinished), Is.EqualTo(count == 2 ? 1 : 0));
        }

        [Test]
        public void Whoever_is_lapped_goes_first_even_close_to_the_line()
        {
            LineUp(4);
            DriveLap(0);
            DriveLap(0);
            Pass(3, 1, 2, 3, 4, 5);
            DriveLap(1);
            Assert.That(Out(), Is.Empty, "two are still in their first lap");
            DriveLap(2);
            Assert.That(Out(), Is.EqualTo(new[] { 3 }));
            DriveLap(2);
            Assert.That(Out(), Is.EqualTo(new[] { 1, 3 }), "the second lap counts from the first one on");
        }

        [Test]
        public void Several_can_be_out_at_once_if_the_others_are_laps_ahead()
        {
            LineUp(4);
            foreach (var vehicle in new[] { 0, 0, 1, 1 }) DriveLap(vehicle);
            Assert.That(Out(), Is.Empty);
            DriveLap(2);
            Assert.That(Out(), Is.EqualTo(new[] { 2, 3 }));
            Assert.That((vehicles[3].OutAtPosition, vehicles[2].OutAtPosition), Is.EqualTo((4, 3)));
        }

        [Test]
        public void If_all_who_are_left_have_finished_the_lap_long_ago_the_one_behind_is_out()
        {
            LineUp(4);
            foreach (var vehicle in new[] { 0, 0, 0, 1, 1, 1 }) DriveLap(vehicle);
            Assert.That(vehicles.Select(progress => progress.FinishPosition), Is.EqualTo(new[] { 1, 2, 0, 0 }));
            Assert.That(Out(), Is.Empty, "the others drive on");
            DriveLap(2);
            Assert.That(Out(), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(Order(), Is.EqualTo(new[] { 0, 1, 2, 3 }));
        }

        [Test]
        public void When_the_time_is_up_all_but_the_first_are_out_in_their_order()
        {
            LineUp(5);
            foreach (var vehicle in new[] { 0, 1, 2, 3 }) DriveLap(vehicle);
            Assert.That(Out(), Is.EqualTo(new[] { 4 }));
            for (var lap = 2; lap <= 4; lap++) DriveLap(0);
            Pass(3, 1, 2);
            Pass(1, 1);
            Assert.That(Out(), Is.EqualTo(new[] { 4 }), "the others can still finish the lap");
            now = 90f;
            vehicles = KnockoutRules.ThrowOutAllButFirst(WithMetres(), now).ToArray();
            Assert.That(vehicles.Select(progress => progress.OutAtPosition), Is.EqualTo(new[] { 0, 3, 4, 2, 5 }));
            Assert.That(new[] { 1, 2, 3 }.Select(vehicle => vehicles[vehicle].WentOutAt), Is.All.EqualTo(90f));
            Assert.That(vehicles[4].WentOutAt, Is.Not.EqualTo(90f), "was out before");
            Assert.That(Order(), Is.EqualTo(new[] { 0, 3, 1, 2, 4 }));
        }

        [Test]
        public void Whoever_turns_around_behind_the_line_has_finished_the_lap_all_the_same()
        {
            LineUp(3);
            DriveLap(0);
            Step(0, new StepFacts { PassedCheckpoint = 0, Backwards = true });
            Pass(2, 1, 2, 3);
            DriveLap(1);
            Assert.That(Out(), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Nothing_counts_any_more_for_whoever_is_out()
        {
            LineUp(3);
            Pass(2, 3);
            Assert.That(vehicles[2].HasMissedCheckpoint, Is.True);
            now = 42f;
            DriveLap(0);
            DriveLap(1);
            var gone = vehicles[2];
            Assert.That((gone.IsOut, gone.WentOutAt, gone.HasMissedCheckpoint), Is.EqualTo((true, 42f, false)));
            var (after, events) = RaceRules.Step(configuration, Underway, gone, new StepFacts { PassedCheckpoint = 1, Accelerates = true, Mobility = Mobility.Helpless }, 100f);
            Assert.That((after, events), Is.EqualTo((gone, RaceEvents.None)));
        }

        [Test]
        public void It_is_over_as_soon_as_one_is_left_and_otherwise_soon_after_somebody_can_not_lose_any_more()
        {
            Assert.That(After(Underway, stillIn: 3, finished: 0), Is.EqualTo(RacePhase.Underway));
            Assert.That(After(Underway, stillIn: 1, finished: 1), Is.EqualTo(RacePhase.Over));
            Assert.That(After(Underway, stillIn: 3, finished: 1), Is.EqualTo(RacePhase.LastChance), "the others may not even drive");
            Assert.That(After(new RaceClock { Phase = RacePhase.LastChance }, stillIn: 1, finished: 1), Is.EqualTo(RacePhase.Over));

            static RacePhase After(RaceClock clock, int stillIn, int finished) => RaceRules.StepClock(clock, new RaceFacts { Vehicles = stillIn, Finished = finished }, 1f).Phase;
        }

        [Test]
        public void A_sign_shows_the_last_one_from_the_middle_of_the_lap_on()
        {
            LineUp(3);
            Assert.That(AtRisk(), Is.Null);
            Pass(0, 1, 2);
            Assert.That(AtRisk(), Is.Null);
            Pass(0, 3);
            Pass(1, 1);
            Assert.That(AtRisk(), Is.EqualTo(2));
            Pass(2, 1, 2);
            Assert.That(AtRisk(), Is.EqualTo(1), "it can still change");
            Pass(0, 4, 5, 0);
            Pass(2, 3, 4, 5, 0);
            Assert.That(Out(), Is.EqualTo(new[] { 1 }));
            Assert.That(AtRisk(), Is.Null, "in the next lap it begins anew");
            Pass(2, 1, 2, 3);
            Assert.That(AtRisk(), Is.EqualTo(0));
            Pass(2, 4, 5, 0);
            Assert.That(AtRisk(), Is.Null, "nobody is left who could go");
        }

        [Test]
        public void The_lap_in_which_somebody_went_out_follows_from_their_position() =>
            Assert.That(Enumerable.Range(2, 7).Select(position => KnockoutRules.LapOfGoingOut(8, position)), Is.EqualTo(new[] { 7, 6, 5, 4, 3, 2, 1 }));

        /// <summary>All of them right behind the start line, and over it.</summary>
        void LineUp(int count)
        {
            now = 0f;
            vehicles = new RaceProgress[count];
            configuration = new RaceConfiguration(KnockoutRules.LapsFor(count), Checkpoints);
            for (var i = 0; i < count; i++) Pass(i, 0);
        }

        void DriveLap(int vehicle) => Pass(vehicle, 1, 2, 3, 4, 5, 0);

        void Pass(int vehicle, params int[] checkpoints)
        {
            foreach (var checkpoint in checkpoints) Step(vehicle, new StepFacts { PassedCheckpoint = checkpoint });
        }

        void Step(int vehicle, StepFacts facts)
        {
            facts.AlreadyFinished = vehicles.Count(progress => progress.HasFinished);
            (vehicles[vehicle], _) = RaceRules.Step(configuration, Underway, vehicles[vehicle], facts, 0.1f);
            vehicles = KnockoutRules.ThrowOutLast(WithMetres(), configuration, now).ToArray();
        }

        IReadOnlyList<(RaceProgress, float)> WithMetres() => vehicles.Select(progress => (progress, 0f)).ToArray();

        IEnumerable<int> Order() => RaceRules.Order(WithMetres());

        int[] Out() => Enumerable.Range(0, vehicles.Length).Where(i => vehicles[i].IsOut).ToArray();

        int? AtRisk()
        {
            var order = Order().ToArray();
            return KnockoutRules.LastOne(order.Select(i => vehicles[i]).ToArray(), configuration) is { } last ? order[last] : (int?)null;
        }
    }
}
