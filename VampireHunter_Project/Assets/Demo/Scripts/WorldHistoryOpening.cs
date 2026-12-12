using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

public sealed class WorldHistoryOpening : MonoBehaviour
{
    const string MovieName = "VampireHunter-WorldHistory.mp4";
    const float StartupTimeout = 12f;
    const float PlaybackGrace = 8f;

    VideoPlayer video;
    Action onFinished;
    float startedAt;
    bool hasFrame;
    GUIStyle skipLabel;

    public bool IsActive => onFinished != null;

    public static bool TryPlay(GameObject owner, Action finished)
    {
        if (owner.TryGetComponent<WorldHistoryOpening>(out _)) return true;

        string path = Path.Combine(Application.streamingAssetsPath, MovieName);
        bool local = !path.Contains("://");
        if (local && !File.Exists(path)) return false;

        var opening = owner.AddComponent<WorldHistoryOpening>();
        opening.Play(local ? new Uri(path).AbsoluteUri : path, finished);
        return true;
    }

    void Play(string url, Action finished)
    {
        onFinished = finished;
        startedAt = Time.realtimeSinceStartup;
        video = gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.source = VideoSource.Url;
        video.url = url;
        video.renderMode = VideoRenderMode.APIOnly;
        video.audioOutputMode = VideoAudioOutputMode.Direct;
        video.skipOnDrop = true;
        video.loopPointReached += OnEnded;
        video.errorReceived += OnError;
        video.Play();
    }

    void Update()
    {
        if (!IsActive) return;
        hasFrame |= video.frame >= 0 && video.texture != null;
        float elapsed = Time.realtimeSinceStartup - startedAt;
        double deadline = hasFrame && video.length > 0
            ? StartupTimeout + video.length + PlaybackGrace
            : StartupTimeout;
        if (Input.GetKeyDown(KeyCode.Escape) || elapsed > deadline)
            Finish();
    }

    void OnGUI()
    {
        if (!IsActive) return;
        int depth = GUI.depth;
        GUI.depth = -1001;
        var screen = new Rect(0, 0, Screen.width, Screen.height);
        StoryUi.Fill(screen, Color.black);
        if (hasFrame && video.texture != null)
            GUI.DrawTexture(screen, video.texture, ScaleMode.ScaleToFit, false);

        if (skipLabel == null)
        {
            skipLabel = StoryUi.Text(16);
            skipLabel.alignment = TextAnchor.MiddleRight;
            if (CourtyardText.Chinese) skipLabel.font = CourtyardText.ChineseFont;
        }
        GUI.Label(new Rect(screen.width - 165, 12, 145, 35),
            CourtyardText.Get("Esc  ·  Skip", "Esc  ·  跳过"), skipLabel);
        GUI.depth = depth;
    }

    void OnEnded(VideoPlayer _) => Finish();

    void OnError(VideoPlayer _, string message)
    {
        Debug.LogWarning("World history opening could not play: " + message);
        Finish();
    }

    void Finish()
    {
        var finished = onFinished;
        if (finished == null) return;
        onFinished = null;
        ReleaseVideo();
        Destroy(this);
        finished();
    }

    void ReleaseVideo()
    {
        if (!video) return;
        video.loopPointReached -= OnEnded;
        video.errorReceived -= OnError;
        video.Stop();
        Destroy(video);
        video = null;
    }

    void OnDestroy() => ReleaseVideo();
}
