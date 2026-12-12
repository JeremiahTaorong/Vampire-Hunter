using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Development player used only to collect engine counters (Batches / SetPass / Triangles / GC)
// that release players do not expose through ProfilerRecorder.
public static class PerfDevBuild20261210
{
    public static void BuildDev()
    {
        string folder = Path.Combine("Builds", "ChapterDemo", "DEV-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        string output = Path.GetFullPath(Path.Combine(folder, "Vampire Hunter Chapter Demo Dev.app"));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var result = BuildPipeline.BuildPlayer(new[]
        {
            DemoChapterLauncher.ScenePath,
            Room01PlayEntry.OrbitPrologue,
            CourtyardLibraryConnection.FormalPath,
            DemoChapterRun.CryptPath,
            DemoChapterRun.ChapelPath,
            DemoChapterRun.FinalePath
        }, output, BuildTarget.StandaloneOSX, BuildOptions.Development);
        if (result.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Perf dev build failed: " + result.summary.result);
        Debug.Log("PERF DEV BUILD PASS " + result.summary.totalSize + " bytes at " + output);
    }
}
