using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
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
        // The window and taskbar show the product name; the exe and its _Data folder keep an ASCII name so archive
        // tools never mangle them. The release product name also picks the player's PlayerPrefs registry key
        // (HKCU\Software\<company>\<product>). It is applied only while building, so Editor PlayerPrefs keep their key.
        public const string ReleaseProductName = "던전 앤 볼";
        public const string ExeName = "DungeonAndBall.exe";
        // The Erpin icon the site uses (web/src/app/icon.png).
        public const string IconPath = "Assets/Art/AppIcon/app-icon.png";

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

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null)
            {
                throw new InvalidOperationException($"Build-0: app icon missing at {IconPath}.");
            }

            var defaultIcons = new[] { icon };
            if (!PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).SequenceEqual(defaultIcons))
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, defaultIcons, IconKind.Any);
            }

            string editorProductName = PlayerSettings.productName;
            PlayerSettings.productName = ReleaseProductName;
            try
            {
                return BuildPlayer(scenes, folder);
            }
            finally
            {
                PlayerSettings.productName = editorProductName;
            }
        }

        private static BuildReport BuildPlayer(string[] scenes, string folder)
        {
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, ExeName),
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
