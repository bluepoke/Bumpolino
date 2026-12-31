using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Bumpolino.Editor
{
    /// <summary>Builds the game for measuring how it goes over a bad connection, with everything that this needs (see NetworkMeasurement).</summary>
    public static class MeasurementBuild
    {
        const string Folder = "Builds/Measurement";

        [MenuItem("Bumpolino/Build for measuring")]
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = $"{Folder}/Bumpolino.exe",
                target = BuildTarget.StandaloneWindows64,
                // Otherwise it is still that of the Server after a build of that.
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.Development,
                // Without it Netcode does not simulate a bad connection.
                extraScriptingDefines = new[] { "NETCODE_DEBUG" }
            });
            var isDone = report.summary.result == BuildResult.Succeeded;
            if (isDone) Debug.Log($"The game for measuring is in {Folder}");
            else Debug.LogError("There is no game for measuring");
            if (Application.isBatchMode) EditorApplication.Exit(isDone ? 0 : 1);
        }
    }
}
