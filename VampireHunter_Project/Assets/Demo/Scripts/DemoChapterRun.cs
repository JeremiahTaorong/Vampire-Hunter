using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class DemoChapterHandoff
{
    public int hp = 100;
    public int bp;
    public int committedC;
    public int potions = 2;
    public int purificationRelics;
    public int altarVow;
    public bool infected;
    public bool permanentFallen;
    public bool burstEquipped;
    public bool mistUnlocked;
    public bool slotAIsBlood;
    public bool slotBIsBlood;
}

public static class DemoChapterRun
{
    public const int FallenThreshold = HunterRules.FallenThreshold;
    public static bool EnteringChapelFromFinale { get; set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => EnteringChapelFromFinale = false;
    public const string CryptScene = "Crypt_04_05";
    public const string ChapelScene = "Room06_RuinedChapel";
    public const string FinaleScene = "ThroneRoom";
    public const string CryptPath = "Assets/Crypt/Generated/" + CryptScene + ".unity";
    public const string ChapelPath = "Assets/Room06/Scenes/" + ChapelScene + ".unity";
    public const string FinalePath = "Assets/Chapters/ThroneRoom/Scenes/" + FinaleScene + ".unity";

    public static string DirectoryFor(string chapter) => CourtyardSave.HasSelectedRun
        ? Path.Combine(RunStorage.Root, "DemoChapterRuns", CourtyardSave.Slot, chapter)
        : null;

    public static string SceneFor(int chapter)
    {
        switch (chapter)
        {
            case 0: return CourtyardRegionLink.OrbitPrologueScene;
            case 1:
            case 2: return CourtyardLibraryConnection.FormalScene;
            case 4:
            case 5: return CryptScene;
            case 6: return ChapelScene;
            case 8: return FinaleScene;
            default: return null;
        }
    }

    public static bool CanTravel(int chapter)
    {
        var scene = SceneFor(chapter);
        return scene != null && Application.CanStreamedLevelBeLoaded(scene);
    }

    public static bool Travel(int chapter, DemoChapterHandoff handoff, bool ritualFragment = false)
    {
        if (!CourtyardSave.HasSelectedRun || DemoGameplayGate.Traveling || !CanTravel(chapter)) return false;
        var save = CourtyardSave.Read();
        save.arrivedFrom = save.resumeChapter;
        save.resumeChapter = chapter;
        save.arrival = handoff;
        save.arrivalPending = handoff != null;
        save.ritualFragment |= ritualFragment;
        var unified = UnifiedGameState.LoadCurrent();
        unified.resumeChapter = chapter;
        if (ritualFragment) unified.fragmentCrypt = true;
        if (handoff != null)
        {
            unified.hp = Mathf.Clamp(handoff.hp, 1, unified.MaxHP);
            unified.bp = Mathf.Clamp(handoff.bp, 0, unified.MaxBP(false));
            unified.committedC = Mathf.Clamp(handoff.committedC, 0, HunterRules.CorruptionMax);
            unified.potions = Mathf.Clamp(handoff.potions, 0, HunterRules.MaxPotions);
            // The handoff may predate an ash use. Inventory belongs to the run.
            handoff.purificationRelics = unified.purificationRelics;
            if (handoff.altarVow != 0) unified.chapelAltarVow = handoff.altarVow;
            unified.infected |= handoff.infected;
            unified.permanentFallen |= handoff.permanentFallen;
            if (handoff.burstEquipped) { unified.bloodBurstUnlocked = true; unified.slotAIsBlood = true; }
            if (handoff.mistUnlocked) unified.bloodMistUnlocked = true;
            unified.slotAIsBlood = handoff.slotAIsBlood || unified.slotAIsBlood;
            unified.slotBIsBlood = handoff.slotBIsBlood || unified.slotBIsBlood;
        }
        UnifiedGameState.SaveCurrent();
        if (chapter == 2) save.destination = CourtyardLibraryConnection.HallCheckpoint;
        if (handoff != null && chapter == 2) save.hp = Mathf.Clamp(handoff.hp, 1, 100);
        save.fieldNotes = FieldNotesJournal.Ensure().ExportRecords();
        save.Write();
        EnteringChapelFromFinale = chapter == 6 && save.arrivedFrom == 8;
        return Load(chapter, true);
    }

    public static DemoChapterHandoff Arrival(int chapter)
    {
        if (!CourtyardSave.HasSelectedRun) return null;
        var run = CourtyardSave.Read();
        return run.resumeChapter == chapter && run.arrivalPending ? run.arrival : null;
    }

    public static void ClearArrival(int chapter)
    {
        var save = CourtyardSave.Read();
        if (save.resumeChapter != chapter || save.arrival == null) return;
        save.arrivedFrom = 0;
        save.arrivalPending = false;
        save.Write();
    }

    internal static bool StartPrologue() => !DemoGameplayGate.Traveling && CanTravel(0) && Load(0);

    public static bool Continue()
    {
        if (DemoGameplayGate.Traveling || !CourtyardSave.TryReadLatestRun(out var slot, out var save)) return false;
        int chapter = save.resumeChapter == 0 ? 1 : save.resumeChapter;
        if (!CanTravel(chapter)) return false;
        CourtyardSave.Slot = slot;
        FieldNotesJournal.Ensure().NewGame();
        FieldNotesJournal.Ensure().RestoreJourney(save);
        return Load(chapter);
    }

    public static bool StartTest(int chapter)
    {
        if (!CanTravel(chapter) || DemoGameplayGate.Traveling || chapter == 0) return false;
        CourtyardSave.Slot = CourtyardSave.NewRunSlot();
        FieldNotesJournal.Ensure().NewGame();
        var save = new CourtyardSave { prologueComplete = true, chapterTest = true, resumeChapter = chapter };
        save.hiddenCommittedC = chapter >= 2 ? 10 : 5;
        save.hiddenCPrologueHunt = true;
        if (chapter == 2)
        {
            save.cleared = save.evidence = save.inscription = save.tally = save.courtyardConclusion = true;
            save.holyWaterUnlocked = save.silverDashUnlocked = true;
            save.courtyardIntroSeen = save.libraryEntranceOpened = save.hiddenCCourtyardConclusion = true;
            save.destination = CourtyardLibraryConnection.HallCheckpoint;
            save.fieldNotes = new[] { "room01.silver", "room01.runes", "room01.tally", "room01.warning", "room01.holywater", "room01.silverdash" };
            FieldNotesJournal.Ensure().RestoreRecords(save.fieldNotes);
        }
        if (chapter >= 4)
        {
            save.arrivalPending = true;
            save.arrival = new DemoChapterHandoff
            {
                committedC = chapter == 4 ? 10 : chapter == 6 ? 30 : 22,
                bp = chapter == 4 ? 0 : chapter == 8 ? 40 : 20,
                infected = chapter > 4,
                burstEquipped = chapter > 4,
                mistUnlocked = chapter == 8
            };
            save.ritualFragment = chapter >= 6;
        }
        save.Write();
        UnifiedGameState.ResetForNewRun(chapter);
        return Load(chapter);
    }

    internal static AsyncOperation PendingScene { get; private set; }

    static bool Load(int chapter, bool crossing = false)
    {
        var load = SceneManager.LoadSceneAsync(SceneFor(chapter));
        if (load == null) return false;
        PendingScene = load;
        if (crossing) ChapterPassage.Cross(load,chapter);
        DemoGameplayGate.Traveling = true;
        load.completed += _ =>
        {
            PendingScene = null;
            DemoGameplayGate.Traveling = false;
            DemoGameplayGate.DrainInput();
        };
        Time.timeScale = 1;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        return true;
    }
}
