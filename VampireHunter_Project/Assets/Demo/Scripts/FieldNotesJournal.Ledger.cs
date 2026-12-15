using UnityEngine;
using VampireHunter.Crypt;

public sealed partial class FieldNotesJournal
{
    static string Note(string en, string zh) => CourtyardText.Get(en, zh);
    bool HasEnding => Has("room08.ending.Humanity") || Has("room08.ending.Inheritance") || Has("room08.ending.TooLate");
    bool HasStance => Has("room08.accept") || Has("room08.reject");
    bool Infected => crypt ? crypt.progress.infected : chapel || throne || Has("room04.seal");
    bool Bound => crypt ? crypt.progress.permanentFallen : chapel ? chapel.Story.State.permanentFallen :
        throne ? throne.preBossPermanentFallen || Has("room08.fallen") : UnifiedGameState.LoadCurrent().permanentFallen;
    int CurrentCorruption => crypt ? crypt.progress.EffectiveC :
        chapel ? Mathf.Min(100, chapel.Story.State.committedC + chapel.Story.PendingC) :
        throne ? Mathf.CeilToInt(throne.EffectiveCorruption) : UnifiedGameState.LoadCurrent().committedC;

    string LibraryLead()
    {
        if (Has("room02.crypt")) return Note("The north stair connects the library and the crypt.", "北梯已通，可在图书馆与地下墓穴之间往返。");
        if (Has("room02.open")) return Note("The mechanism is engaged. Take the north stair.", "开门装置已启动。前往北门，下楼进入墓穴。");
        if (!Has("room02.map") && !Has("room02.diary")) return Note("Look for a floor plan and Elias's diary.", "寻找布局图和 Elias 的日记。");
        if (!Has("room02.map")) return Note("Find the floor plan in the south foyer.", "还缺南侧前厅的布局图。");
        if (!Has("room02.diary")) return Note("Look for the diary in the lower stacks.", "还缺下层书廊的日记。");
        if (InLibraryHall && puzzle && puzzle.ShelvesInPosition)
            return Note("The shelves are aligned. Use the mechanism left of the north door.", "书架已对齐，启动北门左侧的装置。");
        return Note("Align the three shelves, then use the mechanism left of the north door.", "依照布局图调整三道书架，再去启动北门左侧的装置。");
    }

    string CourtLead()
    {
        if (courtyard && courtyard.State != null && !courtyard.State.cleared)
            return Note("Clear the courtyard before examining the ruins.", "先清除庭院里的威胁，再检查废墟。");
        if (!Has("room01.silver")) return Note("Inspect the cuts in the ruined chapel.", "调查庭院内礼拜堂废墟的银痕。");
        if (!Has("room01.tally")) return Note("Check the cart in the west arcade.", "检查西侧回廊的手推车和登记板。");
        if (!Has("room01.warning")) return Note("Read the warning on the mausoleum terrace.", "沿主阶登上陵墓高台，查看碑文。");
        if (!Has("room01.conclusion")) return Note("Compare all three sites on the courtyard page.", "回到庭院页，对照三处物证并确认去向。");
        return Note("Cross the eastern bridge to the library.", "过东桥前往图书馆。");
    }

    string JourneyLead()
    {
        if (throne)
        {
            if (HasEnding) return Note("The confrontation is over.", "对峙已结束。");
            if (HasStance) return Note("Face Elias. The altar has sealed the way back.", "与 Elias 决战。祭坛已封闭退路。");
            if (throne.FinalArenaLocked) return Note("Hear Elias out.", "听完 Elias 的回答。");
            var bag = UnifiedGameState.LoadCurrent();
            if (!throne.IsFallen && !bag.ActiveSlotBIsBlood(false)) return Note("Equip Blood Mist Dash [L].", "先用 [L] 装配血雾冲刺。");
            return Note("Inspect the altar [E] or return through the entrance.", "按 [E] 查看祭坛。确认封闭前，可从入口返回礼拜堂。");
        }
        if (chapel) return chapel.Story.Objective;
        if (crypt) return (CourtyardText.Chinese ? CryptText.T(crypt.ObjectiveText) : crypt.ObjectiveText).Replace('\n',' ');
        if (InLibraryHall) return LibraryLead();
        if (courtyard) return CourtLead();
        if (Has("mentor")) return Note("Follow the trail to the castle.", "循着刻记前往古堡。");
        if (Concluded)
        {
            var flow = prologue ? prologue.GetComponent<DemoPrologueFlow>() : null;
            if (flow && flow.Current == DemoPrologueFlow.Stage.MentorClue) return Note("Examine the hunter's mark.", "查看林路上的猎人刻记。");
            return Note("Follow the trail east into the pines.", "沿拖痕向东上松林山道。");
        }
        return PrologueChoicesReady ? Note("Compare the evidence on the prologue page.", "回到序章页，对照三条线索，推断村民的去向。") :
            Note("Investigate the village and question the witness.", "调查村落，询问幸存者。");
    }

