using System;
using System.IO;
using UnityEngine;
// Isolated Human demo adapter. Never reads/writes the formal game's save slot.
[Serializable]
public sealed class CourtyardSave
{
    public int schemaVersion = 1;
    public int hp = 100;
    public bool cleared, evidence, inscription, tally;
    public string checkpoint = "room01.entrance";
    public string destination = "Courtyard";
    public string returnScene="Courtyard_Presentation";
    public bool libraryMap, libraryDiary, libraryUnlocked, libraryComplete, libraryEntranceOpened, libraryIntroSeen;
    public bool holyWaterUnlocked, holyWaterPracticed, silverDashUnlocked;
    public int hiddenCommittedC;
    public bool hiddenCPrologueHunt, hiddenCCourtyardConclusion;
    public bool prologueComplete, courtyardConclusion, courtyardIntroSeen;
    public int resumeChapter, arrivedFrom;
    public bool chapterTest, ritualFragment, arrivalPending;
    public DemoChapterHandoff arrival;
    public string[] fieldNotes=new string[0];
    const string DefaultSlot = "courtyard-room01-delivery";
    public static string Slot = DefaultSlot;
    public static bool HasSelectedRun => Slot != DefaultSlot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSlot() => Slot = DefaultSlot;
    const string RunPrefix = "courtyard-run-";
    const string LatestRunKey = "Demo.LatestCourtyardRun";
    public static string PathName => SlotPath(Slot);
    static string SlotPath(string slot) => Path.Combine(RunStorage.Root, slot + ".json");
    public static string NewRunSlot() => RunPrefix + Guid.NewGuid().ToString("N");

    static bool IsRunSlot(string slot) => slot.StartsWith(RunPrefix, StringComparison.Ordinal) &&
        Guid.TryParseExact(slot.Substring(RunPrefix.Length), "N", out _);

    public static void RememberRun()
    {
        if (!IsRunSlot(Slot) || Read().chapterTest) return;
        if (RunStorage.Isolated) { RunStorage.Latest = Slot; return; }
        PlayerPrefs.SetString(LatestRunKey, Slot);
        PlayerPrefs.Save();
    }

    public static bool TryReadLatestRun(out string slot, out CourtyardSave data)
    {
        slot = RunStorage.Isolated ? RunStorage.Latest ?? "" : PlayerPrefs.GetString(LatestRunKey);
        data = IsRunSlot(slot) ? ReadSlot(SlotPath(slot)) : null;
        return data != null && data.prologueComplete;
    }

    public static CourtyardSave Read() => ReadSlot(PathName) ?? new CourtyardSave();

    static CourtyardSave ReadSlot(string filename)
    {
        foreach (var path in new[]{filename,filename+".bak"})
        {
            if (!File.Exists(path)) continue;
            try {
                var data = JsonUtility.FromJson<CourtyardSave>(File.ReadAllText(path));
                if (data != null && data.schemaVersion == 1 && data.hp > 0 && data.hp <= 100 && data.hiddenCommittedC >= 0 && (!data.evidence || data.cleared) && (!data.inscription || data.evidence) && (!data.tally || data.evidence)) return data;
            } catch (Exception ex) { Debug.LogWarning("Courtyard save fallback: " + ex.Message); }
        }
        return null;
    }
    public void Write()
    {
        var temp = PathName+".tmp";
        using (var stream = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
        using (var writer = new StreamWriter(stream)) { writer.Write(JsonUtility.ToJson(this,true)); writer.Flush(); stream.Flush(true); }
        if (File.Exists(PathName)) File.Replace(temp,PathName,PathName+".bak");
        else File.Move(temp,PathName);
    }
}
