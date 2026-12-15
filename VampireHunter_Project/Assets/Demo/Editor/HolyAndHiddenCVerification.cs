using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireCombatTest;

[InitializeOnLoad]
public static class HolyAndHiddenCVerification
{
    const string Pending = "Vampire.HolyAndHiddenCVerification";
    static string Evidence => RunStorage.Isolated ? "Evidence/RC/holy" : "Evidence/holy-skills-hidden-c-20261207";
    static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
    static int passed, failed;
    static double deadline, waitUntil;
    static string report = "";
    static string testSlot;
    static bool started;

    static HolyAndHiddenCVerification() => EditorApplication.update += Tick;

    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Directory.CreateDirectory(Evidence);
        EditorSceneManager.OpenScene("Assets/Demo/Scenes/Prologue_CastleVista.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Pending, false) || !EditorApplication.isPlaying) return;
        if (!started)
        {
            var flow = UnityEngine.Object.FindObjectOfType<DemoPrologueFlow>();
            if (!flow) return;
            started = true;
            passed = failed = 0;
            Steps.Clear();
            Steps.Push(Verify(flow));
            report = $"Unity {Application.unityVersion} / {SystemInfo.graphicsDeviceType} / {DateTime.Now:O}\n";
            deadline = EditorApplication.timeSinceStartup + 180;
            waitUntil = 0;
            return;
        }
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Check(false, "Verification timed out");
                Finish();
                return;
            }
            if (Time.realtimeSinceStartup < waitUntil) return;
            while (Steps.Count > 0)
            {
                var top = Steps.Peek();
                if (top.MoveNext())
                {
                    if (top.Current is WaitForSeconds w)
                    {
                        var field = typeof(WaitForSeconds).GetField("m_Seconds",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        float sec = field != null ? (float)field.GetValue(w) : .1f;
                        waitUntil = Time.realtimeSinceStartup + sec;
                    }
                    else if (top.Current is IEnumerator nested)
                    {
                        Steps.Push(nested);
                        continue;
                    }
                    return;
                }
                Steps.Pop();
            }
            Finish();
        }
        catch (Exception ex)
        {
            failed++;
            report += "FAIL Exception: " + ex + "\n";
            Debug.LogException(ex);
            Finish();
        }
    }

    static void Check(bool value, string description)
    {
        if (value) passed++; else failed++;
        string line = (value ? "PASS " : "FAIL ") + description;
        report += line + "\n";
        Debug.Log("HOLY_HIDDENC " + line);
    }

    static void Finish()
    {
        SessionState.EraseBool(Pending);
        started = false;
        Steps.Clear();
        if (!string.IsNullOrEmpty(testSlot))
        {
            string path = Path.Combine(RunStorage.Root, testSlot + ".json");
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }
        File.WriteAllText(Evidence + "/verification.txt", report + $"RESULT {passed}/{passed + failed}\n");
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static IEnumerator WaitUntil(Func<bool> predicate, float timeout = 15f)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
    }

    static IEnumerator Verify(DemoPrologueFlow flow)
    {
        yield return null;
        yield return null;
        testSlot = "holy-hiddenc-qa-" + DateTime.UtcNow.Ticks;
        CourtyardSave.Slot = testSlot;

        yield return WaitUntil(() => !CinematicChapterReveal.IsPlaying && !CinematicChapterReveal.BlocksInput, 30f);
        var combat = flow.GetComponent<FormalCombat>();
        var hunter = combat.Hunter;
        var agent = flow.GetComponent<NavMeshAgent>();
        var zombie = flow.enemy.GetComponent<DemoEnemy>();
        var link = flow.GetComponent<CourtyardRegionLink>();

        Check(CourtyardSave.Read().hiddenCommittedC == 0 && !CourtyardSave.Read().hiddenCPrologueHunt,
            "Fresh prologue run starts with hiddenCommittedC=0 and hiddenCPrologueHunt=false");
        Check(!combat.HolyWaterUnlocked && !combat.SilverDashUnlocked,
            "Prologue investigation keeps both active skills locked");

        flow.BeginHunt();
        yield return null;
        var afterHunt = CourtyardSave.Read();
        Check(afterHunt.hiddenCPrologueHunt && afterHunt.hiddenCommittedC == 5,
            "Prologue BeginHunt records hiddenCPrologueHunt=true and hiddenCommittedC=5");
        flow.BeginHunt();
        yield return null;
        Check(CourtyardSave.Read().hiddenCommittedC == 5,
            "Repeated BeginHunt call is idempotent for hiddenCommittedC");
        Check(combat.HolyWaterUnlocked && !combat.SilverDashUnlocked,
            "Prologue hunt unlocks Holy Water while keeping Silver Dash locked");

        var zombieActor = combat.Arena.enemies.Single();
        Check(zombieActor && zombieActor.Alive && zombieActor.gameObject.activeInHierarchy && zombieActor.hasControl,
            "Prologue zombie combat actor is ready");
        Vector3 zPos = zombie.transform.position;
        if (NavMesh.SamplePosition(zPos - Vector3.forward * 2.5f, out var nearZ, 2.5f, NavMesh.AllAreas))
            agent.Warp(nearZ.position);
        yield return null;

        combat.Arena.ToggleTargetLock();
        var lockedBefore = combat.Arena.Locked;
        Check(lockedBefore == zombieActor, "Target lock engages on prologue zombie");

        Vector3 aimGround = zombieActor.transform.position;
        Vector2 zScreen = combat.Arena.view.WorldToScreenPoint(aimGround);
        float zHpBefore = zombieActor.health;
        Check(combat.TryAimHolyWater(zScreen) && hunter.State == CombatState.HolyWater,
            "Holy Water begins 0.22s windup on ground target");
        yield return new WaitForSeconds(.08f);
        Check(hunter.State == CombatState.HolyWater && combat.HolyWaterCooldown == 0f,
            "Holy Water has not entered cooldown before release frame");
        hunter.Receive(zombieActor, 4f, false, false);
        yield return null;
        Check(hunter.State == CombatState.Hurt && combat.HolyWaterCooldown == 0f && Mathf.Approximately(zombieActor.health, zHpBefore),
            "R47: hit-stun during Holy Water windup interrupts cast without cooldown or damage");

        yield return WaitUntil(() => hunter.State == CombatState.Free);
        zScreen = combat.Arena.view.WorldToScreenPoint(zombieActor.transform.position);
        Check(combat.TryAimHolyWater(zScreen) && hunter.State == CombatState.HolyWater,
            "Holy Water re-casts immediately after interrupted windup");
        yield return new WaitForSeconds(.30f);
        Check(combat.HolyWaterCooldown > 4.5f, "Holy Water enters 6s cooldown after release");
        Check(combat.Arena.Locked == lockedBefore, "F08: Holy Water does not alter normal-attack locked target");
        Check(Mathf.Approximately(zombieActor.health, zHpBefore - CombatFighter.HolyWaterDamage),
            $"Holy Water deals {CombatFighter.HolyWaterDamage} damage to zombie");
        Check(zombieActor.IsSlowed && Mathf.Approximately(zombieActor.SpeedMultiplier, CombatFighter.HolyWaterSlowFactor),
            "Holy Water slows normal enemy by 45%");
        ScreenCapture.CaptureScreenshot(Evidence + "/01-prologue-holywater.png");
        yield return WaitUntil(() => hunter.State == CombatState.Free);

        zombie.TakeDamage(zombie.maxHealth);
        yield return null;
        flow.FinishMentorStory();
        var prepSave = CourtyardSave.Read();
        prepSave.courtyardIntroSeen = true;
        prepSave.Write();
        NavMesh.SamplePosition(link.overlookExit.position, out var gatePoint, 2f, NavMesh.AllAreas);
        agent.Warp(gatePoint.position);
        Check(link.EnterCourtyard(), "Completed prologue transitions into Courtyard_LibraryHall");

        yield return WaitUntil(() => SceneManager.GetActiveScene().name == CourtyardLibraryConnection.FormalScene, 20f);
        yield return null;
        yield return null;

        var chapter = UnityEngine.Object.FindObjectOfType<CourtyardChapter>();
        combat = chapter.GetComponent<FormalCombat>();
        hunter = combat.Hunter;
        agent = chapter.GetComponent<NavMeshAgent>();
        Check(chapter.State.prologueComplete && chapter.State.hiddenCommittedC == 5 && chapter.State.hiddenCPrologueHunt && !chapter.State.hiddenCCourtyardConclusion,
            "Courtyard receives hiddenCommittedC=5 from prologue");
        Check(combat.HolyWaterUnlocked && !combat.SilverDashUnlocked,
            "Courtyard starts with Holy Water unlocked and Silver Dash locked");

        NavMesh.SamplePosition(chapter.thrall.transform.position + Vector3.forward * 2f, out var thrallApproach, 2.5f, NavMesh.AllAreas);
        agent.Warp(thrallApproach.position);
        yield return new WaitForSeconds(.25f);
        Check(chapter.CombatActive, "Courtyard Thrall encounter activates");
        chapter.thrall.TakeDamage(chapter.thrall.maxHealth);
        yield return null;
        yield return null;
        Check(chapter.SilverDashUnlocked && combat.SilverDashUnlocked && CourtyardSave.Read().silverDashUnlocked,
            "Defeating Thrall unlocks and persists Silver Dash");

        var beast = chapter.beast;
        var beastActor = combat.Arena.enemies[1];
        yield return new WaitForSeconds(.15f);
        Check(beastActor && beastActor.Alive && beastActor.gameObject.activeInHierarchy && beastActor.hasControl,
            "Blood Beast combat actor is active");

        if (combat.HolyWaterCooldown > 0f)
            yield return new WaitForSeconds(combat.HolyWaterCooldown + .1f);
        if (NavMesh.SamplePosition(beast.transform.position - Vector3.forward * 3.5f, out var beastApproach, 2.5f, NavMesh.AllAreas))
            agent.Warp(beastApproach.position);
        yield return null;

        float beastHpBeforeDash = beastActor.health;
        Vector2 beastScreen = combat.Arena.view.WorldToScreenPoint(beast.transform.position + Vector3.up * .9f);
        Check(combat.TryAimSilverDash(beastScreen) && hunter.State == CombatState.SilverDash,
            "Silver Dash starts when aiming at Blood Beast");
        Check(combat.SilverDashCooldown > 4.0f, "Silver Dash enters 5s cooldown");
        Check(hunter.DashInvulnerable && CombatFighter.SilverDashInvulnerableDuration < hunter.RollInvulnerableSeconds,
            $"F12: Silver Dash i-frames ({CombatFighter.SilverDashInvulnerableDuration:F2}s) are strictly shorter than Roll ({hunter.RollInvulnerableSeconds:F2}s)");
        float hpAtDashStart = hunter.health;
        hunter.Receive(beastActor, 15f, false, false);
        Check(Mathf.Approximately(hunter.health, hpAtDashStart), "Silver Dash ignores hit during startup i-frame window");
        yield return new WaitForSeconds(.13f);
        Check(!hunter.DashInvulnerable, "Silver Dash i-frames expire after 0.10s before dash completes");
        ScreenCapture.CaptureScreenshot(Evidence + "/02-courtyard-silverdash-hud.png");
        yield return WaitUntil(() => hunter.State == CombatState.Free);
        Check(Mathf.Approximately(beastActor.health, beastHpBeforeDash - CombatFighter.SilverDashDamage),
            $"F05: Silver Dash deals {CombatFighter.SilverDashDamage} damage to Blood Beast exactly once");
        Check(agent.isOnNavMesh && NavMesh.SamplePosition(hunter.transform.position, out _, .35f, NavMesh.AllAreas),
            "Silver Dash keeps hunter strictly on NavMesh");

        float beastHpBeforeHoly = beastActor.health;
        Vector2 beastGroundScreen = combat.Arena.view.WorldToScreenPoint(beast.transform.position);
        Check(combat.TryAimHolyWater(beastGroundScreen) && hunter.State == CombatState.HolyWater,
            "Holy Water targets ground near Blood Beast");
        yield return new WaitForSeconds(.32f);
        Check(Mathf.Approximately(beastActor.health, beastHpBeforeHoly - CombatFighter.HolyWaterDamage) && beastActor.IsSlowed,
            "Holy Water damages and slows Blood Beast");
        yield return WaitUntil(() => hunter.State == CombatState.Free);

        Vector3 wallProbe = chapter.entranceBarrier.transform.position - chapter.entranceBarrier.transform.forward * 1.6f;
        if (NavMesh.SamplePosition(wallProbe, out var wallNav, 3f, NavMesh.AllAreas))
            agent.Warp(wallNav.position);
        yield return WaitUntil(() => combat.SilverDashCooldown <= 0f && hunter.State == CombatState.Free, 10f);
        Vector3 beforeWallDash = hunter.transform.position;
        Vector3 barrierTarget = chapter.entranceBarrier.transform.position;
        Vector2 groundAimScreen = combat.Arena.view.WorldToScreenPoint(new Vector3(barrierTarget.x, beforeWallDash.y, barrierTarget.z));
        Check(combat.TryAimSilverDash(groundAimScreen) && hunter.State == CombatState.SilverDash,
            "Silver Dash accepts ground/directional cast toward barrier");
        yield return WaitUntil(() => hunter.State == CombatState.Free);
        Check(agent.isOnNavMesh && NavMesh.SamplePosition(hunter.transform.position, out _, .35f, NavMesh.AllAreas),
            "Silver Dash against barrier does not leave NavMesh or pass barrier");

        beast.TakeDamage(beast.maxHealth);
        yield return null;
        Check(chapter.State.cleared, "Courtyard encounter clears after Beast defeat");
        foreach (var kind in new[] { CourtyardInteraction.Kind.Evidence, CourtyardInteraction.Kind.Tally, CourtyardInteraction.Kind.Inscription })
        {
            var item = UnityEngine.Object.FindObjectsOfType<CourtyardInteraction>().First(x => x.kind == kind);
            NavMesh.SamplePosition(item.transform.position, out var pt, 2.5f, NavMesh.AllAreas);
            agent.Warp(pt.position);
            yield return null;
            Check(chapter.Interact(kind), $"Courtyard interaction {kind} succeeds");
            chapter.GetComponent<CourtyardPresentation>().DismissReading();
            yield return null;
        }
        var journal = FieldNotesJournal.Ensure();
        journal.Open();
        yield return null;
        Check(journal.ResolveCourtyard(true), "Courtyard three-clue deduction confirms via Field Notes");
        journal.Close();
        yield return null;
        Check(chapter.State.courtyardConclusion && chapter.State.hiddenCCourtyardConclusion && chapter.State.hiddenCommittedC == 10,
            "Courtyard conclusion increments hiddenCommittedC from 5 to 10");
        Check(!chapter.ConfirmInvestigation() && chapter.State.hiddenCommittedC == 10 && CourtyardSave.Read().hiddenCommittedC == 10,
            "Repeated ConfirmInvestigation is idempotent and persisted hiddenCommittedC stays 10");

        var door = UnityEngine.Object.FindObjectsOfType<CourtyardInteraction>().First(x => x.kind == CourtyardInteraction.Kind.LibraryDoor);
        NavMesh.SamplePosition(door.transform.position, out var doorPt, 2.5f, NavMesh.AllAreas);
        agent.Warp(doorPt.position);
        yield return null;
        Check(chapter.Interact(CourtyardInteraction.Kind.LibraryDoor), "Library double door opens");
        yield return new WaitForSeconds(.35f);
        var arrival = chapter.GetComponent<CourtyardLibraryArrival>();
        var puzzle = LibraryHallPuzzle.Instance;
        var clicker = chapter.GetComponent<LibraryShelfClicker>();
        Vector3 r1Front = chapter.libraryConnection.continuousHall.TransformPoint(new Vector3(10.6f, 0f, 5.55f));
        NavMesh.SamplePosition(r1Front, out var r1Nav, 3f, NavMesh.AllAreas);
        agent.Warp(r1Nav.position);
        yield return null;
        yield return WaitUntil(() => !CinematicChapterReveal.IsPlaying, 12f);
        if (combat.HolyWaterCooldown > 0f) yield return new WaitForSeconds(combat.HolyWaterCooldown + .1f);
        Check(arrival.UsesFormalHallControls && clicker.NearbyShelf() == puzzle.r1,
            "Hunter stands within Library R1 shelf rotation range");
        Check(combat.ShouldDeferQToLibraryShelf(),
            "FormalCombat defers Q to LibraryShelfClicker when near rotatable shelf");
        Check(!puzzle.r1.isOpen && arrival.TryRotateNearby(),
            "Q priority rotates Library R1 shelf");
        Check(combat.HolyWaterCooldown == 0f, "Rotating shelf with Q does not trigger Holy Water cooldown");
        ScreenCapture.CaptureScreenshot(Evidence + "/03-library-shelf-q-priority.png");
        yield return null;
        yield return null;
    }
}
