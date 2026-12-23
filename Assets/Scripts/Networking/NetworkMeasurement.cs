#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Bumpolino.Simulation;
using Unity.Entities;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Plays a network game without anybody at the PC and records it, to compare what the PCs saw.
    /// Usage: Bumpolino.exe -measure result.csv [-join address] [-players 2] [-seconds 30] [-port 7979]
    /// [-obstacles 25] [-rest 5]. Nobody drives for the last seconds given by "rest", so that everything comes to a stop.
    /// Hosts unless it is told to join. x, z and heading are where the Vehicle was at the start of a tick, before
    /// a correction is smoothed. The last tick of each frame is recorded, "corrected" if the
    /// frame simulated several ticks because it started over from what the Host said.
    /// result.csv.obstacles tells where the Loose Obstacles are shown, result.csv.frames what each frame cost.
    /// Add --loadNetworkSimulatorJsonFile profile.json on the joining PC to simulate a bad connection. This
    /// needs a development build with the define NETCODE_DEBUG; check the recorded ping.
    /// </summary>
    public sealed class NetworkMeasurement : MonoBehaviour
    {
        readonly Dictionary<NetworkVehicle, Step> lastSteps = new Dictionary<NetworkVehicle, Step>();
        const uint TicksBetweenObstacleRecords = 6;

        readonly Stopwatch busy = new Stopwatch();
        StreamWriter file;
        StreamWriter obstacleFile;
        StreamWriter frameFile;
        Entity metrics;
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
            file = new StreamWriter(path);
            obstacleFile = new StreamWriter(path + ".obstacles");
            obstacleFile.WriteLine("tick,obstacle,x,y,z");
            frameFile = new StreamWriter(path + ".frames");
            frameFile.WriteLine("time,busyMs,ticks,snapshotTick,snapshotBits,snapshotGhosts");
            file.WriteLine("time,tick,corrected,place,here,x,z,heading,shownX,shownZ,throttle,speed,ping");
            chasers = Enumerable.Range(0, int.Parse(Argument("-players") ?? "1")).Select(player => new Chaser(player)).ToArray();
            endsAt = Time.realtimeSinceStartup + Seconds("-seconds", 30f);
            foreach (var chaser in chasers) chaser.StopsAt = endsAt - Seconds("-rest", 0f);

            var address = Argument("-join");
            if (address == null && Argument("-obstacles") is { } obstacleCount) ArrangeObstacles(int.Parse(obstacleCount));
            var port = ushort.Parse(Argument("-port") ?? NetworkGame.DefaultPort.ToString());
            var started = address == null
                ? NetworkGame.Current.Host(port, chasers)
                : NetworkGame.Current.Join(address, port, chasers);
            if (!started) throw new InvalidOperationException("Could not start the network game");
            MeasureFrames();
        }

        static void ArrangeObstacles(int count)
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

        /// <summary>Times everything between waiting for the next frame and recording it.</summary>
        void MeasureFrames()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; i < loop.subSystemList.Length; i++)
                if (loop.subSystemList[i].type == typeof(Initialization))
                    loop.subSystemList[i].subSystemList = loop.subSystemList[i].subSystemList
                        .Prepend(new PlayerLoopSystem { type = typeof(NetworkMeasurement), updateDelegate = busy.Restart }).ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        void LateUpdate()
        {
            RecordFrame();
            RecordObstacles();
            foreach (var vehicle in FindObjectsByType<NetworkVehicle>())
            {
                if (lastSteps.TryGetValue(vehicle, out var step)) Record(vehicle, step);
                else vehicle.StepStarted += RememberStep;
                lastSteps[vehicle] = default;
            }
            if (Time.realtimeSinceStartup < endsAt) return;
            NetworkGame.Current.Leave();
            enabled = false;
            Application.Quit();
        }

        void OnDestroy()
        {
            file?.Dispose();
            obstacleFile?.Dispose();
            frameFile?.Dispose();
        }

        void RecordFrame()
        {
            var ticks = lastSteps.Values.Select(step => step.CountInFrame).DefaultIfEmpty().Max();
            var size = ReadSnapshotSize();
            WriteLine(frameFile, Time.realtimeSinceStartup, (float)busy.Elapsed.TotalMilliseconds, ticks,
                size.SnapshotTick, size.TotalSizeInBits, size.TotalGhostCount);
        }

        /// <summary>What the last snapshot from the Host took. Only known on a joining PC.</summary>
        SnapshotMetrics ReadSnapshotSize()
        {
            var world = ClientServerBootstrap.ClientWorld;
            if (Netcode.IsServerRole || world == null) return default;
            if (metrics == Entity.Null)
                metrics = world.EntityManager.CreateEntity(typeof(GhostMetricsMonitor), typeof(SnapshotMetrics), typeof(GhostMetrics));
            return world.EntityManager.GetComponentData<SnapshotMetrics>(metrics);
        }

        void RecordObstacles()
        {
            if (!NetworkGame.Current.IsConnected || !Netcode.Tick.IsValid) return;
            var tick = Netcode.Tick.TickIndexForValidTick;
            if (tick % TicksBetweenObstacleRecords != 0) return;
            foreach (var obstacle in FindObjectsByType<LooseObstacle>())
            {
                var position = obstacle.transform.position;
                WriteLine(obstacleFile, tick, obstacle.GetComponent<GhostObject>().GhostId, position.x, position.y, position.z);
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
            WriteLine(file, Time.realtimeSinceStartup, step.Tick, step.CountInFrame > 1 ? 1f : 0f, vehicle.Place,
                vehicle.IsDrivenHere ? 1f : 0f, step.Position.x, step.Position.z, step.Rotation.eulerAngles.y, shown.x, shown.z,
                throttle, vehicle.GetComponent<Vehicle>().ForwardSpeed, Netcode.IsServerRole ? 0f : Netcode.LocalConnection.RTT);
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
        /// Waits, then rams whatever is closest over and over, backing up in between. Every other Player
        /// goes for Loose Obstacles, the rest for Vehicles.
        /// </summary>
        sealed class Chaser : IVehicleControls
        {
            const float Patience = 0.7f;
            const float WaitingTime = 2f;
            const float RammingDistance = 3.5f;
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
                if (player % 2 == 1 && obstacles.Length > 0) targets = obstacles;
                var target = targets.OrderBy(candidate => Vector3.Distance(here, candidate.position)).FirstOrDefault();
                var towards = own.transform.InverseTransformPoint(target == null ? Vector3.zero : target.position);
                var steer = Mathf.Clamp(Mathf.Atan2(towards.x, towards.z) * SteeringEagerness, -1f, 1f);

                var stuck = now > lastMovingAt + Patience;
                if (Mathf.Abs(own.GetComponent<Vehicle>().ForwardSpeed) > MovingSpeed || stuck || lastMovingAt == 0f) lastMovingAt = now;
                var hasRammed = target != null && towards.magnitude < RammingDistance;
                if (now > backingUpUntil && (stuck || hasRammed)) backingUpUntil = now + BackingUpTime;
                return now < backingUpUntil
                    ? new VehicleInput { Throttle = -1f, Steer = -steer }
                    : new VehicleInput { Throttle = 1f, Steer = steer };
            }
        }
    }
}
#endif
