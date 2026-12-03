using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BumpAhead.EditorTools
{
    public static class BuildScript
    {
        public static void BuildWindows() => Build("Builds/Windows/BumpAhead.exe", BuildOptions.None);

        public static void BuildTest() => Build("Builds/Test/BumpAhead.exe", BuildOptions.Development);

        static void Build(string path, BuildOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options,
            });
            Debug.Log($"[CargoBuild] {report.summary.result} errors={report.summary.totalErrors} -> {path}");
            if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
