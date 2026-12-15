using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class Room01Build
{
    public static void Mac() => Build(BuildTarget.StandaloneOSX, "Vampire Hunter Room 01.app");
    public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Windows/Vampire Hunter Room 01.exe");

    [MenuItem("Vampire Demo/Build Chapter Demo (macOS)")]
    public static void ChapterDemoMac()
    {
        // A running player can read later scenes from the bundle long after startup.
        // Keep each build in a fresh directory so an older player never reads new scene files.
        string revisionFolder = Path.Combine("ChapterDemo", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        string output = Build(BuildTarget.StandaloneOSX, DemoChapterLauncher.GameTitleChinese + ".app", revisionFolder);
#if UNITY_EDITOR_OSX
        SetMacDisplayNames(output);
#endif
    }

#if UNITY_EDITOR_OSX
    [MenuItem("Vampire Demo/Build Release Candidate (macOS)")]
    public static void ReleaseCandidate()
    {
        string folder = Path.Combine("ReleaseCandidate", DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        string path = Build(BuildTarget.StandaloneOSX, DemoChapterLauncher.GameTitleChinese + ".app", folder, BuildOptions.CleanBuildCache | BuildOptions.CompressWithLz4HC);
        SetMacDisplayNames(path);
        RunMacBundleTool(path, "/usr/bin/codesign", "--verify --deep --strict .");
        Debug.Log("RC VERIFIED " + path);
    }
#endif

    const string Library = "Assets/Chapters/LibraryHall/Scenes/LibraryHall_Presentation_Detail.unity";
    const string LibraryNav = "Assets/Chapters/LibraryHall/Scenes/LibraryHall_DynamicNavigation.asset";

    [MenuItem("Vampire Demo/Bake Room 02 dynamic navigation")]
    public static void BakeLibrary()
    {
        var scene=EditorSceneManager.OpenScene(Library);
        var surface=UnityEngine.Object.FindObjectOfType<NavMeshSurface>();
        var puzzle=UnityEngine.Object.FindObjectOfType<LibraryHallPuzzle>();
        if(!surface || !puzzle)throw new InvalidOperationException("Room 02 navigation and puzzle are required.");
        var dynamicObjects=new[] {puzzle.r1.transform,puzzle.r2.transform,puzzle.r3.transform,puzzle.doorLeft,puzzle.doorRight};
        var moving=dynamicObjects.SelectMany(item=>item.GetComponentsInChildren<Collider>()).Where(item=>item.enabled).ToArray();
        var current=AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(LibraryNav);
        try {
            foreach(var collider in moving)collider.enabled=false;
            surface.BuildNavMesh();
            if(!surface.navMeshData)throw new InvalidOperationException("Room 02 navigation bake failed.");
            if(current) {
                EditorUtility.CopySerialized(surface.navMeshData,current);
                surface.navMeshData=current;
            } else AssetDatabase.CreateAsset(surface.navMeshData,LibraryNav);
        } finally {
            foreach(var collider in moving)collider.enabled=true;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save Room 02 navigation.");
        AssetDatabase.SaveAssets();
    }

    static string Build(BuildTarget target, string filename, string folder = "Room01", BuildOptions options = BuildOptions.None)
    {
        if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
            throw new InvalidOperationException("Unity platform support is not installed for "+target);
        string output=Path.GetFullPath(Path.Combine("Builds",folder,filename));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var result=BuildPipeline.BuildPlayer(new[] {
            DemoChapterLauncher.ScenePath,
            Room01PlayEntry.OrbitPrologue,
            CourtyardLibraryConnection.FormalPath,
            DemoChapterRun.CryptPath,
            DemoChapterRun.ChapelPath,
            DemoChapterRun.FinalePath
        },output,target,options);
        if(result.summary.result!=BuildResult.Succeeded)
            throw new InvalidOperationException("Room 01 build failed: "+result.summary.result);
        UnityEngine.Debug.Log("ROOM01 BUILD PASS "+result.summary.totalSize+" bytes");
        return output;
    }

#if UNITY_EDITOR_OSX
    static void SetMacDisplayNames(string appPath)
    {
        // Keep the Unity product identity for the existing saves and PlayerPrefs.
        string plistPath = Path.Combine(appPath, "Contents", "Info.plist");
        var plist = XDocument.Load(plistPath);
        var entries = plist.Root.Element("dict");
        SetPlistString(entries, "CFBundleName", DemoChapterLauncher.GameTitleEnglish);
        SetPlistString(entries, "CFBundleDisplayName", DemoChapterLauncher.GameTitleChinese);
        // Preserve the plist data without the empty DTD subset emitted by Mono's XML writer.
        plist.DocumentType?.Remove();
        plist.Save(plistPath);

        RunMacBundleTool(appPath, "/usr/bin/plutil", "-lint Contents/Info.plist");
        RunMacBundleTool(appPath, "/usr/bin/codesign", "--force --sign - --preserve-metadata=identifier,entitlements,flags .");
        UnityEngine.Debug.Log("CHAPTER DEMO DISPLAY NAMES SET");
    }

    static void RunMacBundleTool(string appPath, string executable, string arguments)
    {
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = appPath,
            Arguments = arguments,
            UseShellExecute = false
        }))
        {
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new IOException($"{executable} failed for the renamed macOS bundle.");
        }
    }

    static void SetPlistString(XElement entries, string name, string value)
    {
        var key = entries.Elements("key").FirstOrDefault(element => element.Value == name);
        var replacement = new XElement("string", value);
        if (key == null)
            entries.Add(new XElement("key", name), replacement);
        else
            key.ElementsAfterSelf().First().ReplaceWith(replacement);
    }
#endif
}
