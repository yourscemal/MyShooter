using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyShooter.EditorTools
{
    /// <summary>
    /// One-stop build pipeline for MyShooter. Produces reproducible standalone builds from the
    /// scene list in <see cref="EditorBuildSettings"/>, into a git-ignored <c>Build/&lt;platform&gt;/</c>
    /// folder, with consistent product metadata.
    ///
    /// <para>Drive it three ways:</para>
    /// <list type="bullet">
    ///   <item>Editor menu: <b>MyShooter ▸ Build ▸ …</b>.</item>
    ///   <item>Batch mode (CI / terminal):
    ///     <c>Unity -batchmode -quit -projectPath . -executeMethod MyShooter.EditorTools.GameBuilder.BuildMacFromCommandLine</c>.</item>
    /// </list>
    ///
    /// <para>Each target is guarded: if the platform's build-support module isn't installed, the build
    /// logs a clear actionable error (install it via Unity Hub) instead of throwing a cryptic one.</para>
    /// </summary>
    public static class GameBuilder
    {
        private const string Company = "Shabinas";
        private const string Product = "MyShooter";
        private const string OutputRoot = "Build"; // sibling of Assets/, git-ignored

        // ---- Editor menu entry points -------------------------------------------------------

        [MenuItem("MyShooter/Build/macOS (Apple Silicon + Intel)", priority = 0)]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "macOS", "MyShooter.app");

        [MenuItem("MyShooter/Build/Windows (x64)", priority = 1)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Windows", "MyShooter.exe");

        [MenuItem("MyShooter/Build/Android (APK)", priority = 2)]
        public static void BuildAndroid() => Build(BuildTarget.Android, "Android", "MyShooter.apk");

        [MenuItem("MyShooter/Build/Open Build Folder", priority = 20)]
        public static void OpenBuildFolder()
        {
            var path = Path.GetFullPath(OutputRoot);
            Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path);
        }

        // ---- Command-line entry points (batchmode) ------------------------------------------

        public static void BuildMacFromCommandLine() => BuildMac();
        public static void BuildWindowsFromCommandLine() => BuildWindows();
        public static void BuildAndroidFromCommandLine() => BuildAndroid();

        // ---- Core -----------------------------------------------------------------------------

        private static void Build(BuildTarget target, string folder, string artifactName)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError(
                    $"[GameBuilder] Build support for {target} is not installed. " +
                    $"Open Unity Hub ▸ Installs ▸ (this editor) ▸ Add Modules and install the " +
                    $"\"{ModuleHint(target)}\" module, then retry.");
                return;
            }

            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[GameBuilder] No enabled scenes in Build Settings — nothing to build.");
                return;
            }

            // Keep product metadata consistent across every build.
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = Product;

            var outDir = Path.Combine(OutputRoot, folder);
            Directory.CreateDirectory(outDir);
            var locationPath = Path.Combine(outDir, artifactName);

            Debug.Log($"[GameBuilder] Building {target} → {locationPath}  ({scenes.Length} scenes, v{PlayerSettings.bundleVersion})");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = locationPath,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[GameBuilder] ✅ {target} build succeeded: {summary.totalSize / (1024 * 1024)} MB in " +
                          $"{summary.totalTime.TotalSeconds:0.0}s → {Path.GetFullPath(locationPath)}");
            }
            else
            {
                Debug.LogError($"[GameBuilder] ❌ {target} build {summary.result}: {summary.totalErrors} error(s).");
            }
        }

        private static string ModuleHint(BuildTarget target) => target switch
        {
            BuildTarget.StandaloneWindows64 => "Windows Build Support (Mono/IL2CPP)",
            BuildTarget.StandaloneOSX => "Mac Build Support",
            BuildTarget.Android => "Android Build Support (SDK/NDK/OpenJDK)",
            BuildTarget.iOS => "iOS Build Support",
            _ => target.ToString() + " Build Support",
        };
    }
}
