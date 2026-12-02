using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OutbreakCommander.EditorTools
{
    /// <summary>
    /// Command-line builds for releases. Unity must be closed, then for example:
    /// Unity -batchmode -quit -projectPath . -executeMethod OutbreakCommander.EditorTools.BuildScript.BuildAll -logFile -
    /// Output: Builds/Release/Windows/OutbreakCommander.exe and Builds/Release/macOS/OutbreakCommander.app
    /// </summary>
    public static class BuildScript
    {
        private const string Root = "Builds/Release";

        public static void BuildWindows() => Exit(Build(BuildTarget.StandaloneWindows64, $"{Root}/Windows/OutbreakCommander.exe"));

        public static void BuildMac() => Exit(Build(BuildTarget.StandaloneOSX, $"{Root}/macOS/OutbreakCommander.app"));

        public static void BuildAll()
        {
            bool ok = Build(BuildTarget.StandaloneOSX, $"{Root}/macOS/OutbreakCommander.app")
                   && Build(BuildTarget.StandaloneWindows64, $"{Root}/Windows/OutbreakCommander.exe");
            Exit(ok);
        }

        private static bool Build(BuildTarget target, string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[BuildScript] No enabled scenes in Build Settings.");
                return false;
            }

            Debug.Log($"[BuildScript] Building {target} v{PlayerSettings.bundleVersion} -> {path}");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None
            });
            var summary = report.summary;
            Debug.Log($"[BuildScript] {target}: {summary.result}, {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime}");
            return summary.result == BuildResult.Succeeded;
        }

        private static void Exit(bool ok)
        {
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
