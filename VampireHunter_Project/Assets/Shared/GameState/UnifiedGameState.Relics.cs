using System;
using UnityEngine;

// Vials are permanent, ash is spent. A claimed ash box must stay empty even at zero stock.
public sealed partial class UnifiedGameState
{
    public const string CourtVial = "room01.cure_fragment", RitualVial = "room05.cure_fragment",
        ChapelVial = "room06.cure_fragment", CourtAsh = "room01.purification_relic", ChapelAsh = "room06.purification_relic";
    public string CureCount => FragmentCount + "/3";
    public int AshReduction => Mathf.Clamp(committedC, 0, HunterRules.PurificationRelicReduction);

    internal void ReconcileRelics()
    {
        fragmentCourtyard |= HasClaimed(CourtVial);
        fragmentCrypt |= HasClaimed(RitualVial);
        fragmentChapel |= HasClaimed(ChapelVial);
        if (fragmentCourtyard) MarkClaimed(CourtVial);
        if (fragmentCrypt) MarkClaimed(RitualVial);
        if (fragmentChapel) MarkClaimed(ChapelVial);
        purificationRelics = Mathf.Max(0, purificationRelics);
    }

    internal void RestoreRelicEvidence(CourtyardSave run)
    {
        if (run == null) return;
        var ids = run.fieldNotes ?? Array.Empty<string>();
        fragmentCourtyard |= Array.IndexOf(ids, "room01.fragment") >= 0;
        fragmentCrypt |= run.ritualFragment || Array.IndexOf(ids, "room05.fragment") >= 0;
        fragmentChapel |= Array.IndexOf(ids, "room06.fragment") >= 0;
        if (Array.IndexOf(ids, "room01.ash") >= 0) MarkClaimed(CourtAsh);
        if (Array.IndexOf(ids, "room06.ash") >= 0) MarkClaimed(ChapelAsh);
        ReconcileRelics();
    }

    public bool ClaimRelic(string id)
    {
        ReconcileRelics();
        switch (id)
        {
            case CourtVial: case RitualVial: case ChapelVial:
                if (!MarkClaimed(id)) return false;
                ReconcileRelics();
                return true;
            case CourtAsh: case ChapelAsh:
                if (!MarkClaimed(id)) return false;
                purificationRelics++;
                return true;
            default: return false;
        }
    }

    public bool CanUseAsh(bool inCombat, out string en, out string zh)
    {
        if (inCombat) { en = "Wait until combat ends."; zh = "战斗结束后才能使用洁净圣灰。"; }
        else if (finalArenaLocked) { en = "The final altar is sealed."; zh = "终局祭坛已封闭，无法再使用洁净圣灰。"; }
        else if (!infected) { en = "No infection to cleanse."; zh = "尚未感染，无需使用洁净圣灰。"; }
        else if (permanentFallen) { en = "Ash cannot reverse a permanent fall."; zh = "已永久堕落，洁净圣灰无法逆转。"; }
        else if (purificationRelics <= 0) { en = "No consecrated ash left."; zh = "已无洁净圣灰。"; }
        else if (committedC <= 0) { en = "Corruption is already at zero."; zh = "腐化已为零，无需使用洁净圣灰。"; }
        else { en = zh = null; return true; }
        return false;
    }

    public string AshReceipt(int reduced) => CourtyardText.Get(
        "Corruption −" + reduced + "  ·  Now " + committedC + "/100  ·  Ash left " + purificationRelics,
        "清除 " + reduced + " 点腐化   ·   当前 " + committedC + "/100   ·   洁净圣灰剩余 " + purificationRelics + " 份");

    public string MissingVials()
    {
        var names = new System.Collections.Generic.List<string>();
        if (!fragmentCourtyard) names.Add(CourtyardText.Get("courtyard ruins", "庭院的礼拜堂废墟"));
        if (!fragmentCrypt) names.Add(CourtyardText.Get("ritual altar", "血祭大厅祭坛"));
        if (!fragmentChapel) names.Add(CourtyardText.Get("west stair alcove in the chapel", "礼拜堂西侧断阶旁"));
        return string.Join(CourtyardText.Get(", ", "、"), names);
    }
}
