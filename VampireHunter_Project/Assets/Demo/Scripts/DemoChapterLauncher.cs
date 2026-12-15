using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public sealed class DemoChapterLauncher : MonoBehaviour
{
    public const string GameTitleChinese = "长夜无赦";
    public const string GameTitleEnglish = "The Unshriven Night";
    public const string SceneName = "DemoChapterMenu";
    public const string ScenePath = "Assets/Demo/Scenes/" + SceneName + ".unity";
    public static bool IsOpen { get; private set; }
    static bool shown, replay;
    internal static void RestartStory()
    {
        if(replay)return;
        replay=true; shown=false;Time.timeScale=1;AudioListener.pause=false;
        SceneManager.LoadSceneAsync(SceneName);
    }
    bool open, firstRepaint;
    bool hasSavedRun;
    string unavailable;
    GUIStyle label, caption;
    Texture2D titleArt, landscape;
    AudioSource theme;
    bool still;
    string loadingTitle;
    float openedAt;

    static readonly int[] Chapters = { 1, 2, 4, 5, 6, 8 };
    static readonly string[] English = { "Courtyard", "Library Hall", "Crypt Entrance", "Blood Ritual Hall", "Ruined Chapel", "Throne Room" };
    static readonly string[] Chinese = { "庭院", "藏书大厅", "墓穴入口", "血祭大厅", "破败礼拜堂", "王座厅" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        shown = false;
        IsOpen = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool boot = scene.name == SceneName;
        if (shown || (Application.isBatchMode && !SceneViewEvidence.BatchPlayer) ||
            (!boot && scene.name != CourtyardRegionLink.OrbitPrologueScene)) return;
        shown = true;
        if (boot)
        {
            var camera = new GameObject("Menu camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.010f, .010f, .017f);
            camera.cullingMask = 0;
            camera.gameObject.AddComponent<AudioListener>();
        }
        var launcher = new GameObject("Demo chapter launcher").AddComponent<DemoChapterLauncher>();
        if (RunStorage.Isolated && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vh-seed-checkpoint") >= 0)
        {
            CourtyardSave.Slot = CourtyardSave.NewRunSlot();
            new CourtyardSave { prologueComplete=true, resumeChapter=1, hp=79 }.Write();
            CourtyardSave.RememberRun();
            CourtyardSave.Slot = CourtyardSave.NewRunSlot();
        }
        launcher.Open();
        if(boot && replay){ replay=false;launcher.BeginNewPlaythrough();return; }
        DemoChapterStartupProbe.AttachIfRequested(launcher);
        ChapterPathPerfProbe.AttachIfRequested();
    }

    internal void Open()
    {
        open = IsOpen = true;
        if (gameObject.scene.name != SceneName)
        {
            Time.timeScale = 0;
            AudioListener.pause = true;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        hasSavedRun = CourtyardSave.TryReadLatestRun(out _, out _);
        still = RunStorage.ReducedMotion;
        openedAt = Time.unscaledTime;
        landscape = Resources.Load<Texture2D>("Title/Moonpass");
        if (!theme && gameObject.scene.name == SceneName)
        {
            theme = gameObject.AddComponent<AudioSource>();
            theme.clip = Resources.Load<AudioClip>("Score/Lanterns");
            theme.loop = true;
            theme.volume = 0;
            theme.Play();
        }
        if(!titleArt)titleArt=Portrait(0);
        page=focus=0;
        if(!shade){
            gleam=new Texture2D(384,64,TextureFormat.RGBAHalf,false,true);
            gleam.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<64;y++)for(int x=0;x<384;x++){
                float u=Mathf.Abs(x-192)/192f,v=Mathf.Abs(y-31.5f)/31.5f;
                float edge=Mathf.Abs(v-.81f);
                float line=Mathf.Exp(-edge*43)*1.4f+Mathf.Exp(-edge*8)*.22f;
                float a=Mathf.Clamp01((line+.085f)*(1-u*u)*Mathf.Exp(-u*u*3));
                gleam.SetPixel(x,y,new Color(1,.59f,.20f,a));
            }
            gleam.Apply(false,true);
            shade=new Texture2D(256,160,TextureFormat.RGBAHalf,false,true);
            shade.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<160;y++)for(int x=0;x<256;x++){
                float edge=Mathf.Max(Mathf.Abs(x-128)/128f,Mathf.Abs(y-80)/80f);
                float a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,edge));
                shade.SetPixel(x,y,new Color(.0026f,.0035f,.0047f,a));
            }
            shade.Apply(false,true);
        }
    }

    void Close()
    {
        if (!open) return;
        IsOpen = open = false;
        if (theme) theme.Stop();
        Time.timeScale = 1;
        AudioListener.pause = false;
        DemoGameplayGate.DrainInput();
    }

    bool audioChanged;
    void OnEnable() => AudioSettings.OnAudioConfigurationChanged += ResetOutput;
    void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= ResetOutput;
    void ResetOutput(bool deviceChanged) => audioChanged = true;
    void OnDestroy() { Close(); if(shade)Destroy(shade); if(gleam)Destroy(gleam); if(titleArt)Destroy(titleArt);foreach(var t in art)if(t)Destroy(t); }

    internal bool Choose(int chapter)
    {
        if (chapter == 0 && gameObject.scene.name != SceneName)
        {
            Close();
            return true;
        }
        bool started;
        if (chapter == 0) started = DemoChapterRun.StartPrologue();
        else if (chapter < 0) started = DemoChapterRun.Continue();
        else started = DemoChapterRun.StartTest(chapter);
        if (started)
        {
            int index = System.Array.IndexOf(Chapters,chapter);
            loadingTitle = index >= 0 ? T(English[index],Chinese[index]) :
                chapter == 0 ? T("Prologue","序章") : T("Continue playthrough","继续正式进度");
            Close();
        }
        else unavailable = T("This chapter could not be opened.", "无法打开这一章节。");
        return started;
    }

    void Update()
    {
        if (!open) return;
        if (TryGetComponent<WorldHistoryOpening>(out _)) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { if(page!=0)Show(0); else Application.Quit(); return; }
        if (audioChanged && theme)
        {
            audioChanged = false;
            if (!theme.isPlaying) theme.Play();
        }
        if (theme) theme.volume = .52f * Mathf.SmoothStep(0, 1, (Time.unscaledTime - openedAt) / 2);
        int count=Count;
        int step=Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.LeftArrow)?-1:
                 Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.RightArrow)?1:0;
        focus=(focus+step+count)%count;
        if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){Activate(focus);return;}
        foreach (int chapter in Chapters)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + chapter)) ||
                Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0 + chapter)))
            {
                Choose(chapter);
                return;
            }
        }
    }

    internal void BeginNewPlaythrough()
    {
        if (theme) theme.Stop();
        if (gameObject.scene.name == SceneName && WorldHistoryOpening.TryPlay(gameObject, () => Choose(0)))
            return;
        Choose(0);
    }

    void OnGUI()
    {
        if (!open && loadingTitle != null && DemoChapterRun.PendingScene != null)
        {
            DrawLoading(DemoChapterRun.PendingScene.progress);
            return;
        }
        if (!open || TryGetComponent<WorldHistoryOpening>(out var opening) && opening.IsActive) return;
        label ??= MakeLabel(23);
        caption ??= MakeLabel(17);

        var matrix = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -1000;
        float w=Screen.width,h=Screen.height;
        float fit=Mathf.Min(w/1672f,h/941f);
        var canvas=new Rect((w-1672*fit)/2,(h-941*fit)/2,1672*fit,941*fit);
        StoryUi.Fill(new Rect(0,0,w,h),Color.black);
        GUI.matrix=matrix*Matrix4x4.TRS(canvas.position,Quaternion.identity,Vector3.one*fit);
        if(titleArt)GUI.DrawTexture(new Rect(0,0,1672,941),titleArt);
        // Shield the printed options in the supplied artwork from the live menu.
        GUI.DrawTexture(new Rect(-45,361,800,553),shade);
        if(page==1)Cards();
        else Menu();
        if(!string.IsNullOrEmpty(unavailable))Ink(new Rect(0,870,716,42),unavailable,19,true);
        previousPointer=Event.current.mousePosition;
        GUI.matrix = matrix;
        GUI.depth = depth;
        if (!firstRepaint && Event.current.type == EventType.Repaint)
        {
            firstRepaint = true;
            Debug.Log("DEMO LAUNCHER READY");
        }
    }

    // The macOS player composites IMGUI after the linear scene pass.
    // Use the same linear half-float input as the journal and retain shadow detail.
    Texture2D Portrait(int id){
        var source=Resources.Load<Texture2D>("Title/Gate"+id);
        if(!source || !source.isReadable)return source;
        var raw=source.GetPixels32();
        var pixels=new Color[raw.Length];
        var lut=new float[256];
        for(int i=0;i<256;i++)lut[i]=Mathf.GammaToLinearSpace(i/255f);
        for(int i=0;i<raw.Length;i++){
            var p=raw[i];
            pixels[i]=new Color(lut[p.r],lut[p.g],lut[p.b],p.a/255f);
        }
        var display=new Texture2D(source.width,source.height,TextureFormat.RGBAHalf,false,true);
        display.wrapMode=TextureWrapMode.Clamp;
        display.SetPixels(pixels);display.Apply(false,true);
        Resources.UnloadAsset(source);
        return display;
    }
    Texture2D shade,gleam;
    readonly Texture2D[] art=new Texture2D[7];
    int page,focus;
    Vector2 previousPointer;
    int Count=>page==1?8:page==2?5:page==3?1:hasSavedRun?6:5;
    internal void Show(int n){page=n;focus=0;unavailable=null;}
    internal void Activate(int i){
        if(page==1){if(i==7)Show(0);else Choose(i==0?0:Chapters[i-1]);return;}
        if(page==2){
            if(i==0){CourtyardText.ToggleLanguage();label=caption=null;}
            if(i==1)DemoAudioControl.ToggleMute();
            if(i==2)RunStorage.LargeText=!RunStorage.LargeText;
            if(i==3)RunStorage.ReducedMotion=still=!still;
            if(i==4)Show(0);
            return;
        }
        if(page==3){Show(0);return;}
        switch(i+(hasSavedRun?0:1)){
            case 0: Choose(-1); break;
            case 1: BeginNewPlaythrough();break;
            case 2:Show(1);break;
            case 3:Show(2);break;
            case 4:Show(3);break;
            case 5:Application.Quit();break;
        }
    }
    void Ink(Rect r,string s,int size,bool gold=false){
        var style=StoryUi.Text(size,true,gold);
        style.alignment=TextAnchor.MiddleCenter;
        style.wordWrap=false;
        style.normal.textColor=gold?new Color(1,.875f,.65f):new Color(.84f,.826f,.8f);
        GUI.Label(r,s,style);
    }
    bool Hot(Rect r,int i){
        if(r.Contains(Event.current.mousePosition)&&previousPointer!=Event.current.mousePosition)focus=i;
        return focus==i;
    }
    void Row(int i,Rect r,string s){
        bool hot=Hot(r,i);
        if(hot){
            GUI.DrawTexture(new Rect(r.x-12,r.y-5,r.width+24,r.height+10),gleam);
            Ink(new Rect(r.x-3,r.y,40,r.height),"◇",22,true);
            Ink(new Rect(r.xMax-37,r.y,40,r.height),"◇",22,true);
        }
        Ink(r,s,hot?28:25,hot);
        if(GUI.Button(r,GUIContent.none,GUIStyle.none))Activate(i);
    }
    void Menu(){
        string back=T("BACK","返 回");
        if(page==3){
            Ink(new Rect(0,468,714,54),T("CREDITS","制作名单"),29,true);
            Ink(new Rect(0,541,714,45),"The Unshriven Night   /   Unity",22);
            Ink(new Rect(0,596,714,45),T("Music and assets","音乐与美术素材"),22,true);
            Ink(new Rect(0,648,714,45),"Kevin MacLeod   ·   Poly Haven   ·   Noto",21);
            Row(0,new Rect(147,753,420,54),back);return;
        }
        string[] list=page==2?new[]{
            T("Language   ·   English","语言   ·   简体中文"),
            AudioListener.volume>.5f?T("Sound   ·   On","声音   ·   开启"):T("Sound   ·   Off","声音   ·   关闭"),
            RunStorage.LargeText?T("Large text","大字阅读"):T("Standard text","标准字号"),
            still?T("Reduced motion","减少运镜"):T("Full motion","标准运镜"),back}:
            new[]{T("C O N T I N U E","继 续 游 戏"),T("N E W   G A M E","新 游 戏"),T("CHAPTER  SELECT","章 节 选 择"),T("S E T T I N G S","设 置"),T("C R E D I T S","制 作 名 单"),T("Q U I T   G A M E","退 出 游 戏")};
        int count=Count,offset=list.Length-count;
        for(int i=0;i<count;i++)Row(i,new Rect(147,(count==6?436:456)+i*(count==6?65:69),420,54),list[i+offset]);
    }
    void Cards(){
        StoryUi.Fill(new Rect(0,0,1672,941),new Color(.002f,.003f,.006f,.97f));
        Ink(new Rect(0,53,1672,70),T("C H A P T E R   S E L E C T","章  节  选  择"),37,true);
        StoryUi.GoldLine(new Rect(485,143,702,4));
        string[] numerals={"PROLOGUE","I","II","III","IV","V","FINALE"};
        for(int i=0;i<7;i++){
            if(!art[i])art[i]=Portrait(i+1);
            var r=new Rect(61+i*223,204,212,514);
            bool on=Hot(r,i);
            if(on)r.y-=14;
            StoryUi.Fill(r,on?new Color(.79f,.63f,.37f):new Color(.23f,.21f,.18f));
            StoryUi.Fill(new Rect(r.x+2,r.y+2,208,510),new Color(.04f,.044f,.06f));
            var old=GUI.color;
            GUI.color=on?Color.white:new Color(.79f,.79f,.79f);
            if(art[i])GUI.DrawTexture(new Rect(r.x+4,r.y+4,204,414),art[i],ScaleMode.ScaleAndCrop);
            GUI.color=old;
            Ink(new Rect(r.x,r.y+427,212,30),T(numerals[i],i==0?"序章":i==6?"终章":numerals[i]),17,true);
            Ink(new Rect(r.x,r.y+457,212,44),i==0?T("The Missing","边境失踪案"):T(English[i-1],Chinese[i-1]),20,on);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none))Activate(i);
        }
        Ink(new Rect(0,750,1672,45),T("Prologue starts a new story. Other chapters use separate saves.","序章开启新旅程，其余章节使用独立存档。"),20);
        Row(7,new Rect(656,824,360,56),T("BACK","返 回"));
    }

    void DrawLoading(float progress)
    {
        var screen = new Rect(0,0,Screen.width,Screen.height);
        if (landscape) GUI.DrawTexture(screen,landscape,ScaleMode.ScaleAndCrop,false);
        StoryUi.Fill(screen,new Color(.008f,.009f,.018f,.54f));
        var previous = GUI.matrix;
        float scale = Mathf.Min(Screen.width/1440f,Screen.height/810f);
        GUI.matrix = previous * Matrix4x4.TRS(new Vector3(Screen.width*.72f,Screen.height*.78f,0),
            Quaternion.identity,Vector3.one*scale);
        label ??= MakeLabel(23);
        caption ??= MakeLabel(17);
        StoryUi.Fill(new Rect(-268,-74,536,132),new Color(.017f,.015f,.029f,.82f));
        GUI.Label(new Rect(-242,-58,484,36),loadingTitle,label);
        GUI.Label(new Rect(-242,-16,484,28),T("Loading…","正在载入……"),caption);
        StoryUi.Fill(new Rect(-218,28,436,2),new Color(.25f,.23f,.25f));
        StoryUi.Fill(new Rect(-218,28,436*Mathf.Clamp01(progress/.9f),2),new Color(.92f,.71f,.54f));
        GUI.matrix = previous;
    }

    static GUIStyle MakeLabel(int size)
    {
        var style = StoryUi.Text(size, true);
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = new Color(.89f, .88f, .94f);
        if (CourtyardText.Chinese) style.font = CourtyardText.ChineseFont;
        return style;
    }

    static string T(string english, string chinese) => CourtyardText.Get(english, chinese);
}
