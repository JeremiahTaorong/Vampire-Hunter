using System.Collections;
using UnityEngine;

public static class CourtyardText
{
    static Font chineseFont;
    public static Font ChineseFont => chineseFont ? chineseFont : (chineseFont =
        Resources.Load<Font>("Fonts/NotoSansSC-Regular") ?? Font.CreateDynamicFontFromOSFont(new[] {"PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC"}, 28));
    public static bool Chinese => Room06Localization.Chinese;
    public static void ToggleLanguage() => Room06Localization.SetLanguage(!Chinese);
    public static string Get(string english, string chinese) => Chinese ? chinese : english;
    public static string Silver => Get("Three clean gouges in the limestone, spaced a hand's breadth apart. Only an Order silver blade bites stone like that without rolling its edge. Elias fought something inside this chapel.",
        "石灰岩上三道利落的刻痕，间距正好一掌宽。只有教团的银刃能咬进石面而不卷刃。Elias Voss 曾在这座礼拜堂里交过手。");
    public static string Runes => Get("Right beside the silver cuts, someone scored crooked sigils into the mortar and filled them with blood. Not dry enough to be old. Not hunter's work.",
        "紧挨着银痕的地方，有人在灰浆里刻出扭曲的纹路，还往槽里灌了血。血色未彻底发黑，绝不是旧年留下的——也不是猎人的手笔。");
    public static string Warning => Get("\"If you reach this place, do not trust everything you see.\" — Elias Voss",
        "“如果你走到了这里，别轻信眼前所见。”——Elias Voss");
    public static string Tally => Get("Three villagers stacked beside an empty handcart, still wearing their wool coats. A carved oak watch-token hangs from one cold wrist; twine-tied bone tags dangle from every belt.\n\nThe slate beside them reads: \"Three bodies. Tags kept. Ledger carried back to the Library.\"",
        "三名村民叠在空手推车旁，身上还穿着粗呢衣。一只僵冷的手腕上挂着村里的橡木巡夜牌；每人的腰带上都用麻绳拴着编号牌。\n\n石台上的登记板写着：“三具遗体。身份牌留存。总簿已送回图书馆。”");
    public static string TrailMark => Get("Beneath the lettering, a single blade-notch points east across the ravine toward the bridge.",
        "字迹下方另有一道短刃刻记，斜指东面跨过峡谷的石桥。");
    public static string EarlierConclusion => Get("Elias left his warning facing the inner keep. The trail leads into the library.",
        "Elias Voss 的警告面向内城。线索通往图书馆。");
    public static string Conclusion => Get("The dead were logged and the register carried into the Library. Elias's notch points across the same bridge. Whatever he is hiding from—or guarding—it waits inside.",
        "死者已被编录，总簿送进了图书馆；Elias Voss 的刻记也指着同一座桥。无论他在躲什么、又或者在守什么，答案都在里面。");
}


[DefaultExecutionOrder(-20)]
public sealed class CourtyardPresentation : MonoBehaviour
{
    enum Panel { None, Evidence, Runes, Tally, Warning, Complete }
    static CourtyardPresentation active;
    static int releasedFrame = -1;
    public static bool BlocksInput => DemoPauseMenu.BlocksInput || CinematicChapterReveal.BlocksInput ||
        (active && active.panel != Panel.None) || Time.frameCount <= releasedFrame;

    CourtyardChapter chapter;
    DemoMovement movement;
    CourtyardEffects effects;
    Panel panel;
    bool wrong, paused, taughtHoly;
    float savedTime, noticeUntil;
    string notice;
    GameObject cluePreviewRoot;
    Transform cluePreviewPivot;
    Camera cluePreviewCamera;
    RenderTexture cluePreviewTex;

    static string T(string english, string chinese) => CourtyardText.Get(english, chinese);
    bool InHall => chapter.libraryConnection && chapter.libraryConnection.ContainsHallPosition(transform.position);
    internal bool ShowsHud => panel == Panel.None && !InHall;

