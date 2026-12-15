using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using VampireHunter.Finale;

// Editor-only, requires a temporary store. Campaign fixtures set the entrance stats.
// Dialogue, damage acceptance, the phase change, seal crossing, ending and reload all
// run through the shipped director. This is not a manual difficulty test.
[DefaultExecutionOrder(31000)]
sealed partial class DemoChapterIntegrationRunner
{
    // Presentation poses are applied in LateUpdate (200), the held props at 250.
    // In batch mode WaitForEndOfFrame never resumes. Capture after both instead.
    string pendingView;
    IEnumerator ViewAfterPose(string name)
    {
        pendingView = name;
        while (pendingView != null) yield return null;
    }

    void LateUpdate()
    {
        if (pendingView == null) return;
        string name = pendingView;
        pendingView = null;
        if (name.StartsWith("awakening-",StringComparison.Ordinal))
        {
            var face = FindObjectOfType<ThroneRoomDirector>().boss.GetComponent<ThroneRoomPresentation>().EndingMouth;
            Vector3 p = Camera.main.WorldToViewportPoint(face);
            Check(p.z > 0 && p.y > .2f && p.y < .69f && p.x > .18f && p.x < .82f,
                name + " face remains in the shot " + p);
        }
        SceneViewEvidence.Save(Evidence+"/"+name+".png");
    }

    IEnumerator VerifyEndingRoutes()
    {
        if (!RunStorage.Isolated) throw new InvalidOperationException("An isolated profile is required.");
        yield return null;
        var menu = new GameObject("Ending checks").AddComponent<DemoChapterLauncher>();
        Invoke(menu,"Open");
        yield return null;
        Check((bool)Invoke(menu,"Choose",8), "08 launches from the chapter menu");
        scratchSlots.Add(CourtyardSave.Slot);
        yield return SceneReady<ThroneRoomDirector>(DemoChapterRun.FinaleScene);
        yield return RunEnding(ThroneRoomEndingCinematic.Route.Humanity,3,false,false,true);
        yield return Launch(8);
        yield return RunEnding(ThroneRoomEndingCinematic.Route.IncompleteCure,1,false,false,false);
        yield return Launch(8);
        yield return RunEnding(ThroneRoomEndingCinematic.Route.Inheritance,2,true,false,false);
        yield return Launch(8);
        yield return RunEnding(ThroneRoomEndingCinematic.Route.PermanentFallen,3,false,true,false);
    }

