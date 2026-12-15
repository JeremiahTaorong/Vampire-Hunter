using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Shared arbitration only. No chapter opening content is automatically played.
public static class DemoGameplayGate
{
    public static bool Traveling;
    static int inputBlockedThrough;
    public static bool WorldBlocked => Traveling || DemoPresentation.Active;
    public static bool InputBlocked => WorldBlocked || Time.frameCount <= inputBlockedThrough;
    public static void DrainInput() { inputBlockedThrough = Time.frameCount + 2; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Traveling = false; inputBlockedThrough = -1; }
}

[DefaultExecutionOrder(-200)]
public sealed class DemoPresentation : MonoBehaviour
{
    [Serializable] sealed class Seen { public List<string> ids = new List<string>(); }
    public static bool Active => current && current.IsPlaying;
    static DemoPresentation current;
    public bool IsPlaying { get; private set; }
    public bool Paused { get; private set; }
    public bool Suspended { get; private set; }
    public string SaveDirectoryOverride;
    public string Subtitle { get; set; }
    public float Progress => duration > 0 ? Mathf.Clamp01(elapsed / duration) : 0;
    float duration, elapsed, previousTimeScale, escapeStarted;
    bool escapeHeld, followEnabled, feedbackEnabled;
    string id;
    Action<float> sample;
    Action completed;
    Action canceled;
    Camera view;
    DemoCamera follow;
    Behaviour feedback;
    Vector3 oldPosition;
    Quaternion oldRotation;
    float oldFov;
    string Store => Path.Combine(string.IsNullOrEmpty(SaveDirectoryOverride)
        ? Path.Combine(RunStorage.Root, "DemoPresentation") : SaveDirectoryOverride, "seen-v1.json");

    public bool HasSeen(string key)
    {
        foreach (var path in new[] { Store, Store + ".bak" })
        {
            try { if (File.Exists(path)) return JsonUtility.FromJson<Seen>(File.ReadAllText(path))?.ids?.Contains(key) == true; }
            catch (Exception) { }
        }
        return false;
    }
    void Remember(string key)
    {
        Seen seen = null;
        foreach (var path in new[] { Store, Store + ".bak" })
        {
            try { if (File.Exists(path)) { seen = JsonUtility.FromJson<Seen>(File.ReadAllText(path)); if (seen?.ids != null) break; } }
            catch (Exception) { }
        }
        if (seen?.ids == null) seen = new Seen();
        if (!seen.ids.Contains(key)) seen.ids.Add(key);
        DemoAtomicFile.Write(Store, JsonUtility.ToJson(seen, true));
    }
    public bool Play(string key, float seconds, Action<float> sampler, Action onCompleted = null, Action onCanceled = null, bool forceReplay = false)
    {
        if (Active || DemoGameplayGate.Traveling || Time.timeScale <= 0 || string.IsNullOrWhiteSpace(key)
            || seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds) || (!forceReplay && HasSeen(key))) return false;
        view = GetComponent<Camera>();
        if (!view) return false;
        current = this; id = key; duration = seconds; elapsed = 0; sample = sampler; completed = onCompleted; canceled = onCanceled;
        oldPosition = view.transform.position; oldRotation = view.transform.rotation; oldFov = view.fieldOfView;
        follow = view.GetComponent<DemoCamera>(); followEnabled = follow && follow.enabled;
        feedback = view.GetComponent("CryptCameraFeedback") as Behaviour; feedbackEnabled = feedback && feedback.enabled;
        if (follow) follow.enabled = false;
        if (feedback) feedback.enabled = false;
        foreach (var movement in FindObjectsOfType<DemoMovement>()) movement.TakeManualControl();
        previousTimeScale = Time.timeScale; Time.timeScale = 0; IsPlaying = true; Paused = false;
        escapeHeld = false; Subtitle = null;
        try { sample?.Invoke(0); } catch { Finish(false); throw; }
        return true;
    }
    public void SetPaused(bool paused) { if (IsPlaying) Paused = paused; }
    // A chapter may suspend input as well as playback while its window is unfocused.
    public void SetSuspended(bool suspended) { Suspended = suspended; escapeHeld = false; }
    public void Skip() { if (IsPlaying) Finish(true); }
    public void Cancel() { if (IsPlaying) Finish(false); }
    void Finish(bool commit)
    {
        if (!IsPlaying) return;
        // The commit callback must use idempotent chapter events; skipping and ending share this path.
        try { if (commit) { sample?.Invoke(1); completed?.Invoke(); Remember(id); } else canceled?.Invoke(); }
        finally
        {
            IsPlaying = false; Paused = false; sample = null; completed = null; canceled = null; Subtitle = null;
            if (view) { view.transform.SetPositionAndRotation(oldPosition, oldRotation); view.fieldOfView = oldFov; }
            if (follow) { follow.enabled = followEnabled; if (followEnabled) follow.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver); }
            if (feedback) feedback.enabled = feedbackEnabled;
            Time.timeScale = previousTimeScale; if (current == this) current = null;
            DemoGameplayGate.DrainInput();
        }
    }
    void Update()
    {
        if (!IsPlaying || Suspended) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { escapeHeld = true; escapeStarted = Time.unscaledTime; }
        if (escapeHeld && Input.GetKey(KeyCode.Escape) && Time.unscaledTime - escapeStarted >= 1) { Skip(); return; }
        if (escapeHeld && Input.GetKeyUp(KeyCode.Escape)) { escapeHeld = false; SetPaused(!Paused); }
        if (Paused) { if (Input.GetKeyDown(KeyCode.Q)) Application.Quit(); return; }
        elapsed = Mathf.Min(duration, elapsed + Time.unscaledDeltaTime);
        try { if (elapsed >= duration) Finish(true); else sample?.Invoke(Progress); }
        catch (Exception error) { Finish(false); Debug.LogException(error); }
    }
    void OnDisable() { Finish(false); }
    void OnGUI()
    {
        if (!IsPlaying) return;
        var old = GUI.matrix;
        float scale = Screen.width / 2048f, height = Screen.height / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float bar = height * .085f;
        StoryUi.Fill(new Rect(0, 0, 2048, bar), Color.black);
        StoryUi.Fill(new Rect(0, height - bar, 2048, bar), Color.black);
        StoryUi.Subtitle(new Rect(307, height - bar - 100f, 1434, 76), Subtitle);
        var style = StoryUi.Text(20, true);
        GUI.Label(new Rect(307, height - bar + 12f, 1434, 36), Paused ? CourtyardText.Get("PAUSED / Q to quit / Esc to resume / hold Esc to skip", "已暂停 / Q 退出游戏 / 按 Esc 继续 / 长按 Esc 跳过") : CourtyardText.Get("Esc to pause / hold Esc to skip", "按 Esc 暂停 / 长按 Esc 跳过"), style);
        GUI.matrix = old;
    }
}

public static class DemoAtomicFile
{
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, text);
        if (File.Exists(path)) File.Replace(temporary, path, path + ".bak"); else File.Move(temporary, path);
    }
}
