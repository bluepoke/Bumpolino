using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Networking;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bumpolino.Tests
{
    /// <summary>Opens a network game in the test area as the Host and plays it in real time.</summary>
    public class NetworkGameTests
    {
        const ushort Port = 7991;

        NetworkGame game;

        [UnitySetUp]
        public IEnumerator LoadTestArea()
        {
            yield return SceneManager.LoadSceneAsync("TestArea");
            game = Object.FindAnyObjectByType<NetworkGame>();
        }

        [UnityTearDown]
        public IEnumerator Leave()
        {
            game.Leave();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Each_Player_on_the_Host_drives_their_own_Vehicle()
        {
            var first = new ScriptedControls { Input = { Throttle = 1f } };
            var second = new ScriptedControls { Input = { Throttle = -1f } };
            game.Host(Port, first, second);
            yield return new WaitForSeconds(0.2f);

            var vehicles = VehiclesInOrder();
            Assert.That(vehicles.Length, Is.EqualTo(2), "one Vehicle for each Player");
            var starts = vehicles.Select(vehicle => vehicle.transform.position.x).ToArray();
            yield return new WaitForSeconds(0.8f);

            Assert.That(vehicles[0].transform.position.x, Is.GreaterThan(starts[0] + 3f), "drives forwards");
            Assert.That(vehicles[1].transform.position.x, Is.LessThan(starts[1] - 1f), "reverses");
        }

        [UnityTest]
        public IEnumerator Every_Vehicle_has_a_Player_Marker_of_its_own()
        {
            Assert.That(Object.FindAnyObjectByType<Vehicle>().GetComponent<MarkerBearer>().Marker, Is.Not.Null, "when driving alone");

            game.Host(Port, new ScriptedControls(), new ScriptedControls(), new ScriptedControls());
            yield return new WaitForSeconds(0.2f);

            var markers = VehiclesInOrder().Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker).ToArray();
            Assert.That(markers.Length, Is.EqualTo(3));
            Assert.That(markers, Has.None.Null);
            Assert.That(markers.Distinct().Count(), Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator Drives_as_fast_as_without_a_network_game()
        {
            game.Host(Port, new ScriptedControls { Input = { Throttle = 1f } });
            yield return new WaitForSeconds(0.2f);
            var vehicle = VehiclesInOrder().Single().GetComponent<Vehicle>();
            yield return new WaitForSeconds(1.6f);

            Assert.That(vehicle.ForwardSpeed, Is.EqualTo(vehicle.Stats.topSpeed).Within(1f));
        }

        [UnityTest]
        public IEnumerator Leaving_returns_to_driving_alone()
        {
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.2f);
            game.Leave();
            yield return new WaitForSeconds(0.2f);

            Assert.That(Object.FindObjectsByType<NetworkVehicle>(), Is.Empty);
            Assert.That(Object.FindObjectsByType<Vehicle>().Length, Is.EqualTo(1));
            Assert.That(Physics.simulationMode, Is.EqualTo(SimulationMode.FixedUpdate));
        }

        [UnityTest]
        public IEnumerator Loose_Obstacles_can_be_pushed_and_stay_where_they_land()
        {
            var inScene = Object.FindObjectsByType<LooseObstacle>().Length;
            var controls = new ScriptedControls();
            game.Host(Port, controls);
            yield return new WaitForSeconds(0.2f);

            var obstacles = Object.FindObjectsByType<LooseObstacle>();
            Assert.That(obstacles.Length, Is.EqualTo(inScene), "each one takes part exactly once");
            Assert.That(obstacles.All(obstacle => obstacle.GetComponent<GhostObject>()), Is.True, "all of them are shared");

            var pushed = obstacles[0].transform;
            var start = VehiclesInOrder().Single().transform.TransformPoint(0f, 0f, 7f);
            pushed.position = start;
            controls.Input.Throttle = 1f;
            yield return new WaitForSeconds(1f);
            controls.Input = new VehicleInput { Handbrake = true };
            // Which kind this one is depends on the order in the scene. Barrels can topple over, rock and roll for a while.
            var body = pushed.GetComponent<Rigidbody>();
            var atRest = 0f;
            for (var waited = 0f; waited < 15f && atRest < 0.5f; waited += Time.deltaTime)
            {
                yield return null;
                var isMoving = body.linearVelocity.magnitude > 0.01f || body.angularVelocity.magnitude > 0.01f;
                atRest = isMoving ? 0f : atRest + Time.deltaTime;
            }
            Assert.That(atRest, Is.GreaterThanOrEqualTo(0.5f), "comes to rest");
            var landed = pushed.position;
            yield return new WaitForSeconds(0.5f);

            Assert.That(Vector3.Distance(landed, start), Is.GreaterThan(3f), "pushed away");
            Assert.That(Vector3.Distance(pushed.position, landed), Is.LessThan(0.01f), "stays");
        }

        [UnityTest]
        public IEnumerator A_network_game_starts_with_Loose_Obstacles_in_their_places()
        {
            var alone = Object.FindObjectsByType<LooseObstacle>();
            var places = alone.Select(obstacle => obstacle.transform.position).ToArray();
            alone[0].GetComponent<Rigidbody>().position += Vector3.right * 2f;
            yield return new WaitForSeconds(0.1f);
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.2f);

            foreach (var obstacle in Object.FindObjectsByType<LooseObstacle>())
                Assert.That(places.Min(place => Vector3.Distance(place, obstacle.transform.position)), Is.LessThan(0.1f));

            game.Leave();
            yield return new WaitForSeconds(0.2f);
            Assert.That(Object.FindObjectsByType<LooseObstacle>(), Is.EquivalentTo(alone));
        }

        [UnityTest]
        public IEnumerator Nobody_starts_inside_a_Loose_Obstacle()
        {
            game.Host(Port, new ScriptedControls(), new ScriptedControls());
            yield return new WaitForSeconds(0.2f);
            var secondPlace = VehiclesInOrder()[1].transform.position;
            game.Leave();
            yield return null;

            Object.Instantiate(Object.FindAnyObjectByType<LooseObstacle>(), secondPlace, Quaternion.identity);
            game.Host(Port, new ScriptedControls(), new ScriptedControls());
            yield return new WaitForSeconds(0.2f);

            foreach (var vehicle in VehiclesInOrder())
                Assert.That(Vector3.Distance(vehicle.transform.position, secondPlace), Is.GreaterThan(3f));
        }

        [UnityTest]
        public IEnumerator A_Bump_makes_only_the_Bumped_Driver_swear_and_counts_once()
        {
            var controls = new ScriptedControls();
            game.Host(Port, new ScriptedControls(), controls);
            yield return new WaitForSeconds(0.2f);
            var vehicles = VehiclesInOrder();
            var causes = new List<Vehicle>();
            foreach (var vehicle in vehicles) vehicle.GetComponent<BumpCounter>().Bumped += causes.Add;
            vehicles[1].transform.position = vehicles[0].transform.TransformPoint(0f, 0f, -10f);
            controls.Input.Throttle = 1f;
            yield return new WaitForSeconds(1.2f);

            Assert.That(vehicles.Select(vehicle => vehicle.GetComponent<BumpCounter>().BumpsTaken), Is.EqualTo(new[] { 1, 0 }));
            Assert.That(causes, Is.EqualTo(new[] { vehicles[1].GetComponent<Vehicle>() }), "caused once");
            Assert.That(vehicles.Select(vehicle => vehicle.GetComponent<SwearingDriver>().IsSwearing), Is.EqualTo(new[] { true, false }));
        }

        [UnityTest]
        public IEnumerator A_Crash_ejects_both_Drivers_who_drive_on_afterwards()
        {
            var controls = new[] { new ScriptedControls(), new ScriptedControls() };
            game.Host(Port, controls);
            yield return new WaitForSeconds(0.2f);
            var vehicles = VehiclesInOrder();
            var ejections = vehicles.Select(vehicle => vehicle.GetComponent<Ejection>()).ToArray();
            var causes = new List<Vehicle>();
            foreach (var vehicle in vehicles) vehicle.GetComponent<BumpCounter>().Crashed += causes.Add;
            var start = vehicles[0].transform;
            vehicles[1].transform.SetPositionAndRotation(start.TransformPoint(0f, 0f, 24f), start.rotation * Quaternion.Euler(0f, 180f, 0f));
            foreach (var control in controls) control.Input.Throttle = 1f;
            for (var waited = 0f; waited < 3f && !ejections[0].State.IsDriverOut; waited += Time.deltaTime) yield return null;
            Assert.That(ejections.Select(ejection => ejection.State.IsDriverOut), Is.EqualTo(new[] { true, true }));
            Assert.That(causes, Is.EquivalentTo(vehicles.Select(vehicle => vehicle.GetComponent<Vehicle>())), "each has caused one");

            foreach (var control in controls) control.Input.Throttle = -1f;
            yield return new WaitForSeconds(5f);
            Assert.That(ejections.Select(ejection => ejection.State.IsDriverOut), Is.EqualTo(new[] { false, false }));
            Assert.That(vehicles[0].GetComponent<Vehicle>().ForwardSpeed, Is.LessThan(-2f), "drives again");
        }

        [UnityTest]
        public IEnumerator Power_Ups_are_collected_from_shared_crates_and_used()
        {
            var inScene = Object.FindObjectsByType<PowerUpCrate>().Length;
            var controls = new ScriptedControls();
            game.Host(Port, controls);
            yield return new WaitForSeconds(0.2f);
            var crates = Object.FindObjectsByType<PowerUpCrate>();
            Assert.That(crates.Length, Is.EqualTo(inScene), "each one takes part exactly once");
            Assert.That(crates.All(crate => crate.GetComponent<GhostObject>()), Is.True, "all of them are shared");

            var vehicle = VehiclesInOrder().Single();
            var powerUps = vehicle.GetComponent<PowerUps>();
            vehicle.transform.position = crates[0].transform.position;
            for (var waited = 0f; waited < 1f && crates[0].IsThere; waited += Time.deltaTime) yield return null;
            Assert.That(powerUps.State.Carried, Is.Not.EqualTo(PowerUp.None));

            var held = powerUps.State;
            held.Carried = PowerUp.OilSlick;
            powerUps.GetType().GetProperty("State").SetValue(powerUps, held);
            controls.Input.UsePowerUp = true;
            yield return new WaitForSeconds(0.2f);
            Assert.That(powerUps.State.Carried, Is.EqualTo(PowerUp.None), "is used");
            var slick = Object.FindObjectsByType<OilSlick>().Single();
            Assert.That(slick.GetComponent<GhostObject>(), "is shared");

            game.Leave();
            yield return new WaitForSeconds(0.2f);
            Assert.That(Object.FindObjectsByType<OilSlick>(), Is.Empty);
            Assert.That(Object.FindObjectsByType<PowerUpCrate>().Length, Is.EqualTo(inScene));
        }

        [UnityTest]
        public IEnumerator A_giant_car_and_a_punch_have_their_effect_in_a_network_game()
        {
            var controls = new ScriptedControls();
            game.Host(Port, controls, new ScriptedControls());
            yield return new WaitForSeconds(0.2f);
            var vehicles = VehiclesInOrder();
            var powerUps = vehicles[0].GetComponent<PowerUps>();
            vehicles[1].transform.position = vehicles[0].transform.TransformPoint(0f, 0f, 9f);
            var start = vehicles[1].transform.position;
            powerUps.TryCollect(PowerUp.BoxingGlove);
            yield return new WaitForSeconds(0.1f);
            controls.Input.UsePowerUp = true;
            yield return new WaitForSeconds(0.8f);
            Assert.That(Vector3.Distance(vehicles[1].transform.position, start), Is.GreaterThan(2f), "is pushed away");
            Assert.That(vehicles[1].GetComponent<BumpCounter>().BumpsTaken, Is.EqualTo(1));

            controls.Input.UsePowerUp = false;
            powerUps.TryCollect(PowerUp.GiantCar);
            yield return new WaitForSeconds(0.1f);
            controls.Input.UsePowerUp = true;
            yield return new WaitForSeconds(1f);
            Assert.That(vehicles[0].transform.localScale.x, Is.GreaterThan(1.4f), "is larger");
        }

        [UnityTest]
        public IEnumerator A_magnet_and_a_scare_horn_have_their_effect_in_a_network_game()
        {
            var controls = new ScriptedControls();
            game.Host(Port, controls, new ScriptedControls());
            yield return new WaitForSeconds(0.2f);
            var vehicles = VehiclesInOrder();
            var powerUps = vehicles.Select(vehicle => vehicle.GetComponent<PowerUps>()).ToArray();
            vehicles[1].transform.position = vehicles[0].transform.TransformPoint(0f, 0f, 20f);
            powerUps[0].TryCollect(PowerUp.Magnet);
            yield return new WaitForSeconds(0.1f);
            controls.Input.UsePowerUp = true;
            for (var waited = 0f; waited < 4f && (waited < 0.5f || powerUps[0].State.HasMagnet); waited += Time.deltaTime) yield return null;
            Assert.That(Distance(), Is.InRange(3f, 8f), "is pulled up to the other one");

            controls.Input.UsePowerUp = false;
            powerUps[0].TryCollect(PowerUp.ScareHorn);
            yield return new WaitForSeconds(0.1f);
            var before = Distance();
            controls.Input.UsePowerUp = true;
            yield return new WaitForSeconds(0.8f);
            Assert.That(Distance(), Is.GreaterThan(before + 1.5f), "is pushed away");
            Assert.That(vehicles.Select(vehicle => vehicle.GetComponent<BumpCounter>().BumpsTaken), Is.EqualTo(new[] { 0, 0 }));

            float Distance() => Vector3.Distance(vehicles[0].transform.position, vehicles[1].transform.position);
        }

        [Test]
        public void Every_choice_of_Bots_reaches_the_other_PCs([Values] BotChoice choice, [Values] bool hasBots)
        {
            var bots = hasBots ? choice : (BotChoice?)null;
            var sent = SentOptions.Of(new GameOptions { Bots = bots, Arena = "Scrapyard" }, "City");
            Assert.That(IsPossible(sent), Is.True);
            Assert.That(sent.ToOptions().Bots, Is.EqualTo(bots));
        }

        [Test]
        public void Every_choice_of_the_Weather_reaches_the_other_PCs([Values] WeatherChoice choice)
        {
            var sent = SentOptions.Of(new GameOptions { Weather = choice, Arena = "Scrapyard" }, "City");
            Assert.That(IsPossible(sent), Is.True);
            Assert.That(sent.ToOptions().Weather, Is.EqualTo(choice));
            sent.Weather = (WeatherChoice)77;
            Assert.That(IsPossible(sent), Is.False, "another PC can send anything");
        }

        [Test]
        public void The_other_PCs_know_the_Track_and_the_Arena_and_which_of_them_counts([Values] ContestKind contest)
        {
            var chosen = new GameOptions { Contest = contest, Track = "City", Arena = "Scrapyard" };
            var sent = SentOptions.Of(chosen, chosen.Venue);
            Assert.That(IsPossible(sent), Is.True);
            var arrived = sent.ToOptions();
            Assert.That((arrived.Contest, arrived.Track, arrived.Arena), Is.EqualTo((contest, "City", "Scrapyard")));
            var isDerby = contest == ContestKind.Derby;
            var isAutoball = contest == ContestKind.Autoball;
            Assert.That(arrived.Venue, Is.EqualTo(isAutoball ? "Stadium" : isDerby ? "Scrapyard" : "City"));
            if (!isAutoball) Assert.That(IsPossible(SentOptions.Of(chosen, isDerby ? "City" : "Scrapyard")), Is.False, "a Derby only in an Arena, and a Race only on a Track");
            sent.Contest = (ContestKind)77;
            Assert.That(IsPossible(sent), Is.False, "another PC can send anything");
        }

        static bool IsPossible(SentOptions sent) => sent.IsPossible(new[] { "City" }, new[] { "Scrapyard" });

        [Test]
        public void The_other_PCs_hear_of_it_when_the_Host_has_drawn_other_Weather()
        {
            var before = new LobbyMessage { Race = 2, Options = SentOptions.Of(new GameOptions { Weather = WeatherChoice.Random }, "City") };
            var after = before;
            after.Weather = Weather.Rain;
            Assert.That(after.IsSameAs(before), Is.False);
        }

        [Test]
        public void The_Host_shares_everything_about_Power_Ups()
        {
            object state = new PowerUpState();
            var number = 1;
            foreach (var field in typeof(PowerUpState).GetFields())
                field.SetValue(state, field.FieldType == typeof(float) ? (float)number++ : field.FieldType == typeof(int) ? number++ : field.FieldType == typeof(bool) ? true : (object)PowerUp.JumpSpring);
            var powerUps = Object.FindAnyObjectByType<PowerUps>();
            powerUps.Accept((PowerUpState)state);
            var snapshot = PowerUpSnapshot.Of(powerUps);
            powerUps.Accept(default);
            snapshot.HandTo(powerUps);
            Assert.That(powerUps.State, Is.EqualTo(state));
        }

        [UnityTest]
        public IEnumerator Bots_on_the_Host_fill_the_free_places_and_drive()
        {
            game.Host(Port, new ScriptedControls());
            game.FillWithBots(NetworkMeasurement.LayOutOval(), BotLevel.Medium);
            yield return new WaitForSeconds(0.2f);

            var vehicles = VehiclesInOrder();
            Assert.That(vehicles.Select(vehicle => vehicle.Place), Is.EqualTo(Enumerable.Range(0, NetworkGame.MostVehicles)));
            Assert.That(vehicles.Count(vehicle => vehicle.IsDrivenHere), Is.EqualTo(1), "Bots belong to no Player");
            Assert.That(vehicles.Select(vehicle => vehicle.GetComponent<MarkerBearer>().Marker).Distinct().Count(), Is.EqualTo(8));
            var starts = vehicles.Select(vehicle => vehicle.transform.position).ToArray();
            yield return new WaitForSeconds(4f);

            var moved = vehicles.Select((vehicle, i) => Vector3.Distance(vehicle.transform.position, starts[i])).ToArray();
            Assert.That(moved.Skip(1).Count(metres => metres > 5f), Is.GreaterThanOrEqualTo(6), string.Join(", ", moved));
        }

        [UnityTest]
        public IEnumerator The_moving_Obstacle_is_where_the_tick_says([Values("Road Sweeper", "Tram", "Tumbleweed", "Crab", "Rolling Rock")] string kind)
        {
            NetworkMeasurement.LayOutOval();
            Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{kind}.prefab"));
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.3f);

            var shared = Object.FindObjectsByType<MovingObstacle>();
            Assert.That(shared.Length, Is.EqualTo(1), "only the one for all PCs is left");
            var start = shared[0].transform.position;
            var startTick = Netcode.Tick.TickIndexForValidTick;
            yield return new WaitForSeconds(1f);

            var tick = Netcode.Tick.TickIndexForValidTick;
            // About 5 or 6 m/s along the road. A crab that turns round now and then gets less far.
            Assert.That(Vector3.Distance(shared[0].transform.position, start) / ((tick - startTick) / 60f), Is.InRange(1f, 8f), "m/s");
            var track = Object.FindAnyObjectByType<Track>();
            var point = track.NearestPoint(shared[0].transform.position);
            Assert.That(shared[0].LaneIn(0f, point), Is.EqualTo(track.LaneOf(shared[0].transform.position, point)).Within(0.3f), "what Bots expect");
            var expected = shared[0].PoseAt(tick / 60d).position;
            // Shown up to a tick or two late.
            Assert.That(Vector3.Distance(shared[0].transform.position, expected), Is.LessThan(0.3f));

            game.Leave();
            yield return null;
            Assert.That(Object.FindObjectsByType<MovingObstacle>().Length, Is.EqualTo(1), "the one for driving alone is back");
        }

        [UnityTest]
        public IEnumerator Several_moving_Obstacles_of_a_kind_keep_their_distance()
        {
            NetworkMeasurement.LayOutOval();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tumbleweed.prefab");
            foreach (var metres in new[] { 10f, 60f }) Object.Instantiate(prefab).GetComponent<MovingObstacle>().StartsAt = metres;
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.5f);

            var shared = Object.FindObjectsByType<MovingObstacle>();
            Assert.That(shared.Select(obstacle => obstacle.StartsAt), Is.EquivalentTo(new[] { 10f, 60f }));
            Assert.That(Vector3.Distance(shared[0].transform.position, shared[1].transform.position), Is.GreaterThan(15f));
        }

        [UnityTest]
        public IEnumerator The_crane_swings_its_wreck_where_the_tick_says()
        {
            NetworkMeasurement.LayOutOval();
            Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Swinging Wreck.prefab"));
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.3f);

            var shared = Object.FindObjectsByType<SwingingWreck>();
            Assert.That(shared.Length, Is.EqualTo(1), "only the one for all PCs is left");
            // Until it has left the end where it rests.
            yield return new WaitForSeconds(2.5f);
            var expected = shared[0].PoseAt(Netcode.Tick.TickIndexForValidTick / 60d).position;
            Assert.That(Vector3.Distance(shared[0].transform.position, shared[0].PoseAt(0d).position), Is.GreaterThan(2f), "is on its way");
            // Shown up to a tick or two late, and faster than others.
            Assert.That(Vector3.Distance(shared[0].transform.position, expected), Is.LessThan(0.6f));

            game.Leave();
            yield return null;
            Assert.That(Object.FindObjectsByType<SwingingWreck>().Length, Is.EqualTo(1), "the one for driving alone is back");
        }

        [UnityTest]
        public IEnumerator The_kraken_swings_its_arm_where_the_tick_says()
        {
            NetworkMeasurement.LayOutOval();
            Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Kraken Arm.prefab"));
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(0.3f);

            var shared = Object.FindObjectsByType<KrakenArm>();
            Assert.That(shared.Length, Is.EqualTo(1), "only the one for all PCs is left");
            // Until it has left the end where it rests.
            yield return new WaitForSeconds(3.5f);
            var expected = shared[0].PoseAt(Netcode.Tick.TickIndexForValidTick / 60d).position;
            Assert.That(Vector3.Distance(shared[0].transform.position, shared[0].PoseAt(0d).position), Is.GreaterThan(2f), "is on its way");
            // Shown up to a tick or two late.
            Assert.That(Vector3.Distance(shared[0].transform.position, expected), Is.LessThan(1f));

            game.Leave();
            yield return null;
            Assert.That(Object.FindObjectsByType<KrakenArm>().Length, Is.EqualTo(1), "the one for driving alone is back");
        }

        [UnityTest]
        public IEnumerator Every_cannonball_lands_where_its_own_shot_is_aimed_at()
        {
            NetworkMeasurement.LayOutOval();
            var fort = LayOutFort(20f, 60f);
            for (var shot = 0; shot < fort.ShotCount; shot++)
                Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cannonball.prefab")).GetComponent<Cannonball>().Shot = shot;
            game.Host(Port, new ScriptedControls());
            yield return new WaitForSeconds(1f);

            var shared = Object.FindObjectsByType<Cannonball>().OrderBy(ball => Vector3.Distance(ball.transform.position, fort.TargetOf(0).position)).ToArray();
            Assert.That(shared.Length, Is.EqualTo(2), "only the ones for all PCs are left");
            for (var shot = 0; shot < 2; shot++)
            {
                Assert.That(shared[shot].Shot, Is.EqualTo(shot));
                Assert.That(Vector3.Distance(shared[shot].transform.position, fort.TargetOf(shot).position), Is.LessThan(3f));
            }

            game.Leave();
            yield return null;
            Assert.That(Object.FindObjectsByType<Cannonball>().Length, Is.EqualTo(2), "the ones for driving alone are back");
        }

        /// <param name="targets">m along the road</param>
        static Fort LayOutFort(params float[] targets)
        {
            var fort = new GameObject("Fort").AddComponent<Fort>();
            var layout = new UnityEditor.SerializedObject(fort);
            layout.FindProperty("track").objectReferenceValue = Object.FindAnyObjectByType<Track>();
            var shots = layout.FindProperty("shots");
            shots.arraySize = targets.Length;
            for (var i = 0; i < targets.Length; i++)
            {
                shots.GetArrayElementAtIndex(i).FindPropertyRelative("muzzle").objectReferenceValue = fort.transform;
                shots.GetArrayElementAtIndex(i).FindPropertyRelative("metres").floatValue = targets[i];
            }
            layout.ApplyModifiedPropertiesWithoutUndo();
            return fort;
        }

        static NetworkVehicle[] VehiclesInOrder() =>
            Object.FindObjectsByType<NetworkVehicle>().OrderBy(vehicle => vehicle.Place).ToArray();
    }
}
