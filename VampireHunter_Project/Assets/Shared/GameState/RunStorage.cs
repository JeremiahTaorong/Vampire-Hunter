using System;
using System.IO;
using UnityEngine;

// Explicit QA sessions never look up the player's most recent campaign.
public static class RunStorage
{
    public static bool Isolated { get; private set; } = Array.Exists(Environment.GetCommandLineArgs(),
        arg => arg == "-vh-isolated" || arg == "-vh-startup-probe" || arg == "-vh-path-probe" ||
               arg == "-room01-input" || arg == "-room01-probe");

    // A Finder-launched performance request also needs its own data directory.
    internal static void IsolateProbe() => Isolated = true;
    static bool? largeText, reducedMotion;
    public static bool LargeText
    {
        get => largeText ?? PlayerPrefs.GetInt("Room01.LargeText") != 0;
        set
        {
            if (Isolated) largeText = value;
            else PlayerPrefs.SetInt("Room01.LargeText", value ? 1 : 0);
        }
    }
    public static bool ReducedMotion
    {
        get => reducedMotion ?? PlayerPrefs.GetInt("Room01.ReduceMotion") != 0;
        set
        {
            if (Isolated) reducedMotion = value;
            else PlayerPrefs.SetInt("Room01.ReduceMotion", value ? 1 : 0);
        }
    }
    static string root;
    public static string Latest;
    public static string Root
    {
        get
        {
            if (!Isolated) return Application.persistentDataPath;
            if (root != null) return root;
            root = Path.Combine(Application.temporaryCachePath, "VH-QA", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Debug.Log("Isolated QA storage: " + root);
            return root;
        }
    }
}
