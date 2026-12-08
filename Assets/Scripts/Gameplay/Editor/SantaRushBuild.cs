using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SantaRush.Gameplay.Editor
{
    public static class SantaRushBuild
    {
        private const string WindowsOutput = "Builds/Windows/SantaRush.exe";
        private const string LinuxOutput = "Builds/Linux/SantaRush.x86_64";
        private const string WebGLOutput = "Builds/WebGL";

        [MenuItem("SantaRush/Build/Windows")]
        public static void BuildWindows()
        {
            if (!Build(BuildTarget.StandaloneWindows64, WindowsOutput))
                ExitWithFailure();
        }

        [MenuItem("SantaRush/Build/Linux")]
        public static void BuildLinux()
        {
            if (!Build(BuildTarget.StandaloneLinux64, LinuxOutput))
                ExitWithFailure();
        }

        [MenuItem("SantaRush/Build/WebGL")]
        public static void BuildWebGL()
        {
            var previousCompressionFormat = PlayerSettings.WebGL.compressionFormat;
            var previousDecompressionFallback = PlayerSettings.WebGL.decompressionFallback;
            var previousDataCaching = PlayerSettings.WebGL.dataCaching;
            var previousManagedStrippingLevel = PlayerSettings.GetManagedStrippingLevel(BuildTargetGroup.WebGL);
            var previousTemplate = PlayerSettings.WebGL.template;
            var previousRunInBackground = PlayerSettings.runInBackground;
            var succeeded = false;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.dataCaching = false;
                PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.High);
                PlayerSettings.WebGL.template = "APPLICATION:Default";
                PlayerSettings.runInBackground = true;
                succeeded = Build(BuildTarget.WebGL, WebGLOutput);
            }
            catch (Exception exception)
            {
                Debug.LogError($"Player build failed for WebGL: {exception}");
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = previousCompressionFormat;
                PlayerSettings.WebGL.decompressionFallback = previousDecompressionFallback;
                PlayerSettings.WebGL.dataCaching = previousDataCaching;
                PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, previousManagedStrippingLevel);
                PlayerSettings.WebGL.template = previousTemplate;
                PlayerSettings.runInBackground = previousRunInBackground;
            }

            if (!succeeded)
                ExitWithFailure();
        }

        private static bool Build(BuildTarget target, string defaultOutput)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var scenes = GetBuildScenes();

                var outputPath = GetOutputPath(defaultOutput);
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = target,
                    options = BuildOptions.None
                });
                stopwatch.Stop();

                var summary = report.summary;
                var summaryText =
                    $"Player build {summary.result}: target={target}, output={outputPath}, " +
                    $"size={FormatSize(summary.totalSize)} ({summary.totalSize:N0} bytes), " +
                    $"duration={stopwatch.Elapsed.TotalSeconds:F1}s, " +
                    $"warnings={summary.totalWarnings}, errors={summary.totalErrors}";
                if (summary.result == BuildResult.Succeeded)
                {
                    Debug.Log(summaryText);
                    return true;
                }

                Debug.LogError(summaryText);
                return false;
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                Debug.LogError($"Player build failed for {target} after {stopwatch.Elapsed.TotalSeconds:F1}s: {exception}");
                return false;
            }
        }

        private static string[] GetBuildScenes()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] != "-buildScenes")
                    continue;

                var scenes = args
                    .Skip(i + 1)
                    .TakeWhile(argument => !argument.StartsWith("-", StringComparison.Ordinal))
                    .SelectMany(argument => argument.Split(','))
                    .Select(scene => scene.Trim())
                    .Where(scene => !string.IsNullOrEmpty(scene))
                    .ToArray();
                if (scenes.Length == 0)
                    throw new ArgumentException("The -buildScenes argument requires one or more scene paths.");
                return scenes;
            }

            var enabledScenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();
            if (enabledScenes.Length == 0)
                throw new InvalidOperationException("No enabled scenes are configured in Editor Build Settings.");
            return enabledScenes;
        }

        private static string GetOutputPath(string defaultOutput)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] != "-buildOutput")
                    continue;
                if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new ArgumentException("The -buildOutput argument requires a path.");
                return ResolveOutputPath(args[i + 1]);
            }

            return ResolveOutputPath(defaultOutput);
        }

        private static string ResolveOutputPath(string path)
        {
            var projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(projectRoot, path));
        }

        private static string FormatSize(ulong bytes)
        {
            const double bytesPerMegabyte = 1024d * 1024d;
            return $"{bytes / bytesPerMegabyte:F1} MiB";
        }

        private static void ExitWithFailure()
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
        }
    }
}
