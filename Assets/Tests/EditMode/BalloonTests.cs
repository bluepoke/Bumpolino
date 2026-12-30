using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>Where a Balloon goes, and when it drops a tomato.</summary>
    public class BalloonTests
    {
        // From the first to the last, with the numbers of their Player Markers.
        static readonly (int marker, bool isNeighbour)[] StillIn = { (4, false), (2, true), (7, false), (1, true) };

        [Test]
        public void It_is_at_first_above_the_first_one_of_the_same_PC()
        {
            Assert.That(Open(StillIn).Above, Is.EqualTo(2));
        }

        [Test]
        public void It_is_above_the_first_one_of_all_if_nobody_of_the_same_PC_is_still_in()
        {
            Assert.That(Open(StillIn.Where(one => !one.isNeighbour).ToArray()).Above, Is.EqualTo(4));
        }

        [Test]
        public void Steering_right_leads_to_the_one_ahead_and_left_to_the_one_behind([Values(-1f, 1f)] float steer)
        {
            var state = Open(StillIn);
            var seen = Enumerable.Range(0, 4).Select(_ => (state = Steer(Steer(state, 0f), steer)).Above).ToArray();
            Assert.That(seen, Is.EqualTo(steer > 0f ? new[] { 4, 1, 7, 2 } : new[] { 7, 1, 4, 2 }), "all the way round");
        }

        [Test]
        public void It_moves_on_once_until_the_steering_is_let_go()
        {
            var state = Steer(Steer(Open(StillIn), 0f), 1f);
            foreach (var steer in new[] { 1f, 0.4f, 1f }) state = Steer(state, steer);
            Assert.That(state.Above, Is.EqualTo(4));
        }

        [Test]
        public void Whoever_still_steers_and_holds_the_button_from_driving_does_nothing_yet()
        {
            var state = Open(StillIn);
            bool drops;
            (state, drops) = BalloonRules.Step(state, 1f, true, StillIn, 20f);
            Assert.That((state.Above, drops), Is.EqualTo((2, false)));
        }

        [Test]
        public void It_goes_to_another_one_when_the_one_below_is_out()
        {
            var state = BalloonRules.Step(Open(StillIn), 0f, false, StillIn.Where(one => one.marker != 2).ToArray(), 1f).state;
            Assert.That(state.Above, Is.EqualTo(1), "of the same PC again");
        }

        [Test]
        public void It_stays_where_it_is_when_the_standings_change()
        {
            var state = BalloonRules.Step(Open(StillIn), 0f, false, StillIn.Reverse().ToArray(), 1f).state;
            Assert.That(state.Above, Is.EqualTo(2));
        }

        [Test]
        public void A_tomato_drops_at_most_every_8_seconds_and_never_before_it_has_opened()
        {
            var state = Open(StillIn, now: 100f);
            var dropped = new System.Collections.Generic.List<float>();
            // Somebody who presses the button all the time.
            for (var i = 1; i <= 400; i++)
            {
                var now = 100f + i * 0.05f;
                bool drops;
                (state, drops) = BalloonRules.Step(state, 0f, i % 2 == 0, StillIn, now);
                if (drops) dropped.Add(now);
            }
            Assert.That(dropped, Has.Count.EqualTo(3));
            Assert.That(dropped[0], Is.EqualTo(102.5f).Within(0.11f));
            Assert.That(dropped[1] - dropped[0], Is.EqualTo(8f).Within(0.11f).And.GreaterThan(7.99f));
            Assert.That(dropped[2] - dropped[1], Is.EqualTo(8f).Within(0.11f).And.GreaterThan(7.99f));
        }

        [Test]
        public void Holding_the_button_drops_only_one()
        {
            var state = Open(StillIn);
            var count = 0;
            for (var i = 1; i <= 400; i++)
            {
                bool drops;
                (state, drops) = BalloonRules.Step(state, 0f, i > 100, StillIn, i * 0.05f);
                if (drops) count++;
            }
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void How_much_of_the_next_tomato_is_there_grows_until_it_is_ready()
        {
            var state = Open(StillIn);
            state = BalloonRules.Step(state, 0f, false, StillIn, 9f).state;
            Assert.That(BalloonRules.ShareOfTomato(state, 9f), Is.EqualTo(1f));
            state = BalloonRules.Step(state, 0f, true, StillIn, 10f).state;
            Assert.That(BalloonRules.ShareOfTomato(state, 10f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(BalloonRules.ShareOfTomato(state, 14f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(BalloonRules.ShareOfTomato(state, 18f), Is.EqualTo(1f).Within(0.001f));
        }

        static BalloonState Open((int, bool)[] stillIn, float now = 0f) => BalloonRules.Step(default, 0.8f, true, stillIn, now).state;

        static BalloonState Steer(BalloonState state, float steer) => BalloonRules.Step(state, steer, false, StillIn, 1f).state;
    }
}
