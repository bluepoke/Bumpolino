using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Bumpolino.Editor
{
    /// <summary>Builds the game for the Server: for Linux and without a display.</summary>
    public static class ServerBuild
    {
        const string Folder = "Server/game";
        const string TitleScreen = "Title";

        [MenuItem("Bumpolino/Build for the Server")]
        public static void Build()
        {
            var isSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64);
            // Nobody is there to press a button.
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled && Path.GetFileNameWithoutExtension(scene.path) != TitleScreen);
            var report = !isSupported ? null : BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.Select(scene => scene.path).ToArray(),
                locationPathName = $"{Folder}/Bumpolino.x86_64",
                target = BuildTarget.StandaloneLinux64,
                subtarget = (int)StandaloneBuildSubtarget.Server
            });
            var isDone = report && report.summary.result == BuildResult.Succeeded;
            // The service only lets in PCs with the same one.
            if (isDone) File.WriteAllText($"{Folder}/version.txt", PlayerSettings.bundleVersion);
            if (isDone) Debug.Log($"The game for the Server is in {Folder}");
            else Debug.LogError("There is no game for the Server. Is the module \"Linux Dedicated Server Build Support\" installed?");
            if (Application.isBatchMode) EditorApplication.Exit(isDone ? 0 : 1);
        }
    }
}
