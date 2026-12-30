using System;
using Bumpolino.Rules;
using Bumpolino.Simulation;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Bumpolino.Networking
{
    /// <summary>
    /// Runs one game on the Server, without a display and without Players of its own. The service that has started it reads
    /// in its output how it is going. It ends by itself when nobody is left.
    /// </summary>
    public sealed class GameServer : MonoBehaviour
    {
        const string Argument = "-serve";
        const string IdVariable = "BUMPOLINO_GAME_ID";
        const string JoinCodeVariable = "BUMPOLINO_JOIN_CODE";
        const float SecondsBetweenReports = 1f;

        // As many as there are steps of the simulation.
        const int FramesPerSecond = 60;

        readonly Abandonment abandonment = new Abandonment();
        ushort port;
        bool isOpen;
        float reportAt;
        float checkedAt;
        bool wasUnderway;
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
            HideDisplays();
            SceneManager.sceneLoaded += (_, _) => HideDisplays();
            var server = new GameObject("Game Server").AddComponent<GameServer>();
            server.port = port;
            DontDestroyOnLoad(server.gameObject);
        }

        /// <summary>Nobody sees them, and the build for the Server lacks what is needed to lay out their texts.</summary>
        static void HideDisplays()
        {
            foreach (var display in FindObjectsByType<UIDocument>())
                if (display.rootVisualElement != null) display.rootVisualElement.style.display = DisplayStyle.None;
        }

        void Update()
        {
            var session = (NetworkSession)Controls.NetworkPlay.Current;
            // Not before the menu has set itself up.
            if (!isOpen)
            {
                isOpen = session.Serve(port, Environment.GetEnvironmentVariable(IdVariable) ?? "", JoinCode.Clean(Environment.GetEnvironmentVariable(JoinCodeVariable)));
                if (!isOpen) End(1);
                return;
            }
            // Something went wrong, like a Track that is missing.
            if (!session.IsInLobby)
            {
                Report($"The game can't go on: {session.LastEnd}");
                End(1);
                return;
            }
            var now = Time.realtimeSinceStartup;
            if (abandonment.IsAbandoned(session.PCs > 0, now))
            {
                End(0);
                return;
            }
            if (now < reportAt) return;
            reportAt = now + SecondsBetweenReports;
            WatchRate(FindAnyObjectByType<Contest>() is { } race && race.Clock.IsRunning, now);
            Tell($"@game {{\"pcs\":{session.PCs},\"players\":{session.Players.Count},\"isRaceRunning\":{(session.IsRaceRunning ? "true" : "false")}}}");
        }

        /// <summary>Tells after each Race whether the Server was fast enough for it.</summary>
        void WatchRate(bool isUnderway, float now)
        {
            var steps = Netcode.Tick.IsValid ? (int)Netcode.Tick.TickIndexForValidTick : 0;
            var rate = (steps - stepsBefore) / (now - checkedAt);
            (stepsBefore, checkedAt) = (steps, now);
            // Without the time in which the Track was loaded.
            if (isUnderway && wasUnderway) lowestRate = Mathf.Min(lowestRate, rate);
            wasUnderway = isUnderway;
            if (!isUnderway)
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
