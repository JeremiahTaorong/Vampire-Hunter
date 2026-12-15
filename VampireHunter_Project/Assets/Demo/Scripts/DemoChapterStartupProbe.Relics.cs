using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using VampireHunter.Crypt;
using VampireHunter.Finale;
using Station = CourtyardLibraryArrival.Station;

// One opt-in transit through the shipped scenes. Never use a real slot or replay the fights.
internal sealed partial class DemoChapterStartupProbe
{
    int relicChecks, relicFailures;

    void ConfirmRelic(bool ok, string checkpoint)
    {
        ++relicChecks;
        if (!ok) ++relicFailures;
        Debug.Log("RELIC " + (ok ? "OK " : "FAIL ") + checkpoint);
    }

    IEnumerator RelicFrame(string label, float settle = .28f)
    {
        yield return new WaitForSecondsRealtime(settle);
        Shot(label);
        yield return new WaitForSecondsRealtime(.2f);
    }

    IEnumerator ReadFieldNotes(string label, bool analysis)
    {
        var notes = FieldNotesJournal.Ensure();
        notes.Open();
        ConfirmRelic(FieldNotesJournal.IsOpen, label + " opens");
        if (!FieldNotesJournal.IsOpen) yield break;
        yield return RelicFrame(label, 1.34f);
        if (analysis)
        {
            notes.SelectArticle("story");
            yield return RelicFrame(label + "-analysis", .55f);
        }
        notes.Close();
        yield return new WaitForSecondsRealtime(.8f);
    }

    void TestRelicRules()
    {
        var old = new UnifiedGameState();
        old.claimedPickupIds.Add(UnifiedGameState.CourtVial);
        old.RestoreRelicEvidence(new CourtyardSave { ritualFragment = true, fieldNotes = new[] { "room06.fragment", "room01.ash" } });
        ConfirmRelic(old.FragmentCount == 3 && !old.ClaimRelic(UnifiedGameState.CourtAsh) && old.purificationRelics == 0,
            "legacy evidence merged without reviving spent ash");
        var bag = new UnifiedGameState { committedC = 4 };
        bag.ClaimRelic(UnifiedGameState.CourtAsh);
        bool Use(bool busy) => bag.TryUsePurificationRelic(busy, out _, out _, out _);
        ConfirmRelic(!Use(false) && bag.purificationRelics == 1, "uninfected keeps stock");
        bag.infected = true;
        ConfirmRelic(!Use(true) && bag.purificationRelics == 1, "combat keeps stock");
        bag.permanentFallen = true;
        ConfirmRelic(!Use(false) && bag.purificationRelics == 1, "permanent fall keeps stock");
        bag.permanentFallen = false;
        bag.committedC = 0;
        ConfirmRelic(!Use(false) && bag.purificationRelics == 1, "zero corruption keeps stock");
        bag.committedC = 4;
        ConfirmRelic(bag.TryUsePurificationRelic(false, out var n, out _, out _) && n == 4 && bag.committedC == 0 &&
            bag.purificationRelics == 0, "four corruption removes exactly four");
        bag.committedC = 20;
        ConfirmRelic(!Use(false) && bag.committedC == 20, "empty stock gives no benefit");
        bag.ClaimRelic(UnifiedGameState.ChapelAsh);
        bag.finalArenaLocked = true;
        ConfirmRelic(!Use(false) && bag.purificationRelics == 1, "sealed arena rejects ash");
        bool valid = true;
        for (int fragments=0; fragments<=3; ++fragments)
        for (int flags=0; flags<8; ++flags)
        {
            bool before=(flags&1)!=0, accept=(flags&2)!=0, after=(flags&4)!=0;
            var result=ThroneRoomDirector.DecideEnding(before,accept,after,fragments);
            valid &= (result==ThroneRoomDirector.FinaleEnding.Humanity)==(!before && !after && !accept && fragments==3) &&
                (result==ThroneRoomDirector.FinaleEnding.Inheritance)==(!before && accept) &&
                result!=ThroneRoomDirector.FinaleEnding.None;
        }
        ConfirmRelic(valid,"32 ending inputs, original choice and corruption rules");
    }

