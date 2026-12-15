using System.IO;
using UnityEngine;
using VampireHunter.Crypt;

public sealed partial class FieldNotesJournal
{
    // Preserve the player's actual discovery order. Navigation uses chapter order,
    // while optional investigations within each chapter follow the saved sequence.
    internal void RestoreJourney(CourtyardSave run)
    {
        RestoreRecords(run.fieldNotes);
        if (run.evidence) { Remember("room01.silver"); Remember("room01.runes"); }
        if (run.tally) Remember("room01.tally");
        if (run.inscription) { Remember("room01.warning"); Remember("room01.trailmark"); }
        if (run.courtyardConclusion) Remember("room01.conclusion");
        if (run.holyWaterUnlocked) Remember("room01.holywater");
        if (run.silverDashUnlocked) Remember("room01.silverdash");
        if (run.libraryMap) Remember("room02.map");
        if (run.libraryDiary) Remember("room02.diary");
        if (run.libraryUnlocked) Remember("room02.open");
        if (run.libraryComplete) Remember("room02.crypt");
        if (!CourtyardSave.HasSelectedRun) return;

        // Older releases only serialized notes at a crossing. Read the same slot's
        // checked chapter snapshots, never the standalone or development saves.
        string cryptPath = Path.Combine(DemoChapterRun.DirectoryFor("Crypt"), "crypt-v1.json");
        if (CryptChapter.ReadJournalProgress(cryptPath) is CryptProgress p)
        {
            Remember("room04.arrival");
            if (p.foundCloth) Remember("room04.cloth");
            if (p.foundChains) Remember("room04.chains");
            if (p.infected) Remember("room04.seal");
            if (p.echoAttuned) Remember("room04.echo");
            if (p.cleared || p.resumeRoom == 5) Remember("room05.arrival");
            if (p.cleared) Remember("room05.cleared");
            if (p.fragment)
            {
                Remember("room05.fragment");
                UnifiedGameState.LoadCurrent().ClaimRelic(UnifiedGameState.RitualVial);
            }
            if (p.survivorHeard) Remember("room05.witness");
        }
        var state = new Room06StorySave(DemoChapterRun.DirectoryFor("Chapel")).Load();
        if (state.arrivalSeen || state.clearedEncounters != 0 || state.archiveRead || state.vestryRead || state.recordRead)
            RecordChapel(state, true);
        SyncRelicNotes();
    }

    void SyncRelicNotes()
    {
        if (!CourtyardSave.HasSelectedRun) return;
        var bag = UnifiedGameState.LoadCurrent();
        if (bag.fragmentCourtyard) Remember("room01.fragment");
        if (bag.HasClaimed(UnifiedGameState.CourtAsh)) Remember("room01.ash");
        if (bag.fragmentCrypt) Remember("room05.fragment");
        if (bag.fragmentChapel) Remember("room06.fragment");
        if (bag.HasClaimed(UnifiedGameState.ChapelAsh)) Remember("room06.ash");
    }

    internal void RecordChapel(Room06StoryState state, bool restoring = false)
    {
        void Seen(bool known, string id)
        {
            if (!known) return;
            if (restoring) Remember(id);
            else Record(id);
        }
        Seen(state.arrivalSeen || state.clearedEncounters != 0, "room06.arrival");
        Seen((state.clearedEncounters & 1) != 0, "room06.forecourt");
        Seen(state.archiveRead, "room06.archive");
        Seen(state.vestryRead, "room06.vestry");
        Seen(state.towerDiscovered, "room06.stair");
        Seen(state.recordRead, "room06.record");
        Seen(state.fontUsed, "room06.font");
        Seen(state.altar == 1, "room06.holy");
        Seen(state.altar == 2, "room06.blood");
        Seen(state.mistUnlocked, "room06.mist");
        Seen(state.sealBroken, "room06.seal");
        Seen((state.clearedEncounters & 8) != 0, "room06.guardian");
        Seen(state.chapterComplete, "room06.complete");
    }

    internal void ResetChapelNotes()
    {
        bool Removed(string id) => (id.StartsWith("room06.") && id != "room06.fragment" && id != "room06.ash")
                                  || id.StartsWith("room08.");
        chronology.RemoveAll(Removed);
        discovered.RemoveWhere(Removed);
        unread.RemoveWhere(Removed);
        dirtySlot = CourtyardSave.Slot;
    }

    // Coalesce simultaneous observations. The prologue, courtyard and hall own
    // live save objects and export notes themselves. Never replace those objects.
    void FlushLateChapterNotes()
    {
        if (dirtySlot == null) return;
        string slot = dirtySlot;
        dirtySlot = null;
        if (!CourtyardSave.HasSelectedRun || slot != CourtyardSave.Slot || DemoGameplayGate.Traveling) return;
        var run = CourtyardSave.Read();
        if (run.resumeChapter < 4) return;
        run.fieldNotes = ExportRecords();
        run.Write();
    }

    void OnApplicationQuit() => FlushLateChapterNotes();
}
