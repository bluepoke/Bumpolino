using System;
using Bumpolino.Rules;
using Unity.Netcode;
using UnityEngine;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Runs one game on the Server, without a display and without Players of its own. The service that has started it reads
    /// in its output how it is going. It ends by itself when nobody is left.
    /// </summary>
    public sealed class GameServer : MonoBehaviour
    {
        const string Argument = "-serve";
        const string JoinCodeVariable = "BUMPOLINO_JOIN_CODE";
        const float SecondsBetweenReports = 1f;

        // As many as there are steps of the simulation.
        const int FramesPerSecond = 60;

        readonly Abandonment abandonment = new Abandonment();
        ushort port;
        bool isOpen;
        float reportAt;
        float checkedAt;
        int stepsBefore;
        float lowestRate = float.PositiveInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIfWanted()
        {
            var all = Environment.GetCommandLineArgs();
            var place = Array.IndexOf(all, Argument);
            if (place < 0 || place + 1 >= all.Length || !ushort.TryParse(all[place + 1], out var port)) return;
            Application.targetFrameRate = FramesPerSecond;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = 0f;
            var server = new GameObject("Game Server").AddComponent<GameServer>();
            server.port = port;
            DontDestroyOnLoad(server.gameObject);
        }

        void Update()
        {
            var session = (NetworkSession)Controls.NetworkPlay.Current;
            // Not before the menu has set itself up.
            if (!isOpen)
            {
                isOpen = session.Serve(port, JoinCode.Clean(Environment.GetEnvironmentVariable(JoinCodeVariable)));
                if (!isOpen) End(1);
                return;
            }
            var now = Time.realtimeSinceStartup;
            if (abandonment.IsAbandoned(session.IsAnybodyConnected, now))
            {
                End(0);
                return;
            }
            if (now < reportAt) return;
            reportAt = now + SecondsBetweenReports;
            WatchRate(session.IsRaceRunning, now);
            Tell($"@game {{\"players\":{session.Players.Count},\"isRaceRunning\":{(session.IsRaceRunning ? "true" : "false")}}}");
        }

        /// <summary>Tells after each Race whether the Server was fast enough for it.</summary>
        void WatchRate(bool isRaceRunning, float now)
        {
            var steps = Netcode.Tick.IsValid ? (int)Netcode.Tick.TickIndexForValidTick : 0;
            var rate = (steps - stepsBefore) / (now - checkedAt);
            (stepsBefore, checkedAt) = (steps, now);
            if (isRaceRunning) lowestRate = Mathf.Min(lowestRate, rate);
            else
            {
                if (lowestRate < float.PositiveInfinity) Report($"The simulation had at least {lowestRate:0} steps per second");
                lowestRate = float.PositiveInfinity;
            }
        }

        /// <summary>For the log of the Server.</summary>
        internal static void Report(string what) => Tell($"@log {what}");

        static void Tell(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);

        void End(int exitCode)
        {
            enabled = false;
            Application.Quit(exitCode);
        }
    }
}
