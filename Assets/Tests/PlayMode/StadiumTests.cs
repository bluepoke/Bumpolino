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
    /// <summary>How the Ball, the Goals and the kick-off work in the stadium, faster than real time.</summary>
    public class StadiumTests
    {
        static readonly VehicleInput FullThrottle = new VehicleInput { Throttle = 1f };

        Autoball autoball;
        Arena arena;
        Ball ball;

        [UnitySetUp]
        public IEnumerator LoadStadium()
        {
            yield return TestScene.Load("Stadium");
            autoball = Object.FindAnyObjectByType<Autoball>();
            arena = autoball.Arena;
            ball = autoball.Ball;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Restore()
        {
            Time.captureDeltaTime = 0f;
            TestSetup.Reset();
            TestScene.RestorePhysics();
        }

        [Test]
        public void Two_Teams_of_the_same_size_start_alike_in_their_own_halves()
        {
            var vehicles = Join(6);
            Assert.That(autoball.HasRoom, Is.False);
            var stripes = vehicles.Where(vehicle => autoball.TeamOf(vehicle) == Team.Stripes).ToArray();
            var dots = vehicles.Except(stripes).ToArray();
            Assert.That(stripes.Length, Is.EqualTo(3));
            Assert.That(stripes, Has.All.Matches<Vehicle>(vehicle => vehicle.transform.position.x < arena.Middle.x - 10f));
            Assert.That(dots, Has.All.Matches<Vehicle>(vehicle => vehicle.transform.position.x > arena.Middle.x + 10f));
            Assert.That(stripes.Select(MetresToBall), Is.EquivalentTo(dots.Select(MetresToBall)).Using<float>((a, b) => Mathf.Abs(a - b) < 0.1f ? 0 : 1));
            foreach (var vehicle in vehicles)
            {
                Assert.That(Vector3.Angle(vehicle.transform.forward, Vector3.ProjectOnPlane(arena.Middle - vehicle.transform.position, Vector3.up)), Is.LessThan(1f), "faces the Ball");
                Assert.That(vehicles.Where(other => other != vehicle).Min(other => Vector3.Distance(other.transform.position, vehicle.transform.position)), Is.GreaterThan(5f));
            }
        }

        [Test]
        public void No_crate_has_a_Magnet_a_Bee_Swarm_or_a_Swap_but_all_the_others_are_there()
        {
            var vehicle = Join(1)[0];
            Random.InitState(1);
            var found = TestScene.FoundIn(Object.FindAnyObjectByType<PowerUpCrate>(), vehicle, 120).Distinct();
            Assert.That(found, Is.EquivalentTo(new[] { PowerUp.Turbo, PowerUp.OilSlick, PowerUp.Shield, PowerUp.GiantCar, PowerUp.JumpSpring, PowerUp.BoxingGlove, PowerUp.ScareHorn }));
        }

        [Test]
        public void The_crates_treat_everybody_alike_whichever_Team_leads([Values(0, 2)] int goalsOfDots)
        {
            Join(4);
            TestScene.StartRace(autoball);
            autoball.Accept(new AutoballGame { GoalsOfDots = goalsOfDots });
            autoball.Step(TestScene.DeltaTime);
            var crate = Object.FindAnyObjectByType<PowerUpCrate>();
            Random.InitState(1);
            var goodOnes = new[] { autoball.Standings[0], autoball.Standings[3] }
                .Select(vehicle => TestScene.FoundIn(crate, vehicle, 300).Count(found => found is PowerUp.Turbo or PowerUp.GiantCar or PowerUp.BoxingGlove)).ToArray();
            TestContext.WriteLine($"{goodOnes[0]} for the first and {goodOnes[1]} for the last one of 300");
            Assert.That(goodOnes[1], Is.EqualTo(goodOnes[0]).Within(45));
        }

        [Test]
        public void A_single_Vehicle_can_shoot_the_Ball_across_half_the_field_and_that_is_neither_a_Bump_nor_a_Crash()
        {
            var vehicle = Join(1)[0];
            var bumps = 0;
            vehicle.GetComponent<BumpCounter>().Bumped += _ => bumps++;
            vehicle.GetComponent<BumpCounter>().Crashed += _ => bumps++;
            TestScene.StartRace(autoball);
            ball.PlaceAt(arena.Middle + new Vector3(-10f, 0f, 14f), 0f);
            TestScene.Place(vehicle, ball.Body.position + Vector3.left * 20f + Vector3.down * (ball.Radius - TestScene.RideHeight), 90f);
            var start = ball.Body.position.x;
            for (var seconds = 0f; seconds < 1.2f; seconds += TestScene.DeltaTime) Step(vehicle, FullThrottle);
            Assert.That(vehicle.transform.up.y, Is.GreaterThan(0.7f), "stays on its wheels");
            for (var seconds = 0f; seconds < 4f && ball.Body.position.x < start + 38f; seconds += TestScene.DeltaTime) Step(vehicle, new VehicleInput { Handbrake = true });
            TestContext.WriteLine($"{ball.Body.position.x - start:F1} m, {ball.Body.linearVelocity.magnitude:F1} m/s left, Vehicle at {vehicle.transform.position.x - start:F1} m");
            Assert.That(ball.Body.position.x - start, Is.GreaterThan(36f));
            Assert.That(bumps, Is.Zero);
        }

        [Test]
        public void The_Shared_Zoom_always_shows_the_Players_and_the_Ball()
        {
            var vehicles = Join(2);
            TestScene.StartRace(autoball);
            var view = Camera.main;
            view.aspect = 16f / 9f;
            var zoom = view.GetComponent<Presentation.SharedZoom>();
            var bots = vehicles.Select((vehicle, i) => autoball.NewBot(vehicle, BotLevel.Hard, i)).ToArray();
            for (var seconds = 0f; seconds < 40f; seconds += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select((vehicle, i) => (vehicle, bots[i].ReadInput())).ToArray());
                autoball.Step(TestScene.DeltaTime);
                zoom.Follow(TestScene.DeltaTime);
                foreach (var place in vehicles.Select(vehicle => vehicle.transform.position).Append(ball.transform.position))
                {
                    var seen = view.WorldToViewportPoint(place);
                    Assert.That(seen.z > 0f && seen.x is > 0f and < 1f && seen.y is > 0f and < 1f, $"loses sight of {place} after {seconds:F1} s");
                }
            }
        }

        [Test]
        public void Vehicles_that_squeeze_the_Ball_between_them_do_not_shoot_it_into_the_sky([Values(2, 4)] int count)
        {
            var vehicles = Join(count);
            TestScene.StartRace(autoball);
            var highest = 0f;
            var fastest = 0f;
            // From different sides, and never quite at the same time.
            for (var round = 0; round < 12; round++)
            {
                ball.PlaceAt(arena.Middle, 0f);
                for (var i = 0; i < count; i++)
                {
                    var from = Quaternion.Euler(0f, 360f / count * i + round * 3f, 0f) * Vector3.forward * (18f + i * 0.02f * round);
                    TestScene.Place(vehicles[i], arena.Middle + from + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(-from).eulerAngles.y);
                }
                for (var seconds = 0f; seconds < 3f; seconds += TestScene.DeltaTime)
                {
                    TestScene.Simulate(TestScene.DeltaTime, vehicles.Select(vehicle => (vehicle, FullThrottle)).ToArray());
                    highest = Mathf.Max(highest, ball.Body.position.y - arena.Middle.y);
                    fastest = Mathf.Max(fastest, ball.Body.linearVelocity.magnitude);
                }
            }
            TestContext.WriteLine($"up to {highest:F1} m high and {fastest:F1} m/s fast");
            Assert.That(highest, Is.LessThan(8f));
            Assert.That(fastest, Is.LessThan(40f));
        }

        [Test]
        public void Whoever_is_hit_by_the_Ball_is_neither_Bumped_nor_ejected()
        {
            var vehicle = Join(1)[0];
            var bumps = 0;
            vehicle.GetComponent<BumpCounter>().Bumped += _ => bumps++;
            vehicle.GetComponent<BumpCounter>().Crashed += _ => bumps++;
            TestScene.StartRace(autoball);
            TestScene.Place(vehicle, arena.Middle + Vector3.up * TestScene.RideHeight, 0f);
            ball.PlaceAt(arena.Middle + Vector3.right * 15f, 0f);
            ball.Body.linearVelocity = Vector3.left * 40f;
            var touched = false;
            ball.Touched += _ => touched = true;
            for (var seconds = 0f; seconds < 1f; seconds += TestScene.DeltaTime) Step(vehicle, default);
            Assert.That(touched, Is.True);
            Assert.That(bumps, Is.Zero);
        }

        [TestCase(-1, Team.Dots), TestCase(1, Team.Stripes)]
        public void The_whole_Ball_behind_the_line_is_a_Goal_and_then_everybody_starts_over(int side, Team scoring)
        {
            var vehicles = Join(4);
            var starts = vehicles.Select(vehicle => vehicle.transform.position).ToArray();
            TestScene.StartRace(autoball);
            foreach (var vehicle in vehicles) TestScene.Place(vehicle, vehicle.transform.position + Vector3.back * 6f, 30f);

            ball.PlaceAt(arena.MiddleOfGoal(side), 0f);
            Steps(0.1f);
            Assert.That(autoball.Game.GoalsOf(scoring), Is.Zero, "on the line");
            var scorer = vehicles.First(vehicle => autoball.TeamOf(vehicle) == scoring);
            TestScene.Place(scorer, arena.MiddleOfGoal(side) + new Vector3(side * -4.6f, TestScene.RideHeight, 0f), side * 90f);
            for (var seconds = 0f; seconds < 3f && autoball.Game.GoalsOf(scoring) == 0; seconds += TestScene.DeltaTime) Step(scorer, FullThrottle);
            Assert.That(autoball.Game.GoalsOf(scoring), Is.EqualTo(1));
            Assert.That(Mathf.Abs(ball.Body.position.x - arena.Middle.x) - ball.Radius, Is.GreaterThan(arena.Size.x / 2f - 0.01f));
            Assert.That(autoball.ScoreOf(scorer).Goals, Is.EqualTo(1));

            Steps(1.8f);
            Assert.That(autoball.Game.Stage, Is.EqualTo(AutoballStage.Cheering));
            Assert.That(vehicles.Any(vehicle => vehicle.IsHeld), Is.False);
            Steps(0.4f);
            for (var i = 0; i < 4; i++) Assert.That(Vector3.Distance(vehicles[i].transform.position, starts[i]), Is.LessThan(0.3f));
            Assert.That(Vector3.Distance(ball.Body.position, arena.Middle + Vector3.up * ball.Radius), Is.LessThan(0.1f));
            Assert.That(vehicles, Has.All.Matches<Vehicle>(vehicle => vehicle.IsHeld));
            Steps(3f);
            Assert.That(autoball.Game.Stage, Is.EqualTo(AutoballStage.Playing));
            Assert.That(vehicles.Any(vehicle => vehicle.IsHeld), Is.False);
            Assert.That(vehicles, Has.All.Matches<Vehicle>(vehicle => autoball.ProgressOf(vehicle).SecondsLeftOfStartBoost == 0f));
        }

        [Test]
        public void After_a_draw_the_next_Goal_wins_and_whoever_scores_it_is_first_and_gets_the_Award()
        {
            var vehicles = Join(4);
            TestScene.StartRace(autoball);
            var scorer = vehicles[3];
            Assert.That(autoball.TeamOf(scorer), Is.EqualTo(Team.Dots));
            autoball.Accept(new AutoballGame { SecondsPlayed = AutoballRules.SecondsOfGame + 5f, GoalsOfStripes = 1, GoalsOfDots = 1 });
            ball.PlaceAt(arena.MiddleOfGoal(-1), 0f);
            TestScene.Place(scorer, arena.MiddleOfGoal(-1) + new Vector3(4.6f, TestScene.RideHeight, 0f), -90f);
            for (var seconds = 0f; seconds < 3f && autoball.Clock.IsRunning; seconds += TestScene.DeltaTime) Step(scorer, FullThrottle);
            Assert.That((autoball.Clock.Phase, autoball.Game.GoalsOfStripes, autoball.Game.GoalsOfDots), Is.EqualTo((RacePhase.Over, 1, 2)));
            Assert.That(autoball.Standings.Select(vehicle => vehicles.IndexOf(vehicle)), Is.EqualTo(new[] { 3, 1, 0, 2 }), "the winners first");
            Assert.That(autoball.AwardOf(scorer)?.Award, Is.EqualTo(Award.TopScorer));
        }

        [Test]
        public void Whoever_gets_in_the_way_of_a_shot_at_their_own_Goal_has_stopped_it([Values(0, 1)] int inTheWay)
        {
            var vehicles = Join(2);
            TestScene.StartRace(autoball);
            TestScene.Place(vehicles[1 - inTheWay], arena.Middle + new Vector3(0f, TestScene.RideHeight, 15f), 0f);
            TestScene.Place(vehicles[inTheWay], arena.Middle + new Vector3(-28f, TestScene.RideHeight, 0f), 0f);
            ball.PlaceAt(arena.Middle + Vector3.left * 15f, 0f);
            ball.Body.linearVelocity = Vector3.left * 14f;
            Steps(2f);
            Assert.That(autoball.Game.GoalsOfDots, Is.Zero);
            Assert.That(autoball.CountsOf(vehicles[inTheWay]).ShotsStopped, Is.EqualTo(inTheWay == 0 ? 1 : 0), "Stripes defend this one");
        }

        [Test]
        public void A_Ball_that_hardly_moves_any_more_or_has_left_the_field_comes_back_to_the_middle()
        {
            var vehicle = Join(1)[0];
            TestScene.StartRace(autoball);
            Steps(6f);
            Assert.That(ball.Body.position.y, Is.EqualTo(ball.Radius).Within(0.1f), "stays there as long as nobody has touched it");

            var corner = arena.Inside(arena.Middle + new Vector3(50f, 0f, 40f), 2f);
            ball.PlaceAt(corner, 0f);
            TestScene.Place(vehicle, corner + (arena.Middle - corner).normalized * 6f + Vector3.up * TestScene.RideHeight, Quaternion.LookRotation(corner - arena.Middle).eulerAngles.y);
            var touched = false;
            ball.Touched += _ => touched = true;
            while (!touched) Step(vehicle, FullThrottle);
            // As if others pinned it there from all sides.
            ball.Body.constraints = RigidbodyConstraints.FreezeAll;
            for (var seconds = 0f; seconds < 4.7f; seconds += TestScene.DeltaTime) Step(vehicle, default);
            Assert.That(Vector3.ProjectOnPlane(ball.Body.position - corner, Vector3.up).magnitude, Is.LessThan(1f));
            for (var seconds = 0f; seconds < 0.6f; seconds += TestScene.DeltaTime) Step(vehicle, default);
            Assert.That(MetresFromMiddle, Is.LessThan(3f), "after five seconds");
            ball.Body.constraints = RigidbodyConstraints.None;

            foreach (var outside in new[] { new Vector3(60f, 2f, 0f), new Vector3(0f, 2f, 30f), new Vector3(0f, -9f, 0f) })
            {
                TestScene.Place(ball, arena.Middle + outside, 0f);
                Step(vehicle, default);
                Assert.That(MetresFromMiddle, Is.LessThan(1f));
            }
        }

        [Test]
        public void The_Ball_never_gets_out_however_fast_it_is()
        {
            for (var way = 0; way < 24; way++)
                foreach (var upwards in new[] { 0f, 15f })
                {
                    ball.PlaceAt(arena.Middle, 0f);
                    ball.Body.linearVelocity = Quaternion.Euler(0f, way * 15f, 0f) * Vector3.forward * 60f + Vector3.up * upwards;
                    for (var step = 0; step < 180; step++)
                    {
                        Physics.Simulate(TestScene.DeltaTime);
                        Assert.That(arena.IsLost(ball.Body.position), Is.False, $"at {ball.Body.position}");
                    }
                }
        }

        [Test]
        public void One_Bot_of_a_Team_goes_for_the_Ball_and_one_stays_near_the_own_Goal([Values] BotLevel level)
        {
            var vehicles = Join(6);
            TestScene.StartRace(autoball);
            var bots = vehicles.Select((vehicle, i) => autoball.NewBot(vehicle, level, i)).ToArray();
            var teams = vehicles.GroupBy(autoball.TeamOf).ToArray();
            var (looks, chasing, guarded, crowded) = (0, 0, 0, 0);
            for (var seconds = 0f; seconds < 60f; seconds += TestScene.DeltaTime)
            {
                TestScene.Simulate(TestScene.DeltaTime, vehicles.Select((vehicle, i) => (vehicle, bots[i].ReadInput())).ToArray());
                autoball.Step(TestScene.DeltaTime);
                // Everybody is somewhere on the way right after a kick-off.
                if (autoball.Game.Stage != AutoballStage.Playing || autoball.Game.SecondsInStage < 5f) continue;
                foreach (var team in teams)
                {
                    // Whoever guards the Goal may come out to meet the Ball.
                    if (Vector3.Distance(ball.Body.position, autoball.GoalOf(team.Key)) < 40f) continue;
                    looks++;
                    if (team.Any(vehicle => MetresToBall(vehicle) < 22f)) chasing++;
                    if (team.Any(vehicle => Vector3.Distance(vehicle.transform.position, autoball.GoalOf(team.Key)) < 20f)) guarded++;
                    if (team.Count(vehicle => MetresToBall(vehicle) < 11f) > 1) crowded++;
                }
            }
            var (chased, guards, crowds) = ((float)chasing / looks, (float)guarded / looks, (float)crowded / looks);
            TestContext.WriteLine($"{level}: {looks * TestScene.DeltaTime:F0} s, after the Ball {chased:P0}, near the Goal {guards:P0}, more than one at the Ball {crowds:P0}, {autoball.Game.GoalsOfStripes} : {autoball.Game.GoalsOfDots}");
            Assert.That(looks * TestScene.DeltaTime, Is.GreaterThan(10f));
            Assert.That(chased, Is.GreaterThan(0.6f));
            Assert.That(guards, Is.GreaterThan(0.85f));
            Assert.That(crowds, Is.LessThan(0.25f));
        }

        [UnityTest]
        public IEnumerator Six_Bots_score_Goals_and_the_Ball_never_gets_stuck([Values] BotLevel level)
        {
            yield return SceneManager.LoadSceneAsync("Stadium");
            Physics.simulationMode = SimulationMode.FixedUpdate;
            autoball = Object.FindAnyObjectByType<Autoball>();
            Random.InitState(1);
            var bots = Object.FindAnyObjectByType<Bots>();
            bots.Choice = (BotChoice)level;
            while (autoball.HasRoom) bots.TakePlaces(1);
            Assert.That(bots.Vehicles.Count, Is.EqualTo(6));
            var (crashes, longestRest, movedAt, place) = (0, 0f, 0f, Vector3.zero);
            foreach (var vehicle in bots.Vehicles) vehicle.GetComponent<BumpCounter>().Crashed += _ => crashes++;

            // Steps are as long as ever, but many of them make up a frame.
            Time.captureDeltaTime = 0.1f;
            for (var giveUp = Time.time + 600f; autoball.Clock.Phase != RacePhase.Over;)
            {
                Assert.That(Time.time, Is.LessThan(giveUp), "takes too long");
                yield return null;
                var now = autoball.Ball.Body.position;
                if (Vector3.Distance(now, place) > 1f || autoball.Game.Stage != AutoballStage.Playing || !autoball.Clock.IsRunning) (place, movedAt) = (now, Time.time);
                longestRest = Mathf.Max(longestRest, Time.time - movedAt);
            }
            var game = autoball.Game;
            TestContext.WriteLine($"{level}: {game.GoalsOfStripes} : {game.GoalsOfDots} in {game.SecondsPlayed:F0} s, own Goals {autoball.Standings.Sum(vehicle => autoball.ScoreOf(vehicle).OwnGoals)}, {crashes} Crashes, longest rest {longestRest:F1} s");
            Assert.That(game.GoalsOfStripes + game.GoalsOfDots, Is.GreaterThan(0));
            Assert.That(autoball.Standings.Sum(vehicle => autoball.ScoreOf(vehicle).Goals + autoball.ScoreOf(vehicle).OwnGoals), Is.EqualTo(game.GoalsOfStripes + game.GoalsOfDots), "each of them belongs to somebody");
            Assert.That(longestRest, Is.LessThan(5.5f));
        }

        float MetresToBall(Vehicle vehicle) => Vector3.Distance(vehicle.transform.position, ball.transform.position);

        float MetresFromMiddle => Vector3.ProjectOnPlane(ball.Body.position - arena.Middle, Vector3.up).magnitude;

        static List<Vehicle> Join(int count) => Enumerable.Range(0, count).Select(_ => TestScene.Join()).ToList();

        void Steps(float seconds)
        {
            for (var played = 0f; played < seconds; played += TestScene.DeltaTime)
            {
                autoball.Step(TestScene.DeltaTime);
                foreach (var vehicle in autoball.Standings) vehicle.Step(default, TestScene.DeltaTime);
                Physics.Simulate(TestScene.DeltaTime);
            }
        }

        /// <summary>One step in which only one Vehicle is driven.</summary>
        void Step(Vehicle driven, VehicleInput input)
        {
            autoball.Step(TestScene.DeltaTime);
            TestScene.Simulate(TestScene.DeltaTime, (driven, input));
        }
    }
}
