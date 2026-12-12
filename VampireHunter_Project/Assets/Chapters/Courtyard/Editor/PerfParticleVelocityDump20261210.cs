using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Finds ParticleSystems whose Velocity-over-Lifetime x/y/z curve modes differ.
// Unity logs "Particle Velocity curves must all be in the same mode" every time such
// a system updates, which spammed the Courtyard player logs tens of thousands of times.
public static class PerfParticleVelocityDump20261210
{
    public static void DumpBoth()
    {
        Dump("Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity", "Courtyard");
        Dump("Assets/Demo/Scenes/Prologue_CastleVista.unity", "Prologue");
    }

    static void Dump(string path, string label)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var sb = new System.Text.StringBuilder();
        var systems = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(true);
        sb.AppendLine("PARTICLE VELOCITY MODE DUMP · " + label + " systems=" + systems.Length);
        foreach (var ps in systems)
        {
            var v = ps.velocityOverLifetime;
            var modes = new[] { v.x.mode, v.y.mode, v.z.mode };
            bool mismatch = modes.Distinct().Count() > 1;
            if (!v.enabled && !mismatch) continue;
            sb.AppendLine((mismatch ? "MISMATCH " : "ok       ") + PathOf(ps.transform) +
                          " velocityEnabled=" + v.enabled +
                          " modes=" + string.Join(",", modes.Select(m => m.ToString())) +
                          " space=" + v.space + " mainSpace=" + ps.main.simulationSpace +
                          " playing=" + ps.isPlaying + " active=" + ps.gameObject.activeInHierarchy);
        }
        Directory.CreateDirectory("Evidence/perf-20261210");
        File.WriteAllText("Evidence/perf-20261210/" + label + "-particle-velocity.txt", sb.ToString());
        Debug.Log("PERF PARTICLE DUMP WRITTEN " + label);
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (var x = t; x && parts.Count < 5; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }
}
