#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Plays a network game without anybody at the PC and records it, to compare what the PCs saw.
    /// Usage: Bumpolino.exe -measure result.csv (-host | -join address) [-players 2] [-seconds 30] [-port 7979].
    /// Add --loadNetworkSimulatorJsonFile profile.json on the joining PC to simulate a bad connection. This
    /// needs a development build with the define NETCODE_DEBUG; check the recorded ping.
    /// </summary>
    public sealed class NetworkMeasurement : MonoBehaviour
    {
        StreamWriter file;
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
            file.WriteLine("time,tick,place,here,x,z,heading,shownX,shownZ,throttle,speed,ping");
            chasers = Enumerable.Range(0, int.Parse(Argument("-players") ?? "1")).Select(player => new Chaser(player)).ToArray();
            endsAt = Time.realtimeSinceStartup + float.Parse(Argument("-seconds") ?? "30", CultureInfo.InvariantCulture);

            var address = Argument("-join");
            var port = ushort.Parse(Argument("-port") ?? NetworkGame.DefaultPort.ToString());
            var started = address == null
                ? NetworkGame.Current.Host(port, chasers)
                : NetworkGame.Current.Join(address, port, chasers);
            if (!started) throw new InvalidOperationException("Could not start the network game");
        }

        void LateUpdate()
        {
            foreach (var vehicle in FindObjectsByType<NetworkVehicle>()) Record(vehicle);
            if (Time.realtimeSinceStartup < endsAt) return;
            file.Close();
            NetworkGame.Current.Leave();
            enabled = false;
            Application.Quit();
        }

        void Record(NetworkVehicle vehicle)
        {
            var simulated = vehicle.Ghost.Position;
            var shown = vehicle.transform.position;
            var throttle = vehicle.IsDrivenHere ? chasers[vehicle.LocalPlayer].LastInput.Throttle : 0f;
            file.WriteLine(string.Join(",", new[]
            {
                Time.realtimeSinceStartup, Netcode.Tick.TickIndexForValidTick, vehicle.Place, vehicle.IsDrivenHere ? 1f : 0f,
                simulated.x, simulated.z, vehicle.Ghost.Rotation.eulerAngles.y, shown.x, shown.z,
                throttle, vehicle.GetComponent<Vehicle>().ForwardSpeed,
                Netcode.IsServerRole ? 0f : Netcode.LocalConnection.RTT
            }.Select(value => value.ToString("R", CultureInfo.InvariantCulture))));
        }

        static string Argument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(arguments, name);
            return index < 0 || index + 1 >= arguments.Length ? null : arguments[index + 1];
        }

        /// <summary>Waits, then rams whichever Vehicle is closest over and over, backing up in between.</summary>
        sealed class Chaser : IVehicleControls
        {
            const float Patience = 0.7f;
            const float WaitingTime = 2f;
            const float RammingDistance = 3.5f;

            readonly int player;
            float firstSeenAt = -1f;
            float lastMovingAt;
            float backingUpUntil;

            public Chaser(int player) => this.player = player;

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

                var here = own.transform.position;
                var target = vehicles.Where(vehicle => vehicle != own)
                    .OrderBy(vehicle => Vector3.Distance(here, vehicle.transform.position)).FirstOrDefault();
                var towards = own.transform.InverseTransformPoint(target == null ? Vector3.zero : target.transform.position);
                var steer = Mathf.Clamp(Mathf.Atan2(towards.x, towards.z) * 2f, -1f, 1f);

                var stuck = now > lastMovingAt + Patience;
                if (Mathf.Abs(own.GetComponent<Vehicle>().ForwardSpeed) > 2f || stuck || lastMovingAt == 0f) lastMovingAt = now;
                var hasRammed = target != null && towards.magnitude < RammingDistance;
                if (now > backingUpUntil && (stuck || hasRammed)) backingUpUntil = now + 1.2f;
                return now < backingUpUntil
                    ? new VehicleInput { Throttle = -1f, Steer = -steer }
                    : new VehicleInput { Throttle = 1f, Steer = steer };
            }
        }
    }
}
#endif
