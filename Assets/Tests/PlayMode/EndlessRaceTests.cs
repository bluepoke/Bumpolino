using System.Collections;
using System.Collections.Generic;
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
    /// <summary>The Race behind the title.</summary>
    [TestFixture("RaceCircuit"), TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest")]
    public class EndlessRaceTests
    {
        const float Seconds = 480f;

        readonly string scene;

        public EndlessRaceTests(string scene) => this.scene = scene;

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
        }

        [UnityTest]
        public IEnumerator It_goes_on_and_on()
        {
            RaceSetup.Current = RaceSetup.ForShow(scene);
            Random.InitState(1);
            yield return SceneManager.LoadSceneAsync(scene);
            var race = Object.FindAnyObjectByType<Race>();
            Time.captureDeltaTime = 0.25f;
            yield return null;
            var refuelled = new HashSet<Vehicle>();
            var movedAt = new Dictionary<Vehicle, (Vector3 place, float time)>();
            var (longestStop, usedPowerUps) = (0f, false);
            for (var end = Time.time + Seconds; Time.time < end;)
            {
                yield return null;
                foreach (var vehicle in race.Standings)
                {
                    var place = vehicle.transform.position;
                    if (race.Track.IsInRefuellingBay(place)) refuelled.Add(vehicle);
                    usedPowerUps |= vehicle.GetComponent<PowerUps>().State.Carried != PowerUp.None;
                    if (!movedAt.TryGetValue(vehicle, out var moved) || Vector3.Distance(moved.place, place) > 5f) movedAt[vehicle] = (place, Time.time);
                    else longestStop = Mathf.Max(longestStop, Time.time - moved.time);
                }
            }
            var laps = race.Standings.Select(vehicle => race.ProgressOf(vehicle).LapOf(race.Configuration)).ToArray();
            TestContext.WriteLine($"laps {string.Join(", ", laps)}, longest stop {longestStop:F0} s");
            Assert.That(race.Clock.Phase, Is.EqualTo(RacePhase.Underway));
            Assert.That(laps.Length, Is.EqualTo(4));
            Assert.That(laps, Is.All.GreaterThan(GameOptions.MostLaps), "farther than in any other Race");
            Assert.That(refuelled.Count, Is.EqualTo(4));
            Assert.That(usedPowerUps, Is.True);
            Assert.That(longestStop, Is.LessThan(20f), "nobody gets stuck");
        }
    }
}