    public void Initialize(CourtyardChapter owner)
    {
        active = this;
        chapter = owner;
        movement = GetComponent<DemoMovement>();
        effects = gameObject.AddComponent<CourtyardEffects>();
        effects.Initialize(owner);
        if (!owner.StoryOnly && !movement.UsesChapterCombat) gameObject.AddComponent<CourtyardGuard>().Initialize(owner,effects);
        gameObject.AddComponent<PrologueHud>().UseCourtyardCopy(this);
        if (!chapter.State.courtyardIntroSeen)
        {
            bool playMontage = owner.libraryConnection && owner.libraryConnection.IsFormal &&
                !chapter.State.cleared && !RunStorage.ReducedMotion;
            CinematicChapterReveal.Begin(gameObject, "THE ABANDONED COURTYARD", "CHAPTER I", CompleteIntro,
                playMontage ? chapter : null);
        }
    }

    void CompleteIntro()
    {
        chapter.State.courtyardIntroSeen = true;
        chapter.Save();
    }

    internal string ObjectiveText
    {
        get
        {
            var state = chapter.State;
            if (!state.cleared) return T("Clear the courtyard", "清理庭院");
            if (!state.evidence) return T("Examine the marks inside the chapel", "查看礼拜堂内的痕迹");
            if (chapter.LibraryOpen) return T("Cross the east bridge into the library", "过东桥进入图书馆");
            if (chapter.UsesThreeClues && !state.tally) return T("Check the bodies under the west arcade", "查看西侧回廊下的遗体");
            if (!state.inscription) return T("Read the warning atop the mausoleum", "阅读陵墓顶层的警告");
            return T("Review the clues in Field Notes [J]", "按 J 在调查日志中核对线索");
        }
    }

    internal string ControlText
    {
        get
        {
            if (chapter.PlayerHealth.IsDead) return T("R  Retry checkpoint", "R  从检查点重试");
            if (chapter.StoryOnly) return T("WASD  Move     E  Interact     J  Field Notes     Esc  Pause",
                "WASD  移动     E  交互     J  调查日志     Esc  暂停");
            string keys = movement.MouseLookActive
                ? T("LMB Strike   Hold RMB Guard   Space Dodge   R Combo   F Sword   T Torch   MMB Lock   E Interact",
                    "左键 攻击   按住右键 格挡   空格 闪避   R 连招   F 拔收剑   T 火把   中键 锁定   E 交互")
                : T("Click or Tab to look     WASD  Move     E  Interact     T  Torch     J  Field Notes     Esc  Pause",
                    "点击或 Tab 转向     WASD  移动     E  交互     T  火把     J  调查日志     Esc  暂停");
            if (chapter.HolyWaterUnlocked)
                keys += T("     Q  Holy Water", "     Q  圣水") +
                    (chapter.HolyCooldown > 0 ? $"  {chapter.HolyCooldown:0.0} s" : "");
            if (chapter.SilverDashUnlocked)
                keys += T("     C  Silver Dash", "     C  银光冲刺") +
                    (chapter.SilverCooldown > 0 ? $"  {chapter.SilverCooldown:0.0} s" : "");
            return keys;
        }
    }

    readonly System.Collections.Generic.Dictionary<GUIStyle, GUIStyle> chineseStyleCache =
        new System.Collections.Generic.Dictionary<GUIStyle, GUIStyle>();

    internal GUIStyle TextStyle(GUIStyle style)
    {
        if (!CourtyardText.Chinese || !CourtyardText.ChineseFont || style == null) return style;
        if (!chineseStyleCache.TryGetValue(style, out var cached))
        {
            cached = new GUIStyle(style) { font = CourtyardText.ChineseFont };
            chineseStyleCache[style] = cached;
        }
        return cached;
    }

