using System.Linq;
using Bumpolino.Rules;
using NUnit.Framework;

namespace Bumpolino.Tests
{
    /// <summary>What counts as a shot that somebody has stopped in front of their own Goal.</summary>
    public class ShotStopTests
    {
        const int Attacker = 0;
        const int Defender = 1;
        const int OtherDefender = 3;

        ShotStops stops;

        [SetUp]
        public void Begin()
        {
            stops = new ShotStops();
            Look(null, Attacker);
            Look(Team.Dots);
        }

        [Test]
        public void Whoever_turns_a_shot_away_has_stopped_it_once()
        {
            Assert.That(Look(Team.Dots, Defender), Is.Null);
            Assert.That(LookOn(null, 1f, Defender), Is.EqualTo(new[] { Defender }), "however long they touch it");
        }

        [Test]
        public void A_touch_that_does_not_turn_the_Ball_away_is_not_enough()
        {
            Look(Team.Dots, Defender);
            Assert.That(LookOn(Team.Dots, 1f), Is.Empty);
        }

        [Test]
        public void Whoever_only_touches_a_Ball_that_goes_elsewhere_stops_nothing([Values(null, Team.Stripes)] Team? goalAhead)
        {
            Look(goalAhead);
            Look(goalAhead, Defender);
            Assert.That(LookOn(null, 1f), Is.Empty);
        }

        [Test]
        public void An_opponent_or_whoever_has_shot_it_there_themselves_stops_nothing()
        {
            Look(Team.Dots, Attacker);
            Assert.That(LookOn(null, 1f), Is.Empty);
            Look(Team.Dots, Defender);
            LookOn(null, 1f);
            Look(Team.Dots);
            Look(Team.Dots, Defender);
            Assert.That(LookOn(null, 1f), Is.Empty, "their own shot");
            Look(Team.Dots);
            Look(Team.Dots, OtherDefender);
            Assert.That(LookOn(null, 1f), Is.EqualTo(new[] { OtherDefender }), "that of the other one");
        }

        [Test]
        public void After_a_Goal_nothing_has_been_stopped()
        {
            Look(null, Defender);
            stops.Forget();
            Assert.That(LookOn(null, 1f), Is.Empty);
        }

        /// <summary>One step of the game. Even numbers play for the Stripes.</summary>
        int? Look(Team? goalAhead, params int[] touches) => stops.Step(goalAhead, touches.Select(vehicle => (vehicle, (Team)(vehicle % 2))).ToArray(), 1f / 60f);

        int[] LookOn(Team? goalAhead, float seconds, params int[] touches) =>
            Enumerable.Range(0, (int)(seconds * 60f)).Select(_ => Look(goalAhead, touches)).Where(stopped => stopped != null).Select(stopped => stopped.Value).ToArray();
    }
}
