using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireHunter.Crypt;

internal sealed class DemoChapterStartupProbe : MonoBehaviour
{
    const string Flag = "-vh-startup-probe";
    int chapter;
    bool verifyCastleGate, measureFrames;
    string output;

    internal static void AttachIfRequested(DemoChapterLauncher launcher)
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, Flag);
        bool measure = Array.IndexOf(args, "-vh-measure-frames") >= 0;
        bool castleGate = false;
        int room = 0;
        string destination;
        if (at >= 0 && at + 2 < args.Length)
        {
            castleGate = args[at + 1] == "castle";
            if (!castleGate && !int.TryParse(args[at + 1], out room)) return;
            destination = args[at + 2];
        }
        else
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // Opt-in request next to a local QA build, for Finder launches.
            var bundle = new DirectoryInfo(Application.dataPath);
            while (bundle != null && !bundle.Name.EndsWith(".app", StringComparison.Ordinal))
                bundle = bundle.Parent;
            if (bundle?.Parent == null) return;
            var request = Path.Combine(bundle.Parent.FullName, "fullscreen-performance-chapter.txt");
            if (!File.Exists(request) ||
                !int.TryParse(File.ReadAllText(request), out room) || (room != 0 && room != 1)) return;
            destination = Path.Combine(bundle.Parent.FullName, "fullscreen-performance-" + room);
            measure = true;
#else
            return;