    void Update()
    {
        if (!chapter || CinematicChapterReveal.BlocksInput || InHall || FieldNotesJournal.IsOpen) return;
        if (Input.GetKeyDown(KeyCode.F8)) CourtyardText.ToggleLanguage();
        if (Input.GetKeyDown(KeyCode.F9))
        {
            RunStorage.LargeText = !RunStorage.LargeText;
            if (RunStorage.LargeText) Notify("Larger reading text", "已放大勘验文字和字幕", 2f);
            else Notify("Standard reading text", "已恢复标准勘验文字和字幕", 2f);
        }
        if (Input.GetKeyDown(KeyCode.F10))
        {
            RunStorage.ReducedMotion = !RunStorage.ReducedMotion;
            if (RunStorage.ReducedMotion) Notify("Reduced chapter camera motion", "已减少章节入场镜头移动", 2f);
            else Notify("Full chapter camera motion", "已恢复章节入场镜头移动", 2f);
        }
        if (!taughtHoly && chapter.CombatActive && chapter.thrall && !chapter.thrall.IsAlive && chapter.beast.IsAlive)
        {
            taughtHoly = true;
            Notify("Wait out its crouch and dodge, or break the pounce with Holy Water [Q].",
                "看准血兽伏身扑击闪避，或用圣水 [Q] 打断。", 8f);
        }
        if (panel == Panel.Warning && !chapter.UsesThreeClues && !chapter.State.courtyardConclusion)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) Resolve(true);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) Resolve(false);
        }
        else if (panel != Panel.None && panel != Panel.Complete && Next()) ContinueReading();
        if (paused && Input.GetKeyDown(KeyCode.Escape)) Close();
        if (panel != Panel.None && cluePreviewPivot && Input.GetMouseButton(0) && StoryUi.IsMouseInInspectionViewport())
        {
            cluePreviewPivot.Rotate(Vector3.up, -Input.GetAxisRaw("Mouse X") * 5f, Space.World);
            cluePreviewPivot.Rotate(Vector3.right, Input.GetAxisRaw("Mouse Y") * 3f, Space.World);
            if (cluePreviewCamera) cluePreviewCamera.Render();
        }
    }

    static bool Next() => Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) ||
        Input.GetKeyDown(KeyCode.KeypadEnter);

    internal void ContinueReading()
    {
        if (panel == Panel.Evidence) Open(Panel.Runes);
        else Close();
    }

    void Open(Panel next)
    {
        FieldNotesJournal.Ensure().Close();
        movement.TakeManualControl();
        if (!paused)
        {
            savedTime = Time.timeScale;
            paused = true;
            Time.timeScale = 0;
        }
        panel = next;
        PrepareCluePreview(next);
    }

    void Close()
    {
        if (paused) Time.timeScale = savedTime;
        paused = false;
        panel = Panel.None;
        releasedFrame = Time.frameCount;
        ReleaseCluePreview();
    }

    void PrepareCluePreview(Panel targetPanel)
    {
        ReleaseCluePreview();
        string sourceName = targetPanel switch
        {
            Panel.Evidence => "Silver cuts and chapel runes",
            Panel.Runes => "Silver cuts and chapel runes",
            Panel.Tally => "Register tally",
            Panel.Warning => "Elias's warning stone and east trail mark",
            _ => null
        };
        if (string.IsNullOrEmpty(sourceName)) return;
        var source = GameObject.Find(sourceName);
        if (!source) return;
        var renderers = source.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        cluePreviewRoot = new GameObject("Courtyard clue preview (temporary)");
        cluePreviewRoot.transform.position = new Vector3(1200f, 1200f, 1200f);
        cluePreviewPivot = new GameObject("Clue rotation pivot").transform;
        cluePreviewPivot.SetParent(cluePreviewRoot.transform, false);

        var clone = Instantiate(source, cluePreviewPivot);
        clone.name = "Clue specimen";
        clone.transform.localPosition = Vector3.zero;
        clone.transform.rotation = targetPanel == Panel.Tally ? Quaternion.Euler(13f, -15f, -5f) :
            targetPanel == Panel.Runes ? Quaternion.Euler(6f, -17f, -3f) : Quaternion.Euler(9f, 14f, 0f);
        clone.transform.localScale = source.transform.lossyScale;
        foreach (var m in clone.GetComponentsInChildren<MonoBehaviour>(true)) m.enabled = false;
        foreach (var c in clone.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var l in clone.GetComponentsInChildren<Light>(true)) l.enabled = false;
        const int PreviewLayer = 30;
        foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PreviewLayer;

        var cloneRenderers = clone.GetComponentsInChildren<Renderer>();
        if (cloneRenderers.Length == 0) { ReleaseCluePreview(); return; }
        Bounds b = cloneRenderers[0].bounds;
        foreach (var r in cloneRenderers) b.Encapsulate(r.bounds);
        clone.transform.position += cluePreviewPivot.position - b.center;

        var camGo = new GameObject("Clue preview camera", typeof(Camera));
        camGo.transform.SetParent(cluePreviewRoot.transform, false);
        cluePreviewCamera = camGo.GetComponent<Camera>();
        cluePreviewCamera.orthographic = true;
        cluePreviewCamera.orthographicSize = Mathf.Max(0.25f, Mathf.Max(b.size.y, b.size.x) * 0.65f);
        cluePreviewCamera.nearClipPlane = 0.01f;
        cluePreviewCamera.farClipPlane = 20f;
        cluePreviewCamera.transform.position = cluePreviewPivot.position + Vector3.back * 4f;
        cluePreviewCamera.transform.LookAt(cluePreviewPivot);
        cluePreviewCamera.clearFlags = CameraClearFlags.SolidColor;
        cluePreviewCamera.backgroundColor = Color.clear;
        cluePreviewCamera.cullingMask = 1 << PreviewLayer;
        cluePreviewCamera.allowHDR = false;

        cluePreviewTex = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32) { name = "Courtyard clue preview" };
        cluePreviewCamera.targetTexture = cluePreviewTex;

        AddPreviewLight("Key", new Vector3(28f, -25f, 0f), 1.5f, new Color(1f, 0.88f, 0.73f), PreviewLayer);
        AddPreviewLight("Fill", new Vector3(-20f, 145f, 0f), 0.75f, new Color(0.65f, 0.77f, 1f), PreviewLayer);
        cluePreviewCamera.Render();
    }

    void AddPreviewLight(string label, Vector3 rotation, float intensity, Color color, int layer)
    {
        var go = new GameObject(label, typeof(Light));
        go.transform.SetParent(cluePreviewRoot.transform, false);
        go.transform.rotation = Quaternion.Euler(rotation);
        var light = go.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.cullingMask = 1 << layer;
        light.shadows = LightShadows.None;
    }

    void ReleaseCluePreview()
    {
        if (cluePreviewCamera) cluePreviewCamera.targetTexture = null;
        if (cluePreviewRoot) { cluePreviewRoot.SetActive(false); Destroy(cluePreviewRoot); }
        if (cluePreviewTex) { cluePreviewTex.Release(); Destroy(cluePreviewTex); }
        cluePreviewRoot = null;
        cluePreviewPivot = null;
        cluePreviewCamera = null;
        cluePreviewTex = null;
    }

    void OnDestroy()
    {
        if (active != this) return;
        Close();
        active = null;
    }

    public void ReadEvidence()
    {
        var journal = FieldNotesJournal.Ensure();
        journal.Record("room01.silver");
        journal.Record("room01.runes");
        Open(Panel.Evidence);
    }

    public void ReadTally() => Open(Panel.Tally);

    public void ReadWarning()
    {
        FieldNotesJournal.Ensure().Record("room01.warning");
        wrong = false;
        Open(Panel.Warning);
    }

    public void DismissReading()
    {
        if (paused) Close();
    }

    public bool Resolve(bool followTrail)
    {
        if (chapter.UsesThreeClues || panel != Panel.Warning || !chapter.State.inscription || !chapter.State.evidence) return false;
        wrong = !followTrail;
        if (!followTrail) return false;
        chapter.ConfirmInvestigation();
        return true;
    }

    public IEnumerator Complete()
    {
        Close();
        panel = Panel.Complete;
        for (float elapsed = 0; elapsed < 4f && panel == Panel.Complete; elapsed += Time.unscaledDeltaTime)
        {
            if (elapsed > 1f && Next()) break;
            yield return null;
        }
        if (panel == Panel.Complete) Close();
    }

    public void HolyImpact(Vector3 point) => effects.HolyImpact(point);

    public void Notify(string english, string chinese, float seconds = 4)
    {
        notice = T(english, chinese);
        noticeUntil = Time.unscaledTime + seconds;
    }

    internal string InteractionLabel(CourtyardInteraction.Kind kind)
    {
        switch (kind)
        {
            case CourtyardInteraction.Kind.Checkpoint: return T("Mark checkpoint", "标记检查点");
            case CourtyardInteraction.Kind.Evidence: return T("Examine cuts and sigils", "查看划痕与刻纹");
            case CourtyardInteraction.Kind.Tally: return T("Inspect bodies and tally", "查看遗体与登记牌");
            case CourtyardInteraction.Kind.Inscription: return T("Read the stone warning", "阅读石碑警告");
            case CourtyardInteraction.Kind.LibraryDoor:
                if (!chapter.LibraryOpen) return T("Try the library doors", "查看图书馆大门");
                return T("Open the library doors", "推开图书馆大门");
            case CourtyardInteraction.Kind.ReturnDoor: return T("Return to the ridge road", "返回山脊林路");
            case CourtyardInteraction.Kind.CureFragment: return T("Take cure fragment", "拾取解药碎片");
            case CourtyardInteraction.Kind.PurificationRelic: return T("Take consecrated ash", "拾取洁净圣灰");
            default: return T("Interact", "互动");
        }
    }

    void OnGUI()
    {
        if (DemoGameplayGate.Traveling || !chapter || CinematicChapterReveal.IsPlaying || InHall || FieldNotesJournal.IsOpen || DemoPauseMenu.IsOpen) return;
        var matrix = GUI.matrix;
        int depth = GUI.depth;
        float scale = Screen.width / 2048f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -20;
        if (panel != Panel.None) DrawReading();
        else if (!chapter.CombatActive && !chapter.PlayerHealth.IsDead)
        {
            if (chapter.Interactions != null)
            {
                Font markerFont = CourtyardText.Chinese ? CourtyardText.ChineseFont : null;
                foreach (var item in chapter.Interactions)
                {
                    if (!item || !item.isActiveAndEnabled) continue;
                    if (item.kind == CourtyardInteraction.Kind.Checkpoint || item.kind == CourtyardInteraction.Kind.ReturnDoor) continue;
                    if (chapter.IsInteractionCompleted(item.kind)) continue;

                    float dist = Vector3.Distance(chapter.transform.position, item.transform.position);
                    if (dist > 22f) continue;
                    StoryUi.DrawWorldDiamondMarker(movement.viewCamera, item.transform.position, markerFont);
                }
            }
            if (chapter.Nearby && !chapter.IsInteractionCompleted(chapter.Nearby.kind))
            {
                var kind = chapter.Nearby.kind;
                string label = kind == CourtyardInteraction.Kind.LibraryDoor && chapter.LibraryOpen &&
                    chapter.libraryConnection && chapter.libraryConnection.IsContinuous && !chapter.RequiresLibraryDoorInteraction
                    ? T("Walk into the library", "走进图书馆")
                    : "[ E ]  " + InteractionLabel(kind);
                bool relic = kind == CourtyardInteraction.Kind.CureFragment || kind == CourtyardInteraction.Kind.PurificationRelic;
                StoryUi.InteractionPrompt(movement.viewCamera, chapter.Nearby.transform.position + Vector3.up * (relic ? 1.05f : .6f), label,
                    relic ? 350f : 290f, CourtyardText.Chinese ? CourtyardText.ChineseFont : null);
            }
        }
        if (panel == Panel.None && Time.unscaledTime < noticeUntil)
            GUI.Label(new Rect(324, Screen.height / scale - 138, 1400, 78), notice, StoryUi.Text(RunStorage.LargeText ? 28 : 24, true));
        GUI.matrix = matrix;
        GUI.depth = depth;
    }

    void DrawReading()
    {
        string title, body, noteLabel = null, noteText = null, primaryLabel;
        string eyebrow = T("FIELD INSPECTION · CHAPTER I COURTYARD", "现场勘验 · 第一章 庭院");
        string badge = T("Recorded in Notes [J]", "已收录至调查日志 [J]");
        string choice1 = null, choice2 = null;

        switch (panel)
        {
            case Panel.Evidence:
                title = T("Silver Cuts", "银刃划痕");
                body = CourtyardText.Silver;
                noteLabel = T("Clue Link", "线索关联");
                noteText = T("Beside the silver cuts, crooked blood-filled grooves score the mortar—inspect the stained runes next.",
                    "紧挨着银痕的灰浆里刻着扭曲纹路，下一步将查看暗红刻纹。");
                primaryLabel = T("[ E ]  Next · Stained Grooves", "[ E ]  下一条 · 暗红刻纹");
                break;
            case Panel.Runes:
                title = T("Stained Grooves", "暗红刻纹");
                body = CourtyardText.Runes;
                noteLabel = T("Inspection Note", "勘验结论");
                noteText = T("Order silver steel and fresh blood-sigils inside the chapel point toward a struggle here.",
                    "礼拜堂内同时存在教团银刃与未干血纹，证明此处曾爆发冲突。");
                primaryLabel = T("[ E ]  Finish", "[ E ]  完成勘验");
                break;
            case Panel.Tally:
                title = T("Numbered Dead", "编号遗体");
                string[] tallyParts = CourtyardText.Tally.Split(new[] { "\n\n" }, System.StringSplitOptions.None);
                body = tallyParts[0];
                noteLabel = T("Slate Record", "登记板记录");
                noteText = tallyParts.Length > 1 ? tallyParts[1] : null;
                primaryLabel = T("[ E ]  Record", "[ E ]  收入记录");
                break;
            case Panel.Warning:
                title = T("Elias Voss's Warning", "Elias Voss 的警告");
                body = CourtyardText.Warning;
                noteLabel = T("Trail Deduction", "线索推演");
                noteText = chapter.UsesThreeClues ? CourtyardText.TrailMark :
                    chapter.State.courtyardConclusion ? CourtyardText.EarlierConclusion : wrong ?
                    T("He carved the warning facing inward. Look to the library.", "他把警告刻在朝向内城的一侧。答案在图书馆。") :
                    T("The bridge to the library lies ahead. Or did Elias double back?", "图书馆就在东桥那头。还是说 Elias Voss 已经折返？");
                if (!chapter.UsesThreeClues && !chapter.State.courtyardConclusion)
                {
                    choice1 = T("[ 1 ]  Cross toward the library", "[ 1 ]  过桥前往图书馆");
                    choice2 = T("[ 2 ]  Return to the west gate", "[ 2 ]  返回西门");
                    primaryLabel = null;
                }
                else
                {
                    primaryLabel = T("[ E ]  Continue", "[ E ]  继续");
                }
                break;
            default:
                eyebrow = T("INVESTIGATION COMPLETE · CHAPTER I", "调查完成 · 第一章 庭院");
                title = T("The Trail Crosses the Bridge", "线索指向东桥");
                body = chapter.StoryOnly ? T("Three signs pieced together. Next, the Library Hall.", "三处线索已核对。下一站，藏书大厅。") :
                    T("The courtyard is clear and all three traces are recorded. Next, the Library Hall.",
                        "庭院威胁已清除，三处线索已记录。下一站，藏书大厅。");
                primaryLabel = T("[ E ]  Continue", "[ E ]  继续");
                break;
        }

        var res = StoryUi.DrawInspectionModal(
            null,
            cluePreviewTex,
            eyebrow,
            badge,
            title,
            body,
            noteLabel,
            noteText,
            primaryLabel,
            T("[ Esc ]  Return", "[ Esc ]  返回调查"),
            choice1,
            choice2,
            cluePreviewTex != null
        );

        if (res.Choice1Clicked) Resolve(true);
        else if (res.Choice2Clicked) Resolve(false);
        else if (res.PrimaryClicked) ContinueReading();
        else if (res.SecondaryClicked || res.ClosedClicked) Close();
    }
}