    static void AimAtRelic(Transform hunter, Vector3 point, DemoCamera orbit)
    {
        var direction=Vector3.ProjectOnPlane(point-hunter.position, Vector3.up);
        if (direction.sqrMagnitude < .01f) return;
        hunter.rotation=Quaternion.LookRotation(direction);
        if (orbit) orbit.RestoreConnectionView(hunter.eulerAngles.y, 12f, false);
    }

    // Chapel-only delta: test the alternative west-first reveal and measure the two plinths
    // without a second trip through the castle or repeating the inventory and ending matrix.
    IEnumerator VerifyChapelLayout()
    {
        var chapel=FindObjectOfType<Room06Chapter>();
        if (!chapel || !chapel.Story || !CourtyardSave.Read().chapterTest)
        { Finish(false,"Missing isolated chapel fixture"); yield break; }
        var story=chapel.Story;
        var notes=FieldNotesJournal.Ensure();
        chapel.Cinematics.Cancel(true);
        story.State.clearedEncounters=7;
        story.Save();
        story.Interact("archive");
        ConfirmRelic(story.Text.Contains("东侧") && !story.Text.Contains("两夜") &&
            !notes.AnalysisFor("chapel").Contains("两夜"), "west first reserves the date comparison");
        story.Close();
        story.Interact("record");
        ConfirmRelic(story.Text.Contains("东侧") && !story.State.recordRead,"lectern names the missing wing");
        story.Close();
        story.Interact("vestry");story.Close();
        story.Interact("bell");story.Close();
        story.Interact("record");story.Choose(0);
        ConfirmRelic(!Room06Localization.Text(story.Text).Contains("两夜") && !notes.AnalysisFor("chapel").Contains("两夜"),
            "second page leaves the date unresolved");
        story.Choose(0);
        ConfirmRelic(Room06Localization.Text(story.Text).Contains("两夜") && notes.AnalysisFor("chapel").Contains("两夜"),
            "page three and notes agree on the date");
        yield return RelicFrame("date",.6f);
        story.Close();
        chapel.Cinematics.Cancel(true);
        yield return new WaitForSecondsRealtime(.4f);
        chapel.OpenMap();
        yield return RelicFrame("map");
        chapel.Resume();
        foreach(string id in new[]{"cureFragment","purificationRelic"})
        {
            bool west=id=="cureFragment";
            var root=chapel.World.Target(id);
            int i=System.Array.IndexOf(Room06Chapter.Sites,id);
            var point=chapel.SitePoint(i);
            var blocked=Physics.OverlapBox(point+Vector3.up*.66f,new Vector3(.34f,.6f,.34f),Quaternion.identity,
                ~0,QueryTriggerInteraction.Ignore).Where(c=>!c.transform.IsChildOf(root)).Select(c=>c.name).ToArray();
            ConfirmRelic(blocked.Length==0,id+" clear of stonework "+string.Join(",",blocked));
            var stand=point+(west?new Vector3(1.23f,0,-1.53f):new Vector3(-.72f,0,-1.84f));
            var route=new NavMeshPath();
            bool complete=NavMesh.SamplePosition(stand,out var hit,.45f,NavMesh.AllAreas) &&
                NavMesh.CalculatePath(new Vector3(0,0,-3),hit.position,NavMesh.AllAreas,route) &&
                route.status==NavMeshPathStatus.PathComplete;
            ConfirmRelic(complete,id+" reachable from crossing");
            chapel.Combat.Fighter.Teleport(stand);
            chapel.Cinematics.Cancel(true);
            AimAtRelic(chapel.Hunter,point,chapel.Combat.Motion.DemoView);
            chapel.Combat.Motion.DemoView.RestoreConnectionView(chapel.Hunter.eulerAngles.y-32f,17f,false);
            yield return RelicFrame(west?"west-vial":"east-ash",1.02f);
            var eye=chapel.View.transform.position;
            var line=point+Vector3.up*(west?1.06f:.866f)-eye;
            bool hitTarget=Physics.Raycast(eye,line.normalized,out var target,line.magnitude+.1f,~0,
                QueryTriggerInteraction.Ignore) && target.transform.IsChildOf(root);
            ConfirmRelic(chapel.Nearby==i && hitTarget,id+" click ray "+(target.collider?target.collider.name:"none")+" nearby="+chapel.Nearby);
            chapel.Visit(i);
            if(story.IsModal)chapel.Choose(0);
            chapel.Cinematics.Cancel(true);
            yield return new WaitForSecondsRealtime(.3f);
        }
        chapel.OpenMap();
        yield return RelicFrame("map-after");
        chapel.Resume();
        Finish(relicFailures==0,$"Chapel layout and sequence {relicChecks-relicFailures}/{relicChecks}");
    }

