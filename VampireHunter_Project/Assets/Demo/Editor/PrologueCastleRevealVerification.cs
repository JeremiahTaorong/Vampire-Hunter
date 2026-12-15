using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class PrologueCastleRevealVerification
{
    const string Pending = "Vampire.PrologueCastleRevealVerification";
    static string Evidence => RunStorage.Isolated ? "Evidence/RC/gate" : "Evidence/prologue-castle-approach-20261207";
    static int passed, failed;
    static bool started, enteringCourtyard;
    static double deadline;
    static string report, testSavePath;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Demo/Scenes/Prologue_CastleVista.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Arm()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        Directory.CreateDirectory(Evidence);
        report = $"Unity {Application.unityVersion} / {SystemInfo.graphicsDeviceType} / {DateTime.Now:O}\n";
        deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup > deadline)
        {
            Check(false, "Verification timed out");
            Finish();
            return;
        }
        if (enteringCourtyard && SceneManager.GetActiveScene().name == CourtyardLibraryConnection.FormalScene)
        {
            Check(CourtyardSave.Read().prologueComplete, "The real courtyard scene loads and receives prologue completion");
            Finish();
            return;
        }
        if (started || !EditorApplication.isPlaying) return;
        var flow = UnityEngine.Object.FindObjectOfType<DemoPrologueFlow>();
        if (!flow) return;
        started = true;
        flow.StartCoroutine(Verify(flow));
    }

    static void Check(bool value, string description)
    {
        if (value) passed++; else failed++;
        string line = (value ? "PASS " : "FAIL ") + description;
        report += line + "\n";
        Debug.Log("CASTLE_REVEAL " + line);
    }

    static void Finish()
    {
        SessionState.EraseBool(Pending);
        EditorApplication.update -= Tick;
        if (testSavePath != null) File.Delete(testSavePath);
        File.WriteAllText(Evidence + "/verification.txt", report + $"RESULT {passed}/{passed + failed}\n");
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static IEnumerator Verify(DemoPrologueFlow flow)
    {
        yield return null;
        yield return new WaitUntil(() => !CinematicChapterReveal.IsPlaying);
        var movement = flow.GetComponent<DemoMovement>();
        var agent = flow.GetComponent<NavMeshAgent>();
        var camera = movement.viewCamera;
        var follow = camera.GetComponent<DemoCamera>();
        var link = flow.GetComponent<CourtyardRegionLink>();
        var narrative = flow.GetComponent<PrologueNarrative>();
        var journal = FieldNotesJournal.Ensure();
        var anchor = flow.mentorClue.transform.position;
        var gate = link.overlookExit.position;
        var toward = Vector3.ProjectOnPlane(gate - anchor, Vector3.up).normalized;

        Check(NavMesh.SamplePosition(anchor, out var trigger, 2.8f, NavMesh.AllAreas), "The original ending point is reachable");
        Check(NavMesh.SamplePosition(trigger.position - toward * 4.7f, out var approach, 2.2f, NavMesh.AllAreas),
            "The uphill approach has a playable approach position");
        agent.Warp(trigger.position);
        yield return new WaitForSecondsRealtime(.22f);
        Check(follow.enabled && !link.IsAvailable && flow.Current == DemoPrologueFlow.Stage.Investigate,
            "Reaching the ridge before investigation and combat does not start the reveal");
        agent.Warp(approach.position);
        flow.BeginHunt();
        flow.enemy.GetComponent<DemoEnemy>().TakeDamage(10000);
        yield return new WaitForSecondsRealtime(.3f);
        Check(flow.Current == DemoPrologueFlow.Stage.MentorClue && !flow.mentorClue.activeInHierarchy,
            "Enemy defeat enables the ridge beat while the old pedestal stays hidden");
        Check(follow.enabled && !narrative.HasPanel && !link.IsAvailable, "The sequence waits for arrival");

        float fov = camera.fieldOfView;
        agent.Warp(trigger.position);
        yield return new WaitUntil(() => !follow.enabled);
        Check(PrologueNarrative.BlocksInput && !narrative.HasPanel && !journal.Has("mentor") && !link.IsAvailable,
            "Arrival acquires the camera and blocks exploration without opening the old item panel");
        journal.Open();
        Check(!FieldNotesJournal.IsOpen, "Field Notes do not interrupt the sequence");
        Vector3 playerAtStart = flow.transform.position;
        // Capturing frames synchronously can stall the editor on first shader use.
        // Schedule on the reveal's own unscaled clock, never on the previous capture.
        float shotStart = Time.unscaledTime;
        yield return new WaitUntil(() => Time.unscaledTime >= shotStart + 1.3f);
        SceneViewEvidence.Save(Evidence + "/01-hunter-looks-up.png");
        yield return new WaitUntil(() => Time.unscaledTime >= shotStart + 4.12f);
        Vector3 wideA = camera.transform.position;
        SceneViewEvidence.Save(Evidence + "/02-castle-reveal.png");
        yield return new WaitUntil(() => Time.unscaledTime >= shotStart + 7.72f);
        Vector3 wideB = camera.transform.position;
        Check(Vector3.Distance(wideA, wideB) > 42f && wideA.y > gate.y + 25f && wideB.y > gate.y + 25f,
            $"The elevated castle camera travels {Vector3.Distance(wideA, wideB):F1} m around the façade");
        SceneViewEvidence.Save(Evidence + "/03-castle-arc.png");
        yield return new WaitUntil(() => Time.unscaledTime >= shotStart + 9.91f);
        Check(Vector3.Distance(camera.transform.position, gate) < 24f &&
            Vector3.Angle(camera.transform.forward, gate - camera.transform.position) < 18f &&
            Vector3.Distance(playerAtStart, flow.transform.position) < .04f,
            "The destination shot closes in on the actual playable gate");
        SceneViewEvidence.Save(Evidence + "/04-main-gate.png");

        yield return new WaitUntil(() => follow.enabled);
        yield return new WaitForSecondsRealtime(.18f);
        Check(!PrologueNarrative.BlocksInput && !narrative.HasPanel &&
            Mathf.Abs(fov - camera.fieldOfView) < .01f && agent.isOnNavMesh,
            "Orbit controls and field of view return on the road");
        var arrival = GameObject.Find("Castle reveal road arrival").transform;
        Check(Vector3.Distance(arrival.position, flow.transform.position) < 1.5f &&
            Vector3.Angle(Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up), arrival.forward) < 2f,
            $"Control returns at {flow.transform.position:F2} with the camera facing along the road");
        Check(flow.Current == DemoPrologueFlow.Stage.Complete && link.IsAvailable && journal.Has("mentor") &&
            flow.GetComponent<DemoHealth>().Victory, "The sequence records the mentor and unlocks the actual gate");
        Check(!link.EnterCourtyard(), "The gate still requires walking up to the physical entrance");
        var route = new NavMeshPath();
        var oldRoute = new NavMeshPath();
        bool connected = NavMesh.SamplePosition(gate, out var door, 2f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(trigger.position, door.position, NavMesh.AllAreas, oldRoute) &&
            oldRoute.status == NavMeshPathStatus.PathComplete && agent.CalculatePath(door.position, route) &&
            route.status == NavMeshPathStatus.PathComplete;
        Check(connected, "The original approach and the shortened approach both reach the gate");
        float before = PathLength(oldRoute), after = PathLength(route);
        Check(connected && after > 40f && after < before * .72f,
            $"Walkable route to the gate is {before:F1} m before handoff and {after:F1} m after handoff");
        yield return new WaitForSecondsRealtime(.2f);
        SceneViewEvidence.Save(Evidence + "/05-return-to-gameplay.png");
        yield return new WaitForSecondsRealtime(.35f);
        Check(follow.enabled && !flow.mentorClue.activeInHierarchy, "The sequence stays closed after regaining control");
        if (connected) yield return WalkIntoCourtyard(agent, route, gate, link);
        if (!enteringCourtyard) Finish();
    }

    static float PathLength(NavMeshPath path)
    {
        var corners = path.corners;
        float length = 0f;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    static IEnumerator WalkIntoCourtyard(NavMeshAgent agent, NavMeshPath route, Vector3 gate, CourtyardRegionLink link)
    {
        agent.speed = 8f;
        Check(agent.SetPath(route), "The hunter can traverse the remaining road on the live NavMesh");
        float end = Time.realtimeSinceStartup + 30f;
        while (Vector3.Distance(agent.transform.position, gate) > 2f && Time.realtimeSinceStartup < end)
            yield return null;
        bool reached = Vector3.Distance(agent.transform.position, gate) <= 2f;
        Check(reached, "The hunter reaches the physical entrance without another warp");
        if (!reached) yield break;

        CourtyardSave.Slot = "castle-approach-verification-" + Guid.NewGuid().ToString("N");
        testSavePath = CourtyardSave.PathName;
        enteringCourtyard = link.EnterCourtyard();
        Check(enteringCourtyard, "The physical gate accepts the normal courtyard interaction");
    }
}
