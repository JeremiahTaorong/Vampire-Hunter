using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireHunter.Crypt;
using VampireHunter.Finale;
using Station=CourtyardLibraryArrival.Station;

// Entered only with an isolated startup probe and the explicit -vh-veil switch.
internal sealed partial class DemoChapterStartupProbe
{
    void Shot(string label)
    {
        SceneViewEvidence.Save(Path.Combine(output,label+".png"));
        Debug.Log($"VEIL {label} time={Time.time:F2} contacts={CombatPresence.Contacts} peak={CombatPresence.Peak:F3} particles={CombatPresence.Glowing}");
    }
    IEnumerator CheckRoute()
    {
        if(!RunStorage.Isolated){Finish(false,"Test run needed");yield break;}
        var crypt=FindObjectOfType<CryptChapter>();
        var sequence=FindObjectOfType<CryptCinematics>();
        var playerView=Camera.main.GetComponent<DemoPresentation>();
        float deadline=Time.realtimeSinceStartup+115f;
        if(chapter==4)
        {
            while((!playerView.HasSeen(CryptCinematics.EntranceId) || !crypt.CanBeginAction) && Time.realtimeSinceStartup<deadline)yield return null;
            crypt.Warp(new Vector3(0,0,19.5f));
            yield return new WaitForSecondsRealtime(.5f);
            crypt.Interact("seal");
            if(!sequence.IsPlayingSequence){Finish(false,"Missing seal cinematic");yield break;}
            yield return new WaitForSecondsRealtime(1.5f);Shot("infection-approach");
            yield return new WaitForSecondsRealtime(3.25f);Shot("infection-pulse");
            yield return new WaitForSecondsRealtime(3.6f);Shot("infection-echo");
            yield return new WaitForSecondsRealtime(3.7f);Shot("infection-orbit");
            while(!crypt.CanBeginAction && Time.realtimeSinceStartup<deadline)yield return null;
            if(!crypt.progress.infected || !FieldNotesJournal.Ensure().Has("room04.seal"))
            {Finish(false,"Missing blood seal event");yield break;}
            crypt.Interact("echo");
            yield return new WaitForSecondsRealtime(2.4f);
            crypt.progress.burstEquipped=true;
            crypt.Warp(crypt.preparationSpawn.position);
            yield return new WaitForSecondsRealtime(1.76f);Shot("ritual-title");
            yield return new WaitForSecondsRealtime(2.04f);Shot("ritual-guardian");
            yield return new WaitForSecondsRealtime(1.65f);Shot("ritual-witness");
            yield return new WaitForSecondsRealtime(2.75f);Shot("ritual-return");
        }
        while((sequence.IsPlayingSequence || !crypt.CanBeginAction) && Time.realtimeSinceStartup<deadline)yield return null;
        Debug.Log($"VEIL gate ritual ready={crypt.CanBeginAction} seen={sequence.GuardianSeen} position={crypt.transform.position}");
        if(!crypt.BeginBattle()){Finish(false,"Begin guardian");yield break;}
        yield return new WaitForSecondsRealtime(.55f);
        Shot("ritual-battle");
        int contacts=CombatPresence.Contacts;
        crypt.elite.ReceiveBasicHit(14);
        if(CombatPresence.Contacts!=contacts || !crypt.elite.ReceiveBurst(24))
        {Finish(false,"Guardian ward");yield break;}
        yield return new WaitForSecondsRealtime(.44f);
        crypt.elite.ReceiveBasicHit(CryptElite.EncounterHealth);
        yield return new WaitForSecondsRealtime(.46f);
        Debug.Log($"VEIL ritual contacts={CombatPresence.Contacts-contacts} voicePeak={CombatPresence.Peak:F4}");
        if(!crypt.progress.cleared || CombatPresence.Contacts!=contacts+2 || CombatPresence.Peak<.001f)
        {Finish(false,"Guardian hurt voices");yield break;}
        crypt.Interact("exit");
        if(DemoGameplayGate.Traveling){Finish(false,"Uncleared story exit");yield break;}
        crypt.Interact("fragment");crypt.CloseModal();yield return null;
        crypt.Interact("survivor");crypt.CloseModal();yield return null;
        crypt.GetComponent<DemoHealth>().RestoreChapterHealth(77);
        int hp=crypt.GetComponent<DemoHealth>().Health;
        crypt.Interact("exit");
        if(!DemoGameplayGate.Traveling){Finish(false,"Ritual exit did not open");yield break;}
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(1.86f);Shot("chapel-title");
        var chapel=FindObjectOfType<Room06Chapter>();
        while(chapel && !chapel.Story.State.arrivalSeen && Time.realtimeSinceStartup<deadline)yield return null;
        if(!chapel || chapel.Story.State.hp!=hp || !CourtyardSave.Read().ritualFragment || !FieldNotesJournal.Ensure().Has("room05.witness"))
        {Finish(false,"Arrival from ritual");yield break;}
        if(chapel.Story.IsModal)chapel.Choose(0);
        yield return new WaitForSecondsRealtime(.65f);
        Shot("chapel-reached");yield return new WaitForSecondsRealtime(.2f);
        chapel.Story.Interact("throne");
        if(DemoGameplayGate.Traveling || chapel.Story.IsModal){Finish(false,"Chapel seal bypass");yield break;}
        // Stage the last checkpoint in the isolated test slot. All travel is requested
        // through the regular door actions, including their story and save checks.
        var state=chapel.Story.State;
        state.mistUnlocked=true;
        state.archiveRead=state.vestryRead=state.recordRead=true;
        state.clearedEncounters=15;state.combatCleared=true;
        chapel.Story.BreakSeal();
        chapel.Combat.Fighter.Teleport(Room06World.MainExit+Vector3.back*1.8f);
        yield return new WaitForSecondsRealtime(.7f);
        chapel.Story.Interact("throne");
        yield return new WaitForSecondsRealtime(.3f);Shot("throne-gate");yield return new WaitForSecondsRealtime(.2f);
        chapel.Choose(0);
        if(!DemoGameplayGate.Traveling){Finish(false,"Throne door");yield break;}
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(1.7f);Shot("throne-arrival");
        var director=FindObjectOfType<ThroneRoomDirector>();
        if(!director){Finish(false,"Throne scene missing");yield break;}
        while((director.InArrivalFade || CinematicChapterReveal.BlocksInput || director.InteractionLocksPlayer || director.IsOpeningDialogue) && Time.realtimeSinceStartup<deadline)
        {
            if(director.IsOpeningDialogue)director.AdvanceOpeningForProbe();
            yield return null;
        }
        yield return new WaitForSecondsRealtime(.5f);
        Shot("throne-ready");yield return new WaitForSecondsRealtime(.2f);
        Debug.Log($"VEIL throne ready={director.stage} hp={director.player.health} ritualHP={hp}");
        if(director.stage!=ThroneRoomDirector.ChapterStage.Preparation || director.player.health!=hp)
        {Finish(false,"Missing throne handoff");yield break;}
        var gate=FindObjectOfType<ThroneRoomEntryGate>();
        var approach=Vector3.ProjectOnPlane(director.player.transform.position-gate.transform.position,Vector3.up);
        var pos=gate.transform.position+approach.normalized*1.5f;
        pos.y=director.player.transform.position.y;director.player.transform.position=pos;
        yield return new WaitForSecondsRealtime(.45f);
        if(!gate.InReturnRange(director.player.transform.position)){Finish(false,"Entry gate reach");yield break;}
        director.SendMessage("TryReturnToChapel",SendMessageOptions.RequireReceiver);
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(1.25f);Shot("chapel-north");yield return new WaitForSecondsRealtime(.2f);
        chapel=FindObjectOfType<Room06Chapter>();
        if(!chapel || !chapel.Story.State.sealBroken || Vector3.Distance(chapel.Hunter.position,Room06World.MainExit)>4 ||
            chapel.Story.State.hp!=hp || Camera.main.transform.forward.z>-.4f)
        {Finish(false,"Return to chapel");yield break;}
        chapel.Combat.Fighter.Teleport(Room06World.Spawn);
        yield return new WaitForSecondsRealtime(.4f);
        chapel.Story.Interact("return");
        chapel.Choose(0);
        while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
        yield return new WaitForSecondsRealtime(1.6f);Shot("ritual-reentry");yield return new WaitForSecondsRealtime(.2f);
        crypt=FindObjectOfType<CryptChapter>();
        if(crypt)Debug.Log($"VEIL reverse ritual hp={crypt.GetComponent<DemoHealth>().Health} pos={crypt.transform.position} eye={Camera.main.transform.position} look={Camera.main.transform.forward}");
        Finish(crypt && crypt.CanBeginAction && crypt.progress.fragment && crypt.progress.survivorHeard &&
            crypt.transform.position.z>55 && Camera.main.transform.forward.z<-.4f &&
            crypt.progress.cleared && crypt.GetComponent<DemoHealth>().Health==hp, "Ritual / chapel / throne / chapel / ritual");
    }

