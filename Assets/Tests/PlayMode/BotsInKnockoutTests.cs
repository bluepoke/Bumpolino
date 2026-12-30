using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>A whole Knockout of Bots on every Track.</summary>
    public class BotsInKnockoutTests
    {
        [TearDown]
        public void RestoreTime() => Time.captureDeltaTime = 0f;

        [UnityTest]
        public IEnumerator Eight_Bots_drive_until_one_is_left([Values("RaceCircuit", "City", "Desert", "Beach", "Mountains", "Forest", "PirateHarbour")] string scene)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions());
            yield return SceneManager.LoadSceneAsync(scene);
            var race = Object.FindAnyObjectByType<Race>();
            var bots = Object.FindAnyObjectByType<Bots>();
            Random.InitState(1);
            race.IsKnockout = true;
            bots.Choice = BotChoice.Mixed;
            bots.TakePlaces(8);
            race.SkipStart();
            Time.captureDeltaTime = 0.25f;

            var left = 8;
            for (var giveUp = Time.time + 1000f; race.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), $"takes too long, {left} are left");
                yield return null;
                var now = race.StillIn.Count();
                if (now == left) continue;
                Assert.That(now, Is.LessThan(left), "nobody comes back");
                left = now;
                TestContext.WriteLine($"{race.SecondsSinceGreen:F0} s: {left} are left");
                var standings = race.Standings;
                Assert.That(standings.Select(vehicle => vehicle.IsOut), Is.EqualTo(Enumerable.Range(0, 8).Select(i => i >= left)));
                // Usually only one more. Two at once if the leader is a whole lap ahead by then.
                Assert.That(standings.Skip(left).Select(race.LapOfGoingOut), Is.EqualTo(Enumerable.Range(1, 8 - left).Reverse()));
                Assert.That(race.StillIn.Select(vehicle => race.ProgressOf(vehicle).CheckpointsPassed), Is.All.GreaterThan((8 - left) * race.Track.Checkpoints.Count), "all others have finished that lap");
            }
            Assert.That(left, Is.EqualTo(1));
            Assert.That(race.ProgressOf(race.Standings[0]).HasFinished, Is.True);
            Assert.That(race.Standings.Select(race.PositionOf), Is.EqualTo(Enumerable.Range(1, 8)));
        }
    }
}
