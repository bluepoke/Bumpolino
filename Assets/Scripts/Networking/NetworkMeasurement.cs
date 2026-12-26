#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Bumpolino.Presentation;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.Splines;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Plays a network game without anybody at the PC and records it, to compare what the PCs saw.
    /// Usage: Bumpolino.exe -measure result.csv [-join address] [-players 2] [-seconds 30] [-port 7979]
    /// [-looseobstacles 25] [-rest 5] [-bots medium]. Bots of the Host drive around the test area, also during the "rest".
    /// Nobody drives for the last seconds given by "rest", so that everything comes to a stop.
    /// Hosts unless it is told to join. x, z and heading are where the Vehicle was at the start of a tick, before
    /// a correction is smoothed. The last tick of each frame is recorded, "corrected" if the
    /// frame simulated several ticks because it started over from what the Host said.
    /// result.csv.obstacles tells where the loose and moving Obstacles are shown, result.csv.frames what each frame cost.
    /// Add --loadNetworkSimulatorJsonFile profile.json on the joining PC to simulate a bad connection. This
    /// needs a development build with the define NETCODE_DEBUG; check the recorded ping.
    /// </summary>
    public sealed class NetworkMeasurement : MonoBehaviour
    {
        const uint TicksBetweenObstacleRecords = 6;

        readonly Dictionary<NetworkVehicle, Step> lastSteps = new Dictionary<NetworkVehicle, Step>();
        readonly Stopwatch frameClock = new Stopwatch();
        StreamWriter vehicleFile;
        StreamWriter obstacleFile;
        StreamWriter frameFile;
        Entity metricsEntity;
        float busyMilliseconds;
        int ticksInFrame;
        Chaser[] chasers;
        float endsAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartFromCommandLine()
        {
            var path = Argument("-measure");
            if (path != null) new GameObject("Network Measurement").AddComponent<NetworkMeasurement>().Begin(path);
        }

        void Begin(string path)
        {
            Application.targetFrameRate = 60;
            vehicleFile = new StreamWriter(path);
            obstacleFile = new StreamWriter(path + ".obstacles");
            obstacleFile.WriteLine("tick,obstacle,x,y,z,turnX,turnY,turnZ,turnW");
            frameFile = new StreamWriter(path + ".frames");
            frameFile.WriteLine("time,busyMs,ticks,snapshotTick,snapshotBits,snapshotGhosts");
            vehicleFile.WriteLine("time,tick,corrected,place,here,x,z,heading,shownX,shownZ,throttle,speed,ping,bumps,swearing,ejection,driverX,driverZ,carried,turbo,shield,slipping,crates,slicks,slickAge,giant,spring,punch,size");
            chasers = Enumerable.Range(0, int.Parse(Argument("-players") ?? "1")).Select(player => new Chaser(player)).ToArray();
            endsAt = Time.realtimeSinceStartup + Seconds("-seconds", 30f);
            foreach (var chaser in chasers) chaser.StopsAt = endsAt - Seconds("-rest", 0f);

            var address = Argument("-join");
            if (address == null && Argument("-looseobstacles") is { } obstacleCount) ArrangeLooseObstacles(int.Parse(obstacleCount));
            var port = ushort.Parse(Argument("-port") ?? NetworkGame.DefaultPort.ToString());
            var started = address == null
                ? NetworkGame.Current.Host(port, chasers)
                : NetworkGame.Current.Join(address, port, chasers);
            if (!started) throw new InvalidOperationException("Could not start the network game");
            if (address == null && Argument("-bots") is { } level) NetworkGame.Current.FillWithBots(LayOutOval(), Enum.Parse<BotLevel>(level, ignoreCase: true));
            MeasureFrames();
        }

        /// <summary>A Track on the flat ground of the test area, which has none of its own.</summary>
        public static Track LayOutOval()
        {
            var corners = Enumerable.Range(0, 8).Select(i => i * Mathf.PI / 4f)
                .Select(angle => new float3(Mathf.Sin(angle) * 22f, 0f, Mathf.Cos(angle) * 16f));
            var oval = new GameObject("Oval", typeof(SplineContainer));
            oval.GetComponent<SplineContainer>().Spline = new Spline(corners, TangentMode.AutoSmooth, closed: true);
            return oval.AddComponent<Track>();
        }

        static void ArrangeLooseObstacles(int count)
        {
            var inScene = FindObjectsByType<LooseObstacle>();
            for (var i = 0; i < count; i++)
            {
                var original = inScene[i % inScene.Length];
                var position = new Vector3(-22f + i / 6 * 2.4f, original.transform.position.y, -10f + i % 6 * 2.4f);
                Instantiate(original, position, Quaternion.Euler(0f, i * 25f, 0f));
            }
            foreach (var obstacle in inScene) DestroyImmediate(obstacle.gameObject);
        }

        /// <summary>Times the scripts and systems of each frame, but neither rendering nor this recording.</summary>
        void MeasureFrames()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type == typeof(Initialization)) RunFirst(ref loop.subSystemList[i], frameClock.Restart);
                if (loop.subSystemList[i].type == typeof(PostLateUpdate)) RunFirst(ref loop.subSystemList[i], FinishFrame);
            }
            PlayerLoop.SetPlayerLoop(loop);

            static void RunFirst(ref PlayerLoopSystem phase, PlayerLoopSystem.UpdateFunction action) =>
                phase.subSystemList = phase.subSystemList
                    .Prepend(new PlayerLoopSystem { type = typeof(NetworkMeasurement), updateDelegate = action }).ToArray();
        }

        void FinishFrame()
        {
            frameClock.Stop();
            busyMilliseconds = (float)frameClock.Elapsed.TotalMilliseconds;
        }

        void LateUpdate()
        {
            frameClock.Stop();
            RecordFrame();
            RecordObstacles();
            foreach (var vehicle in FindObjectsByType<NetworkVehicle>())
            {
                if (lastSteps.TryGetValue(vehicle, out var step)) Record(vehicle, step);
                else vehicle.StepStarted += RememberStep;
                lastSteps[vehicle] = default;
            }
            frameClock.Start();
            if (Time.realtimeSinceStartup < endsAt) return;
            NetworkGame.Current.Leave();
            enabled = false;
            Application.Quit();
        }

        void OnDestroy()
        {
            vehicleFile?.Dispose();
            obstacleFile?.Dispose();
            frameFile?.Dispose();
        }

        /// <summary>Records the frame before this one, because this one is not over yet.</summary>
        void RecordFrame()
        {
            var size = ReadSnapshotSize();
            WriteLine(frameFile, Time.realtimeSinceStartup, busyMilliseconds, ticksInFrame,
                size.SnapshotTick, size.TotalSizeInBits, size.TotalGhostCount);
            ticksInFrame = lastSteps.Values.Select(step => step.CountInFrame).DefaultIfEmpty().Max();
        }

        /// <summary>What the last snapshot from the Host took. Only known on a joining PC.</summary>
        SnapshotMetrics ReadSnapshotSize()
        {
            var world = ClientServerBootstrap.ClientWorld;
            if (Netcode.IsServerRole || world == null) return default;
            if (metricsEntity == Entity.Null)
                metricsEntity = world.EntityManager.CreateEntity(typeof(GhostMetricsMonitor), typeof(SnapshotMetrics), typeof(GhostMetrics));
            return world.EntityManager.GetComponentData<SnapshotMetrics>(metricsEntity);
        }

        void RecordObstacles()
        {
            if (!NetworkGame.Current.IsConnected || !Netcode.Tick.IsValid) return;
            var tick = Netcode.Tick.TickIndexForValidTick;
            if (tick % TicksBetweenObstacleRecords != 0) return;
            foreach (var obstacle in FindObjectsByType<Obstacle>().Where(obstacle => obstacle.GetComponent<GhostObject>()))
            {
                obstacle.transform.GetPositionAndRotation(out var position, out var turn);
                WriteLine(obstacleFile, tick, obstacle.GetComponent<GhostObject>().GhostId, position.x, position.y, position.z,
                    turn.x, turn.y, turn.z, turn.w);
            }
        }

        static void WriteLine(StreamWriter target, params float[] values) =>
            target.WriteLine(string.Join(",", values.Select(value => value.ToString("R", CultureInfo.InvariantCulture))));

        static float Seconds(string name, float otherwise) =>
            Argument(name) is { } seconds ? float.Parse(seconds, CultureInfo.InvariantCulture) : otherwise;

        void RememberStep(NetworkVehicle vehicle)
        {
            lastSteps.TryGetValue(vehicle, out var step);
            vehicle.transform.GetPositionAndRotation(out step.Position, out step.Rotation);
            step.Tick = Netcode.Tick.TickIndexForValidTick;
            step.CountInFrame++;
            lastSteps[vehicle] = step;
        }

        void Record(NetworkVehicle vehicle, Step step)
        {
            if (step.CountInFrame == 0) return;
            var shown = vehicle.transform.position;
            var throttle = vehicle.IsDrivenHere ? chasers[vehicle.LocalPlayer].LastInput.Throttle : 0f;
            var ejection = vehicle.GetComponent<Ejection>();
            var powerUps = vehicle.GetComponent<PowerUps>().State;
            WriteLine(vehicleFile, Time.realtimeSinceStartup, step.Tick, step.CountInFrame > 1 ? 1f : 0f, vehicle.Place,
                vehicle.IsDrivenHere ? 1f : 0f, step.Position.x, step.Position.z, step.Rotation.eulerAngles.y, shown.x, shown.z,
                throttle, vehicle.GetComponent<Vehicle>().ForwardSpeed, Netcode.IsServerRole ? 0f : Netcode.LocalConnection.RTT,
                vehicle.GetComponent<BumpCounter>().BumpsTaken, vehicle.GetComponent<SwearingDriver>().IsSwearing ? 1f : 0f,
                (float)ejection.State.Phase, ejection.DriverPlace.x, ejection.DriverPlace.z,
                (float)powerUps.Carried, powerUps.SecondsLeftOfTurbo, powerUps.SecondsLeftOfShield, powerUps.SecondsLeftOfSlipping,
                FindObjectsByType<PowerUpCrate>().Count(crate => crate.IsThere), FindObjectsByType<OilSlick>().Length,
                FindObjectsByType<OilSlick>().Select(slick => slick.Age).DefaultIfEmpty().Max(),
                powerUps.SecondsLeftOfGiant, powerUps.SecondsLeftOfSpring, powerUps.SecondsLeftOfPunch, vehicle.transform.localScale.x);
        }

        static string Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, name);
            return index < 0 || index + 1 >= arguments.Length ? null : arguments[index + 1];
        }

        struct Step
        {
            public uint Tick;
            public int CountInFrame;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        /// <summary>
        /// Waits, then rams whatever is closest over and over, backing up in between. Every other one
        /// goes for Loose Obstacles, the rest for Vehicles.
        /// </summary>
        sealed class Chaser : IVehicleControls
        {
            const float Patience = 0.7f;
            const float WaitingTime = 2f;
            const float RammingDistance = 3.5f;
            const float DistanceToUsePowerUp = 9f;
            const float BackingUpTime = 1.2f;
            const float MovingSpeed = 2f;
            const float SteeringEagerness = 2f;

            readonly int player;
            float firstSeenAt = -1f;
            float lastMovingAt;
            float backingUpUntil;

            public Chaser(int player) => this.player = player;

            public float StopsAt { get; set; }

            public VehicleInput LastInput { get; private set; }

            public VehicleInput ReadInput() => LastInput = Decide();

            VehicleInput Decide()
            {
                var now = Time.realtimeSinceStartup;
                var vehicles = FindObjectsByType<NetworkVehicle>();
                var own = vehicles.FirstOrDefault(vehicle => vehicle.IsDrivenHere && vehicle.LocalPlayer == player);
                if (own == null) return default;
                if (firstSeenAt < 0f) firstSeenAt = now;
                if (now < firstSeenAt + WaitingTime) return default;
                if (now > StopsAt) return new VehicleInput { Handbrake = true };

                var here = own.transform.position;
                var targets = vehicles.Where(vehicle => vehicle != own).Select(vehicle => vehicle.transform).ToArray();
                var obstacles = FindObjectsByType<LooseObstacle>().Select(obstacle => obstacle.transform).ToArray();
                if (own.Place % 2 == 1 && obstacles.Length > 0) targets = obstacles;
                var crates = FindObjectsByType<PowerUpCrate>().Where(crate => crate.IsThere).Select(crate => crate.transform).ToArray();
                var carries = own.GetComponent<PowerUps>().State.Carried != PowerUp.None;
                if (!carries && crates.Length > 0) targets = crates;
                var target = targets.OrderBy(candidate => Vector3.Distance(here, candidate.position)).FirstOrDefault();
                var towards = own.transform.InverseTransformPoint(target == null ? Vector3.zero : target.position);
                var steer = Mathf.Clamp(Mathf.Atan2(towards.x, towards.z) * SteeringEagerness, -1f, 1f);

                var stuck = now > lastMovingAt + Patience;
                if (Mathf.Abs(own.GetComponent<Vehicle>().ForwardSpeed) > MovingSpeed || stuck || lastMovingAt == 0f) lastMovingAt = now;
                var hasRammed = target != null && towards.magnitude < RammingDistance;
                if (now > backingUpUntil && (stuck || hasRammed)) backingUpUntil = now + BackingUpTime;
                return now < backingUpUntil
                    ? new VehicleInput { Throttle = -1f, Steer = -steer }
                    // Uses what it carries when it gets close.
                    : new VehicleInput { Throttle = 1f, Steer = steer, UsePowerUp = carries && towards.magnitude < DistanceToUsePowerUp };
            }
        }
    }
}
#endif
