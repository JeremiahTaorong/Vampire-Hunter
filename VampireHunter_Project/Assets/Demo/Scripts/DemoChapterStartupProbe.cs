using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireHunter.Crypt;

[DefaultExecutionOrder(-40)]
internal sealed partial class DemoChapterStartupProbe : MonoBehaviour
{
    VampireCombatTest.CombatFighter gaitActor;
    Vector3 gaitInput;
    bool gaitSprint;
    // Only assigned during the isolated movement probe, after FormalCombat polls the keyboard.
    void Update()
    {
        if (!gaitActor) return;
        gaitActor.moveInput=gaitInput;
        gaitActor.sprint=gaitSprint;
    }
    const string Flag = "-vh-startup-probe";
    int chapter;
    bool verifyCastleGate, measureFrames;
    string output;
    bool movie, resume;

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
            RunStorage.IsolateProbe();
            destination = Path.Combine(bundle.Parent.FullName, "fullscreen-performance-" + room);
            measure = true;
#else
            return;
#endif
        }
        var runner = new GameObject("Packaged startup verification");
        DontDestroyOnLoad(runner);
        var probe = runner.AddComponent<DemoChapterStartupProbe>();
        probe.movie = RunStorage.Isolated && room == 0 && Array.IndexOf(args,"-vh-movie") >= 0;
        probe.resume = RunStorage.Isolated && room == 1 && Array.IndexOf(args,"-vh-continue") >= 0;
        probe.chapter = room;
        probe.verifyCastleGate = castleGate;
        probe.output = destination;
        probe.measureFrames = measure;
        probe.StartCoroutine(probe.Verify(launcher));
    }

    IEnumerator Verify(DemoChapterLauncher launcher)
    {
        Directory.CreateDirectory(output);
        bool reading = RunStorage.Isolated && chapter == 1 &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "-vh-reading") >= 0;
        if (reading) RunStorage.ReducedMotion = true;
        if (resume)
        {
            CourtyardSave.Slot = CourtyardSave.NewRunSlot();
            new CourtyardSave { prologueComplete=true, resumeChapter=1, hp=79 }.Write();
            CourtyardSave.RememberRun();
            CourtyardSave.Slot = CourtyardSave.NewRunSlot();
            launcher.Open();
        }
        yield return new WaitForSecondsRealtime(1.5f);
        Debug.Log($"QA display {Screen.fullScreenMode} {Screen.width}x{Screen.height} system={Display.main.systemWidth}x{Display.main.systemHeight} muted={AudioListener.volume==0}");
        bool soundTest = RunStorage.Isolated && chapter==0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-vh-sound")>=0;
        bool signalOk=true;
        if(soundTest) yield return Signal("menu", x=>signalOk &= x);
        bool offscreen = SceneViewEvidence.BatchPlayer;
        if (!offscreen)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "launcher.png"));
            float menuDeadline = Time.realtimeSinceStartup + 8f;
            while (!File.Exists(Path.Combine(output, "launcher.png")) && Time.realtimeSinceStartup < menuDeadline)
                yield return null;
            if (!File.Exists(Path.Combine(output, "launcher.png")) || !DemoChapterLauncher.IsOpen)
            {
                Finish(false, "Menu frame missing");
                yield break;
            }
        }
        else if (!DemoChapterLauncher.IsOpen || movie || reading)
        {
            Finish(false, "Batch player needs a menu and cannot validate presented UI or video");
            yield break;
        }
        bool gateQA=RunStorage.Isolated && Array.IndexOf(Environment.GetCommandLineArgs(),"-vh-gate-ui")>=0;
        if(gateQA && chapter==2){
            launcher.Show(1);yield return RelicFrame("cards",.6f);
            Finish(true,"Menu artwork");yield break;
        }
        if(gateQA && chapter==1){
            launcher.Show(1);yield return RelicFrame("chapters",.65f);
            launcher.Show(2); launcher.Activate(0);yield return RelicFrame("options",.45f);
            CourtyardSave.Slot=CourtyardSave.NewRunSlot();
            new CourtyardSave { prologueComplete=true,resumeChapter=1,hp=79 }.Write();
            CourtyardSave.RememberRun();
            launcher.Open();yield return RelicFrame("continue",.45f);
            launcher.Show(1);launcher.Activate(1);
        }
        else if (movie)
        {
            launcher.BeginNewPlaythrough();
            var player = launcher.GetComponent<UnityEngine.Video.VideoPlayer>();
            float deadline = Time.realtimeSinceStartup + 110;
            double last = 0;
            bool captured = false;
            while (player && Time.realtimeSinceStartup < deadline)
            {
                if (player.texture && player.time > last) last = player.time;
                if (last >= 5 && !captured)
                {
                    Debug.Log($"QA movie direct mute={player.GetDirectAudioMute(0)}");
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "opening.png"));
                    captured = true;
                }
                yield return null;
            }
            Debug.Log($"QA movie last frame time={last:F2}");
            if (last < 82 || player) { Finish(false,"Opening did not finish"); yield break; }
        }
        else if (!launcher.Choose(resume ? -1 : chapter) ||
                 (resume && (CourtyardSave.Slot != RunStorage.Latest || CourtyardSave.Read().hp != 79)))
        {
            Finish(false, "Launch or resume failed");
            yield break;
        }

        if (!offscreen && RunStorage.Isolated && launcher && DemoChapterRun.PendingScene != null)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output,"loading.png"));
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
        if (chapter == 1 && RunStorage.Isolated && !offscreen)
        {
            float entered = Time.realtimeSinceStartup;
            foreach (float t in new[] {.42f, 6.3f, 8.45f, 10.65f})
            {
                while (Time.realtimeSinceStartup-entered < t) yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "entrance-" + Mathf.RoundToInt(t*100) + ".png"));
            }
        }
        while (Time.realtimeSinceStartup < timeout)
        {
            if (chapter == 0)
                ready = CinematicChapterReveal.Active && (offscreen || CinematicChapterReveal.Active.LiveBlurReady);
            else if (chapter == 1)
            {
                var courtyard = FindObjectOfType<CourtyardChapter>();
                if (courtyard && courtyard.State != null && courtyard.State.courtyardIntroSeen &&
                    !CinematicChapterReveal.BlocksInput)
                    ready = courtyard.GetComponent<NavMeshAgent>().isOnNavMesh;
            }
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
                if (chapel && chapel.Story && chapel.Hunter && !CinematicChapterReveal.BlocksInput && chapel.Story.State.arrivalSeen)
                {
                    if (chapel.Story.IsModal)
                    {
                        yield return new WaitForSecondsRealtime(.4f);
                        if (!offscreen) ScreenCapture.CaptureScreenshot(Path.Combine(output, "arrival-modal.png"));
                        yield return new WaitForSecondsRealtime(.2f);
                        chapel.Choose(0);
                    }
                    else ready = !chapel.Overlay;
                }
            }
            else if (chapter == 8)
            {
                var director = FindObjectOfType<VampireHunter.Finale.ThroneRoomDirector>();
                if (director && !director.InArrivalFade && !CinematicChapterReveal.BlocksInput)
                {
                    if (director.IsOpeningDialogue)
                    {
                        if (!offscreen && !File.Exists(Path.Combine(output, "opening-dialogue.png")))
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

        if(ready && gateQA && chapter==1){
            yield return InspectObject(new Vector3(31,6,4),new Vector3(-6,-1,-15),"arch");
            bool ok=!GameObject.Find("PLACEHOLDER_Glowing window") && !GameObject.Find("Reference chapel window") && !CourtyardText.Chinese && CourtyardSave.Read().chapterTest;
            Finish(ok,"Chapter select / English / chapel arch");yield break;
        }
        if(ready && RunStorage.Isolated && Array.IndexOf(Environment.GetCommandLineArgs(),"-vh-chart")>=0)
        {
            yield return CheckNewPages();
            yield break;
        }
        if (ready && RunStorage.Isolated && Array.IndexOf(Environment.GetCommandLineArgs(), "-vh-relic") >= 0)
        {
            yield return VerifyRelics();
            yield break;
        }
        if(ready && RunStorage.Isolated && Array.IndexOf(Environment.GetCommandLineArgs(),"-vh-veil")>=0)
        {
            yield return VerifyPassageAndCombat();
            yield break;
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
                yield return new WaitForSecondsRealtime(2.2f);
                if (!offscreen) ScreenCapture.CaptureScreenshot(Path.Combine(output, "reveal.png"));
                float revealWait = Time.realtimeSinceStartup + 15f;
                while (CinematicChapterReveal.IsPlaying && Time.realtimeSinceStartup < revealWait)
                    yield return null;
                yield return new WaitForSecondsRealtime(.45f);
            }
            else
                yield return new WaitForSecondsRealtime(.45f);
            if (measureFrames && !offscreen)
                yield return MeasureFrames();
            SceneViewEvidence.Save(Path.Combine(output, "destination.png"));
            yield return new WaitForSecondsRealtime(.35f);
            if (reading)
            {
                var display = FindObjectOfType<CourtyardPresentation>();
                if (!display) { Finish(false, "Missing courtyard presentation"); yield break; }
                display.ReadTally();
                foreach (bool large in new[]{false,true})
                {
                    RunStorage.LargeText = large;
                    yield return new WaitForSecondsRealtime(.33f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, large ? "large.png" : "standard.png"));
                    yield return new WaitForSecondsRealtime(.3f);
                }
                CourtyardText.ToggleLanguage();
                yield return new WaitForSecondsRealtime(.25f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "alternate.png"));
                yield return new WaitForSecondsRealtime(.35f);
                CourtyardText.ToggleLanguage();
                display.DismissReading();
                foreach (var page in new[] { "silver", "runes", "warning" })
                {
                    if (page=="silver") display.ReadEvidence();
                    else if (page=="runes") display.ContinueReading();
                    else display.ReadWarning();
                    yield return new WaitForSecondsRealtime(.25f);
                    if (Time.timeScale!=0 || !GameObject.Find("Clue specimen"))
                    { Finish(false, "Inspection preview unavailable: "+page); yield break; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, page+".png"));
                    yield return new WaitForSecondsRealtime(.35f);
                    if (page!="silver") display.DismissReading();
                }
                if (Time.timeScale <= 0) { Finish(false, "Inspection did not release time"); yield break; }
            }
            if (!offscreen && (chapter == 2 || chapter == 4 || chapter == 5 || chapter == 6 || chapter == 8))
            {
                var journal = FieldNotesJournal.Ensure();
                journal.Open();
                yield return new WaitForSecondsRealtime(chapter == 2 ? 1.0f : .45f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output, "journal.png"));
                yield return new WaitForSecondsRealtime(.2f);
                journal.Close();
                yield return new WaitForSecondsRealtime(.25f);
            }
            if(RunStorage.Isolated && Array.IndexOf(Environment.GetCommandLineArgs(),"-vh-mix")>=0)
            {
                yield return Signal("chapter-"+chapter,x=>signalOk &= x);
                if(!signalOk){ Finish(false,"Missing chapter music");yield break; }
                var menuCheck=FindObjectOfType<DemoPauseMenu>();
                var chapelCheck=FindObjectOfType<Room06Chapter>();
                if(menuCheck && menuCheck.TryPause())
                {
                    yield return new WaitForSecondsRealtime(.3f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(output,"escape.png"));
                    Debug.Log("PAUSE CHECK "+chapter+" "+DemoPauseMenu.IsOpen+" "+Cursor.visible);
                    yield return new WaitForSecondsRealtime(.2f);
                    menuCheck.Resume();
                }
                else if(chapelCheck && !chapelCheck.Overlay)
                {
                    chapelCheck.Pause();
                    yield return new WaitForSecondsRealtime(.3f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(output,"escape.png"));
                    Debug.Log("PAUSE CHECK chapel "+chapelCheck.Paused);
                    yield return new WaitForSecondsRealtime(.2f);
                    chapelCheck.Resume();
                }
                else Debug.Log("PAUSE CHECK blocked "+chapter+" attached="+(menuCheck!=null));
                yield return new WaitForSecondsRealtime(.35f);
                if(chapter==8)
                {
                    foreach(var name in new []{"Arrival01","Arrival02","Arrival03","Altar01","Altar02","Altar03","Altar04","Altar05","Altar05Fallen","Altar06"})
                    {
                        var line=VampireHunter.Finale.ThroneRoomVoice.Load("Dialogue/"+name);
                        var original=Resources.Load<AudioClip>("Voice/Dialogue/"+name);
                        if(!line || line==original || !original || Mathf.Abs(line.length-original.length)>.01f)
                        { Finish(false,"Voice mismatch "+name); yield break; }
                        Debug.Log($"VOICE {name} {line.length:F3}");
                    }
                }
                if(chapter==0 || chapter==1)
                {
                    var input=FindObjectOfType<VampireCombatTest.FormalCombat>();
                    if(input && input.Hunter)
                    {
                        var actor=input.Hunter;
                        if(chapter==0)
                        {
                            actor.Request(VampireCombatTest.CombatCommand.Equip);
                            yield return new WaitForSecondsRealtime(3);
                            actor.Request(VampireCombatTest.CombatCommand.Light);
                            yield return new WaitForSecondsRealtime(3);
                            actor.Request(VampireCombatTest.CombatCommand.Equip);
                            yield return new WaitForSecondsRealtime(3);
                        }
                        gaitActor=actor;
                        var dir=Quaternion.Euler(0,input.Arena.CameraYaw,0)*Vector3.forward;
                        float start=Time.time;
                        float limit=Time.realtimeSinceStartup+13;
                        while(Time.time-start<8 && Time.realtimeSinceStartup<limit)
                        {
                            yield return null;
                            float t=Time.time-start;
                            gaitInput=t<4?dir:t<5?Vector3.zero:-dir;
                            gaitSprint=t>=5;
                            if(actor.motion && actor.motion.actor)
                            {
                                var rig=actor.motion.actor;
                                float left=rig.GetBoneTransform(HumanBodyBones.LeftFoot).position.y-input.transform.position.y;
                                float right=rig.GetBoneTransform(HumanBodyBones.RightFoot).position.y-input.transform.position.y;
                                Debug.Log($"GAIT {Time.time:F3} {actor.motion.Key} {actor.motion.Phase:F3} {left:F3} {right:F3}");
                            }
                        }
                        gaitActor=null;actor.moveInput=Vector3.zero;actor.sprint=false;
                        yield return new WaitForSecondsRealtime(.6f);
                    }
                }
            }
            if(soundTest)
            {
                yield return new WaitForSecondsRealtime(2);
                var pauseMenu=FindObjectOfType<DemoPauseMenu>();
                yield return Signal("village", x=>signalOk &= x);
                if(Array.IndexOf(Environment.GetCommandLineArgs(), "-vh-reset-audio") >= 0)
                {
                    if(!AudioSettings.Reset(AudioSettings.GetConfiguration()))
                    { Finish(false,"Audio reset failed"); yield break; }
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Signal("after-reset", x=>signalOk &= x);
                }
                if(!pauseMenu || !pauseMenu.TryPause()) { Finish(false,"Audio or pause failed"); yield break; }
                yield return new WaitForSecondsRealtime(.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"pause.png"));
                yield return new WaitForSecondsRealtime(.7f);
                DemoAudioControl.ToggleMute();
                yield return new WaitForSecondsRealtime(.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(output,"mute.png"));
                yield return new WaitForSecondsRealtime(.6f);
                DemoAudioControl.ToggleMute();
                pauseMenu.Resume();
                yield return new WaitForSecondsRealtime(.6f);
                yield return Signal("resume", x=>signalOk &= x);
                if(!signalOk) { Finish(false,"Audio output missing"); yield break; }
            }
            var capture = Path.Combine(output, "destination.png");
            float captureDeadline = Time.realtimeSinceStartup + 5f;
            while (!File.Exists(capture) && Time.realtimeSinceStartup < captureDeadline)
                yield return null;
            ready = File.Exists(capture);
        }
        Finish(ready, (ready ? "Rendered " : "Failed to render ") + expected);
    }

    IEnumerator Signal(string stage, Action<bool> result)
    {
        var data = new float[4096];
        float energy=0;
        AudioListener.GetOutputData(data,0);
        for(int i=0;i<12;i++)
        {
            yield return new WaitForSecondsRealtime(.10f);
            AudioListener.GetOutputData(data,0);
            foreach(float x in data) energy+=x*x;
        }
        float rms=Mathf.Sqrt(energy/(12*data.Length));
        bool music=false;
        foreach(var src in FindObjectsOfType<AudioSource>())
            if(src.isPlaying && src.clip && (src.clip.name=="Lanterns" || src.GetComponent<ChapterScore>()) && src.volume>0)
            {
                music=true;
                Debug.Log($"MIX {stage} track={src.clip.name} vol={src.volume:F2} offset={src.time:F2}");
            }
        Debug.Log($"AUDIO {stage} rms={rms} music={music}");
        result(music && rms>.00001f);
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

    IEnumerator MapShot(string name)
    {
        var book=FieldNotesJournal.Ensure();
        book.OpenChart();
        yield return RelicFrame(name,1.47f);
        ConfirmRelic(FieldNotesJournal.IsOpen,name);
        book.Close();
        yield return new WaitForSecondsRealtime(.92f);
    }

    IEnumerator CheckNewPages()
    {
        float until=Time.realtimeSinceStartup+30;
        while((CinematicChapterReveal.IsPlaying||DemoPresentation.Active) && Time.realtimeSinceStartup<until)yield return null;
        if(chapter==4)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            while((CryptEntranceCinematic.BlocksInput || CinematicChapterReveal.BlocksInput || DemoPresentation.Active || DemoGameplayGate.InputBlocked) && Time.realtimeSinceStartup<until)yield return null;
            yield return new WaitForSecondsRealtime(.5f);
        }
        else if(chapter!=2 && chapter!=8)yield return MapShot("chart-"+chapter);
        if(chapter==0)
        {
            int loaded=0;
            for(int i=0;i<26;i++){var clip=Resources.Load<AudioClip>("Spoken/Case"+i);if(clip&&clip.length>.2f) loaded++;}
            ConfirmRelic(loaded==26,"testimony clips "+loaded);
            yield return VerifyCastleGate();
            yield break;
        }
        if(chapter==4)
        {
            var c=FindObjectOfType<CryptChapter>();
            c.Interact("cloth");
            yield return new WaitForSecondsRealtime(.3f);
            bool read=c.ModalOpen && Cursor.visible;
            c.CloseModal();
            yield return new WaitForSecondsRealtime(.45f);
            ConfirmRelic(read && !Cursor.visible && Cursor.lockState==CursorLockMode.Locked,"cloth close and mouse recapture "+Cursor.lockState);
            c.progress.Infect(); c.progress.echoAttuned=true;c.progress.burstEquipped=true;c.ApplyWorld();
            c.Warp(c.preparationSpawn.position);
            yield return new WaitForSecondsRealtime(.5f);
            yield return MapShot("chart-ritual");
        }
        if(chapter==2)
        {
            var seal=FindObjectOfType<LibraryReliquary>();
            ConfirmRelic(seal && seal.GetComponent<MeshFilter>().sharedMesh.vertexCount>2000,"seal mesh");
            if(seal)yield return InspectObject(seal.transform.position,seal.transform.forward*2.25f,"seal");
        }
        if(chapter==8)
        {
            var d=FindObjectOfType<VampireHunter.Finale.ThroneRoomDirector>();
            d.PreviewBook();
            yield return RelicFrame("story-end",.65f);
        }
        Finish(relicFailures==0,"New pages "+chapter);
    }
    IEnumerator InspectObject(Vector3 center,Vector3 offset,string label)
    {
        var eye=Camera.main;
        void Frame(UnityEngine.Rendering.ScriptableRenderContext ctx,Camera view)
        {
            if(view!=eye)return;
            view.transform.position=center+offset;
            view.transform.LookAt(center);
        }
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=Frame;
        try{yield return RelicFrame(label,.35f);}
        finally{UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=Frame;}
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
        SceneViewEvidence.Save(Path.Combine(output, "destination.png"));
        yield return new WaitForSecondsRealtime(.5f);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-vh-chart")>=0){
            yield return MapShot("chart-court");
            ConfirmRelic(!GameObject.Find("Angel robe") && !GameObject.Find("Reference chapel window"),"prototype geometry disabled");
            var statue=GameObject.Find("Reference fountain angel");
            if(statue)yield return InspectObject(statue.transform.position+Vector3.up,Vector3.back*4,"statue");
        }
        Finish(relicFailures==0 && File.Exists(Path.Combine(output, "destination.png")),
            "Castle gate loaded and rendered Courtyard_LibraryHall after the entrance cinematic");
    }

    void Finish(bool passed, string detail)
    {
        var summary = (passed ? "PASS " : "FAIL ") + (SceneViewEvidence.BatchPlayer ? "OFFSCREEN " : "") + detail;
        File.WriteAllText(Path.Combine(output, "startup-result.txt"), summary + Environment.NewLine);
        Debug.Log("DEMO STARTUP PROBE " + summary);
        Application.Quit(passed ? 0 : 1);
    }
}
