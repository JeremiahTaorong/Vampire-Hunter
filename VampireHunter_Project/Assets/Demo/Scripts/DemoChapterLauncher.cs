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
    static bool shown;
    bool open, firstRepaint;
    bool hasSavedRun;
    string unavailable;
    GUIStyle heading, label, caption;
    Texture2D titleArt;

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
        if (shown || Application.isBatchMode ||
            (!boot && scene.name != CourtyardRegionLink.OrbitPrologueScene)) return;
        shown = true;
        if (boot)
        {
            var camera = new GameObject("Menu camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.010f, .010f, .017f);
            camera.cullingMask = 0;
        }
        var launcher = new GameObject("Demo chapter launcher").AddComponent<DemoChapterLauncher>();
        launcher.Open();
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
        titleArt = Resources.Load<Texture2D>("Title/UnshrivenNight");
    }

    void Close()
    {
        if (!open) return;
        IsOpen = open = false;
        Time.timeScale = 1;
        AudioListener.pause = false;
        DemoGameplayGate.DrainInput();
    }

    void OnDestroy() => Close();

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
        if (started) Close();
        else unavailable = T("This chapter could not be opened.", "无法打开这一章节。");
        return started;
    }

    void Update()
    {
        if (!open) return;
        if (TryGetComponent<WorldHistoryOpening>(out _)) return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { BeginNewPlaythrough(); return; }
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

    void BeginNewPlaythrough()
    {
        if (gameObject.scene.name == SceneName && WorldHistoryOpening.TryPlay(gameObject, () => Choose(0)))
            return;
        Choose(0);
    }

    void OnGUI()
    {
        if (!open || TryGetComponent<WorldHistoryOpening>(out var opening) && opening.IsActive) return;
        label ??= MakeLabel(23);
        caption ??= MakeLabel(17);

        var matrix = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -1000;
        StoryUi.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.010f, .010f, .017f, .94f));
        float scale = Mathf.Min(1.45f, Screen.width / 830f, Screen.height / 667f);
        GUI.matrix = matrix * Matrix4x4.TRS(new Vector3((Screen.width - 780 * scale) * .5f,
            (Screen.height - 620 * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
        StoryUi.Fill(new Rect(0, 0, 780, 620), new Color(.22f, .16f, .21f));
        StoryUi.Fill(new Rect(1, 1, 778, 618), new Color(.025f, .023f, .037f));
        Rect titleRect = new Rect(49, 18, 682, 181);
        if (titleArt)
            GUI.DrawTexture(titleRect, titleArt, ScaleMode.ScaleToFit, true);
        else
        {
            heading ??= MakeLabel(60);
            GUI.Label(titleRect, T(GameTitleEnglish, GameTitleChinese), heading);
        }

        if (DrawButton(new Rect(44, 222, 338, 52), T("New playthrough", "开始新游戏"), true)) BeginNewPlaythrough();
        if (hasSavedRun && DrawButton(new Rect(398, 222, 338, 52), T("Continue playthrough", "继续正式进度"), false)) Choose(-1);
        GUI.Label(new Rect(44, 289, 692, 35), T("CHAPTER TESTS", "章节试玩"), label);

        for (int i = 0; i < Chapters.Length; i++)
        {
            var rect = new Rect(44 + 354 * (i % 2), 333 + 66 * (i / 2), 338, 52);
            if (DrawButton(rect, Chapters[i].ToString("00") + "  " + T(English[i], Chinese[i]), false))
                Choose(Chapters[i]);
        }
        GUI.Label(new Rect(44, 542, 692, 43), unavailable ??
            T("Chapter tests use separate saves.  •  Press Enter to start a new game.", "章节试玩使用独立存档。按回车开始新游戏。"), caption);

        GUI.matrix = matrix;
        GUI.depth = depth;
        if (!firstRepaint && Event.current.type == EventType.Repaint)
        {
            firstRepaint = true;
            Debug.Log("DEMO LAUNCHER READY");
        }
    }

    bool DrawButton(Rect rect, string title, bool primary)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        StoryUi.Fill(rect, hover || primary ? new Color(.61f, .29f, .37f) : new Color(.29f, .27f, .35f));
        StoryUi.Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
            hover ? new Color(.27f, .10f, .16f) : primary ? new Color(.16f, .055f, .09f) : new Color(.061f, .052f, .078f));
        GUI.Label(rect, title, label);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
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
