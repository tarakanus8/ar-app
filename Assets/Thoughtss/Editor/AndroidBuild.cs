using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Thoughtss.Editor
{
    internal static class AndroidBuild
    {
        private const string AppScene = "Assets/Thoughtss/Thoughtss.unity";
        private const string BuildMenu = "Thoughtss/Build Android APK";

        [MenuItem("Thoughtss/Open app scene")]
        private static void OpenApp()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(AppScene);
        }

        [MenuItem(BuildMenu)]
        private static void SelectOutput()
        {
            string filename = EditorUtility.SaveFilePanel("Сохранить APK", "", "Thoughtss.apk", "apk");
            if (string.IsNullOrEmpty(filename))
                return;

            Build(filename);
            EditorUtility.RevealInFinder(filename);
        }

        public static void BuildFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            int outputFlag = Array.IndexOf(args, "-thoughtssApk");
            string filename = outputFlag >= 0 && outputFlag + 1 < args.Length
                ? args[outputFlag + 1]
                : Path.Combine("Builds", "Thoughtss.apk");
            Build(filename);
        }

        private static void Build(string filename)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Select Android as the active Build Profile, then build again.");

            filename = Path.GetFullPath(filename);
            Directory.CreateDirectory(Path.GetDirectoryName(filename));
            bool previousBundleSetting = EditorUserBuildSettings.buildAppBundle;

            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { AppScene },
                    locationPathName = filename,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });

                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Thoughtss: {report.summary.result} ({report.summary.totalErrors} errors).");

                Debug.Log($"Thoughtss APK: {filename}");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
            }
        }
    }
}