    string AshRules()
    {
        if (throne && throne.FinalArenaLocked) return Note("The altar is sealed. Ash is no longer usable.", "祭坛已封闭，无法再使用圣灰。");
        if (!Infected) return Note("Stored for later. No infection to cleanse.", "尚未感染。圣灰已收进行囊，暂时无需使用。");
        if (Bound) return Note("Ash cannot reverse a permanent fall.", "已永久堕落，圣灰无法逆转。");
        if (!crypt && !chapel && !throne) return Note("Use in the crypt or beyond, out of combat.", "回到墓穴及之后的区域，脱离战斗后可用。");
        if ((crypt && crypt.progress.InCombat) || (chapel && chapel.Story.State.combatInProgress))
            return Note("Wait until combat ends.", "正在战斗，脱战后才能使用。");
        if (UnifiedGameState.LoadCurrent().purificationRelics == 0) return Note("None left. Empty containers stay empty.", "行囊中已无圣灰，取过的银匣不会补充。");
        if (CurrentCorruption <= 0) return Note("No Corruption to cleanse. Save the ash.", "腐化已为零，圣灰留待日后。");
        int amount = Mathf.Min(CurrentCorruption, HunterRules.PurificationRelicReduction);
        return Note("[3] or [L] outside combat. One measure now removes " + amount + " Corruption.",
            "脱战后按 [3] 或用 [L]。现在使用一份可清除 " + amount + " 点腐化。");
    }

    string StatusLine()
    {
        if (!Infected) return Note("Uninfected", "尚未感染");
        string state = Bound ? Note("Permanent fall", "永久堕落") :
            (crypt && crypt.progress.TemporaryFallen) || (chapel && chapel.Story.TemporaryFallen) || (throne && throne.TemporaryFallen)
            ? Note("Temporary fall", "临时堕落") : Note("Infected", "已感染");
        return state + Note("   ·   Corruption  ", "   ·   腐化  ") + CurrentCorruption + "/" + HunterRules.CorruptionMax +
            Note("   ·   Threshold  ", "   ·   堕落阈值  ") + HunterRules.FallenThreshold;
    }

    string VialLine(int index, bool taken, bool known, string place)
    {
        return "0" + index + "    " + (taken ? Note("Taken", "已收取") : known ? Note("Missing", "待寻找") : Note("Unknown", "未发现"))
               + "    " + (known || taken ? place : "—");
    }

    float DrawRelicLedger(float x, float y, float w)
    {
        GUI.Label(new Rect(x, y, w, 42), Note("The hunter's satchel", "猎人的行囊"), TitleInk(26, InkDark));
        y += 46;
        y = DrawInkSection(x,y,w,Note("NEXT STEP","当前目标"),JourneyLead(),true);
        if (!ShowCourtyardEntry && !ShowCryptEntry && !ShowChapelEntry && !ShowThroneEntry)
            return DrawInkSection(x,y,w,Note("FIELD NOTES","记录"),Note("As I investigate, I will set down what the evidence tells me.",
                "沿途发现的物证和随身物品，会和调查所得一同记在这里。"),false);
        var bag = UnifiedGameState.LoadCurrent();
        bool hintCourt = Has("room02.seal") || Has("room05.fragment") || ShowThroneEntry;
        bool hintChapel = Has("room06.stair") || Has("room06.record") || ShowThroneEntry;
        string vials = VialLine(1, bag.fragmentCourtyard, hintCourt, Note("Courtyard · ruined chapel", "庭院 · 礼拜堂废墟")) +
            "\n" + VialLine(2, bag.fragmentCrypt, Has("room05.cleared") || ShowThroneEntry, Note("Ritual hall · altar", "血祭大厅 · 祭坛")) +
            "\n" + VialLine(3, bag.fragmentChapel, hintChapel, Note("Chapel · alcove north of the west stair", "残破礼拜堂 · 西侧断阶北边的壁龛"));
        y = DrawInkSection(x,y,w,Note("CURE FRAGMENTS   ", "解药碎片   ") + bag.CureCount, vials, false);
        string ash = "";
        if (bag.HasClaimed(UnifiedGameState.CourtAsh)) ash += Note("Courtyard · mausoleum   ✓\n","庭院 · 陵墓旁   已取\n");
        if (bag.HasClaimed(UnifiedGameState.ChapelAsh)) ash += Note("Chapel · vestry   ✓\n","礼拜堂 · 东侧圣器室   已取\n");
        else if (Has("room06.vestry") || ShowThroneEntry) ash += Note("Chapel · vestry   Missing\n", "礼拜堂 · 东侧圣器室   待寻找\n");
        if (bag.purificationRelics > 0 || ash.Length > 0 || Infected) ash += AshRules();
        else ash = Note("No ash collected yet.", "尚未拾取。");
        y = DrawInkSection(x,y,w,Note("CONSECRATED ASH   ×", "洁净圣灰   ×") + bag.purificationRelics, ash, false);
        if (Infected) y = DrawInkSection(x,y,w,Note("BLOOD","血咒"),StatusLine(),Bound);
        return y;
    }
}