    IEnumerator VerifyRelics()
    {
        if (RunStorage.Isolated && chapter==6) { yield return VerifyChapelLayout(); yield break; }
        if (!RunStorage.Isolated || chapter != 2 || !CourtyardSave.HasSelectedRun || !CourtyardSave.Read().chapterTest)
        { Finish(false,"This route requires the isolated hall fixture."); yield break; }
        TestRelicRules();
        var notes=FieldNotesJournal.Ensure();
        var bag=UnifiedGameState.LoadCurrent();
        var court=FindObjectOfType<CourtyardChapter>();
        var hall=FindObjectOfType<CourtyardLibraryArrival>();
        var display=court.GetComponent<CourtyardPresentation>();
        var agent=court.GetComponent<NavMeshAgent>();
        var camera=Camera.main.GetComponent<DemoCamera>();
        var hallPos=agent.transform.position;
        RunStorage.ReducedMotion = true;
        notes.RestoreRecords(new[]{"trail","emblem","witness","forest","mentor","room01.trailmark","room01.conclusion"});
        ConfirmRelic(notes.Concluded && !notes.Has("room04.seal"),"prior deduction restored, no future seal");
        ConfirmRelic(display.InteractionLabel(CourtyardInteraction.Kind.ReturnDoor)=="返回山脊林路","return prompt preserved");
        foreach (var kind in new[]{CourtyardInteraction.Kind.CureFragment,CourtyardInteraction.Kind.PurificationRelic})
        {
            var site=court.Interactions.FirstOrDefault(i=>i && i.kind==kind);
            if(!site){ConfirmRelic(false,"missing "+kind);continue;}
            var target=site.transform.position;
            bool atSite=false;
            for(int a=0;a<12 && !atSite;a++)
            {
                var stand=target+Quaternion.Euler(0f,a*30f,0f)*Vector3.back*1.55f;
                if(!NavMesh.SamplePosition(stand,out var hit,.57f,agent.areaMask) || Vector3.Distance(hit.position,target)>2.12f)continue;
                atSite=agent.Warp(hit.position);
            }
            AimAtRelic(agent.transform,target,camera);
            string text=display.InteractionLabel(kind);
            yield return RelicFrame(kind==CourtyardInteraction.Kind.CureFragment?"01-court-vial":"02-court-ash",.82f);
            ConfirmRelic(atSite && court.Nearby==site && text==(kind==CourtyardInteraction.Kind.CureFragment ? "拾取解药碎片":"拾取洁净圣灰"),
                kind+" focus "+text+" nearby="+(court.Nearby?court.Nearby.kind.ToString():"none")+" at "+target);
            bool took=court.Interact(kind);
            var visual=site.GetComponentInChildren<GothicRelicVisual>(true);
            ConfirmRelic(took && court.IsInteractionCompleted(kind) && !court.Interact(kind) &&
                visual && !visual.GetComponentInChildren<ParticleSystem>(),kind+" removed, second pickup rejected");
        }
        ConfirmRelic(bag.FragmentCount==1 && bag.purificationRelics==1 && notes.HasUnreadIn("courtyard"),"court stock and unread");
        yield return ReadFieldNotes("03-courtyard",true);
        ConfirmRelic(!notes.HasUnreadIn("courtyard"),"viewing clears both pickup badges");
        agent.Warp(hallPos);
        yield return new WaitForSecondsRealtime(.4f);
        var puzzle=FindObjectOfType<LibraryHallPuzzle>();
        hall.Inspect(Station.Map); hall.ClosePage();
        hall.Inspect(Station.Diary); hall.ClosePage();
        hall.Inspect(Station.Seal); hall.ClosePage();
        if(!puzzle.r1.isOpen)puzzle.r1.Toggle();
        if(puzzle.r2.isOpen)puzzle.r2.Toggle();
        if(puzzle.r3.isOpen)puzzle.r3.Toggle();
        yield return new WaitForSecondsRealtime(1.8f);
        bool opened=hall.Inspect(Station.Drive);hall.ClosePage();
        ConfirmRelic(opened && notes.Has("room02.open") && !notes.Has("room02.crypt"),"opener precedes passage");
        yield return ReadFieldNotes("04-library",false);
        if(!hall.Inspect(Station.Crypt)){Finish(false,"Library crossing"); yield break;}
        float end=Time.realtimeSinceStartup+95f;
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<end)yield return null;
        var crypt=FindObjectOfType<CryptChapter>();
        if (!crypt){Finish(false,"Missing crypt scene");yield break;}
        yield return new WaitForSecondsRealtime(.65f);
        while((!crypt.CanBeginAction || DemoPresentation.Active || CinematicChapterReveal.BlocksInput) && Time.realtimeSinceStartup<end)
        {
            var presenter=Camera.main.GetComponent<DemoPresentation>();
            if(presenter && presenter.IsPlaying)presenter.Skip();
            yield return null;
        }
        ConfirmRelic(notes.Has("room02.crypt") && !notes.Has("room05.arrival") && !notes.Has("room04.seal"),"crypt arrival before infection");
        // Seed just the cleared encounter. The pedestal, inventory, testimony and exit stay live.
        var p=crypt.progress;
        p.Infect(); notes.Record("room04.seal");
        p.echoAttuned=true;notes.Record("room04.echo");
        p.burstEquipped=true;
        p.BeginCombat();crypt.Cleared();crypt.ApplyWorld();
        p.resumeRoom=5;notes.Record("room05.arrival");
        var altar=crypt.fragmentObject.transform.position;
        crypt.Warp(new Vector3(altar.x,0,altar.z-1.9f));
        AimAtRelic(crypt.transform,altar,Camera.main.GetComponent<DemoCamera>());
        yield return RelicFrame("05-ritual-vial",.82f);
        var driver=crypt.GetComponent<CryptCombatDriver>();
        var focus=driver.NearestInteraction();
        ConfirmRelic(crypt.fragmentObject.activeInHierarchy && focus && focus.action=="fragment","ritual focus "+driver.InteractionHint);
        crypt.Interact("fragment");
        ConfirmRelic(crypt.ModalOpen && crypt.ModalTitle.Contains("2/3") && bag.FragmentCount==2 &&
            !crypt.fragmentObject.activeSelf && !p.TakeFragment(),"ritual 2/3, no duplicate");
        yield return RelicFrame("06-fragment-count");
        crypt.CloseModal();
        yield return null;
        crypt.Interact("survivor");crypt.CloseModal();
        yield return new WaitForSecondsRealtime(.2f);
        ConfirmRelic(p.fragment && p.survivorHeard && crypt.ObjectiveText.Contains("chapel"),"survivor plus vial unlocks north exit");
        driver.OpenFieldLoadout();
        yield return RelicFrame("07-ash-preview");
        int original=p.committedC;
        bool purified=SkillLoadoutOverlay.IsOpen && SkillLoadoutOverlay.Instance.UseAsh();
        var saved=CryptChapter.ReadJournalProgress(Path.Combine(crypt.SaveDirectory,"crypt-v1.json"));
        ConfirmRelic(purified && p.committedC==original-15 && saved!=null && saved.committedC==p.committedC && bag.purificationRelics==0,"crypt purification saved");
        yield return RelicFrame("08-ash-spent");
        SkillLoadoutOverlay.Ensure().Close();
        yield return new WaitForSecondsRealtime(.22f);
        yield return ReadFieldNotes("09-ritual",false);
        crypt.Interact("exit");
        if(!DemoGameplayGate.Traveling){Finish(false,"Ritual exit");yield break;}
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<end)yield return null;
        var chapel=FindObjectOfType<Room06Chapter>();
        while(chapel && (!chapel.Story || !chapel.Story.State.arrivalSeen || CinematicChapterReveal.BlocksInput) && Time.realtimeSinceStartup<end)yield return null;
        if(!chapel){Finish(false,"Chapel arrival");yield break;}
        var story=chapel.Story;
        if(story.IsModal)chapel.Choose(0);
        chapel.Cinematics.Cancel(true);
        var state=story.State;
        ConfirmRelic(state.committedC==original-15 && bag.purificationRelics==0 && notes.Has("room05.witness"),"chapel handoff did not replenish ash");
        state.clearedEncounters=7;story.Save();
        story.Interact("vestry");story.Close();
        ConfirmRelic(notes.Has("room06.vestry") && !notes.Has("room06.archive") && !notes.Has("room06.record") &&
            !notes.AnalysisFor("chapel").Contains("两夜"),"east first does not reveal the order");
        story.Interact("bell");story.Close();
        chapel.OpenMap();
        yield return RelicFrame("10-chapel-map");
        chapel.Resume();
        foreach(var id in new[]{"purificationRelic","cureFragment"})
        {
            int i=System.Array.IndexOf(Room06Chapter.Sites,id);
            var site=chapel.SitePoint(i);
            var offset=id=="cureFragment"?new Vector3(1.42f,0,-.24f):new Vector3(-.8f,0,-1.22f);
            chapel.Combat.Fighter.Teleport(site+offset);
            AimAtRelic(chapel.Hunter,site,chapel.Combat.Motion.DemoView);
            chapel.Cinematics.Cancel(true);
            yield return RelicFrame(id=="cureFragment"?"12-chapel-vial":"11-chapel-ash",.85f);
            ConfirmRelic(chapel.Nearby==i,"chapel focus "+id+" nearby="+chapel.Nearby+" position="+chapel.Hunter.position);
            chapel.Visit(i);
            ConfirmRelic(!chapel.AvailableSite(i) && chapel.Nearby!=i && story.IsModal && story.Title.Contains(id=="cureFragment"?"3/3":"×1"),
                "chapel pickup "+id+" "+story.Title);
            yield return RelicFrame(id=="cureFragment"?"13-chapel-count":"11b-chapel-ash");
            if(story.IsModal)chapel.Choose(0);
            chapel.Cinematics.Cancel(true);
            yield return new WaitForSecondsRealtime(.2f);
            ConfirmRelic(chapel.Nearby!=i && !chapel.AvailableSite(i),"empty stand ignored "+id);
        }
        story.Interact("archive");story.Close();
        story.Interact("record");story.Choose(0);
        ConfirmRelic(!notes.Has("room06.record") && !state.recordRead,"page two is still incomplete");
        story.Choose(0);story.Close();
        ConfirmRelic(state.recordRead && notes.Has("room06.record") && !state.mistUnlocked,"third page before training");
        story.Interact("training");story.Choose(0);story.Close();
        story.BreakSeal();chapel.Cinematics.Cancel(true);
        yield return new WaitForSecondsRealtime(.45f);
        ConfirmRelic(notes.Has("room06.mist") && notes.Has("room06.seal") && !notes.Has("room06.guardian") && !notes.Has("room06.complete"),
            "crossing seal does not defeat guardian");
        yield return ReadFieldNotes("14-chapel",true);
        state.clearedEncounters=15;state.combatCleared=true;story.Save();
        chapel.Combat.Fighter.Teleport(Room06World.MainExit+Vector3.back*1.8f);
        story.Interact("throne");
        yield return RelicFrame("15-passage");
        if(story.IsModal)chapel.Choose(0);
        if(!DemoGameplayGate.Traveling){Finish(false,"Throne gate");yield break;}
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<end)yield return null;
        var director=FindObjectOfType<ThroneRoomDirector>();
        if(!director){Finish(false,"Throne scene");yield break;}
        yield return new WaitForSecondsRealtime(.6f);
        while((director.InArrivalFade || director.InteractionLocksPlayer || director.IsOpeningDialogue) && Time.realtimeSinceStartup<end)
        {
            if(director.IsOpeningDialogue)director.AdvanceOpeningForProbe();
            yield return null;
        }
        ConfirmRelic(director.fragmentsCollected==3 && bag.purificationRelics==1 && notes.Has("room06.guardian") && notes.Has("room06.complete"),"finale inventory and chapel milestone");
        yield return ReadFieldNotes("16-throne",true);
        int before=Mathf.RoundToInt(director.startingCorruption);
        director.OpenFieldLoadout();
        bool used=SkillLoadoutOverlay.IsOpen && SkillLoadoutOverlay.Instance.UseAsh();
        SkillLoadoutOverlay.Ensure().Close();
        yield return new WaitForSecondsRealtime(.3f);
        var run=CourtyardSave.Read();
        var stock=JsonUtility.FromJson<UnifiedGameState>(File.ReadAllText(Path.Combine(RunStorage.Root,"UnifiedRuns",CourtyardSave.Slot+".json")));
        ConfirmRelic(used && run.arrival.committedC==Mathf.Max(0,before-15) && stock.committedC==run.arrival.committedC &&
            stock.FragmentCount==3 && stock.purificationRelics==0,"preparation snapshot matches inventory on disk");
        var pos=director.preparationAltar.position;
        pos.y=director.player.transform.position.y;
        director.player.transform.position=pos+Vector3.back*1.45f;
        yield return new WaitForSecondsRealtime(.3f);
        director.TryBeginFinale(director.player);
        yield return RelicFrame("17-altar",1.15f);
        ConfirmRelic(director.IsAltarInteraction && director.AltarReport().Contains("3/3") &&
            !director.AltarReport().Contains("钟楼"),"altar uses collected total");
        director.CancelAltarInspection();
        var savedNotes=run.fieldNotes;
        ConfirmRelic(System.Array.IndexOf(savedNotes,"room06.vestry") < System.Array.IndexOf(savedNotes,"room06.archive") &&
            savedNotes.Contains("room06.record") && savedNotes.Contains("room08.arrival") && !savedNotes.Contains("room08.accept"),
            "persisted discovery order without future choice");
        notes.NewGame();
        notes.RestoreJourney(run);
        ConfirmRelic(notes.Has("room06.guardian") && notes.Has("room05.witness") && notes.Concluded && notes.Has("room01.ash") &&
            notes.ExportRecords().Distinct().Count()==notes.ExportRecords().Length && notes.UnreadCount==0,"journal restore preserves state without duplicates");
        Finish(relicFailures==0, $"Relics and journal {relicChecks-relicFailures}/{relicChecks}");
    }
}