    IEnumerator RunEnding(ThroneRoomEndingCinematic.Route expected,int fragments,bool accept,bool fallen,bool retry)
    {
        string route = expected.ToString();
        var room = FindObjectOfType<ThroneRoomDirector>();
        var actor = room.player;
        var boss = room.boss;
        string slot = CourtyardSave.Slot;
        string disk = Path.Combine(DemoChapterRun.DirectoryFor("Finale"),"ThroneRoomFinale.json");
        Check(disk.StartsWith(RunStorage.Root,StringComparison.Ordinal) && !File.Exists(disk), route+" starts in a fresh isolated slot");
        room.fragmentsCollected=fragments;
        room.preBossPermanentFallen=fallen;
        room.startingCorruption=fallen ? 100f : 22f;
        var data=UnifiedGameState.LoadCurrent();
        data.slotAIsBlood = accept;
        data.slotBIsBlood = false;
        UnifiedGameState.SaveCurrent();
        Invoke(room,"EndOpeningDialogue");
        float until=Time.realtimeSinceStartup+22;
        while (room.InteractionLocksPlayer && Time.realtimeSinceStartup<until) yield return null;
        Check(!room.InteractionLocksPlayer && actor.SlotAUsesBlood==(accept || fallen) && actor.SlotBUsesBlood==fallen,
            route+" preparation reflects the equipped skills and form");
        if (retry) yield return ViewAfterPose("preparation");
        var body=actor.GetComponent<CharacterController>();
        body.enabled=false;
        actor.transform.position=room.preparationAltar.position+Vector3.back*1.5f;
        body.enabled=true;
        yield return null;
        if (!fallen)
        {
            room.TryBeginFinale(actor);
            Check(!room.IsAltarInteraction && !room.FinalArenaLocked && !File.Exists(disk),
                route+" silver dash leaves the arena open for a loadout change");
            var loadout=SkillLoadoutOverlay.Ensure();
            loadout.Open(false);
            Check(loadout && SkillLoadoutOverlay.BlocksInput && room.InteractionLocksPlayer,
                route+" loadout consumes input");
            yield return null;
            data.slotBIsBlood=true;
            UnifiedGameState.SaveCurrent();
            loadout.Close();
            Check(!SkillLoadoutOverlay.IsOpen && SkillLoadoutOverlay.BlocksInput,
                route+" closing the overlay also consumes the closing frame");
            yield return null;
        }
        room.TryBeginFinale(actor);
        Check(room.IsAltarInteraction && !room.FinalArenaLocked,route+" altar asks for confirmation");
        until=Time.realtimeSinceStartup+7;
        while (Camera.main.GetComponent<ThroneRoomCamera>().IsTransitioning && Time.realtimeSinceStartup<until) yield return null;
        yield return null;
        room.TryBeginFinale(actor);
        Check(room.FinalArenaLocked && File.Exists(disk),route+" altar locked after explicit confirmation");
        if(!room.FinalArenaLocked) yield break;
        if (retry)
        {
            // Simulate a pre-fix checkpoint sealed with Silver Dash still selected.
            data.slotBIsBlood=false;
            UnifiedGameState.SaveCurrent();
            var reload=SceneManager.LoadSceneAsync(DemoChapterRun.FinaleScene);
            while(!reload.isDone) yield return null;
            yield return SceneReady<ThroneRoomDirector>(DemoChapterRun.FinaleScene);
            room=FindObjectOfType<ThroneRoomDirector>(); actor=room.player; boss=room.boss;
            Check(room.FinalArenaLocked && !room.StanceChosen && actor.SlotBUsesBlood &&
                !UnifiedGameState.LoadCurrent().slotBIsBlood,
                "Legacy checkpoint provides Mist in the sealed arena without overwriting the equipped skill");
        }
        until=Time.realtimeSinceStartup+12f;
        while(!room.IsAwaitingStance && Time.realtimeSinceStartup<until)
        {
            yield return null;
            Invoke(room,"AdvanceMentorDialogue");
        }
        yield return null;
        Invoke(room,"ChooseStance",accept);
        Check(room.StanceChosen && room.AcceptedPower==accept,route+" dialogue records chosen stance");
        until=Time.realtimeSinceStartup+18f;
        while(!boss.CombatActive && Time.realtimeSinceStartup<until) yield return null;
        Check(boss.CombatActive && room.stage==ThroneRoomDirector.ChapterStage.BossFight,route+" duel starts");
        if(!boss.CombatActive) yield break;
        if (retry)
        {
            room.AddPendingCorruption(8);
            actor.TakeDamage(1000);
            Check(room.stage==ThroneRoomDirector.ChapterStage.Defeated && room.EffectiveCorruption==22f,
                "Defeat discards the uncommitted change");
            yield return new WaitForSecondsRealtime(.85f);
            Invoke(room,"RetryDuel");
            Check(room.stage==ThroneRoomDirector.ChapterStage.BossFight && boss.CombatActive && actor.health==actor.maxHealth,
                "Retry restores the player and reactivates the duel");
            yield return ViewAfterPose("duel");
        }
        until=Time.realtimeSinceStartup+17;
        while(!boss.IsVulnerable && actor.health>0 && Time.realtimeSinceStartup<until) yield return null;
        Check(boss.IsVulnerable && boss.TakeDamage(boss.CurrentHealth) &&
            boss.CurrentPhase==ThroneRoomBoss.Phase.BloodAwakening,route+" hits during a real opening advance the boss phase");
        if (boss.CurrentPhase!=ThroneRoomBoss.Phase.BloodAwakening) yield break;
        Check(room.IsAwakeningCinematic && !boss.TakeDamage(1),route+" awakening protects the transition");
        if (retry)
        {
            float started = Time.unscaledTime;
            foreach (float t in new[]{.95f,1.9f,3.5f,5.12f,6.49f,7.32f})
            {
                while (Time.unscaledTime-started < t) yield return null;
                yield return ViewAfterPose((t>1.5f && t<5.5f ? "awakening-" : "surge-") + Mathf.RoundToInt(t*100));
            }
        }
        until=Time.realtimeSinceStartup+15;
        while (room.IsAwakeningCinematic && Time.realtimeSinceStartup<until) yield return null;
        Check(boss.IsLocked && !boss.TakeDamage(1),route+" blood lock protects the awakened boss");
        yield return null;
        if (retry) yield return ViewAfterPose("lock");
        int bp=actor.blood;
        Invoke(actor,"TriggerSlotB");
        until=Time.realtimeSinceStartup+1.7f;
        while(boss.IsLocked && Time.realtimeSinceStartup<until) yield return null;
        Check(!boss.IsLocked && boss.IsVulnerable && actor.SlotBCooldown>0 &&
            bp-actor.blood==HunterRules.BloodMistCost,route+" C skill crosses the line, consumes BP and starts cooldown");
        if(boss.IsLocked)
        {
            Debug.LogError(route+" failed crossing at "+actor.transform.position+" bp="+actor.blood+" cooldown="+actor.SlotBCooldown);
            yield break;
        }
        Check(boss.TakeDamage(boss.CurrentHealth) && room.IsEnding && File.Exists(disk),route+" exposed boss defeat saves victory");
        yield return null;
        yield return null;
        var film=FindObjectOfType<ThroneRoomEndingCinematic>();
        Check(film && film.IsPlaying && RouteOf(film)==expected,route+" selects its cinematic");
        if(!film) yield break;
        float epilogue = Time.unscaledTime;
        int shot = 0;
        foreach (float t in new[]{1.85f,3.47f,5.57f,7.96f,10.72f})
        {
            while (Time.unscaledTime-epilogue < t) yield return null;
            yield return ViewAfterPose(route+"-"+(++shot));
            if (retry && t > 7.2f)
            {
                var gate = room.entryGate;
                var railing = gate.transform.Find("Moonlit Entry Terrace/Iron balustrade rail");
                Check(railing && !railing.GetComponent<Renderer>().enabled &&
                    GameObject.Find("Causeway") && GameObject.Find("Dawn horizon"),
                    "Dawn swaps the terrace railing for the visible causeway");
                Check(gate && gate.Closure > .99f && gate.GetComponent<BoxCollider>().enabled &&
                      actor.transform.position.z < gate.transform.position.z, "Dawn shot leaves the gameplay barrier locked");
            }
        }
        until=Time.realtimeSinceStartup+10f;
        while(film && film.TitleOpacity<.99f && Time.realtimeSinceStartup<until) yield return null;
        Check(film && film.ShowsEndingCard && film.TitleOpacity>=.99f,route+" reaches the ending card");
        if (retry)
        {
            var railing=room.entryGate.transform.Find("Moonlit Entry Terrace/Iron balustrade rail");
            Check(railing && railing.GetComponent<Renderer>().enabled && !GameObject.Find("Causeway"),
                "Ending card restores the terrace");
        }
        var op=SceneManager.LoadSceneAsync(DemoChapterRun.FinaleScene);
        while(!op.isDone) yield return null;
        yield return SceneReady<ThroneRoomDirector>(DemoChapterRun.FinaleScene);
        room=FindObjectOfType<ThroneRoomDirector>();
        film=FindObjectOfType<ThroneRoomEndingCinematic>();
        Check(room.IsEnding && film && RouteOf(film)==expected && room.fragmentsCollected==fragments &&
            CourtyardSave.Slot==slot && room.AcceptedPower==accept,route+" survives reload with stance and fragments");
        Check(film && film.CanSkip,route+" offers a replay skip");
        if (film && film.CanSkip)
        {
            film.Skip();
            yield return new WaitForSecondsRealtime(2.6f);
            Check(film.ShowsEndingCard,route+" supports skipping on replay");
        }
    }

    static ThroneRoomEndingCinematic.Route RouteOf(ThroneRoomEndingCinematic film) =>
        (ThroneRoomEndingCinematic.Route)typeof(ThroneRoomEndingCinematic)
            .GetField("route",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(film);
}
