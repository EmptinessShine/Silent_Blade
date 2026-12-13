using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SilentBlade.PlayerEditor
{
    /// <summary>
    /// Store-ready Android release: one menu applies the release Player Settings
    /// (IL2CPP, ARM64, icon, version), two more build the signed APK (phones) and AAB (store).
    /// The keystore and its passwords stay on this computer: set them in
    /// Project Settings → Player → Android → Publishing Settings. Never commit *.keystore.
    /// </summary>
    public static class AndroidReleaseBuilder
    {
        private const string IconPath = "Assets/_Game/Art/AppIcon/AppIcon_1024.png";
        private const string OutputFolder = "Builds/Android";
        private const string Version = "1.0.0";
        private const int VersionCode = 1;

        [MenuItem("Silent Blade/Android/1. Apply Release Settings")]
        public static void ApplyReleaseSettings()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetApplicationIdentifier(android, "com.bladestudio.silentblade");
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            else Debug.LogWarning($"[Release] App icon not found at {IconPath}.");

            AssetDatabase.SaveAssets();
            Debug.Log($"[Release] Android settings applied: IL2CPP, ARM64, version {Version} ({VersionCode}), icon set. " +
                      "Now set the keystore in Player → Android → Publishing Settings.");
        }

        [MenuItem("Silent Blade/Android/2. Build Signed APK (install on phones)")]
        public static void BuildApk() => Build(false);

        [MenuItem("Silent Blade/Android/3. Build Signed AAB (store upload)")]
        public static void BuildAab() => Build(true);

        private static void Build(bool appBundle)
        {
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName))
            {
                EditorUtility.DisplayDialog("Keystore missing",
                    "Create or pick a keystore in Project Settings → Player → Android → Publishing Settings, " +
                    "enter its passwords, then build again. Keep the .keystore file outside Git.", "OK");
                return;
            }
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            {
                EditorUtility.DisplayDialog("Keystore passwords",
                    "Unity forgets keystore passwords when it restarts. Type them again in Publishing Settings.", "OK");
                return;
            }

            ApplyReleaseSettings();
            EditorUserBuildSettings.buildAppBundle = appBundle;
            Directory.CreateDirectory(OutputFolder);
            string path = Path.Combine(OutputFolder, $"SilentBlade_{Version}.{(appBundle ? "aab" : "apk")}");

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Release] {path} built: {report.summary.totalSize / (1024f * 1024f):0.0} MB in {report.summary.totalTime:mm\\:ss}.");
                EditorUtility.RevealInFinder(path);
            }
            else
            {
                Debug.LogError($"[Release] Build {report.summary.result} with {report.summary.totalErrors} errors. See the Console.");
            }
        }
    }
}
