using UnityEngine;

public sealed partial class FieldNotesJournal
{
    static string Mission => CourtyardText.Get("Three border hamlets went silent. Elias Voss rode up this ridge in autumn—and never wrote back.", "三个边境村落接连失踪，寂静无声。Elias Voss 秋天曾骑马上这道山脊——自那以后再无音讯。");
    static string Trail => CourtyardText.Get("Clean-severed forearm in the wheel-rut; deep drag marks lead east into the pines.", "车辙里留着一截利落齐断的前臂；深重的拖拽痕迹向东延伸进松林。");
    static string Cross => CourtyardText.Get("Elias's Chapter silver, catch-ring wrenched open in the mud beside the blood.", "Elias Voss 的教团银质十字章，扣环被硬生生扯开，落在血迹旁的泥地里。");
    static string Witness => CourtyardText.Get("A survivor saw a cloaked hunter pass the beasts untouched as a body was hauled east.", "一名幸存者看见披着斗篷的猎人安然穿过怪物群，而一具尸体正被拖向东方。");

    // ===================== LEFT VERSO PAGE =====================
    void DrawLeftVersoPage()
    {
        float x = LeftPageRect.x + 42f;
        float w = LeftPageRect.width - 84f;
        float y = LeftPageRect.y + 34f;

        // Folio running header
        GUI.Label(new Rect(x, y, w * .65f, 22),
            CourtyardText.Get("CODEX · ELIAS VOSS", "猎人手札 · Elias Voss"),
            StampInk(11, InkFaded, TextAnchor.UpperLeft));
        GUI.Label(new Rect(x + w * .65f, y, w * .35f, 22),
            FolioRomanNumber(),
            ScriptInk(14, InkFaded, TextAnchor.UpperRight));
        y += 24f;
        StoryUi.Fill(new Rect(x, y, w, 1.2f), new Color(.35f, .24f, .14f, .55f));
        y += 16f;

        if (IsPrologueActiveSection())
        {
            y = DrawLeftPrologueSpread(x, y, w);
        }
        else if (selected == "courtyard")
        {
            y = DrawLeftCourtyardSpread(x, y, w);
        }
        else if (selected == "library")
        {
            y = DrawLeftLibrarySpread(x, y, w);
        }
        else if (selected == "crypt")
        {
            y = DrawLeftCryptSpread(x, y, w);
        }
        else if (selected == "chapel")
        {
            y = DrawLeftChapelSpread(x, y, w);
        }
        else if (selected == "throne")
        {
            y = DrawLeftThroneSpread(x, y, w);
        }
        else if (selected == "arsenal")
        {
            y = DrawLeftArsenalSpread(x, y, w);
        }
        else
        {
            y = DrawLeftDossierSpread(x, y, w);
        }

        // Bottom Index Strip (quick folio links on left page)
        DrawLeftBottomIndex(x, LeftPageRect.yMax - 208f, w);
    }

    string FolioRomanNumber()
    {
        if (IsPrologueActiveSection()) return CourtyardText.Get("Folio I", "卷一");
        if (selected == "courtyard") return CourtyardText.Get("Folio II", "卷二");
        if (selected == "library") return CourtyardText.Get("Folio III", "卷三");
        if (selected == "crypt") return CourtyardText.Get("Folio IV", "卷四");
        if (selected == "chapel") return CourtyardText.Get("Folio V", "卷五");
        if (selected == "throne") return CourtyardText.Get("Folio VI", "卷六");
        if (selected == "arsenal") return CourtyardText.Get("Field Craft", "技艺");
        return CourtyardText.Get("Dossier", "人物档案");
    }

