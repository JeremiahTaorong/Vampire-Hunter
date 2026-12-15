using System.IO;
using UnityEngine;

// Batch Play Mode has a render device but no presentation frame for ScreenCapture.
public static class SceneViewEvidence
{
    // Only explicit QA players can start the launcher in batch mode. Camera renders
    // exercise the packaged shaders and culling, but do not include screen-space UI.
    internal static bool BatchPlayer => Application.isBatchMode && !Application.isEditor && RunStorage.Isolated;
    public static void Save(string file)
    {
        if (!Application.isBatchMode) { ScreenCapture.CaptureScreenshot(file); return; }
        Camera camera = Camera.main;
        if (!camera) throw new System.InvalidOperationException("No main camera for " + file);
        int width = BatchPlayer ? 3024 : 1600, height = BatchPlayer ? 1898 : 1000;
        if (BatchPlayer) Debug.Log($"QA offscreen camera {camera.name} {width}x{height} {Path.GetFileName(file)}");
        var prior = camera.targetTexture;
        var active = RenderTexture.active;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(file, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = active;
            camera.targetTexture = prior;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
