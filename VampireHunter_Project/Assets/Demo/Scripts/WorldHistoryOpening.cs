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
        video.controlledAudioTrackCount = 1;
        video.SetDirectAudioMute(0, AudioListener.volume <= 0);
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

        if(hasFrame && video){
            double t=video.time;
            string line=null;
            if(t>=0.45 && t<6.92) line=CourtyardText.Get("In the old war, the sky above the ridge burned all night.","雾岭的旧战，烧红了整整一夜的天空。");
            if(t>=7.45 && t<14.92) line=CourtyardText.Get("They fled into the rain. Those ahead turned back for children they had never met.","人们冒雨翻山。走在前头的人，回身牵起了陌生的孩子。");
            if(t>=15.45 && t<21.92) line=CourtyardText.Get("The fires died. Under the keep, the Blood Source still pulsed.","战火熄灭以后，古堡地下的血源仍在搏动。");
            if(t>=22.45 && t<28.92) line=CourtyardText.Get("Generation after generation, hunters took to the hills. The villages waited for their return.","猎人一代代入山，村民每一次都在门前等他们回来。");
            if(t>=29.45 && t<37.92) line=CourtyardText.Get("One winter night, Elias Voss laid down his silver blade and wrapped a child in his cloak.","一个雪夜，伊莱亚斯·沃斯放下银剑，把斗篷裹在一个孩子身上。");
            if(t>=38.45 && t<45.92) line=CourtyardText.Get("Years later the child took up a sword. Voss reached over and lowered his torch.","多年后，那孩子也握起了剑。沃斯伸手，替他压低了火把。");
            if(t>=46.45 && t<52.92) line=CourtyardText.Get("In autumn Voss rode up the ridge alone. The dog at the gate waited until dark.","入秋时，沃斯独自上了山。村口的狗一直等到天黑。");
            if(t>=53.45 && t<60.92) line=CourtyardText.Get("In time, the soup on the hearth grew cold. So did the bowl set aside for someone still out.","后来，灶上的汤凉了。给晚归的人留的那一碗，也凉了。");
            if(t>=61.45 && t<67.92) line=CourtyardText.Get("The bells crossed the valley again. Neighbours gathered around a single flame.","钟声再次越过山谷。邻居们聚到一起，守着同一束火光。");
            if(t>=68.45 && t<75.92) line=CourtyardText.Get("Now the child walks the mountain road. Someone below still waits for him.","那孩子如今也走上了山路。山下还有人等他回来。");
            if(line!=null){
                float h=Mathf.Min(Screen.height,Screen.width*.5625f);
                float w=h*1.64f;
                var rect=new Rect((Screen.width-w)/2,Screen.height*.5f+h*.365f,w,h*.13f);
                var font=StoryUi.Text(Mathf.RoundToInt(h*(CourtyardText.Chinese?.035f:.031f)),true);
                var previous=GUI.color;
                GUI.color=Color.black;
                GUI.Label(new Rect(rect.x+2,rect.y+2,w,rect.height),line,font);
                GUI.color=previous;
                GUI.Label(rect,line,font);
            }
        }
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