    float DrawLeftPrologueSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("Village Inquiry", "村落失踪调查图"), TitleInk(26, InkDark));
        y += 38f;
        int clues = (Has("trail") ? 1 : 0) + (Has("emblem") ? 1 : 0) + (Has("witness") ? 1 : 0);
        GUI.Label(new Rect(x, y, w, 24),
            Concluded ? CourtyardText.Get("Trail confirmed · East to Pine Ridge", "推理已定 · 踪迹指向松林山道")
            : PrologueChoicesReady ? CourtyardText.Get("3 / 3 Clues — Seal conclusion on right page", "三证已齐 · 请在右页加印结论")
            : CourtyardText.Get($"Evidence gathered: {clues} / 3", $"线索收集：{clues} / 3"),
            ScriptInk(16, PrologueChoicesReady ? InkCrimson : InkSepia, TextAnchor.UpperLeft));
        y += 32f;

        // Inked Triangulation Sketch directly on vellum
        float boxH = 216f;
        DrawInkFrame(new Rect(x, y, w, boxH), new Color(.32f, .22f, .13f, .45f));
        GUI.Label(new Rect(x + 12, y + 8, w - 24, 20),
            CourtyardText.Get("FIELD SKETCH · EVIDENCE LINKS", "手绘线索关联图"), StampInk(11, InkFaded));

        Vector2 hub = new Vector2(x + w - 98f, y + 114f);
        Vector2 n1 = new Vector2(x + 148f, y + 60f);
        Vector2 n2 = new Vector2(x + 148f, y + 114f);
        Vector2 n3 = new Vector2(x + 148f, y + 168f);

        DrawInkLink(new Vector2(n1.x + 130f, n1.y), new Vector2(hub.x - 74f, hub.y), Has("emblem"));
        DrawInkLink(new Vector2(n2.x + 130f, n2.y), new Vector2(hub.x - 74f, hub.y), Has("trail"));
        DrawInkLink(new Vector2(n3.x + 130f, n3.y), new Vector2(hub.x - 74f, hub.y), Has("witness"));

        DrawInkNode(n1.x - 130, n1.y - 18, 260, 36, CourtyardText.Get("Worn Silver Cross", "破损教团银十字"), Has("emblem"), "emblem");
        DrawInkNode(n2.x - 130, n2.y - 18, 260, 36, CourtyardText.Get("Severed Arm & Trail", "断臂与血迹拖痕"), Has("trail"), "trail");
        DrawInkNode(n3.x - 130, n3.y - 18, 260, 36, CourtyardText.Get("Witness Testimony", "目击村民证词"), Has("witness"), "witness");

        DrawInkNode(hub.x - 74, hub.y - 28, 148, 56,
            Concluded ? CourtyardText.Get("PINE\nRIDGE ✓", "松林\n山道 ✓")
            : PrologueChoicesReady ? CourtyardText.Get("DEDUCE\nTRAIL ?", "推理\n去向 ?")
            : CourtyardText.Get("UNSOLVED", "待查明"),
            Concluded || PrologueChoicesReady, "mission");

        y += boxH + 18f;

        // Clickable Prologue Entries
        y = DrawInkEntryRow(x, y, w, "mission", CourtyardText.Get("The Order’s Commission", "教团委托与案卷总览"));
        if (Has("trail")) y = DrawInkEntryRow(x, y, w, "trail", CourtyardText.Get("Blood Trail (Arm & Furrow)", "血迹拖痕与断臂"));
        if (Has("emblem")) y = DrawInkEntryRow(x, y, w, "emblem", CourtyardText.Get("The Worn Cross", "破损银十字徽记"));
        if (Has("witness")) y = DrawInkEntryRow(x, y, w, "witness", CourtyardText.Get("Witness Account", "幸存者三问证词"));
        return y;
    }

    float DrawLeftCourtyardSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("Courtyard Grounds", "荒废庭院勘测图"), TitleInk(26, InkDark));
        y += 38f;
        int clues = (Has("room01.silver") ? 1 : 0) + (Has("room01.tally") ? 1 : 0) + (Has("room01.warning") ? 1 : 0);
        GUI.Label(new Rect(x, y, w, 24),
            Has("room01.conclusion") ? CourtyardText.Get("East Bridge route verified · Library Hall", "东桥去向已确认 · 通往藏书大厅")
            : CourtyardChoicesReady ? CourtyardText.Get("3 / 3 Signs — Confirm direction on right page", "三证已齐 · 请在右页确认去向")
            : CourtyardText.Get($"Courtyard traces: {clues} / 3", $"庭院物证：{clues} / 3"),
            ScriptInk(16, CourtyardChoicesReady ? InkCrimson : InkSepia, TextAnchor.UpperLeft));
        y += 32f;

        // Hand-inked Courtyard Cartography on parchment
        float boxH = 290f;
        DrawInkFrame(new Rect(x, y, w, boxH), new Color(.32f, .22f, .13f, .45f));
        GUI.Label(new Rect(x + 12, y + 8, w - 24, 20),
            CourtyardText.Get("COURTYARD TOPOLOGY (WEST → EAST)", "庭院平面拓扑（西门 → 东桥）"), StampInk(11, InkFaded));

        Vector2 west = new Vector2(x + 102f, y + 160f);
        Vector2 north = new Vector2(x + w * .5f, y + 72f);
        Vector2 chapel = new Vector2(x + w * .5f, y + 236f);
        Vector2 bridge = new Vector2(x + w - 98f, y + 160f);

        DrawInkLink(new Vector2(chapel.x - 102f, chapel.y), new Vector2(west.x, west.y + 24f), Has("room01.silver") && Has("room01.tally"));
        DrawInkLink(new Vector2(chapel.x, chapel.y - 24f), new Vector2(north.x, north.y + 24f), Has("room01.silver") && Has("room01.warning"));
        DrawInkLink(new Vector2(west.x + 90f, west.y), new Vector2(bridge.x - 84f, bridge.y), Has("room01.conclusion"));
        DrawInkLink(new Vector2(north.x + 102f, north.y), new Vector2(bridge.x - 84f, bridge.y - 12f), Has("room01.conclusion"));

        DrawInkNode(west.x - 90, west.y - 24, 180, 48,
            CourtyardText.Get("West Arcade\nNumbered Dead", "西侧回廊\n编号遗体"), Has("room01.tally"), null);
        DrawInkNode(north.x - 102, north.y - 24, 204, 48,
            CourtyardText.Get("Mausoleum Terrace\nElias's Warning", "陵墓高台\nElias Voss 碑文"), Has("room01.warning"), null);
        DrawInkNode(chapel.x - 102, chapel.y - 24, 204, 48,
            CourtyardText.Get("Ruined Chapel\nSilver Cuts & Runes", "破败礼拜堂\n银刃与暗红符文"), Has("room01.silver"), null);
        DrawInkNode(bridge.x - 84, bridge.y - 26, 168, 52,
            Has("room01.conclusion") ? CourtyardText.Get("EAST BRIDGE\nLIBRARY ✓", "东桥\n藏书大厅 ✓")
            : CourtyardChoicesReady ? CourtyardText.Get("DEDUCE\nBRIDGE ?", "确认\n东桥 ?")
            : CourtyardText.Get("EAST BRIDGE\n[SEALED]", "东桥大门\n[未解锁]"),
            Has("room01.conclusion") || CourtyardChoicesReady, null);

        y += boxH + 18f;
        GUI.Label(new Rect(x, y, w, 54),
            CourtyardText.Get("Arcade ledger & Elias's blade-notch both point east.",
                              "回廊总簿与 Elias Voss 刀痕同指东桥。"),
            ScriptInk(16, InkSepia, TextAnchor.UpperLeft));
        return y + 60f;
    }

    float DrawLeftLibrarySpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("Library Blueprint", "藏书大厅实时手绘图"), TitleInk(26, InkDark));
        y += 38f;

        bool r1Open = puzzle && puzzle.r1 && puzzle.r1.isOpen;
        bool r2Open = puzzle && puzzle.r2 && puzzle.r2.isOpen;
        bool r3Open = puzzle && puzzle.r3 && puzzle.r3.isOpen;
        bool unlocked = Has("room02.crypt") || (puzzle && puzzle.solved);

        string routeState;
        if (Has("room02.crypt"))
            routeState = CourtyardText.Get("Crypt Gate open · Proceed north.", "墓穴大门已开 · 沿北端深入。");
        else if (unlocked)
            routeState = CourtyardText.Get("Opener engaged · Check North Crypt Gate.", "开门装置已启 · 查验北侧墓穴门。");
        else if (puzzle != null)
        {
            string s1 = r1Open ? CourtyardText.Get("Open", "开") : CourtyardText.Get("Closed", "关");
            string s2 = r2Open ? CourtyardText.Get("Open", "开") : CourtyardText.Get("Closed", "关");
            string s3 = r3Open ? CourtyardText.Get("Open", "开") : CourtyardText.Get("Closed", "关");
            routeState = CourtyardText.Get(
                $"R1 {s1} · R2 {s2} · R3 {s3} · Solve M = 2A + B → Opener [E]",
                $"当前：R1 {s1} · R2 {s2} · R3 {s3} · 解开 M = 2A + B 后启动门旁装置 [E]");
        }
        else
        {
            routeState = CourtyardText.Get("Solve M = 2A + B → Door Opener", "解开 M = 2A + B → 门左侧开门装置");
        }

        GUI.Label(new Rect(x, y, w, 26), routeState, ScriptInk(16, InkCrimson, TextAnchor.UpperLeft));
        y += 34f;

        // Live Inked Architectural Blueprint (2x2 clean parchment zones with live pivot bars)
        float boxH = 330f;
        DrawInkFrame(new Rect(x, y, w, boxH), new Color(.32f, .22f, .13f, .45f));
        GUI.Label(new Rect(x + 12, y + 8, w - 24, 20),
            CourtyardText.Get("LIVE BRASS PIVOT SCHEMATIC (SOUTH → NORTH)", "实时黄铜转轴平面图（南 → 北）"), StampInk(11, InkFaded));

        float cellW = 228f, cellH = 118f;
        float c1 = x + 18f, c2 = x + w - 18f - cellW;
        float row1 = y + 38f, row2 = y + 194f;

        Rect foyer = new Rect(c1, row1, cellW, cellH);
        Rect lower = new Rect(c2, row1, cellW, cellH);
        Rect upper = new Rect(c2, row2, cellW, cellH);
        Rect sanctum = new Rect(c1, row2, cellW, cellH);

        DrawParchmentZone(foyer, CourtyardText.Get("I. FOYER (SOUTH)", "一·前厅（南入口）"));
        DrawParchmentZone(lower, CourtyardText.Get("II. LOWER STACKS", "二·下层书廊"));
        DrawParchmentZone(upper, CourtyardText.Get("III. UPPER STACKS", "三·上层书廊"));
        DrawParchmentZone(sanctum, CourtyardText.Get("IV. SANCTUM (NORTH)", "四·档案区（北端）"));

        // Pivot R1 between Foyer & Lower (horizontal span)
        DrawInkedPivotH(foyer.xMax, lower.x, row1 + cellH * .5f, "R1·W", r1Open);
        // Pivot R2 between Lower & Upper (vertical span on east)
        DrawInkedPivotV(c2 + cellW * .5f, row1 + cellH, row2, "R2·E", r2Open);
        // Pivot R3 between Upper & Sanctum (horizontal span)
        DrawInkedPivotH(sanctum.xMax, upper.x, row2 + cellH * .5f, "R3·N", r3Open);

        DrawInkNode(foyer.x + 14, foyer.y + 30, cellW - 28, 34, CourtyardText.Get("Layout Map", "布局图"), Has("room02.map"), null);
        DrawInkNode(foyer.x + 14, foyer.y + 72, cellW - 28, 34, CourtyardText.Get("Reset Lever", "复位拉杆"), true, null);

        DrawInkNode(lower.x + 14, lower.y + 44, cellW - 28, 44, CourtyardText.Get("Elias's Diary", "Elias Voss 日记"), Has("room02.diary"), null);

        DrawInkNode(upper.x + 14, upper.y + 28, cellW - 28, 34, CourtyardText.Get("Upper Gallery", "上层书廊"), r2Open, null);
        DrawInkNode(upper.x + 14, upper.y + 70, cellW - 28, 38,
            CourtyardText.Get("East Blood Seal", "东墙血印门"), Has("room02.seal"), null, crimson: true);

        DrawInkNode(sanctum.x + 14, sanctum.y + 28, cellW - 28, 34, CourtyardText.Get("Door Opener", "开门装置（门左侧）"), unlocked, null);
        DrawInkNode(sanctum.x + 14, sanctum.y + 70, cellW - 28, 38,
            Has("room02.crypt") ? CourtyardText.Get("Crypt Gate ✓", "北侧墓穴门 ✓") : CourtyardText.Get("North Crypt Gate", "北侧墓穴门"),
            Has("room02.crypt"), null);

        return y + boxH + 14f;
    }

    float DrawLeftArsenalSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("Hunter’s Craft", "教团技艺手记"), TitleInk(26, InkDark));
        y += 38f;
        GUI.Label(new Rect(x, y, w, 34),
            CourtyardText.Get("Human Order creed: silver, sanctified water, steel discipline.",
                              "人类阶段戒律：银刃、圣水、步法，不染血力。"),
            ScriptInk(16, InkSepia, TextAnchor.UpperLeft));
        y += 42f;

        bool holy = Has("room01.holywater") || (combat && combat.HolyWaterUnlocked) || (courtyard && courtyard.HolyWaterUnlocked);
        bool dash = Has("room01.silverdash") || (combat && combat.SilverDashUnlocked) || (courtyard && courtyard.SilverDashUnlocked);

        y = DrawInkSection(x, y, w,
            CourtyardText.Get("HOLY WATER [Q]", "圣水 [Q]") + (holy ? "  ✓" : "  —"),
            holy ? CourtyardText.Get("8m ground throw · 6s CD · 22 DMG · 2.8m stagger & 45% slow. Windup hit cancels cleanly.",
                                     "8米落点投掷 · 6秒CD · 22伤 · 2.8米硬直减速45%；前摇被打断不进CD。")
                 : CourtyardText.Get("Unlocks upon forest hunt or courtyard combat.", "森林猎杀或庭院交战解锁。"), holy);

        y = DrawInkSection(x, y, w,
            CourtyardText.Get("SILVER DASH [C]", "银光冲刺 [C]") + (dash ? "  ✓" : "  —"),
            dash ? CourtyardText.Get("Cursor lunge · 5s CD · 5.5m / 26 DMG once per foe · 0.10s startup i-frames.",
                                     "指敌/指地突进 · 5秒CD · 5.5米 / 26伤（单敌一次） · 0.10秒起步无敌。")
                 : CourtyardText.Get("Defeat the Courtyard Blood Thrall to unlock.", "击败庭院血仆后解锁。"), dash);

        y = DrawInkSection(x, y, w,
            CourtyardText.Get("GUARD [RMB]  ·  ROLL [SPACE]", "举剑格挡 [右键] · 翻滚 [空格]"),
            CourtyardText.Get("Held guard parries frontal blows; Space roll holds longer i-frames than Silver Dash.",
                              "右键格挡震退正面攻击；空格翻滚无敌时间长于银光冲刺。"), false);

        return y;
    }

    float DrawLeftDossierSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("People & Places", "人物与地点"), TitleInk(26, InkDark));
        y += 38f;
        GUI.Label(new Rect(x, y, w, 32),
            CourtyardText.Get("Names & sites recorded from border village to keep.",
                              "边境村落至古堡沿途人物与地点记档。"),
            ScriptInk(16, InkSepia, TextAnchor.UpperLeft));
        y += 40f;

        y = DrawInkEntryRow(x, y, w, "elias", "Elias Voss · " + CourtyardText.Get("Missing Mentor", "失联导师"));
        if (Has("witness")) y = DrawInkEntryRow(x, y, w, "villager", CourtyardText.Get("The Witness · Villager", "目击村民"));
        y = DrawInkEntryRow(x, y, w, "village", CourtyardText.Get("The Border Village", "边境村落"));
        if (Has("forest")) y = DrawInkEntryRow(x, y, w, "forest", CourtyardText.Get("The Pine Ridge", "松林山道"));
        if (Has("mentor")) y = DrawInkEntryRow(x, y, w, "castle", CourtyardText.Get("The Keep", "山巅古堡"));
        return y;
    }

    void DrawLeftBottomIndex(float x, float y, float w)
    {
        var rows = new System.Collections.Generic.List<(string id, string label, bool unread, string tag)>();
        rows.Add(("mission", CourtyardText.Get("Prologue · The Vanishing", "序章 · 边境村落失踪案"),
            HasUnreadIn("mission") || HasUnreadIn("trail") || HasUnreadIn("emblem") || HasUnreadIn("witness"),
            PrologueChoicesReady ? CourtyardText.Get("DEDUCE", "可推演") : Concluded ? "✓" : null));
        if (ShowCourtyardEntry)
            rows.Add(("courtyard", CourtyardText.Get("Ch. I · The Abandoned Courtyard", "第一章 · 荒废庭院"),
                HasUnreadIn("courtyard"), CourtyardChoicesReady ? CourtyardText.Get("DEDUCE", "可推演") : Has("room01.conclusion") ? "✓" : null));
        if (ShowLibraryEntry)
            rows.Add(("library", CourtyardText.Get("Ch. II · The Library Hall", "第二章 · 藏书大厅"),
                HasUnreadIn("library"), LibraryChoicesReady ? CourtyardText.Get("SOLVE", "可归纳") : LibraryConcluded || Has("room02.crypt") ? "✓" : null));
        if (ShowCryptEntry)
            rows.Add(("crypt", CourtyardText.Get("Ch. III · The Crypt & Ritual", "第三章 · 地下墓穴与血祭"),
                false, (Has("room05.fragment") && Has("room05.witness")) || (crypt && crypt.progress != null && crypt.progress.fragment && crypt.progress.survivorHeard) ? "✓" : null));
        if (ShowChapelEntry)
            rows.Add(("chapel", CourtyardText.Get("Ch. V · The Ruined Chapel", "第五章 · 残破礼拜堂"),
                false, (chapel && chapel.Story && chapel.Story.State.sealBroken) || Has("room06.seal") ? "✓" : null));
        if (ShowThroneEntry)
            rows.Add(("throne", CourtyardText.Get("Finale · The Throne Room", "终章 · 王座大厅"),
                false, (throne && throne.IsEnding) || Has("room08.victory") ? "✓" : null));
        if (ShowArsenalEntry)
            rows.Add(("arsenal", CourtyardText.Get("Craft & Bestiary · Field Manual", "猎人技艺与遭遇图鉴"),
                HasUnreadIn("arsenal"), null));

        float rowStep = rows.Count >= 6 ? 25f : 30f;
        float top = LeftPageRect.yMax - (30f + rows.Count * rowStep + 14f);
        StoryUi.Fill(new Rect(x, top - 10f, w, 1f), new Color(.35f, .24f, .14f, .45f));
        GUI.Label(new Rect(x, top, w, 20), CourtyardText.Get("CHAPTER INDEX", "章节目录"), StampInk(11, InkFaded));
        top += 22f;
        foreach (var row in rows)
        {
            DrawInkEntryRowCompact(x, top, w, rowStep, row.id, row.label, row.unread, row.tag);
            top += rowStep;
        }
    }

    // ===================== RIGHT RECTO PAGE =====================
    void DrawRightRectoPage()
    {
        float x = RightPageRect.x + 42f;
        float w = RightPageRect.width - 84f;
        float topY = RightPageRect.y + 34f;

        GUI.Label(new Rect(x, topY, w, 22),
            CourtyardText.Get("FIELD RECORD & DEDUCTION", "现场记录与推演"),
            StampInk(11, InkFaded, TextAnchor.UpperRight));
        StoryUi.Fill(new Rect(x, topY + 24f, w, 1.2f), new Color(.35f, .24f, .14f, .55f));

        float viewY = topY + 34f;
        float viewH = RightPageRect.yMax - viewY - 40f;
        float maxScroll = Mathf.Max(0f, rightPageHeight - viewH);
        Rect viewRect = new Rect(x, viewY, w, viewH);
        if (Event.current.type == EventType.ScrollWheel && viewRect.Contains(Event.current.mousePosition) && maxScroll > 0f)
        {
            rightPageScroll.y = Mathf.Clamp(rightPageScroll.y + Event.current.delta.y * 28f, 0f, maxScroll);
            Event.current.Use();
        }
        rightPageScroll.y = Mathf.Clamp(rightPageScroll.y, 0f, maxScroll);

        GUI.BeginGroup(viewRect);
        GUI.BeginGroup(new Rect(0, -rightPageScroll.y, w, Mathf.Max(viewH, rightPageHeight)));
        float endY = DrawRightPageBody(w - 10f);
        rightPageHeight = Mathf.Max(viewH, endY + 28f);
        GUI.EndGroup();
        GUI.EndGroup();

        if (rightPageHeight > viewH + 12f && rightPageScroll.y < rightPageHeight - viewH - 12f)
        {
            GUI.Label(new Rect(x, RightPageRect.yMax - 32f, w, 22),
                CourtyardText.Get("↓  Scroll parchment for more", "↓  向下滚动羊皮纸"),
                Sans(12, InkFaded, TextAnchor.UpperRight, FontStyle.Italic));
        }
    }

    float DrawRightPageBody(float w)
    {
        switch (selected)
        {
            case "mission": return DrawRightPrologueMission(w);
            case "courtyard": return DrawRightCourtyard(w);
            case "library": return DrawRightLibrary(w);
            case "crypt": return DrawRightCrypt(w);
            case "chapel": return DrawRightChapel(w);
            case "throne": return DrawRightThrone(w);
            case "arsenal": return DrawRightArsenal(w);
            default: return DrawRightTextEntry(w);
        }
    }

    float DrawRightTitle(float w, string title)
    {
        GUI.Label(new Rect(0, 2, w, 46), title, TitleInk(28, InkDark));
        StoryUi.Fill(new Rect(0, 48, 120, 2f), InkGold);
        return 62f;
    }

    float DrawRightPrologueMission(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("The Order’s Commission", "教团委托"));

        if (PrologueChoicesReady)
        {
            GUI.Label(new Rect(0, y, w, 34), CourtyardText.Get("Where did the missing villagers go?", "失踪的村民被带往何处？"),
                ScriptInk(21, InkCrimson, TextAnchor.UpperLeft));
            y += 38f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("1   They were dragged east into the pine ridge.", "1   被拖向东面的松林山道。"))) Resolve(true);
            y += 48f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("2   They fled the village of their own accord.", "2   村民自行逃离了村落。"))) Resolve(false);
            y += 50f;
            if (WrongAttempt && !Concluded)
                y = DrawInkNote(y, w, feedback, true);
        }

        y = DrawIlluminatedParagraph(y, w, Mission);
        if (Has("trail")) y = DrawInkSection(0, y, w, CourtyardText.Get("B L O O D   T R A I L", "血 迹 拖 痕"), Trail, false);
        if (Has("emblem")) y = DrawInkSection(0, y, w, CourtyardText.Get("W O R N   C R O S S", "磨 损 银 章"), Cross, false);
        if (Has("witness")) y = DrawInkSection(0, y, w, CourtyardText.Get("W I T N E S S", "目 击 证 词"), Witness, false);

        if (Concluded)
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("CONCLUSION · INTO THE PINES", "推理结论 · 深入松林"), feedback, true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        else if (!PrologueChoicesReady)
        {
            string missing = "";
            if (!Has("trail")) missing += CourtyardText.Get("Examine the severed arm and blood trail. ", "调查断臂与血迹拖痕。");
            if (!Has("witness")) missing += CourtyardText.Get("Finish all three questions with the survivor. ", "与幸存者完成全部三项询问。");
            if (!Has("emblem")) missing += CourtyardText.Get("Collect the worn cross.", "拾取磨损的银十字章。");
            y = DrawInkNote(y, w, missing, false);
        }
        return y;
    }

    float DrawRightCourtyard(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Chapter I · The Courtyard", "第一章 · 古堡庭院"));

        if (CourtyardChoicesReady)
        {
            GUI.Label(new Rect(0, y, w, 34), CourtyardText.Get("Where did the trail go from here?", "接下来该往哪里追？"),
                ScriptInk(21, InkCrimson, TextAnchor.UpperLeft));
            y += 38f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("1   Cross the east bridge toward the library.", "1   过东桥前往图书馆。"))) ResolveCourtyard(true);
            y += 48f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("2   Follow Elias back out through the west gate.", "2   退回西门继续追寻 Elias Voss。"))) ResolveCourtyard(false);
            y += 50f;
            if (wrongCourtyardChoice)
                y = DrawInkNote(y, w, CourtyardText.Get("Register went to the Library; Elias's notch points east.",
                    "总簿送去了图书馆，Elias Voss 的刀痕正指东桥。"), true);
        }

        if (Has("room01.silver"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("SILVER CUTS · CHAPEL", "银痕 · 礼拜堂"),
                CourtyardText.Get("Three crisp silver blade-cuts in the limestone—Elias fought here.",
                    "石灰岩上三道教团银刃劈痕，Elias Voss 曾在此交手。"), false);
        if (Has("room01.runes"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("STAINED GROOVES", "暗红符文"),
                CourtyardText.Get("Blood-slick grooves carved beside Elias's marks during or after the bout.",
                    "紧挨银痕刻下的扭曲凹槽，槽内仍留发暗的血。"), false);
        if (Has("room01.tally"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("NUMBERED DEAD · ARCADE", "编号遗体 · 回廊"),
                CourtyardText.Get("Three bone-tagged corpses; slate notes the register moved to the Library.",
                    "三具挂有骨质编号牌的遗体；石板注记总簿已送往图书馆。"), false);
        if (Has("room01.warning"))
            y = DrawInkSection(0, y, w, "Elias Voss · " + CourtyardText.Get("MAUSOLEUM", "陵墓碑文"),
                Has("room01.trailmark")
                    ? CourtyardText.Get("\"Do not trust everything you see.\" — Elias\nKnife-notch beneath points across the east bridge.",
                        "“别轻信眼前所见。”——Elias Voss\n下方刀痕指向东桥。")
                    : CourtyardText.Warning, false);
        if (Has("room01.conclusion"))
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("COURTYARD CONCLUSION", "庭院结论"),
                CourtyardText.Get("Elias crossed the east bridge into the Library.", "Elias Voss 已过东桥进入图书馆。"), true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        return y;
    }

    float DrawRightLibrary(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Chapter II · The Library Hall", "第二章 · 藏书大厅"));

        if (LibraryChoicesReady)
        {
            GUI.Label(new Rect(0, y, w, 34),
                CourtyardText.Get("Why did Elias descend past the drive?", "Elias Voss 为何深入地下墓穴？"),
                ScriptInk(20, InkCrimson, TextAnchor.UpperLeft));
            y += 38f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("1   To study the Blood Source he saw heal a wound.", "1   去研究他亲眼所见能愈合伤口的血之源。"))) ResolveLibrary(true);
            y += 48f;
            if (DrawParchmentChoice(0, y, w, CourtyardText.Get("2   To seal the archives and turn back.", "2   封锁档案室并折返回村。"))) ResolveLibrary(false);
            y += 50f;
            if (LibraryWrongAttempt)
                y = DrawInkNote(y, w, CourtyardText.Get("His layout maps all three pivots; his diary questions saving lives through blood.",
                    "布局图标明三座转轴路线，日记也透露了他对血之治愈力的动摇。"), true);
        }

        if (Has("room02.map"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("LAYOUT MAP", "布局图"),
                CourtyardText.Get(
                    "M = 2A + B\nA:\n[ 0  4  4 ]\n[ 4  4  0 ]\n[ 4  0  4 ]\nB:\n[ 0  1  1 ]\n[ 1  1  0 ]\n[ 1  1  1 ]\nWhat is this?",
                    "M = 2A + B\nA：\n[ 0  4  4 ]\n[ 4  4  0 ]\n[ 4  0  4 ]\nB：\n[ 0  1  1 ]\n[ 1  1  0 ]\n[ 1  1  1 ]\n这是什么？"), false);
        if (Has("room02.diary"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("ELIAS'S DIARY", "Elias Voss 日记"),
                CourtyardText.Get("He saw blood close an open wound—and wondered how many hunters might survive if tamed.",
                    "亲眼看见鲜血愈合伤口后，他开始思索若能约束这股力量能救下多少同袍。"), false);
        if (Has("room02.seal"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("EAST BLOOD SEAL", "东墙血印密室"),
                CourtyardText.Get("Matches Elias's layout sigil. Only blood power from the crypt can unseal it.",
                    "与布局图背面印记相同；需在墓穴获得血力后折返开启。"), false);
        if (Has("room02.crypt"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("CRYPT PASSAGE", "墓穴通道"),
                CourtyardText.Get("Archive drive engaged—north descent open.", "传动装置已启动，北侧通道敞开。"), false);
        if (Has("room02.conclusion"))
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("ARCHIVE SYNTHESIS", "档案归纳"),
                CourtyardText.Get("Grief and forbidden hope pulled Elias below toward the Blood Source and sealed wing.",
                    "执念与救治之望引他走入地底血源，亦连向东墙血印密室。"), true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        return y;
    }

    float DrawLeftCryptSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("Crypt & Ritual Hall", "地下墓穴与血祭"), TitleInk(26, InkDark));
        y += 38f;
        GUI.Label(new Rect(x, y, w, 28),
            CourtyardText.Get("Beneath the Library — blood seal, echoes, and the first cure fragment.",
                "藏书大厅之下——古代血印、旧猎人共鸣与第一份解药碎片。"),
            ScriptInk(15, InkSepia, TextAnchor.UpperLeft));
        y += 38f;
        bool sealDone = Has("room04.seal") || (crypt && crypt.progress != null && crypt.progress.infected);
        bool echoDone = Has("room04.echo") || (crypt && crypt.progress != null && crypt.progress.echoAttuned);
        bool fragDone = Has("room05.fragment") || (crypt && crypt.progress != null && crypt.progress.fragment);
        bool witDone = Has("room05.witness") || (crypt && crypt.progress != null && crypt.progress.survivorHeard);
        y = DrawInkSection(x, y, w, CourtyardText.Get("ANCIENT SEAL (04)", "古代血印（04）"),
            sealDone ? CourtyardText.Get("Blood infection awakened BP & Corruption.", "血印感染已触发，解锁血能（BP）与腐化（C）。") : CourtyardText.Get("Follow the disturbed graves to the central blood seal.", "沿着被翻动过的墓冢调查中央古代血印。"), sealDone);
        y = DrawInkSection(x, y, w, CourtyardText.Get("OLD HUNTER SEAL (04)", "旧猎人封印（04）"),
            echoDone ? CourtyardText.Get("Passage to the ritual hall is open.", "已产生共鸣，通往血祭大厅的北门已开。") : CourtyardText.Get("Hold E at the northern iron gate to resonate and unseal.", "靠近北侧铁门按住 E 共鸣解封。"), echoDone);
        y = DrawInkSection(x, y, w, CourtyardText.Get("ANTIDOTE & WITNESS (05)", "解药碎片与证词（05）"),
            fragDone && witDone ? CourtyardText.Get("Fragment 1/3 & witness testimony secured.", "已取得第 1/3 份解药碎片与幸存者证词。") : CourtyardText.Get("Prepare at the hall entrance, equip Blood Burst [Q], and break the guardian's shield.", "于入口准备区装备「血爆 [Q]」，破除守卫血盾并夺回解药碎片与证词。"), fragDone);
        return y;
    }

    float DrawRightCrypt(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Chapter III · The Crypt", "第三章 · 地下墓穴"));
        bool sealDone = Has("room04.seal") || (crypt && crypt.progress != null && crypt.progress.infected);
        bool echoDone = Has("room04.echo") || (crypt && crypt.progress != null && crypt.progress.echoAttuned);
        bool fragDone = Has("room05.fragment") || (crypt && crypt.progress != null && crypt.progress.fragment);
        bool witDone = Has("room05.witness") || (crypt && crypt.progress != null && crypt.progress.survivorHeard);
        if (Has("room04.cloth"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("TORN HUNTER CLOTH", "撕裂的猎人布片"),
                CourtyardText.Get("Black Order fabric caught beneath fallen stone—someone entered recently.", "压在落石下的黑色教团布料，不久前曾有猎人经过这里。"), false);
        if (Has("room04.chains"))
            y = DrawInkSection(0, y, w, CourtyardText.Get("EMPTY CHAINS", "空铁链"),
                CourtyardText.Get("Iron worn bright by struggling hands; the missing villagers were brought down alive.", "被挣扎磨损发亮的铁链——失踪的村民是被活生生带到地下的。"), false);
        if (sealDone)
            y = DrawInkSection(0, y, w, CourtyardText.Get("BLOOD INFECTION", "古代血印与感染"),
                CourtyardText.Get("The seal forced the Blood Source into my veins. Blood Burst [Q] breaks blood shields.", "血印唤醒了体内的血之源。按 Q 施放「血爆」可击破守卫的血盾。"), true);
        if (echoDone)
            y = DrawInkSection(0, y, w, CourtyardText.Get("OLD HUNTER GATE RESONANCE", "旧猎人封印共鸣"),
                CourtyardText.Get("The infected blood unlocked the northern gate into the Ritual Hall.", "受感染的血脉与旧猎人封印共鸣，通往血祭大厅的大门随之敞开。"), false);
        if (Has("room05.record"))
            y = DrawInkSection(0, y, w, "Elias Voss · " + CourtyardText.Get("FIELD NOTES", "战地手记"),
                CourtyardText.Get("\"Do not mistake its gift for freedom. The cost remains, even when the pain has passed.\"", "“不要把它的馈赠误认作自由。即便痛苦消退，代价依然存在。”"), false);
        if (fragDone)
            y = DrawInkSection(0, y, w, CourtyardText.Get("ANTIDOTE FRAGMENT (1 / 3)", "解药碎片（1 / 3）"),
                CourtyardText.Get("Elias Voss searched for a cure before surrendering to the power.", "Elias Voss 在屈服于血脉力量之前，也曾试图寻找解药。"), true);
        if (witDone)
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("SURVIVOR TESTIMONY", "幸存者证词"),
                CourtyardText.Get("A hunter who knew the symbols came down here—the villagers thought he came to save them.", "曾有一位熟知符文的猎人来到地下——村民们原以为他是来救人的。"), true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        return y;
    }

    float DrawLeftChapelSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("The Ruined Chapel", "残破礼拜堂"), TitleInk(26, InkDark));
        y += 38f;
        var st = chapel && chapel.Story ? chapel.Story.State : null;
        string summary = st == null
            ? CourtyardText.Get("Sanctum ruins, sacred font, and the blood-mist seal.", "礼拜堂废墟、圣水洗礼池与血雾封印。")
            : CourtyardText.Get($"HP {st.hp} · BP {st.bp} · Corruption {st.committedC}/100", $"生命 {st.hp} · 血能 {st.bp} · 腐化 {st.committedC}/100");
        GUI.Label(new Rect(x, y, w, 28), summary, ScriptInk(15, InkSepia, TextAnchor.UpperLeft));
        y += 38f;
        bool fontDone = st != null && st.fontUsed;
        bool altarDone = st != null && st.altar != 0;
        bool mistDone = (st != null && st.mistUnlocked) || Has("room06.mist");
        bool sealDone = (st != null && st.sealBroken) || Has("room06.seal");
        y = DrawInkSection(x, y, w, CourtyardText.Get("FONT & ALTAR VOWS", "圣水池与誓言祭坛"),
            altarDone
                ? (st.altar == 1 ? CourtyardText.Get("Font purified; Vigil oath chosen.", "已饮圣水；誓言祭坛选择「守夜圣誓」。")
                                 : CourtyardText.Get("Font used; Chalice blood pact chosen.", "已触洗礼；誓言祭坛选择「血杯密契」。"))
                : (fontDone ? CourtyardText.Get("Purification Font used. Examine the Altar of Vows.", "已调查圣水池，请前往誓言祭坛做出抉择。")
                            : CourtyardText.Get("Inspect the Purification Font & Altar of Vows.", "在礼拜堂中段调查圣水池与誓言祭坛。")), fontDone || altarDone);
        y = DrawInkSection(x, y, w, CourtyardText.Get("BLOOD MIST DASH [C]", "血雾冲刺 [C]"),
            mistDone ? CourtyardText.Get("Learned at Elias's training rack. Hold WASD toward the other side of the seal and press C to cross.", "已自训练架领悟「血雾冲刺」，按住 WASD 瞄准封印另一侧，再按 C 穿过。")
                     : CourtyardText.Get("Study Elias's confession & training rack in the ruins.", "阅读 Elias Voss 的手记并前往训练架习得「血雾冲刺」。"), mistDone);
        y = DrawInkSection(x, y, w, CourtyardText.Get("NORTH SANCTUM SEAL", "北侧血雾封印与守卫"),
            sealDone ? CourtyardText.Get("Crossed the seal and defeated the Crimson Keeper.", "已突破血雾封印并击败赤血守卫，王座大门敞开。")
                     : CourtyardText.Get("Break through the north blood seal with C to face the keeper.", "面对北侧封印按 C 施放血雾冲刺突破，迎战赤血守卫。"), sealDone);
        return y;
    }

    float DrawRightChapel(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Chapter V · Ruined Chapel", "第五章 · 残破礼拜堂"));
        var st = chapel && chapel.Story ? chapel.Story.State : null;
        bool recordDone = (st != null && st.recordRead) || Has("room06.record");
        bool mistDone = (st != null && st.mistUnlocked) || Has("room06.mist");
        bool sealDone = (st != null && st.sealBroken) || Has("room06.seal");
        y = DrawInkSection(0, y, w, CourtyardText.Get("ELIAS VOSS'S CONFESSION", "Elias Voss 的遗留手记"),
            recordDone
                ? CourtyardText.Get("Elias documented the cost of the Blood Source and left behind the Blood Mist art for crossing sealed sanctums.", "Elias Voss 在手记中记录了血源的代价，并留下了能够穿越封印的「血雾冲刺」技艺。")
                : CourtyardText.Get("Seek Elias Voss's last record inside the chapel ruins to learn why he came here.", "在礼拜堂废墟中寻找 Elias Voss 留下的最后手记。"), recordDone);
        y = DrawInkSection(0, y, w, CourtyardText.Get("CHAPEL ARSENAL", "礼拜堂战技与补给"),
            CourtyardText.Get("[LMB] Attack · [RMB] Guard/Deflect · [Space] Roll · [F] Sword · [T] Torch · [K] Silver Bolt · [C] Blood Mist Dash · [Q] Blood Burst · [R] Sword Combo · [1] Tincture · [2] Blood Regeneration",
                              "[左键] 攻击 · [长按右键] 格挡/弹反 · [空格] 翻滚 · [F] 收拔剑 · [T] 火把 · [K] 银弩箭 · [C] 血雾冲刺 · [Q] 血爆 · [R] 剑术连招 · [1] 药剂 · [2] 血能再生"), false);
        if (st != null && st.archiveRead)
            y = DrawInkSection(0, y, w, CourtyardText.Get("ARCHIVE REGISTER", "档案名册"),
                CourtyardText.Get("The expedition went silent beneath the sanctum. The archive records that Elias ordered the villagers taken before claiming he had no choice.", "教团的探查队在圣所下失去音讯。名册记载，Elias Voss 先下令带走村民，随后才声称自己别无选择。"), false);
        if (st != null && st.vestryRead)
            y = DrawInkSection(0, y, w, CourtyardText.Get("VESTRY INVENTORY", "圣衣室清单"),
                CourtyardText.Get("Silver bolts and tinctures were rationed for the final descent. Elias returned the consecrated water unopened and left the silver clasp behind.", "银弩箭和药剂被调往王座大厅。Elias Voss 归还了未开封的圣水，并留下了银扣。"), false);
        if (st != null && (st.towerDiscovered || st.recordRead))
            y = DrawInkSection(0, y, w, CourtyardText.Get("BELL TOWER LEAD", "钟楼线索"),
                CourtyardText.Get("A vial carved by the west stair points to the Bell Tower. Check the clock marks there.",
                                  "西侧楼梯旁的药瓶刻痕指向钟楼，可查看那里的钟面刻记。"), st.towerDiscovered);
        if (mistDone && sealDone)
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("SANCTUM CLEARANCE", "突破圣所"),
                CourtyardText.Get("With the Crimson Keeper fallen, only the Throne Room doors remain ahead.", "赤血守卫已经倒下，前方即是 Elias Voss 所在的王座大厅。"), true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        return y;
    }

    float DrawLeftThroneSpread(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 36), CourtyardText.Get("The Throne Room", "终章 · 王座大厅"), TitleInk(26, InkDark));
        y += 38f;
        int cur = throne ? Mathf.CeilToInt(throne.EffectiveCorruption) : 0;
        int thr = throne ? Mathf.RoundToInt(throne.fallenThreshold) : 80;
        int frags = throne ? throne.fragmentsCollected : 0;
        string summary = throne
            ? CourtyardText.Get($"Cure Fragments {frags}/3 · Corruption {cur}/{thr}", $"解药碎片 {frags}/3 · 当前腐化 {cur}/{thr}")
            : CourtyardText.Get("Final confrontation with Elias Voss.", "与导师 Elias Voss 的最终对决。");
        GUI.Label(new Rect(x, y, w, 28), summary, ScriptInk(15, cur >= thr ? InkCrimson : InkSepia, TextAnchor.UpperLeft));
        y += 38f;
        y = DrawInkSection(x, y, w, CourtyardText.Get("THE MENTOR'S STAND", "王座下的导师"),
            throne && throne.StanceChosen
                ? (throne.AcceptedPower ? CourtyardText.Get("You accepted Elias's blood pact—Blood Burst strengthened at greater corruption cost.", "你接受了血脉力量——血爆获得强化，但每次施放将付出更高腐化代价。")
                                        : CourtyardText.Get("You refused the Blood Source—deflect counters are honed by silver conviction.", "你拒绝了血源诱惑——坚守人性的弹反反击更加凌厉。"))
                : CourtyardText.Get("Inspect clues around the hall or approach the preparation altar [E] to seal the route and confront Elias Voss.", "调查大厅内的线索，或在准备好后靠近战前祭坛按 [E] 开启终战对话。"), throne && throne.StanceChosen);
        y = DrawInkSection(x, y, w, CourtyardText.Get("BLOOD AWAKENING DUEL", "决斗要点"),
            CourtyardText.Get("Use [RMB] to deflect strikes, [Space] to evade red rain circles, and [WASD + C] to dash across Blood Lock.", "用 [右键] 弹反斩击，用 [空格] 躲开红圈血雨，遭血锁束缚时以 [WASD + C] 血雾冲刺突围。"), false);
        return y;
    }

    float DrawRightThrone(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Finale · Elias Voss", "终章 · 与 Elias Voss 的了断"));
        int cur = throne ? Mathf.CeilToInt(throne.EffectiveCorruption) : 0;
        int thr = throne ? Mathf.RoundToInt(throne.fallenThreshold) : 80;
        y = DrawInkSection(0, y, w, CourtyardText.Get("CORRUPTION THRESHOLD", "腐化界限与结局分歧"),
            CourtyardText.Get($"Staying below {thr} Corruption with all 3 fragments preserves Humanity; accepting the Blood Source leads to Inheritance; falling above {thr} seals Too Late.",
                              $"持有全部 3 份解药碎片且腐化低于 {thr} 可守住「人性」；接受血脉将走向「继承」；腐化达到或超过 {thr} 则堕落为「为时已晚」。"), cur >= thr);
        y = DrawInkSection(0, y, w, CourtyardText.Get("THRONE ROOM CONTROLS", "终战操控清单"),
            CourtyardText.Get("[WASD] Move · [LMB] Attack · [RMB] Deflect / Hold Guard · [MMB] Lock target · [R] Sword Combo · [K] Silver Bolt · [C] Blood Mist Dash · [Q] Blood Burst · [X] Leap",
                              "[WASD] 移动 · [左键] 攻击 · [右键] 弹反／长按格挡 · [中键] 锁敌 · [R] 剑术连招 · [K] 银弩箭 · [C] 血雾冲刺 · [Q] 血爆 · [X] 跃击"), false);
        if (throne && throne.IsEnding)
        {
            y = DrawInkSection(0, y, w, CourtyardText.Get("FINAL RECORD", "终战归档"),
                CourtyardText.Get("The bell of dawn rings over the ruined keep. Your final choice has been etched into the Order's chronicle.", "破晓钟声响彻残破古堡，你的最终抉择已被刻入教团编年史。"), true);
            StampWaxSeal(w - 94f, y - 6f);
            y += 84f;
        }
        return y;
    }

    float DrawRightArsenal(float w)
    {
        float y = DrawRightTitle(w, CourtyardText.Get("Field Bestiary", "遭遇生物图鉴"));
        y = DrawInkSection(0, y, w, CourtyardText.Get("BLOOD THRALL · 70 HP", "血仆 · 70 HP"),
            CourtyardText.Get("Infected villager. Telegraph swings are easy to parry [RMB] or break with Holy Water [Q].",
                              "血疫侵蚀者。挥击前摇明显，可举剑弹反或用圣水 [Q] 硬直减速。"), false);

        y = DrawInkSection(0, y, w, CourtyardText.Get("BLOOD BEAST · 180 HP", "血兽 · 180 HP"),
            CourtyardText.Get("Circles before pouncing. Toss Holy Water [Q] during crouch windup, then Silver Dash [C].",
                              "中距游走后伏身长扑；前摇投圣水 [Q] 减速打断，再接银光冲刺 [C]。"), false);

        y = DrawInkNote(y, w, CourtyardText.Get("Order Covenant: Human craft relies on silver and sanctified water—never blood.",
            "教团戒律：人类技艺仅依凭银器与圣水，不涉血力。"), false);
        return y;
    }

    float DrawRightTextEntry(float w)
    {
        string title = selected == "trail" ? CourtyardText.Get("Blood Trail", "血迹拖痕") :
            selected == "emblem" ? CourtyardText.Get("The Worn Cross", "磨损的银十字章") :
            selected == "witness" ? CourtyardText.Get("Witness Account", "目击证词") :
            selected == "elias" ? "Elias Voss" :
            selected == "villager" ? CourtyardText.Get("The Witness", "目击村民") :
            selected == "village" ? CourtyardText.Get("The Border Village", "边境村落") :
            selected == "forest" ? CourtyardText.Get("The Pine Ridge", "松林山道") : CourtyardText.Get("The Keep", "山巅古堡");

        float y = DrawRightTitle(w, title);
        string body = selected == "trail" ? CourtyardText.Get("A clean-severed forearm cooling in the mud, with a heavy drag furrow aimed east into the pines.", "泥地里一截正在变冷的齐断前臂，沉重的拖拽沟痕直指东面松林。") :
            selected == "emblem" ? CourtyardText.Get("Chapter silver with its catch-ring wrenched open—Elias's baldric mark, dropped beside the raid.", "教团银质十字章，扣环被硬生生扯开——这是 Elias Voss 佩带上的信物，掉在袭击现场旁。") :
            selected == "witness" ? CourtyardText.Get("From behind the stone wall he heard bodies dragged east, and saw a cloaked hunter pass the beasts untouched.", "他在石墙后听见尸体被拖向东方，并亲眼看见一名披斗篷的猎人安然穿过怪物群。") :
            selected == "elias" ? CourtyardText.Get("Chapter veteran who rode to the keep and vanished. His silver lay in the village mud—yet his notches still guide up the ridge.", "骑马前往古堡后失联的教团老兵。他的银章落在村口的泥地里——但他的追踪刻记仍在指引着上山的路。") :
            selected == "villager" ? CourtyardText.Get("Shaken witness behind the garden wall. Heard heavy drags toward the pines and watched a cloaked figure pass untouched.", "躲在菜园石墙后瑟瑟发抖的幸存者，听见朝松林拖去的重物声，并目睹那道披斗篷的身影毫发无损地经过。") :
            selected == "village" ? CourtyardText.Get("Boarded shutters and frost. What began on the pine road reached the well-yard last night.", "木板钉死的窗棂与寒霜。从松林小路开始的灾祸，昨晚终于蔓延到了水井院落。") :
            selected == "forest" ? CourtyardText.Get("Cold mist between the pines. Every smear and drag furrow climbs straight toward the keep.", "松林间弥漫着刺骨的冷雾。每一道血渍与拖拽沟痕都笔直通往山巅古堡。") :
            CourtyardText.Get("Silent above the treeline. Elias's three blade-notches still mark the gate—though I no longer know his allegiance.", "林线之上死寂无声。Elias Voss 留下的三道刀痕仍在标记着城堡大门——只是我已不知他究竟站在哪一边。");

        return DrawIlluminatedParagraph(y, w, body);
    }

    // ===================== INK & PARCHMENT DRAWING HELPERS =====================
    float DrawIlluminatedParagraph(float y, float w, string body)
    {
        if (string.IsNullOrEmpty(body)) return y;
        if (!CourtyardText.Chinese && body.Length > 1)
        {
            // Illuminated gothic drop-cap first letter + clean book body serif
            string first = body.Substring(0, 1);
            string rest = body.Substring(1);
            GUI.Label(new Rect(0, y - 8, 40, 50), first, TitleInk(42, InkCrimson));
            GUIStyle bodyStyle = BodyInk(18, InkDark);
            float h = bodyStyle.CalcHeight(new GUIContent("    " + rest), w - 6f);
            GUI.Label(new Rect(30, y + 4, w - 32f, h + 6f), rest, bodyStyle);
            return y + Mathf.Max(48f, h + 16f);
        }
        GUIStyle s = BodyInk(18, InkDark);
        float fullH = s.CalcHeight(new GUIContent(body), w);
        GUI.Label(new Rect(0, y, w, fullH + 6f), body, s);
        return y + fullH + 18f;
    }

    float DrawInkSection(float x, float y, float w, string heading, string content, bool crimsonAccent)
    {
        GUIStyle detail = BodyInk(16, InkDark);
        float height = detail.CalcHeight(new GUIContent(content), w - 20f);
        StoryUi.Fill(new Rect(x, y + 3, 2.5f, height + 24f), crimsonAccent ? InkCrimson : InkGold);
        GUI.Label(new Rect(x + 14f, y, w - 16f, 20f), heading, StampInk(12, crimsonAccent ? InkCrimson : InkSepia));
        GUI.Label(new Rect(x + 14f, y + 21f, w - 16f, height + 4f), content, detail);
        return y + height + 34f;
    }

    float DrawInkNote(float y, float w, string text, bool warning)
    {
        GUIStyle s = ScriptInk(16, warning ? InkCrimson : InkSepia);
        float h = s.CalcHeight(new GUIContent(text), w - 18f);
        StoryUi.Fill(new Rect(0, y + 4f, w, h + 16f), warning ? new Color(.52f, .10f, .09f, .08f) : new Color(.35f, .24f, .14f, .07f));
        GUI.Label(new Rect(10f, y + 10f, w - 18f, h + 4f), text, s);
        return y + h + 24f;
    }

    bool DrawParchmentChoice(float x, float y, float w, string label)
    {
        Rect r = new Rect(x, y, w, 40f);
        bool hover = r.Contains(Event.current.mousePosition);
        StoryUi.Fill(r, hover ? new Color(.52f, .10f, .09f, .14f) : new Color(.25f, .17f, .10f, .07f));
        DrawInkFrame(r, hover ? InkCrimson : new Color(.35f, .24f, .14f, .45f));
        GUI.Label(new Rect(r.x + 12f, r.y + 8f, 24f, 26f), hover ? "✦" : "◇", BodyInk(16, hover ? InkCrimson : InkGold));
        GUI.Label(new Rect(r.x + 38f, r.y + 9f, r.width - 48f, 26f), label, ScriptInk(18, hover ? InkCrimson : InkDark));
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    float DrawInkEntryRow(float x, float y, float w, string id, string title, bool forceUnread = false, string tag = null)
        => DrawInkEntryRowCompact(x, y, w, 30f, id, title, forceUnread, tag);

    float DrawInkEntryRowCompact(float x, float y, float w, float rowH, string id, string title, bool forceUnread = false, string tag = null)
    {
        Rect r = new Rect(x, y, w, rowH);
        bool active = selected == id;
        bool isUnread = forceUnread || HasUnreadIn(id);
        bool hover = r.Contains(Event.current.mousePosition);

        if (active)
            StoryUi.Fill(r, new Color(.52f, .10f, .09f, .12f));
        else if (hover)
            StoryUi.Fill(r, new Color(.35f, .24f, .14f, .09f));

        float topPad = Mathf.Max(2f, (rowH - 22f) * .5f);
        GUI.Label(new Rect(x + 4f, y + topPad, 20f, 22f), active ? "✒" : "•", BodyInk(15, active ? InkCrimson : InkSepia));
        GUI.Label(new Rect(x + 26f, y + topPad, w - 92f, 22f), title, ScriptInk(rowH < 27f ? 15 : 17, active ? InkCrimson : InkDark));

        if (isUnread)
            GUI.Label(new Rect(x + w - 42f, y + topPad, 38f, 22f), "◆", StampInk(13, InkCrimson, TextAnchor.UpperRight));
        else if (!string.IsNullOrEmpty(tag))
            GUI.Label(new Rect(x + w - 72f, y + topPad + 1f, 68f, 20f), tag, StampInk(11, tag == "✓" ? InkGold : InkCrimson, TextAnchor.UpperRight));

        if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            SelectArticle(id);
        return y + rowH + 1f;
    }

    void DrawParchmentZone(Rect r, string title)
    {
        StoryUi.Fill(r, new Color(.35f, .24f, .14f, .07f));
        DrawInkFrame(r, new Color(.32f, .22f, .13f, .42f));
        GUI.Label(new Rect(r.x + 6, r.y + 5, r.width - 12, 18), title, StampInk(10, InkSepia, TextAnchor.UpperCenter));
    }

    void DrawInkedPivotH(float x1, float x2, float cy, string label, bool isOpen)
    {
        Color c = isOpen ? InkGold : InkCrimson;
        if (isOpen)
        {
            StoryUi.Fill(new Rect(x1, cy - 1.5f, x2 - x1, 3f), c);
            GUI.Label(new Rect(x1 - 4f, cy + 8f, x2 - x1 + 8f, 20f), label, StampInk(10, c, TextAnchor.UpperCenter));
        }
        else
        {
            float mx = (x1 + x2) * .5f;
            StoryUi.Fill(new Rect(mx - 2f, cy - 18f, 4f, 36f), c);
            GUI.Label(new Rect(x1 - 8f, cy + 20f, x2 - x1 + 16f, 20f), label, StampInk(10, c, TextAnchor.UpperCenter));
        }
    }

    void DrawInkedPivotV(float cx, float y1, float y2, string label, bool isOpen)
    {
        Color c = isOpen ? InkGold : InkCrimson;
        if (isOpen)
        {
            StoryUi.Fill(new Rect(cx - 1.5f, y1, 3f, y2 - y1), c);
        }
        else
        {
            float my = (y1 + y2) * .5f;
            StoryUi.Fill(new Rect(cx - 24f, my - 2f, 48f, 4f), c);
        }
        GUI.Label(new Rect(cx + 28f, (y1 + y2) * .5f - 10f, 52f, 20f), label, StampInk(10, c));
    }

    void DrawInkLink(Vector2 a, Vector2 b, bool active)
    {
        Color c = active ? new Color(.48f, .14f, .10f, .82f) : new Color(.36f, .28f, .18f, .38f);
        float w = active ? 2f : 1f;
        float midX = (a.x + b.x) * .5f;
        float xL = Mathf.Min(a.x, midX), xR = Mathf.Max(a.x, midX);
        if (xR - xL > .5f) StoryUi.Fill(new Rect(xL, a.y - w * .5f, xR - xL, w), c);
        float yT = Mathf.Min(a.y, b.y), yB = Mathf.Max(a.y, b.y);
        if (yB - yT > .5f) StoryUi.Fill(new Rect(midX - w * .5f, yT, w, yB - yT), c);
        float x2L = Mathf.Min(midX, b.x), x2R = Mathf.Max(midX, b.x);
        if (x2R - x2L > .5f) StoryUi.Fill(new Rect(x2L, b.y - w * .5f, x2R - x2L, w), c);
    }

    void DrawInkNode(float x, float y, float w, float h, string label, bool active, string targetArticle, bool crimson = false)
    {
        Rect r = new Rect(x, y, w, h);
        Color fill = crimson && active ? new Color(.52f, .10f, .09f, .16f)
            : active ? new Color(.56f, .40f, .15f, .15f)
            : new Color(.24f, .18f, .12f, .05f);
        Color border = crimson && active ? InkCrimson
            : active ? InkGold
            : new Color(.38f, .28f, .18f, .40f);
        StoryUi.Fill(r, fill);
        DrawInkFrame(r, border);
        GUI.Label(new Rect(r.x + 5, r.y + 2, r.width - 10, r.height - 4), label,
            StampInk(11, crimson && active ? InkCrimson : active ? InkDark : InkFaded, TextAnchor.MiddleCenter));
        if (!string.IsNullOrEmpty(targetArticle) && active && GUI.Button(r, GUIContent.none, GUIStyle.none))
            SelectArticle(targetArticle);
    }

    void StampWaxSeal(float x, float y)
    {
        if (!waxSealTex) return;
        GUI.DrawTexture(new Rect(x, y, 82f, 82f), waxSealTex);
        GUI.Label(new Rect(x + 12f, y + 25f, 58f, 32f), CourtyardText.Get("SEALED", "已印"),
            StampInk(11, new Color(.94f, .86f, .72f, .92f), TextAnchor.MiddleCenter));
    }
}
