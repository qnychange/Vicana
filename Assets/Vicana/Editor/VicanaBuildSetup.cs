using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Vicana.Editor
{
    public static class VicanaBuildSetup
    {
        [MenuItem("Tools/Vicana/Configure Android and Icons")]
        public static void Configure()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
            PlayerSettings.Android.bundleVersionCode = Math.Max(2, PlayerSettings.Android.bundleVersionCode);
            // Keep the existing application ID/signing identity, so testers can upgrade in place.
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vicana/Art/MoonIcon.png");
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vicana/Art/MoonAdaptiveBackground.png");
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vicana/Art/MoonAdaptiveForeground.png");
            if (!icon || !background || !foreground) throw new InvalidOperationException("Moon icon assets are missing.");
            foreach (var group in new[] { BuildTargetGroup.Unknown, BuildTargetGroup.Standalone })
            {
                var sizes = PlayerSettings.GetIconSizesForTargetGroup(group, IconKind.Any);
                PlayerSettings.SetIconsForTargetGroup(group, Enumerable.Repeat(icon, sizes.Length).ToArray(), IconKind.Any);
            }
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind);
                foreach (var entry in icons)
                {
                    var textures = new Texture2D[entry.maxLayerCount];
                    for (int layer = 0; layer < textures.Length; layer++)
                        textures[layer] = textures.Length == 1 ? icon : layer == 0 ? background : foreground;
                    entry.SetTextures(textures);
                }
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, kind, icons);
            }
            AssetDatabase.SaveAssets();
            WriteConfigurationReport();
            Debug.Log("Vicana: Android IL2CPP ARMv7 + ARM64, target API 35, and Android/PC moon icons configured.");
        }

        public static void WriteConfigurationReport()
        {
            Directory.CreateDirectory("Logs/Vicana");
            File.WriteAllText("Logs/Vicana/Android-configuration.txt",
                $"Backend: {PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}\n" +
                $"Architectures: {PlayerSettings.Android.targetArchitectures}\nTarget SDK: {(int)PlayerSettings.Android.targetSdkVersion}\n" +
                $"Minimum SDK: {(int)PlayerSettings.Android.minSdkVersion}\nVersion code: {PlayerSettings.Android.bundleVersionCode}\n" +
                $"Application ID: {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}\n" +
                $"Default icon slots: {PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown).Length}\n" +
                $"Standalone icon slots: {PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Standalone).Length}\n");
        }

        private static string ProjectRoot => Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
        private const string LastBuildRootFile = "Library/VicanaLastAndroidBuildRoot.txt";
        private static bool NeedsCleanBuild => !File.Exists(LastBuildRootFile) ||
            !string.Equals(File.ReadAllText(LastBuildRootFile).Trim(), ProjectRoot, StringComparison.OrdinalIgnoreCase);

#if UNITY_EDITOR_WIN
        [MenuItem("Tools/Vicana/Build Windows x64")]
        public static void BuildWindows()
        {
            const string output = "Builds/Windows/Vicana.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var settings = UnityEditor.WindowsStandalone.UserBuildSettings.createSolution;
            try
            {
                UnityEditor.WindowsStandalone.UserBuildSettings.createSolution = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/vicana_5k.unity" },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    options = BuildOptions.None
                });
                Directory.CreateDirectory("Logs/Vicana");
                var errors = report.steps.SelectMany(step => step.messages)
                    .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                    .Select(message => message.content);
                File.WriteAllText("Logs/Vicana/Windows-build.txt",
                    $"Result: {report.summary.result}\nOutput: {report.summary.outputPath}\n" +
                    $"Errors: {report.summary.totalErrors}\nSize: {report.summary.totalSize}\n" +
                    string.Join("\n", errors));
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                    throw new InvalidOperationException("Windows build failed. See Logs/Vicana/Windows-build.txt.");
                Debug.Log("Vicana Windows x64 build: " + Path.GetFullPath(output));
            }
            finally
            {
                UnityEditor.WindowsStandalone.UserBuildSettings.createSolution = settings;
            }
        }
#endif

        [MenuItem("Tools/Vicana/Build Android APK")]
        public static void BuildAndroid() => BuildAndroid(false);

        [MenuItem("Tools/Vicana/Build Android APK (Clean Cache)")]
        public static void BuildAndroidClean() => BuildAndroid(true);

        private static void BuildAndroid(bool forceClean)
        {
            Configure();
            Directory.CreateDirectory("Builds/Android");
            EditorUserBuildSettings.buildAppBundle = false;
            // Bee caches contain absolute paths. A moved project must rebuild them.
            var options = forceClean || NeedsCleanBuild ? BuildOptions.CleanBuildCache : BuildOptions.None;
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/vicana_5k.unity" },
                locationPathName = "Builds/Android/Vicana-arm64.apk",
                target = BuildTarget.Android,
                options = options
            });
            string messages = string.Join("\n", result.steps.SelectMany(step => step.messages.Select(message =>
                $"[{step.name}] [{message.type}] {message.content}")));
            File.WriteAllText("Logs/Vicana/Android-build.txt",
                $"Project: {ProjectRoot}\nOptions: {options}\nResult: {result.summary.result}\n" +
                $"Errors: {result.summary.totalErrors}\nSize: {result.summary.totalSize}\nDuration: {result.summary.totalTime}\n\n{messages}\n");
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Android build failed. Detailed errors: Logs/Vicana/Android-build.txt");
            File.WriteAllText(LastBuildRootFile, ProjectRoot);
        }

        [MenuItem("Tools/Vicana/Validate Android Scripts (No APK)")]
        public static void ValidateAndroidScripts()
        {
            Configure();
            const string reportPath = "Logs/Vicana/Android-script-validation.txt";
            const string output = "Library/Bee/AndroidScriptValidation";
            var errors = new System.Collections.Generic.List<string>();
            Application.LogCallback capture = (message, stack, type) =>
            { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); };
            Application.logMessageReceived += capture;
            try
            {
                var result = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings
                {
                    target = BuildTarget.Android,
                    group = BuildTargetGroup.Android,
                    options = ScriptCompilationOptions.None
                }, output);
                if (result.assemblies == null || result.assemblies.Count == 0 || errors.Count > 0 ||
                    !File.Exists(Path.Combine(output, "Vicana.Runtime.dll")))
                    throw new InvalidOperationException("Android script compilation did not produce the Vicana runtime assembly.\n" + string.Join("\n", errors));
                File.WriteAllText(reportPath,
                    $"Result: Passed\nProject: {ProjectRoot}\nTarget: Android\n" +
                    $"Backend: {PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}\n" +
                    $"Architectures: {PlayerSettings.Android.targetArchitectures}\n" +
                    $"Assemblies: {result.assemblies.Count}\nAPK generated: No\n" + string.Join("\n", result.assemblies));
                Debug.Log("Vicana Android scripts passed compilation. No APK was generated.");
            }
            catch (Exception error)
            {
                File.WriteAllText(reportPath, $"Result: Failed\nProject: {ProjectRoot}\n{error}\n" + string.Join("\n", errors));
                throw;
            }
            finally { Application.logMessageReceived -= capture; }
        }
    }
}
