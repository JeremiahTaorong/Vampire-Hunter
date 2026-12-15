using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using VampireHunter.Crypt;

// Timed chapter actions run at game speed. Warp is used for approach positions,
// not to complete the actions. These are functional checks, not a difficulty run.
sealed partial class DemoChapterIntegrationRunner
{
    IEnumerator VerifyRitualOnly()
    {
        yield return Launch(5);
        var c = FindObjectOfType<CryptChapter>();
        float until = Time.realtimeSinceStartup + 35f;
        while (!c.CanBeginAction && Time.realtimeSinceStartup < until) yield return null;
        Check(c.CanBeginAction, "05 preparation is ready");
        yield return CheckRitual(c);
    }

    IEnumerator CheckInfection(CryptChapter c)
    {
        float until = Time.realtimeSinceStartup + 34;
        while (!c.CanBeginAction && Time.realtimeSinceStartup < until) yield return null;
        Check(c.CanBeginAction, "04 chapter entry hands back control");
        if (!c.CanBeginAction) yield break;
        c.Interact("echo");
        Check(!c.progress.echoAttuned && !c.progress.infected, "04 echo cannot precede the seal");
        var driver = c.GetComponent<CryptCombatDriver>();
        var camera = Camera.main.GetComponent<CryptCinematics>();
        var notes = FieldNotesJournal.Ensure();
        int incoming = c.progress.committedC;
        c.Warp(new Vector3(0,0,18.5f));
        driver.Arena.yaw = 0;
        driver.Arena.pitch = 28;
        driver.Arena.distance = 4.5f;
        driver.Arena.CameraRig.Reset();
        yield return new WaitForSecondsRealtime(.8f);
        var nearby = driver.NearestInteraction();
        Check(nearby && nearby.action == "seal", "04 ancient seal is selectable at the plinth");
        driver.ProcessInput(new CryptInputFrame{Interact=true});
        yield return null;
        Check(c.Action=="Infection" && camera.Current==CryptSequence.Infection && !c.progress.infected,
            "04 E starts infection before the release point");
        if (c.Action!="Infection") yield break;
        float started = Time.realtimeSinceStartup;
        while (camera.Current==CryptSequence.Infection && camera.Seconds<5.4f && Time.realtimeSinceStartup-started<8)
            yield return null;
        Check(!c.progress.infected && !c.CanBeginAction, "04 seal does not commit early or accept another action");
        yield return ViewAfterPose("04-seal");
        while (!c.progress.infected && Time.realtimeSinceStartup-started<17) yield return null;
        Check(c.progress.infected && c.progress.checkpoint==1 && c.progress.committedC==incoming+15 &&
              c.progress.bp==CryptProgress.BurstCost && notes.Has("room04.seal"),
              "04 seal commits infection, checkpoint, BP and journal once");
        while (!c.CanBeginAction && Time.realtimeSinceStartup-started<23) yield return null;
        Check(c.CanBeginAction && !camera.IsPlayingSequence,"04 infection sequence returns control");
        c.Interact("seal");
        Check(c.progress.committedC==incoming+15 && c.CanBeginAction, "04 examining the seal again cannot repeat infection");
        c.Interact("echo");
        Check(c.progress.echoAttuned && notes.Has("room04.echo"), "04 the infected hunter can activate the echo");
        yield return new WaitForSecondsRealtime(CryptSetPieces.PassageDuration+.65f);
        Check(c.echoGate && !c.echoGate.activeSelf,"04 passage opens after the echo animation");
        var path = new NavMeshPath();
        var mask = c.GetComponent<NavMeshAgent>().areaMask;
        bool reachable = NavMesh.SamplePosition(c.preparationSpawn.position,out var end,2f,mask) &&
            NavMesh.CalculatePath(c.transform.position,end.position,mask,path) && path.status==NavMeshPathStatus.PathComplete;
        Check(reachable, "04 activated passage connects to the 05 preparation floor ("+path.status+")");
    }

