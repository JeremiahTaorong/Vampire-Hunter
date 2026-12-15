using System;
using UnityEngine;

/// <summary>
/// Unified non-combat skill loadout & purification relic overlay (R28, R13, R18).
/// Press L outside combat in Crypt (04/05), Chapel (06), or Throne Room (08) to toggle.
/// </summary>
public sealed class SkillLoadoutOverlay : MonoBehaviour
{
    public static SkillLoadoutOverlay Instance { get; private set; }
    public static bool IsOpen => Instance && Instance.open;

    int openedFrame = -1, closedFrame = -1;
    public static bool BlocksInput => IsOpen || (Instance && Instance.closedFrame == Time.frameCount);

    bool open;
    bool inCombat;
    Action onChanged;
    string feedback;
    float feedbackUntil;

    public static SkillLoadoutOverlay Ensure()
    {
        if (!Instance)
        {
            var go = new GameObject("Unified Skill Loadout Overlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SkillLoadoutOverlay>();
        }
        return Instance;
    }

    public void Open(bool combatActive, Action changedCallback = null)
    {
        if (combatActive)
        {
            feedback = T("Cannot swap skills or purify during combat.", "战斗中无法装配技能或使用洁净圣灰。");
            feedbackUntil = Time.unscaledTime + 3.5f;
            return;
        }
        if (FieldNotesJournal.BlocksInput || DemoPauseMenu.BlocksInput || DemoGameplayGate.Traveling) return;
        feedback = null;
        inCombat = false;
        onChanged = changedCallback;
        openedFrame = Time.frameCount;
        open = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        closedFrame = Time.frameCount;
        onChanged = null;
    }

    void Update()
    {
        if (!open || openedFrame == Time.frameCount) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.L))
            Close();
        else if (Input.GetKeyDown(KeyCode.Alpha3)) UseAsh();
    }

    int lastAshFrame = -1;
    internal bool UseAsh()
    {
        if (!open || lastAshFrame == Time.frameCount) return false;
        lastAshFrame = Time.frameCount;
        var state = UnifiedGameState.LoadCurrent();
        feedbackUntil = Time.unscaledTime + 3.5f;
        if (!state.TryUsePurificationRelic(inCombat, out int reduced, out var en, out var zh))
        {
            feedback = T(en, zh);
            return false;
        }
        UnifiedGameState.SaveCurrent();
        feedback = state.AshReceipt(reduced);
        onChanged?.Invoke();
        return true;
    }

    void OnDisable() => Close();

    void OnGUI()
    {
        if (!open) return;
        var state = UnifiedGameState.LoadCurrent();
        var oldMatrix = GUI.matrix;
        int oldDepth = GUI.depth;
        GUI.depth = -900;

        StoryUi.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.01f, 0.008f, 0.007f, 0.84f));
        float scale = Mathf.Min(1.25f, Screen.width / 820f, Screen.height / 620f);
        float w = 740f, h = 540f;
        GUI.matrix = oldMatrix * Matrix4x4.TRS(
            new Vector3((Screen.width - w * scale) * 0.5f, (Screen.height - h * scale) * 0.5f, 0f),
            Quaternion.identity, Vector3.one * scale);

        StoryUi.Panel(new Rect(0, 0, w, h));
        var titleStyle = MakeStyle(26, true, true, TextAnchor.MiddleCenter);
        var sectionStyle = MakeStyle(18, true, true, TextAnchor.MiddleLeft);
        var bodyStyle = MakeStyle(15, false, false, TextAnchor.MiddleLeft);

        GUI.Label(new Rect(28, 18, w - 56, 38), T("HUNTER LOADOUT & RELICS", "技能装配与随身物品"), titleStyle);
        StoryUi.GoldLine(new Rect(240, 58, 260, 4));

        // Summary bar
        string vowText = state.chapelAltarVow == 1
            ? T("Holy Vow", "圣誓")
            : state.chapelAltarVow == 2 ? T("Blood Vow", "血誓") : T("None", "未立誓");
        string summary = string.Format(
            T("Cure {0}/3   ·   Potions {1}/{2}   ·   Ash ×{3}   ·   {4}   ·   Journal [J]",
              "解药碎片  {0}/3   ·   药剂  {1}/{2}   ·   洁净圣灰  ×{3}   ·   {4}   ·   线索见手札 [J]"),
            state.FragmentCount, state.potions, HunterRules.MaxPotions, state.purificationRelics, vowText);
        GUI.Label(new Rect(36, 72, w - 72, 26), summary, MakeStyle(14, false, false, TextAnchor.MiddleCenter));

        // Slot A
        GUI.Label(new Rect(36, 114, w - 72, 26), T("SKILL SLOT A  [Q]", "技能槽 A  [Q]"), sectionStyle);
        bool slotABlood = state.ActiveSlotAIsBlood(false);
        DrawOptionButton(new Rect(36, 146, 326, 78),
            T("Holy Water (Holy)", "圣水（圣系）"),
            T("0 BP · 0 C · 6s CD · Slows & damages foes", "0 血能 · 0 腐化 · 6s 冷却 · 范围伤害并减速"),
            !slotABlood, state.CanUseHolyA, () =>
            {
                state.slotAIsBlood = false;
                UnifiedGameState.SaveCurrent();
                onChanged?.Invoke();
            });
        DrawOptionButton(new Rect(378, 146, 326, 78),
            T("Blood Burst (Blood)", "血爆（血系）"),
            T("20 BP · +8 C · 4.5s CD · Breaks blood shields", "20 血能 · +8 腐化 · 4.5s 冷却 · 高伤并破除血盾"),
            slotABlood, state.CanUseBloodA, () =>
            {
                state.slotAIsBlood = true;
                UnifiedGameState.SaveCurrent();
                onChanged?.Invoke();
            });

        // Slot B
        GUI.Label(new Rect(36, 240, w - 72, 26), T("SKILL SLOT B  [C]", "技能槽 B  [C]"), sectionStyle);
        bool slotBBlood = state.ActiveSlotBIsBlood(false);
        DrawOptionButton(new Rect(36, 272, 326, 78),
            T("Silver Dash (Holy)", "银光冲刺（圣系）"),
            T("0 BP · 0 C · 5s CD · 26 damage along dash", "0 血能 · 0 腐化 · 5s 冷却 · 沿途 26 圣系伤害"),
            !slotBBlood, state.CanUseHolyB, () =>
            {
                state.slotBIsBlood = false;
                UnifiedGameState.SaveCurrent();
                onChanged?.Invoke();
            });
        DrawOptionButton(new Rect(378, 272, 326, 78),
            T("Blood Mist Dash (Blood)", "血雾冲刺（血系）"),
            T("20 BP · +6 C · 3.5s CD · Pierces foes (24) & locks", "20 血能 · +6 腐化 · 3.5s 冷却 · 穿敌(24伤)并破血锁"),
            slotBBlood, state.CanUseBloodB, () =>
            {
                state.slotBIsBlood = true;
                UnifiedGameState.SaveCurrent();
                onChanged?.Invoke();
            });

        bool usable = state.CanUseAsh(inCombat, out string en, out string zh);
        GUI.Label(new Rect(36, 368, w - 72, 26),
            T("CONSECRATED ASH", "洁净圣灰") + "  ×" + state.purificationRelics + "     ·     " +
            (state.infected ? T("Corruption  ", "腐化  ") + state.committedC + "/100" : T("Uninfected", "未感染")), sectionStyle);
        DrawOptionButton(new Rect(36, 398, w - 72, 58),
            usable ? string.Format(T("[3] Use one   ·   Corruption {0} → {1}", "[3] 使用一份   ·   腐化 {0} → {1}"),
                state.committedC, state.committedC - state.AshReduction) : T(en, zh),
            string.Format(T("Outside combat only. Removes up to {0} Corruption. Cure fragments are kept.",
                "仅限脱战后使用，每份最多清除 {0} 点腐化。解药碎片单独保留。"), HunterRules.PurificationRelicReduction),
            false, usable, () => UseAsh(), false);

        if (!string.IsNullOrEmpty(feedback) && Time.unscaledTime < feedbackUntil)
            GUI.Label(new Rect(36, 462, w - 72, 22), feedback, MakeStyle(14, false, true, TextAnchor.MiddleCenter));

        // Close button
        if (DrawSimpleButton(new Rect(w * 0.5f - 105f, 488, 210, 36), T("Close  [L / Esc]", "关闭  [L / Esc]")))
            Close();

        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
    }

    void DrawOptionButton(Rect rect, string title, string desc, bool selected, bool enabled, Action onClick, bool skill = true)
    {
        bool hover = enabled && rect.Contains(Event.current.mousePosition);
        Color border = selected ? StoryUi.Gold : hover ? new Color(0.75f, 0.62f, 0.35f) : new Color(0.28f, 0.24f, 0.19f);
        Color fill = selected ? new Color(0.18f, 0.12f, 0.06f, 0.96f)
            : !enabled ? new Color(0.05f, 0.045f, 0.04f, 0.72f)
            : hover ? new Color(0.14f, 0.10f, 0.06f, 0.94f) : new Color(0.07f, 0.055f, 0.045f, 0.92f);

        StoryUi.Fill(rect, border);
        StoryUi.Fill(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width - 3f, rect.height - 3f), fill);

        var tStyle = MakeStyle(15, true, selected, TextAnchor.UpperLeft);
        var dStyle = MakeStyle(12, false, false, TextAnchor.UpperLeft);
        if (!enabled)
        {
            tStyle.normal.textColor = new Color(.73f,.68f,.6f);
            dStyle.normal.textColor = new Color(.66f,.63f,.57f);
        }

        string tag = !skill ? "" : selected ? T("  [EQUIPPED]", "  [已装配]") : !enabled ? T("  [LOCKED]", "  [不可用]") : "";
        GUI.Label(new Rect(rect.x + 12, rect.y + 8, rect.width - 24, 22), title + tag, tStyle);
        GUI.Label(new Rect(rect.x + 12, rect.y + 32, rect.width - 24, rect.height - 36), desc, dStyle);

        if (enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            onClick?.Invoke();
    }

    bool DrawSimpleButton(Rect rect, string label)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        StoryUi.Fill(rect, hover ? StoryUi.Gold : new Color(0.35f, 0.28f, 0.20f));
        StoryUi.Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
            hover ? new Color(0.24f, 0.14f, 0.07f) : new Color(0.09f, 0.065f, 0.045f));
        GUI.Label(rect, label, MakeStyle(15, true, true, TextAnchor.MiddleCenter));
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    static GUIStyle MakeStyle(int size, bool bold, bool gold, TextAnchor align)
    {
        var style = StoryUi.Text(size, bold, gold);
        style.alignment = align;
        style.wordWrap = true;
        if (CourtyardText.Chinese) style.font = CourtyardText.ChineseFont;
        return style;
    }

    static string T(string en, string zh) => CourtyardText.Get(en, zh);
}
