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
    /// <summary>Whole Races of Bots on every Track but the race circuit, which has its own tests.</summary>
    [TestFixture("City"), TestFixture("Desert"), TestFixture("Beach"), TestFixture("Mountains"), TestFixture("Forest"), TestFixture("PirateHarbour")]
    public class BotsOnEveryTrackTests
    {
        readonly string scene;

        public BotsOnEveryTrackTests(string scene) => this.scene = scene;

        [TearDown]
        public void RestoreTime() => Time.captureDeltaTime = 0f;

        [UnityTest]
        public IEnumerator Bots_finish_a_Race([Values] BotLevel level) => LetBotsRace(scene, (BotChoice)level, WeatherChoice.Sun);

        /// <summary>Seven Bots go round a Track, refuel and hardly ever get stuck.</summary>
        internal static IEnumerator LetBotsRace(string scene, BotChoice choice, WeatherChoice weather)
        {
            RaceSetup.Current = new RaceSetup(new PlayerChoice[0], new GameOptions { Weather = weather });
            yield return SceneManager.LoadSceneAsync(scene);
            var track = Object.FindAnyObjectByType<Track>();
            var race = Object.FindAnyObjectByType<Race>();
            var bots = Object.FindAnyObjectByType<Bots>();
            Random.InitState(1);
            bots.Choice = choice;
            race.HasRefuelling = true;
            Time.captureDeltaTime = 0.25f;
            // Stands in the way all the time.
            Object.FindAnyObjectByType<LocalPlayers>().Join(new ScriptedControls());

            var (limped, refuelled, resets) = (new HashSet<Vehicle>(), new HashSet<Vehicle>(), 0);
            var places = new Dictionary<Vehicle, (Vector3 place, int swaps)>();
            var movedAt = new Dictionary<Vehicle, (Vector3 place, float time)>();
            var longestStop = 0f;
            var start = 0f;
            var winner = 0f;
            for (var giveUp = Time.time + 400f; race.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                yield return null;
                if (!race.Clock.IsRunning) start = Time.time;
                if (winner == 0f && race.Clock.Phase == RacePhase.LastChance) winner = Time.time - start;
                foreach (var vehicle in bots.Vehicles)
                {
                    if (race.ProgressOf(vehicle).IsLimping) limped.Add(vehicle);
                    if (track.IsInRefuellingBay(vehicle.transform.position)) refuelled.Add(vehicle);
                    // Farther than it can drive in that time. A Swap takes it as far.
                    var swaps = vehicle.GetComponent<PowerUps>().State.Swaps;
                    if (places.TryGetValue(vehicle, out var last) && last.swaps == swaps && Vector3.Distance(last.place, vehicle.transform.position) > 12f)
                    {
                        resets++;
                        TestContext.WriteLine($"Reset from {track.NearestPoint(last.place)} m, {last.place}");
                    }
                    places[vehicle] = (vehicle.transform.position, swaps);
                    if (!race.Clock.IsRunning || !movedAt.TryGetValue(vehicle, out var moved) || Vector3.Distance(moved.place, vehicle.transform.position) > 5f)
                        movedAt[vehicle] = (vehicle.transform.position, Time.time);
                    else longestStop = Mathf.Max(longestStop, Time.time - moved.time);
                }
            }
            var finished = bots.Vehicles.Count(vehicle => race.ProgressOf(vehicle).HasFinished);
            TestContext.WriteLine($"{choice} in {weather}: winner after {winner:F0} s, {finished} finished, {limped.Count} limped, {resets} Resets, longest stop {longestStop:F0} s");
            // The Race may end just before one that was bumped again and again gets there.
            Assert.That(finished, Is.GreaterThanOrEqualTo(6));
            Assert.That(bots.Vehicles.Select(vehicle => race.ProgressOf(vehicle).LapOf(race.Configuration)), Is.All.EqualTo(race.Configuration.Laps), "all are at least in their last lap");
            Assert.That(longestStop, Is.LessThan(12f), "nobody gets stuck");
            Assert.That(refuelled.Count, Is.EqualTo(7));
            Assert.That(limped.Count, Is.LessThanOrEqualTo(1));
            Assert.That(resets, Is.LessThanOrEqualTo(2), "hardly ever stuck");
        }
    }
}
