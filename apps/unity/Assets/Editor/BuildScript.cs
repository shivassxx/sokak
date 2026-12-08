using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Sokak.Editor
{
    public static class BuildScript
    {
        public const string IosOutput = "Builds/iOS";

        /// <summary>The enabled scenes of the build settings (Boot first). Build 1003 only had Boot,
        /// so the phone could never load the world.</summary>
        public static string[] Scenes() => System.Linq.Enumerable.ToArray(
            System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(EditorBuildSettings.scenes, s => s.enabled), s => s.path));

        /// <summary>Exports the Xcode project. CI: -executeMethod Sokak.Editor.BuildScript.ExportIOS</summary>
        public static void ExportIOS()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = IosOutput,
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"iOS export failed: {report.summary.result}, {report.summary.totalErrors} errors");
        }
    }
}