#endif
        }
        var runner = new GameObject("Packaged startup verification");
        DontDestroyOnLoad(runner);
        var probe = runner.AddComponent<DemoChapterStartupProbe>();
        probe.chapter = room;
        probe.verifyCastleGate = castleGate;
        probe.output = destination;
        probe.measureFrames = measure;
        probe.StartCoroutine(probe.Verify(launcher));
    }

    IEnumerator Verify(DemoChapterLauncher launcher)
    {
        Directory.CreateDirectory(output);
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "launcher.png"));
        yield return new WaitForSecondsRealtime(.4f);
        if (!File.Exists(Path.Combine(output, "launcher.png")) ||
            !DemoChapterLauncher.IsOpen || !launcher.Choose(chapter))
        {
            Finish(false, "Menu frame or launch action failed");
            yield break;
        }

        string expected = DemoChapterRun.SceneFor(chapter);
        float timeout = Time.realtimeSinceStartup + 60f;
        while (SceneManager.GetActiveScene().name != expected && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (SceneManager.GetActiveScene().name != expected)
        {
            Finish(false, "Scene failed to load: " + expected);
            yield break;
        }

        bool ready = false;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (chapter == 0)
                ready = CinematicChapterReveal.Active && CinematicChapterReveal.Active.LiveBlurReady;
            else if (chapter == 2)
            {
                var library = FindObjectOfType<CourtyardLibraryArrival>();
                if (library && library.UsesFormalHallControls && !CinematicChapterReveal.BlocksInput)
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    while (CinematicChapterReveal.IsPlaying && Time.realtimeSinceStartup < timeout)
                        yield return null;
                    ready = true;
                }
            }
            else if (chapter == 4)
            {
                var crypt = FindObjectOfType<CryptChapter>();
                var cin = FindObjectOfType<CryptCinematics>();
                ready = crypt && !CryptEntranceCinematic.BlocksInput && !CinematicChapterReveal.BlocksInput && (!cin || !cin.IsPlayingSequence);
            }
            else if (chapter == 5)
            {
                var crypt = FindObjectOfType<CryptChapter>();
                var cin = FindObjectOfType<CryptCinematics>();
                if (crypt && crypt.InBattlePreparationArea && crypt.progress.infected && crypt.progress.burstEquipped
                    && !CryptEntranceCinematic.BlocksInput && !CinematicChapterReveal.BlocksInput)
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    float cinWait = Time.realtimeSinceStartup + 20f;
                    while (cin && cin.IsPlayingSequence && Time.realtimeSinceStartup < cinWait)
                        yield return null;
                    yield return new WaitForSecondsRealtime(.35f);
                    ready = true;
                }
            }
            else if (chapter == 6)
            {
                var chapel = FindObjectOfType<Room06Chapter>();
                if (chapel && chapel.Story && chapel.Hunter)
                {
                    if (chapel.Story.IsModal)
                    {
                        yield return new WaitForSecondsRealtime(.4f);
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, "arrival-modal.png"));
                        yield return new WaitForSecondsRealtime(.2f);
                        chapel.Choose(0);
                    }
                    else ready = true;
                }
            }
            else if (chapter == 8)
            {
                var director = FindObjectOfType<VampireHunter.Finale.ThroneRoomDirector>();
                if (director && !director.InArrivalFade && !CinematicChapterReveal.BlocksInput)
                {
                    if (director.IsOpeningDialogue)
                    {
                        if (!File.Exists(Path.Combine(output, "opening-dialogue.png")))
                        {
                            yield return new WaitForSecondsRealtime(.4f);
                            ScreenCapture.CaptureScreenshot(Path.Combine(output, "opening-dialogue.png"));
                            yield return new WaitForSecondsRealtime(.2f);
                        }
                        director.AdvanceOpeningForProbe();
                    }
                    else if (!director.InteractionLocksPlayer)
                        ready = true;
                }
            }
            else ready = true;
            if (ready) break;
            yield return null;
        }

        if (ready && verifyCastleGate)
        {
            yield return VerifyCastleGate();
            yield break;
        }
        if (ready)
        {
            if (chapter == 0 && !verifyCastleGate)
            {
                yield return new WaitForSecondsRealtime(.9f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "reveal.png"));
                float revealWait = Time.realtimeSinceStartup + 15f;
                while (CinematicChapterReveal.IsPlaying && Time.realtimeSinceStartup < revealWait)
                    yield return null;
                yield return new WaitForSecondsRealtime(.45f);
            }
            else
                yield return new WaitForSecondsRealtime(.45f);
            if (measureFrames)
                yield return MeasureFrames();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "destination.png"));
            yield return new WaitForSecondsRealtime(.35f);
            if (chapter == 2 || chapter == 4 || chapter == 5 || chapter == 6 || chapter == 8)
            {
                var journal = FieldNotesJournal.Ensure();
                journal.Open();
                yield return new WaitForSecondsRealtime(chapter == 2 ? 1.0f : .45f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "journal.png"));
                yield return new WaitForSecondsRealtime(.2f);
                journal.Close();
                yield return new WaitForSecondsRealtime(.25f);
            }
            var capture = Path.Combine(output, "destination.png");
            float captureDeadline = Time.realtimeSinceStartup + 5f;
            while (!File.Exists(capture) && Time.realtimeSinceStartup < captureDeadline)
                yield return null;
            ready = File.Exists(capture);
        }
        Finish(ready, (ready ? "Rendered " : "Failed to render ") + expected);
    }

    IEnumerator MeasureFrames()
    {
        // The courtyard entry title needs time to clear before measuring gameplay.
        yield return new WaitForSecondsRealtime(4f);
        var durations = new float[180];
        for (int i = 0; i < durations.Length; i++)
        {
            yield return null;
            durations[i] = Time.unscaledDeltaTime * 1000;
        }
        Array.Sort(durations);
        float total = 0;
        foreach (float duration in durations) total += duration;
        string result = FormattableString.Invariant(
            $"fullscreen={Screen.fullScreenMode} resolution={Screen.width}x{Screen.height} frames={durations.Length} fps={durations.Length * 1000 / total:F1} medianMs={durations[90]:F1} p95Ms={durations[170]:F1}");
        File.WriteAllText(Path.Combine(output, "frame-times.txt"), result + Environment.NewLine);
        Debug.Log("DEMO FRAME TIMES " + result);
    }

    IEnumerator VerifyCastleGate()
    {
        float timeout = Time.realtimeSinceStartup + 25f;
        while (CinematicChapterReveal.IsPlaying && Time.realtimeSinceStartup < timeout)
            yield return null;
        var flow = FindObjectOfType<DemoPrologueFlow>();
        var link = flow ? flow.GetComponent<CourtyardRegionLink>() : null;
        var agent = flow ? flow.GetComponent<NavMeshAgent>() : null;
        if (!link || !link.overlookExit || !agent || !NavMesh.SamplePosition(
                link.overlookExit.position, out var landing, 2.8f, agent.areaMask))
        {
            Finish(false, "Cannot place the hunter at the actual castle gate");
            yield break;
        }
        var state = CourtyardSave.Read();
        state.chapterTest = true;
        state.holyWaterUnlocked = true;
        state.hiddenCommittedC = 5;
        state.hiddenCPrologueHunt = true;
        state.Write();
        flow.ResumeCompletedRegion(100);
        if (!agent.Warp(landing.position) || !link.EnterCourtyard())
        {
            Finish(false, "The actual castle gate rejected the prepared prologue");
            yield break;
        }

        Debug.Log("DEMO STARTUP PROBE castle gate accepted; awaiting courtyard");
        timeout = Time.realtimeSinceStartup + 60f;
        CourtyardChapter courtyard = null;
        while (Time.realtimeSinceStartup < timeout)
        {
            if (SceneManager.GetActiveScene().name == CourtyardLibraryConnection.FormalScene)
            {
                courtyard = FindObjectOfType<CourtyardChapter>();
                if (courtyard && courtyard.State != null && !CinematicChapterReveal.IsPlaying) break;
            }
            yield return null;
        }

        var arrivedAgent = courtyard ? courtyard.GetComponent<NavMeshAgent>() : null;
        if (!courtyard || courtyard.State == null || !courtyard.State.prologueComplete ||
            !arrivedAgent || !arrivedAgent.isOnNavMesh || Time.realtimeSinceStartup >= timeout)
        {
            Finish(false, "Courtyard did not finish loading the castle-gate handoff");
            yield break;
        }
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(output, "destination.png"));
        yield return new WaitForSecondsRealtime(.5f);
        Finish(File.Exists(Path.Combine(output, "destination.png")),
            "Castle gate loaded and rendered Courtyard_LibraryHall after the entrance cinematic");
    }

    void Finish(bool passed, string detail)
    {
        var summary = (passed ? "PASS " : "FAIL ") + detail;
        File.WriteAllText(Path.Combine(output, "startup-result.txt"), summary + Environment.NewLine);
        Debug.Log("DEMO STARTUP PROBE " + summary);
        Application.Quit(passed ? 0 : 1);
    }
}
