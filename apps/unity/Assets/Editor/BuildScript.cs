using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Sokak.Editor
{
    public static class BuildScript
    {
        public const string IosOutput = "Builds/iOS";

        /// <summary>Exports the Xcode project. CI: -executeMethod Sokak.Editor.BuildScript.ExportIOS</summary>
        public static void ExportIOS()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.BootScene },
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
