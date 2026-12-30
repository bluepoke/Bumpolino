#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bumpolino.Controls;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Entities;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Bumpolino.Networking.NetworkMeasurement;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Plays Autoball on the LAN without anybody at the PC and records the Ball, to compare what the PCs saw. All Vehicles are
    /// driven by Bots, but those of the Players on their own PC, so that they react to what is seen there.
    /// Usage: Bumpolino.exe -measure result.csv -autoball [-join address] [-pcs 2] [-players 4] [-seconds 60] [-bots medium].
    /// The Host waits for as many PCs as given by "pcs". The seconds count from the green light.
    /// Each line of result.csv is a frame. x, y, z is where the Ball was at the start of its last tick, before a correction is smoothed.
    /// "correction" is how many m that is away from where the Ball was predicted before for the last tick of the frame before.
    /// "touched" is 1 if a Vehicle that is driven here has touched it.
    /// See <see cref="NetworkMeasurement"/> for how to simulate a bad connection.
    /// </summary>
    public sealed class AutoballMeasurement : MonoBehaviour
    {
        readonly Dictionary<uint, Vector3> predicted = new Dictionary<uint, Vector3>();
        readonly HashSet<NetworkVehicle> watched = new HashSet<NetworkVehicle>();
        FrameCost cost;
        StreamWriter file;
        Autoball autoball;
        Ball ball;
        Entity metricsEntity;
        uint tick;
        uint lastTick;
        int ticksInFrame;
        Vector3 place;
        float correction;
        bool wasTouched;
        float endsAt = float.PositiveInfinity;

        public void Begin(string path)
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            file = new StreamWriter(path);
            file.WriteLine("time,tick,ticks,correction,x,y,z,shownX,shownY,shownZ,velocityX,velocityY,velocityZ,touched,stage,secondsPlayed,stripes,dots,busyMs,ping,snapshotTick,snapshotBits,running");
            StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            yield return SceneManager.LoadSceneAsync(RaceSetup.Menu);
            yield return null;
            var menu = FindAnyObjectByType<MainMenu>();
            menu.enabled = false;
            var models = Resources.FindObjectsOfTypeAll<VehicleModels>()[0];
            var options = new GameOptions { Contest = ContestKind.Autoball, Track = NetworkPlay.Current.Tracks[0], Arena = NetworkPlay.Current.Arenas[0], Bots = System.Enum.Parse<BotChoice>(Argument("-bots") ?? "Medium", ignoreCase: true) };
            var choices = new PlayerChoices(models, Contest.StartPlaces, options, new PlayerChoice[0]);
            choices.JoinWithoutDevices(int.Parse(Argument("-players") ?? "4"));
            var session = NetworkPlay.Current;
            if (Argument("-join") is { } address) session.Join(new OpenGame("", address, NetworkGame.DefaultPort, 0, false));
            else session.Open(choices, options);
            var pcs = int.Parse(Argument("-pcs") ?? "2");
            var isStarted = false;
            while (!FindAnyObjectByType<Contest>())
            {
                yield return null;
                if (session.IsTravelling) continue;
                session.Share(choices);
                if (isStarted || !session.IsLeader || !session.AreAllReady || session.Players.Select(player => player.PC).Distinct().Count() < pcs) continue;
                isStarted = true;
                session.StartRace(null);
            }
            autoball = FindAnyObjectByType<Autoball>();
            cost = new FrameCost();
            var drivers = choices.Players.Select((_, number) => new Driver(autoball, number)).ToArray();
            yield return new WaitUntil(() => !session.IsTravelling);
            NetworkVehicle.ControlsHere = drivers;
            yield return new WaitUntil(() => autoball.Clock.IsRunning);
            endsAt = Time.realtimeSinceStartup + Seconds("-seconds", 60f);
        }

        void LateUpdate()
        {
            // The Ball goes before the game does.
            if (cost == null || !autoball || !autoball.Ball) return;
            cost.Pause();
            foreach (var vehicle in FindObjectsByType<NetworkVehicle>())
                if (watched.Add(vehicle)) vehicle.StepStarted += RememberStep;
            if (ball != autoball.Ball)
            {
                ball = autoball.Ball;
                ball.Touched += Notice;
            }
            Record();
            cost.GoOn();
            if (Time.realtimeSinceStartup < endsAt) return;
            NetworkPlay.Current.Leave();
            enabled = false;
            file.Dispose();
            Application.Quit();
        }

        void Notice(Vehicle vehicle) => wasTouched |= vehicle.GetComponent<NetworkVehicle>().IsDrivenHere;

        void RememberStep(NetworkVehicle vehicle)
        {
            // Once in each step, whichever Vehicle is first.
            if (!ball || tick == Netcode.Tick.TickIndexForValidTick) return;
            tick = Netcode.Tick.TickIndexForValidTick;
            ticksInFrame++;
            place = ball.transform.position;
            if (tick == lastTick && predicted.TryGetValue(tick, out var before)) correction = Vector3.Distance(place, before);
            predicted[tick] = place;
        }

        void Record()
        {
            if (!ball || ticksInFrame == 0) return;
            var shown = ball.transform.position;
            var velocity = ball.Body.linearVelocity;
            var game = autoball.Game;
            var size = ReadSnapshotSize(ref metricsEntity);
            WriteLine(file, Time.realtimeSinceStartup, tick, ticksInFrame, correction, place.x, place.y, place.z, shown.x, shown.y, shown.z, velocity.x, velocity.y, velocity.z,
                wasTouched ? 1f : 0f, (float)game.Stage, game.SecondsPlayed, game.GoalsOfStripes, game.GoalsOfDots, cost.Milliseconds, Netcode.IsServerRole ? 0f : Netcode.LocalConnection.RTT, size.SnapshotTick, size.TotalSizeInBits, autoball.Clock.IsRunning ? 1f : 0f);
            (lastTick, ticksInFrame, correction, wasTouched) = (tick, 0, 0f, false);
            // Or else the same tick would not count when it is the first one that is repeated.
            tick = 0;
            predicted.Remove(lastTick - 120);
        }

        /// <summary>A Bot that drives for a Player on this PC, as they would from what they see.</summary>
        sealed class Driver : IVehicleControls
        {
            readonly Autoball autoball;
            readonly int number;
            IVehicleControls bot;

            public Driver(Autoball autoball, int number) => (this.autoball, this.number) = (autoball, number);

            public VehicleInput ReadInput()
            {
                if (bot == null)
                {
                    var own = FindObjectsByType<NetworkVehicle>().FirstOrDefault(vehicle => vehicle.didStart && vehicle.IsDrivenHere && vehicle.LocalPlayer == number);
                    if (!own) return default;
                    bot = autoball.NewBot(own.GetComponent<Vehicle>(), BotLevel.Hard, number);
                }
                return bot.ReadInput();
            }
        }
    }
}
#endif
