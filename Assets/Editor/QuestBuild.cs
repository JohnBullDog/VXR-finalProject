using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Build And Run On Quest: builds the APK (Builds/VXR-finalProject.apk) and installs + starts it on the
    /// headset connected over USB. Batch mode (Unity closed):
    /// Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.QuestBuild.BuildBatch
    /// (the batch build only builds the APK; install it with adb install -r Builds/VXR-finalProject.apk).
    /// </summary>
    public static class QuestBuild
    {
        public const string ApkPath = "Builds/VXR-finalProject.apk";

        [MenuItem("VXR/Build And Run On Quest", false, 100)]
        public static void BuildAndRunMenu()
        {
            var report = Build(true);
            if (report.summary.result != BuildResult.Succeeded)
                EditorUtility.DisplayDialog("Quest build", "Build failed: " + report.summary.result + ". See the Console.", "OK");
        }

        public static void BuildBatch()
        {
            var report = Build(false);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        static BuildReport Build(bool run)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Cell.unity", "Assets/Scenes/Hallway.unity" },   // the game starts in the cell
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = run ? BuildOptions.AutoRunPlayer : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[Quest build] {s.result}: {s.outputPath}, {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime.TotalMinutes:0.0} min, " +
                      $"{s.totalErrors} errors, {s.totalWarnings} warnings");
            return report;
        }
    }
}
