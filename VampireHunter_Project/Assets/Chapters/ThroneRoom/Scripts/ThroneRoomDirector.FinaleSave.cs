using System;
using System.IO;
using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector
{
    enum FinaleStance { Undecided, Accept, Reject }
    internal enum FinaleEnding { None, Humanity, Inheritance, TooLate }

    [Serializable]
    sealed class FinaleCheckpoint
    {
        public int version;
        public bool locked;
        public bool fallenBeforeDialogue;
        public int fragments;
        public float corruption;
        public FinaleStance stance;
        public FinaleEnding ending;
        public bool permanentlyFallen;
    }

    const int FinaleSaveVersion = 1;
    const string FinaleSaveError = "Could not save the checkpoint. Try again.";
    FinaleCheckpoint checkpoint;
    FinaleCheckpoint pendingVictory;
    string finaleSaveError;
    ThroneRoomEndingCinematic endingCinematic;
    bool endingCinematicQueued;

    static string FinaleSavePath
    {
        get
        {
            var runDirectory = DemoChapterRun.DirectoryFor("Finale");
            if (!string.IsNullOrEmpty(runDirectory)) return Path.Combine(runDirectory, "ThroneRoomFinale.json");
#if UNITY_EDITOR
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ThroneRoomFinale.json"));
#else
            return Path.Combine(RunStorage.Root, "ThroneRoomFinale.json");
#endif
        }
    }

    bool FallenBeforeDialogue => checkpoint != null && checkpoint.locked
        ? checkpoint.fallenBeforeDialogue
        : preBossPermanentFallen || startingCorruption >= fallenThreshold;
    bool finalShotStarted;

#if UNITY_EDITOR
    bool useTemporaryCheckpoint;
    public void UseTemporaryFinaleCheckpointForReview() => useTemporaryCheckpoint = true;
#endif

    static FinaleCheckpoint ReadCheckpoint(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var saved = JsonUtility.FromJson<FinaleCheckpoint>(File.ReadAllText(path));
            if (saved == null || saved.version != FinaleSaveVersion
                || !Enum.IsDefined(typeof(FinaleStance), saved.stance)
                || !Enum.IsDefined(typeof(FinaleEnding), saved.ending)
                || saved.fragments < 0 || saved.fragments > 3
                || !(saved.corruption >= 0f && saved.corruption <= 100f)
                || (saved.ending != FinaleEnding.None && (!saved.locked || saved.stance == FinaleStance.Undecided)))
                return null;
            return saved;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
        {
            Debug.LogWarning("Could not read the throne room checkpoint: " + error.Message);
            return null;
        }
    }

    bool RestoreLockedFinale()
    {
        if (!CourtyardSave.HasSelectedRun) return false;
        var saved = ReadCheckpoint(FinaleSavePath) ?? ReadCheckpoint(FinaleSavePath + ".bak");
        if (saved == null || !saved.locked) return false;
        checkpoint = saved;
        RecordFinale(saved);
        startingCorruption = saved.corruption;
        fragmentsCollected = saved.fragments;
        pendingCorruption = 0f;
        FinalArenaLocked = true;
        if (entryGate) entryGate.SetClosed(true, immediate: true);
        AcceptedPower = saved.stance == FinaleStance.Accept;
        StanceChosen = saved.stance != FinaleStance.Undecided;
        if (saved.ending != FinaleEnding.None) ShowEnding(saved);
        else if (StanceChosen) StartCoroutine(ReturnToCombat());
        else
        {
            stage = ChapterStage.FinalDialogue;
            dialogueLine = 0;
            FrameFinalDialogue();
        }
        return true;
    }

    FinaleCheckpoint CaptureFinale(FinaleStance stance, FinaleEnding ending = FinaleEnding.None, bool fallen = false)
    {
        return new FinaleCheckpoint
        {
            version = FinaleSaveVersion,
            locked = true,
            fallenBeforeDialogue = FallenBeforeDialogue,
            fragments = fragmentsCollected,
            corruption = ending == FinaleEnding.None ? startingCorruption : fallen ? 100f : EffectiveCorruption,
            stance = stance,
            ending = ending,
            permanentlyFallen = fallen
        };
    }

    bool SaveFinale(FinaleCheckpoint saved)
    {
        if (!WriteCheckpoint(saved)) return false;
        checkpoint = saved;
        RecordFinale(saved);
        return true;
    }

    void RecordFinale(FinaleCheckpoint saved)
    {
        if (!CourtyardSave.HasSelectedRun) return;
        var notes = FieldNotesJournal.Ensure();
        notes.Record("room08.locked");
        if (saved.fallenBeforeDialogue) notes.Record("room08.fallen");
        if (saved.stance != FinaleStance.Undecided)
            notes.Record(saved.stance == FinaleStance.Accept ? "room08.accept" : "room08.reject");
        if (saved.ending != FinaleEnding.None)
            notes.Record("room08.ending." + saved.ending);
        var bag = UnifiedGameState.LoadCurrent();
        if (bag.finalArenaLocked == saved.locked && bag.finalStance == (int)saved.stance &&
            bag.preBossPermanentFallen == saved.fallenBeforeDialogue && bag.endingId == (int)saved.ending) return;
        bag.finalArenaLocked = saved.locked;
        bag.preBossPermanentFallen = saved.fallenBeforeDialogue;
        bag.finalStance = (int)saved.stance;
        bag.endingId = (int)saved.ending;
        UnifiedGameState.SaveCurrent();
    }

    void SaveVictory()
    {
        if (pendingVictory == null || !SaveFinale(pendingVictory)) return;
        startingCorruption = checkpoint.corruption;
        pendingCorruption = 0f;
        pendingVictory = null;
        ShowEnding(checkpoint);
    }

    bool WriteCheckpoint(FinaleCheckpoint saved)
    {
        finaleSaveError = null;
#if UNITY_EDITOR
        if (useTemporaryCheckpoint) return true;
#endif
        string path = FinaleSavePath;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var file = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] json = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(saved, true));
                file.Write(json, 0, json.Length);
                file.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(path + ".tmp", path, ReadCheckpoint(path) != null ? path + ".bak" : null);
            else File.Move(path + ".tmp", path);
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
        {
            Debug.LogWarning("Could not save the throne room checkpoint: " + error.Message);
            finaleSaveError = FinaleSaveError;
            return false;
        }
    }

    void ShowEnding(FinaleCheckpoint saved)
    {
        stage = ChapterStage.Ending;
        endingCinematicQueued = true;
        switch (saved.ending)
        {
            case FinaleEnding.Humanity:
                endingTitle = "Humanity";
                break;
            case FinaleEnding.Inheritance:
                endingTitle = "Inheritance";
                break;
            case FinaleEnding.TooLate:
                endingTitle = "Too Late";
                break;
        }
    }

    void StartEndingCinematic()
    {
        endingCinematicQueued = false;
        if (checkpoint == null || player == null || boss == null || chapterCamera == null) return;

        var outcome = ThroneRoomEndingCinematic.Route.Inheritance;
        if (checkpoint.ending == FinaleEnding.Humanity) outcome = ThroneRoomEndingCinematic.Route.Humanity;
        else if (checkpoint.ending == FinaleEnding.TooLate)
            outcome = checkpoint.permanentlyFallen
                ? ThroneRoomEndingCinematic.Route.PermanentFallen
                : ThroneRoomEndingCinematic.Route.IncompleteCure;

        if (endingCinematic == null) endingCinematic = gameObject.AddComponent<ThroneRoomEndingCinematic>();
        endingCinematic.Play(outcome, checkpoint.fragments, player.GetComponent<ThroneRoomPresentation>(),
            boss.GetComponent<ThroneRoomPresentation>(), chapterCamera, entryGate != null ? entryGate.transform : null);
    }
}
}
