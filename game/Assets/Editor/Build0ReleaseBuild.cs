using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Build-0 (docs/plans/active/38 §3): the Windows player that gets uploaded for the beta.
    // Development Build stays off so the development panel, profile reset menu and playtest record compile out
    // (`#if UNITY_EDITOR || DEVELOPMENT_BUILD`). The scene list comes from Build Settings.
    public static class Build0ReleaseBuild
    {
        public const string OutputFolder = "Builds/Release/Windows";

        [MenuItem("Trickal Fan Game/Beta/Build-0 Release Windows Build")]
        public static void BuildFromMenu()
        {
            BuildReport report = Build();
            EditorUtility.RevealInFinder(report.summary.outputPath);
        }

        public static void BuildBatch()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        public static BuildReport Build()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("Build-0: Build Settings has no enabled scenes.");
            }

            string projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            string folder = Path.Combine(projectRoot, OutputFolder);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, PlayerSettings.productName + ".exe"),
                target = BuildTarget.StandaloneWindows64,
                // LZ4HC shrinks the mostly uncompressed textures in the data files without changing how they look.
                options = BuildOptions.CompressWithLz4HC,
            };
            if ((options.options & BuildOptions.Development) != 0)
            {
                throw new InvalidOperationException("Build-0: the release build must not be a Development Build.");
            }

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Build-0: build {report.summary.result} with {report.summary.totalErrors} errors.");
            }

            Debug.Log($"Build-0 release build succeeded: {report.summary.outputPath} " +
                $"(version {PlayerSettings.bundleVersion}, {report.summary.totalSize / (1024 * 1024)} MB, " +
                $"{report.summary.totalWarnings} warnings)");
            return report;
        }
    }
}