    IEnumerator VerifyPassageAndCombat()
    {
        if(!RunStorage.Isolated){Finish(false,"Must isolate saves");yield break;}
        yield return new WaitForSecondsRealtime(.8f);
        Shot("destination");
        if(chapter==4 || chapter==5){yield return CheckRoute();yield break;}
        if(chapter==2)
        {
            var hall=FindObjectOfType<CourtyardLibraryArrival>();
            var puzzle=FindObjectOfType<LibraryHallPuzzle>();
            var agent=hall.GetComponent<NavMeshAgent>();
            var anchor=hall.Anchor(Station.Crypt);
            var axis=(puzzle.doorRight.position-puzzle.doorLeft.position).normalized;
            var north=Vector3.Cross(axis,Vector3.up);
            var stand=anchor.position-north*1.96f;
            Debug.Log($"NORTH {anchor.position} near={stand} origin={hall.transform.position} left={puzzle.doorLeft.position} right={puzzle.doorRight.position}");
            if(!NavMesh.SamplePosition(stand,out var nav,1.3f,agent.areaMask) || !agent.Warp(nav.position))
            {Finish(false,"North gate approach outside navigation");yield break;}
            hall.transform.rotation=Quaternion.LookRotation(north);
            var orbit=Camera.main.GetComponent<DemoCamera>();
            orbit.RestoreConnectionView(hall.transform.eulerAngles.y,orbit.startPitch,false);
            if(hall.Inspect(Station.Crypt)){Finish(false,"Locked gate let player through");yield break;}
            hall.ClosePage();
            hall.Inspect(Station.Map);hall.ClosePage();
            hall.Inspect(Station.Diary);hall.ClosePage();
            if(!puzzle.r1.isOpen)puzzle.r1.Toggle();
            if(puzzle.r2.isOpen)puzzle.r2.Toggle();
            if(puzzle.r3.isOpen)puzzle.r3.Toggle();
            yield return new WaitForSecondsRealtime(1.75f);
            Shot("north-locked");
            if(!hall.Inspect(Station.Drive)){Finish(false,"Drive did not unlock");yield break;}
            hall.ClosePage();
            yield return new WaitForSecondsRealtime(2.2f);
            Shot("north-open");yield return new WaitForSecondsRealtime(.18f);
            var savedHP=hall.GetComponent<DemoHealth>();
            savedHP.RestoreHealth(73);
            if(!hall.TryInspectNearby() || !DemoGameplayGate.Traveling){Finish(false,"Gate not usable after solving");yield break;}
            yield return new WaitForSecondsRealtime(.94f);Shot("stairs");
            yield return new WaitForSecondsRealtime(.49f);Shot("descent");
            float deadline=Time.realtimeSinceStartup+65;
            while((DemoGameplayGate.Traveling || SceneManager.GetActiveScene().name!=DemoChapterRun.CryptScene) && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(1.96f);Shot("title");
            var crypt=FindObjectOfType<CryptChapter>();
            var cameraTrack=FindObjectOfType<CryptCinematics>();
            yield return new WaitForSecondsRealtime(2.6f);Shot("seal");
            yield return new WaitForSecondsRealtime(2.35f);Shot("shoulder");
            while(crypt && !crypt.CanBeginAction && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(.7f);
            Shot("crypt");yield return new WaitForSecondsRealtime(.18f);
            if(!crypt || crypt.GetComponent<DemoHealth>().Health!=73 || !FieldNotesJournal.Ensure().Has("room02.crypt"))
            {Finish(false,"Handoff lost health, journal or scene");yield break;}
            Debug.Log($"VEIL ready={crypt.CanBeginAction} track={cameraTrack.Current} session={crypt.SessionBlocked} gate={DemoGameplayGate.InputBlocked} actor={crypt.transform.position} eye={Camera.main.transform.position}");
            var back=Camera.main.GetComponent<DemoCamera>();
            back.RestoreConnectionView(180,back.startPitch,false);
            yield return new WaitForSecondsRealtime(.54f);
            Shot("south");yield return new WaitForSecondsRealtime(.18f);
            var target=crypt.GetComponent<CryptInteractionFocus>().Select();
            Debug.Log($"VEIL southDoor={(target?target.action:"none")} door={GameObject.Find("Return to library").transform.position}");
            if(target && target.action=="return")target.GetComponent<DemoInteractable>().Activate();
            else {Finish(false,"South gate should be selectable");yield break;}
            if(!DemoGameplayGate.Traveling){Finish(false,"Crypt return blocked");yield break;}
            while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(2.2f);
            var returned=FindObjectOfType<CourtyardLibraryArrival>();
            var save=CourtyardSave.Read();
            Shot("return");yield return new WaitForSecondsRealtime(.27f);
            var nextPuzzle=FindObjectOfType<LibraryHallPuzzle>();
            Vector3 gateCenter=(nextPuzzle.doorLeft.position+nextPuzzle.doorRight.position)*.5f;
            float behind=Vector3.Dot(Camera.main.transform.position-gateCenter,north);
            Debug.Log($"VEIL north travel eye={Camera.main.transform.position} actor={returned.transform.position} behind={behind:F3}");
            if(behind>=-.28f){Finish(false,"Camera outside library wall");yield break;}
            bool ok=returned && save.libraryUnlocked && save.hp==73 && save.resumeChapter==2 &&
                Vector3.Distance(returned.transform.position,returned.Anchor(Station.Crypt).position)<4 &&
                FieldNotesJournal.Ensure().Has("room02.crypt");
            if(!ok){Finish(false,"Return to the north gate");yield break;}
            returned.GetComponent<DemoHealth>().RestoreHealth(61);
            if(!returned.TryInspectNearby() || !DemoGameplayGate.Traveling){Finish(false,"Re-enter the crypt at the same door");yield break;}
            while(DemoGameplayGate.Traveling && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(1.8f);
            crypt=FindObjectOfType<CryptChapter>();
            Shot("reentry");yield return new WaitForSecondsRealtime(.2f);
            Debug.Log($"VEIL reentry={crypt.GetComponent<DemoHealth>().Health} ready={crypt.CanBeginAction}");
            Finish(crypt && crypt.CanBeginAction && crypt.GetComponent<DemoHealth>().Health==61,
                "Library gate / crypt / north gate / reentry");
            yield break;
        }
        if(chapter==6)
        {
            var chapel=FindObjectOfType<Room06Chapter>();
            var fog=UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<VolumetricFogVolumeComponent>();
            Debug.Log($"CHAPEL fog={fog.IsActive()} density={fog.density.value} camera={Camera.main.farClipPlane} horizon={GameObject.Find("The nine bell towers")!=null}");
            var orbit=Camera.main.GetComponent<DemoCamera>();
            if(orbit)
            {
                orbit.RestoreConnectionView(62,orbit.startPitch,false);
                yield return new WaitForSecondsRealtime(.58f);Shot("east");
                orbit.RestoreConnectionView(305,orbit.startPitch,false);
                yield return new WaitForSecondsRealtime(.58f);Shot("west");
                orbit.RestoreConnectionView(0,orbit.startPitch,false);
            }
            var combat=chapel.Combat;
            if(!combat.Fighter.weapon.equipped)
            {
                combat.Fighter.Request(VampireCombatTest.CombatCommand.Equip);
                yield return new WaitForSecondsRealtime(2.1f);
            }
            if(!combat.Busy && !combat.BeginEncounter(1)){Finish(false,"Chapel encounter");yield break;}
            float deadline=Time.realtimeSinceStartup+12;
            while(CombatPresence.Peak<=0 && Time.realtimeSinceStartup<deadline)yield return null;
            Shot("battle");
            if(combat.Enemies.Count==0){Finish(false,"No chapel enemies");yield break;}
            int before=CombatPresence.Contacts;
            var hero=combat.Fighter;
            int hits=hero.HitsDealt;
            float enemyHealth=0;
            foreach(var e in combat.Enemies)enemyHealth+=e.health;
            for(int tries=0;tries<4 && hero.HitsDealt==hits;tries++)
            {
                var actor=combat.Target;
                var towards=Vector3.ProjectOnPlane(actor.transform.position-hero.transform.position,Vector3.up);
                hero.transform.rotation=Quaternion.LookRotation(towards.normalized);
                hero.target=actor;
                bool began=hero.Request(VampireCombatTest.CombatCommand.Light);
                Debug.Log($"VEIL cut {tries} state={hero.State} request={began} range={towards.magnitude:F2} sword={hero.weapon.equipped}");
                deadline=Time.realtimeSinceStartup+1.14f;
                while(hero.HitsDealt==hits && Time.realtimeSinceStartup<deadline)yield return null;
            }
            Shot("impact");
            yield return new WaitForSecondsRealtime(.11f);Shot("spray");
            yield return new WaitForSecondsRealtime(.48f);
            float left=0;foreach(var e in combat.Enemies)left+=e.health;
            Debug.Log($"VEIL blade confirmed={hero.HitsDealt-hits} enemyHP={enemyHealth}->{left} signal={CombatPresence.CutPeak:F3} roar={CombatPresence.VoicePeak:F3}");
            Finish(fog.IsActive() && hero.HitsDealt>hits && left<enemyHealth && CombatPresence.CutPeak>.001f &&
                CombatPresence.VoicePeak>.001f && CombatPresence.Contacts>before,"Chapel fog, monster attack and blade contact");
            yield break;
        }
        if(chapter==8)
        {
            var d=FindObjectOfType<ThroneRoomDirector>();
            var b=d.boss;
            d.stage=ThroneRoomDirector.ChapterStage.BossFight;
            b.BeginCombat();
            b.transform.position=d.player.transform.position+d.player.transform.forward*2.05f;
            b.transform.rotation=Quaternion.LookRotation(-d.player.transform.forward);
            int before=CombatPresence.Contacts;
            if(b.TakeDamage(1) || CombatPresence.Contacts!=before){Finish(false,"Guard counts as flesh");yield break;}
            float deadline=Time.realtimeSinceStartup+18;
            while(!b.IsVulnerable && Time.realtimeSinceStartup<deadline)yield return null;
            if(!b.TakeDamage(b.CurrentHealth)){Finish(false,"Phase one did not expose");yield break;}
            deadline=Time.realtimeSinceStartup+18;
            while(!d.BloodScoreActive && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(.19f);Shot("burst");
            yield return new WaitForSecondsRealtime(.55f);Shot("rose");
            while(d.IsAwakeningCinematic && Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(.56f);Shot("phase2");
            bool music=false;
            foreach(var a in FindObjectsOfType<AudioSource>())
                if(a.clip && a.clip.name=="Awakening" && a.isPlaying && a.volume>.15f)
                {
                    var buf=new float[4096];a.GetOutputData(buf,0);
                    float amp=0;int sample=a.timeSamples;
                    // GetOutputData starts recording its history at the first call.
                    // Span several fresh audio buffers before evaluating signal.
                    for(int i=0;i<10;i++)
                    {
                        yield return new WaitForSecondsRealtime(.05f);
                        a.GetOutputData(buf,0);
                        foreach(float value in buf)amp+=value*value;
                    }
                    float rms=Mathf.Sqrt(amp/(10*buf.Length));
                    music=rms>.001f && a.timeSamples>sample;
                    Debug.Log($"SECOND track={a.clip.name} volume={a.volume:F3} rms={rms:F4} advanced={a.timeSamples-sample}");
                }
            before=CombatPresence.Contacts;
            if(b.TakeDamage(18) || CombatPresence.Contacts!=before){Finish(false,"Ward emitted hit");yield break;}
            b.TryBreakBloodLock(Vector3.back,Vector3.forward);
            yield return new WaitForSecondsRealtime(.12f);Shot("fracture");
            bool hit=b.TakeDamage(20);
            yield return new WaitForSecondsRealtime(.15f);Shot("exposed");
            bool contact=hit && CombatPresence.Contacts>before && CombatPresence.Glowing>0;
            b.ResetForRetry();
            yield return new WaitForSecondsRealtime(2);
            bool restored=false;
            foreach(var a in FindObjectsOfType<AudioSource>())
                if(a.clip && a.clip.name=="Oath" && a.isPlaying && a.volume>.1f)restored=true;
            Debug.Log($"RETRY first={restored} contact={contact} music={music}");
            Finish(restored && contact && music,"Awakening, ward, exposure, retry music");
            yield break;
        }
        Finish(false,"Use chapters 2, 4, 5, 6 or 8");
    }
}