    IEnumerator CheckRitual(CryptChapter c)
    {
        var guardian = c.elite;
        int bp = c.progress.bp, initialC = c.progress.committedC;
        Check(!c.TryBurst(guardian.transform.position) && c.progress.bp==bp && !c.progress.InCombat,
            "05 preparation rejects an early cast without taking BP");
        bool begun = c.BeginBattle();
        Check(begun && c.progress.InCombat && c.arenaGate.activeSelf && guardian.Shielded,
            "05 explicit start closes the arena and raises the shield");
        if (!begun) yield break;
        c.Warp(new Vector3(0,0,41.5f));
        yield return new WaitForSecondsRealtime(.22f);
        // Entering the five-metre threat radius can trigger the normal draw
        // animation. Q is unavailable during that action, as it is in gameplay.
        var driver = c.GetComponent<CryptCombatDriver>();
        if (!c.CombatActionReady)
        {
            Debug.Log("RITUAL approaching in state " + driver.Fighter.State);
            var before = c.progress.bp;
            Check(!c.TryBurst(guardian.transform.position) && c.progress.bp == before, "05 early Q respects the action lock");
        }
        float deadline = Time.realtimeSinceStartup + 4;
        while (!c.CanBeginAction && Time.realtimeSinceStartup < deadline) yield return null;
        Check(c.CanBeginAction, "05 action lock clears before Q");
        var target = guardian.GetComponent<DemoEnemy>();
        int hp = target.Health;
        guardian.ReceiveBasicHit(10);
        Check(target.Health==hp && guardian.Shielded, "05 shield blocks a normal hit");
        int fuel = c.progress.bp;
        driver.ProcessInput(new CryptInputFrame{Burst=true, Pointer=driver.Arena.view.WorldToScreenPoint(guardian.transform.position)});
        bool cast = c.Action=="Blood Burst";
        if (!cast)
        {
            Physics.Linecast(c.transform.position + Vector3.up, guardian.transform.position + Vector3.up * .2f, out var hit);
            Debug.Log("RITUAL rejected " + c.Notice + " at " + c.transform.position + " to " +
                guardian.transform.position + " hit " + hit.collider + " " + (hit.collider ? hit.collider.transform.root.name : "") +
                " bp " + c.progress.bp + " ready " + c.CanBeginAction + " " + c.GetSkillStatus(CryptSkill.BloodBurst).Status);
        }
        Check(cast && c.progress.bp==fuel,"05 Q begins with no cost before release");
        if (!cast) yield break;
        yield return new WaitForSecondsRealtime(.62f);
        Check(!guardian.Shielded && target.Health==hp-30 && c.progress.bp==fuel-CryptProgress.BurstCost &&
            c.progress.pendingC==CryptProgress.BurstCorruption && c.progress.committedC==initialC,
            "05 Q breaks shield, deals 30 and records pending corruption");
        yield return ViewAfterPose("05-broken-shield");
        yield return new WaitForSecondsRealtime(.42f);
        guardian.ReceiveBasicHit(target.Health);
        yield return null;
        Check(c.progress.cleared && !c.arenaGate.activeSelf && c.fragmentObject.activeSelf &&
              c.progress.committedC==initialC+CryptProgress.BurstCorruption && c.progress.pendingC==0,
              "05 exposed guardian defeat commits corruption and reveals the fragment");
        if (!c.progress.cleared) yield break;
        c.Interact("exit");
        Check(!DemoGameplayGate.Traveling && !c.progress.fragment,"05 cannot leave without fragment");
        c.Interact("fragment");
        Check(c.progress.fragment && c.ModalOpen && FieldNotesJournal.Ensure().Has("room05.fragment"),
            "05 taking the fragment records the journal and opens its inspection");
        c.CloseModal();
        yield return null;
        c.Interact("exit");
        Check(!DemoGameplayGate.Traveling && !c.progress.survivorHeard,"05 cannot leave without survivor testimony");
        c.Interact("survivor");
        Check(c.progress.survivorHeard && c.ModalOpen && FieldNotesJournal.Ensure().Has("room05.witness"),
            "05 testimony is recorded");
        c.CloseModal();
        yield return null;
    }
}
