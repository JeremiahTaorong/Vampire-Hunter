using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Targeted grass-quality pass: keep LOD0 unchanged near the player, but switch to
// LOD1/LOD2 earlier and stop distant grass from casting realtime shadows.
// Backups and SHA-256 manifest: Backups/PerfOptimization_20261210/.
public static class PerfGrassLodTune20261210
{
    const string Dir = "Assets/Viking Village/Book of the Dead/Vegetation/MeadowGrass_01";
    const float Lod0Scale = .65f;
    const float Lod1Scale = .65f;
    static readonly System.Collections.Generic.Dictionary<string, float[]> OriginalHeights =
        new System.Collections.Generic.Dictionary<string, float[]>
    {
        { "Meadow_Grass_01_Var1_Prefab.prefab", new[] { .138f, .014f, .005f } },
        { "Meadow_Grass_01_Var2_Prefab.prefab", new[] { .286f, .034f, .014f } },
        { "Meadow_Grass_01_Var3_Prefab.prefab", new[] { .174f, .044f, .007f } },
        { "Meadow_Grass_01_Var4_Prefab.prefab", new[] { .232f, .066f, .020f } },
        { "Meadow_Grass_01_Var5_Prefab.prefab", new[] { .250f, .125f, .010f } },
        { "Meadow_Grass_01_Var6_Prefab.prefab", new[] { .250f, .125f, .010f } },
    };

    public static void Apply()
    {
        var report = new StringBuilder();
        report.AppendLine("GRASS LOD TUNING 2026-12-10");
        var files = Directory.GetFiles(Dir, "Meadow_Grass_01_Var*_Prefab.prefab");
        Array.Sort(files, StringComparer.Ordinal);
        foreach (string path in files)
        {
            var contents = PrefabUtility.LoadPrefabContents(path);
            var group = contents.GetComponentInChildren<LODGroup>(true);
            if (!group)
            {
                report.AppendLine("MISSING LODGroup " + path);
                PrefabUtility.UnloadPrefabContents(contents);
                continue;
            }
            var lods = group.GetLODs();
            string fileName = Path.GetFileName(path);
            OriginalHeights.TryGetValue(fileName, out var original);
            report.Append("ORIGINAL " + fileName + " heights=");
            if (original != null)
                for (int i = 0; i < original.Length; i++)
                    report.Append(original[i].ToString("0.###") + (i + 1 < original.Length ? "," : ""));
            report.AppendLine();
            report.Append("BEFORE " + fileName + " heights=");
            for (int i = 0; i < lods.Length; i++)
                report.Append(lods[i].screenRelativeTransitionHeight.ToString("0.###") + (i + 1 < lods.Length ? "," : ""));
            report.Append(" shadows=");
            foreach (var lod in lods)
                foreach (var r in lod.renderers)
                    report.Append(r ? r.shadowCastingMode.ToString() : "null");
            report.AppendLine();

            var heights = new float[lods.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                float source = original != null && i < original.Length
                    ? original[i]
                    : lods[i].screenRelativeTransitionHeight;
                float scale = i == 0 ? Lod0Scale : i == 1 ? Lod1Scale : 1f;
                heights[i] = source * scale;
                if (i > 0 && heights[i] >= heights[i - 1]) heights[i] = heights[i - 1] * .5f;
                lods[i].screenRelativeTransitionHeight = heights[i];
                if (i > 0)
                    foreach (var r in lods[i].renderers)
                        if (r) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            group.SetLODs(lods);
            group.RecalculateBounds();
            bool saved = PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            report.Append("AFTER  " + Path.GetFileName(path) + " heights=");
            for (int i = 0; i < heights.Length; i++)
                report.Append(heights[i].ToString("0.###") + (i + 1 < heights.Length ? "," : ""));
            report.AppendLine(" saved=" + saved);
        }
        Directory.CreateDirectory("Evidence/perf-20261210");
        File.WriteAllText("Evidence/perf-20261210/grass-lod-tuning.txt", report.ToString());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("PERF GRASS LOD TUNING WRITTEN");
    }
}
