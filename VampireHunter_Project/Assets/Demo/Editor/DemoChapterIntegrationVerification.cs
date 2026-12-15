using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireHunter.Crypt;
using VampireHunter.Finale;

[InitializeOnLoad]
static class DemoChapterIntegrationVerification
{
    const string Pending = "DemoChapterIntegrationVerification";
    static string Evidence => DemoChapterIntegrationVerification.TestDirectory;
    internal static bool RoutesOnly => RunStorage.Isolated && Environment.GetCommandLineArgs().Contains("-vh-ending-matrix");
    internal static bool RitualOnly => RunStorage.Isolated && Environment.GetCommandLineArgs().Contains("-vh-ritual-probe");
    internal static string TestDirectory => RoutesOnly ? "Evidence/RC/ending" :
        RitualOnly ? "Evidence/RC/ritual" :
        RunStorage.Isolated ? "Evidence/RC/integration" : "Evidence/chapter-integration-20261208";
    static bool started;

    static DemoChapterIntegrationVerification()
    {
        EditorApplication.update += () =>
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Pending, false) || started) return;
            if (!UnityEngine.Object.FindObjectOfType<DemoPrologueFlow>()) return;
            started = true;
            var runner = new GameObject("Chapter integration verification");
            UnityEngine.Object.DontDestroyOnLoad(runner);
            runner.AddComponent<DemoChapterIntegrationRunner>();
        };
    }

    public static void Run()
    {
        Directory.CreateDirectory(Evidence);
        SessionState.SetBool(Pending, true);
        EditorSceneManager.OpenScene(Room01PlayEntry.OrbitPrologue);
        EditorApplication.EnterPlaymode();
    }

    internal static void Finish(IEnumerable<string> report, int failures)
    {
        File.WriteAllLines(Evidence + "/play-mode.txt", report);
        SessionState.EraseBool(Pending);
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}

sealed partial class DemoChapterIntegrationRunner : MonoBehaviour
{
    static string Evidence => DemoChapterIntegrationVerification.TestDirectory;
    readonly List<string> report = new List<string>();
    readonly HashSet<string> scratchSlots = new HashSet<string>();
    readonly List<string> runtimeErrors = new List<string>();
    int passes, failures;
    float deadline;

    IEnumerator Start()
    {
        report.Add($"Unity {Application.unityVersion} / {SystemInfo.graphicsDeviceType} / {DateTime.Now:O}");
        Application.logMessageReceived += RecordError;
        deadline = Time.realtimeSinceStartup + 340;
        var steps = new Stack<IEnumerator>();
        steps.Push(DemoChapterIntegrationVerification.RoutesOnly ? VerifyEndingRoutes() :
            DemoChapterIntegrationVerification.RitualOnly ? VerifyRitualOnly() : Verify());
        while (steps.Count > 0 && Time.realtimeSinceStartup < deadline)
        {
            IEnumerator step = steps.Peek();
            object next;
            try
            {
                if (!step.MoveNext()) { steps.Pop(); continue; }
                next = step.Current;
            }
            catch (Exception ex)
            {
                Check(false, ex.ToString());
                break;
            }
            if (next is IEnumerator nested) steps.Push(nested);
            else yield return next;
        }
        if (Time.realtimeSinceStartup >= deadline) Check(false, "Verification met the time limit.");
        foreach (string err in runtimeErrors) report.Add("UNITY ERROR " + err);
        Check(runtimeErrors.Count == 0, "Scenes produce no Unity errors or exceptions during verification");
        foreach (string slot in scratchSlots)
        {
            if (!slot.StartsWith("courtyard-run-", StringComparison.Ordinal)) continue;
            foreach (string tail in new[] { ".json", ".json.bak" })
            {
                var file = Path.Combine(RunStorage.Root, slot + tail);
                if (File.Exists(file)) File.Delete(file);
            }
            var dir = Path.Combine(RunStorage.Root, "DemoChapterRuns", slot);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        report.Add($"RESULT {passes}/{passes + failures}");
        DemoChapterIntegrationVerification.Finish(report, failures);
    }

    void RecordError(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            runtimeErrors.Add(message + "\n" + stack);
    }

    IEnumerator Verify()
    {
        string latest = PlayerPrefs.GetString("Demo.LatestCourtyardRun");
        foreach (int chapter in new[] { 0, 1, 2, 4, 5, 6, 8 })
            Check(DemoChapterRun.CanTravel(chapter), $"{chapter:00} is registered in the build scenes");

        var arch = GameObject.Find("Cut stone arch");
        Check(arch && arch.GetComponent<MeshFilter>().sharedMesh.subMeshCount==4 &&
              arch.GetComponent<MeshRenderer>().sharedMaterials.Select(m=>m ? m.name : null).SequenceEqual(
                  new[]{ "M_Imported_MedievalMasonry","M_Imported_CastleDoor","Camp blackened iron","Porch amber glass" }) &&
              arch.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m && m.shader.isSupported) &&
              !arch.GetComponent<Collider>() && !GameObject.Find("Oak gate stave"),
              "Prologue ironbound gate uses stone, oak, iron and leaded glass with no duplicate doors or extra collision");
        if (RunStorage.Isolated)
        {
            string old = CourtyardSave.Slot;
            string isolated = CourtyardSave.Slot = CourtyardSave.NewRunSlot();
            scratchSlots.Add(isolated);
            var run = new CourtyardSave { hp=73, prologueComplete=true, resumeChapter=1 };
            run.Write();
            CourtyardSave.RememberRun();
            run.hp=58;
            run.Write();
            Check(CourtyardSave.TryReadLatestRun(out var slot,out var current) && slot == isolated && current.hp == 58,
                "Isolated campaign reads most recent save");
            File.WriteAllText(CourtyardSave.PathName,"{broken");
            Check(CourtyardSave.TryReadLatestRun(out _,out var backup) && backup.hp == 73,
                "Damaged isolated primary falls back to the previous complete save");
            CourtyardSave.Slot = old;
        }
        var menu = new GameObject("Verification launcher").AddComponent<DemoChapterLauncher>();
        Invoke(menu, "Open");
        Check(DemoChapterLauncher.IsOpen && Time.timeScale == 0f, "Opening launcher pauses gameplay");
        yield return null;
        Check((bool)Invoke(menu, "Choose", 1), "Launcher selects Room 01");
        scratchSlots.Add(CourtyardSave.Slot);
        yield return SceneReady<CourtyardChapter>(CourtyardLibraryConnection.FormalScene);
        var cour = FindObjectOfType<CourtyardChapter>();
        Check(cour && !cour.State.cleared, "Chapter 01 starts before the courtyard encounter");

        var timber = FindObjectsOfType<MeshFilter>().Where(f=>f.name=="Camp crate" || f.name=="Table top" ||
            f.name=="Bench" || f.name=="Table trestle").ToArray();
        Check(timber.Length==9 && timber.All(f=> f.sharedMesh && f.sharedMesh.subMeshCount==2 &&
            f.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m && m.shader.isSupported)) &&
            timber.Count(f=>f.GetComponent<Collider>())==1 && GameObject.Find("Table top").GetComponent<BoxCollider>(),
            "Nine furnished camp props have two material slots and only the original table collider");
        var streams = FindObjectsOfType<MeshFilter>().Where(f=>f.name=="Fountain arc").ToArray();
        var water = GameObject.Find("Fountain water").GetComponent<Renderer>();
        Check(streams.Length==6 && streams.All(f=>f.sharedMesh && f.sharedMesh.vertexCount==225 &&
            f.GetComponent<Renderer>().sharedMaterial.shader.isSupported &&
            f.GetComponent<Renderer>().bounds.min.y <= water.bounds.max.y &&
            f.GetComponent<Renderer>().bounds.max.y > 2.2f && !f.GetComponent<Collider>()),
            "All six flowing arcs meet the water and do not block movement");
        var torches = FindObjectsOfType<Transform>().Where(t=>t.name=="Warm iron brazier").ToArray();
        Check(torches.Length==15 && torches.All(t=> {
            var bowl=t.Find("Brazier bowl").GetComponent<MeshRenderer>().bounds;
            var post=t.Find("Iron post").GetComponent<MeshRenderer>().bounds;
            var emitter=t.Find("Reused prologue fire and sparks/fx_fire");
            return emitter && post.max.y >= bowl.min.y && post.max.y <= bowl.max.y &&
                (emitter.position-new Vector3(bowl.center.x,bowl.max.y,bowl.center.z)).magnitude<.035f;
        }), "All 15 brazier posts stop inside their bowls and fire starts on the rim");
        var dressings=FindObjectsOfType<MeshFilter>();
        var braziers=dressings.Where(v=>v.name=="Brazier bowl" || v.name=="Brazier iron bowl").ToArray();
        Check(braziers.Length==19 && braziers.All(v=>{
            var parts=v.GetComponent<MeshRenderer>().sharedMaterials;
            return v.sharedMesh && v.sharedMesh.name=="Wrought fire basket" && !v.GetComponent<Collider>()
                && parts.Length==3 && parts.All(m=>m && m.shader.isSupported) && parts[1].IsKeywordEnabled("_EMISSION");
        }), "All nineteen wrought-iron fire baskets have live ember materials and no colliders");
        var piers=dressings.Where(v=>v.name=="Pier thick cap").ToArray();
        Check(piers.Length==4 && piers.All(v=>{
            var bowl=v.transform.parent.Find("Brazier iron bowl").GetComponent<MeshRenderer>().bounds;
            var emitter=v.transform.parent.Find("Reused prologue fire and sparks/fx_fire");
            return v.sharedMesh.name=="Bell pier capital" && emitter &&
                (emitter.position-new Vector3(bowl.center.x,bowl.max.y,bowl.center.z)).magnitude<.035f;
        }), "Four bridge capitals carry centred, lit bowls");
        var inlays=dressings.Where(v=>v.name=="East bank directional sett").ToArray();
        Check(inlays.Length==24 && inlays.All(v=>!v.GetComponent<Collider>() &&
            Physics.RaycastAll(v.transform.position+Vector3.up*.12f,Vector3.down,.22f,~0,QueryTriggerInteraction.Ignore)
                .Any(h=>h.normal.y>.85f && Mathf.Abs(h.point.y-v.transform.position.y)<.04f)),
            "All exposed east-bank guide stones meet the final landing, ramp or ground");
        var exhibits=new[]{ "Register tally", "Silver cuts and chapel runes", "Elias's warning stone and east trail mark",
            "Library wayfinding at the east bridgehead" }.Select(GameObject.Find).ToArray();
        Check(exhibits.All(o=>o && o.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh &&
            f.sharedMesh.subMeshCount>=3 && f.sharedMesh.vertexCount>200 && !o.GetComponent<Collider>() &&
            o.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m && m.shader.isSupported)),
            "All four evidence and wayfinding models use the baked geometry and preserve traversal");
        var effects = cour.GetComponent<CourtyardEffects>();
        if (effects)
        {
            var point = cour.transform.position + Vector3.up;
            for (int i = 0; i < 12; i++) effects.HolyImpact(point + Vector3.right * i * .12f);
            yield return null;
            Check(FindObjectsOfType<ParticleSystem>().Count(ps => ps.name == "Courtyard impacts" && ps.particleCount > 0) == 1 &&
                FindObjectsOfType<AudioSource>().Count(v => v.name == "Courtyard impact audio") == 8,
                "12 overlapping impact bursts share one active emitter and eight spatial voices");
        }
        var flowers = FindObjectsOfType<LODGroup>().Where(g=>g.name=="Geranium").ToArray();
        Check(flowers.Length==256 && flowers.All(g=>g.lodCount==3 && g.GetLODs().All(l =>
            l.renderers.Length==1 && l.renderers[0] && l.renderers[0].sharedMaterial &&
            l.renderers[0].sharedMaterial.name.StartsWith("Reference violet glowing petals"))),
            $"All {flowers.Length} violet flowers have three levels and retain their emissive material");
        yield return InspectEntrance("courtyard", 13.6f);
        yield return Launch(2);
        yield return InspectEntrance("library", 6.5f);
        var decor = GameObject.Find("Formal hall decor");
        if (decor)
        {
            int aligned = 0;
            foreach (Transform pivot in decor.transform)
            {
                if (!pivot.name.EndsWith(" placement") || pivot.name.StartsWith("chandelier_01")) continue;
                var meshes=pivot.GetComponentsInChildren<MeshRenderer>();
                if (meshes.Length == 0) continue;
                var bounds=meshes[0].bounds;
                foreach (var m in meshes) bounds.Encapsulate(m.bounds);
                Vector3 delta = bounds.center-pivot.position;
                Debug.Log($"HALL ALIGN {pivot.name} delta={delta} minY={bounds.min.y-pivot.position.y:F3} size={bounds.size}");
                if (new Vector2(delta.x, delta.z).magnitude < .4f) aligned++;
            }
            Check(aligned == 27, $"Library decorative groups match their local anchors ({aligned} within 40 cm)");
            Check(decor.GetComponentsInChildren<MeshRenderer>().All(r=>r.name!="chandelier_01"),
                "No loose chandelier meshes in the courtyard");
        }
        else Check(false, "Library decoration root exists");
        var library = FindObjectOfType<CourtyardLibraryArrival>();
        var hall = FindObjectOfType<CourtyardChapter>();
        Check(library && library.UsesFormalHallControls && hall.State.hiddenCommittedC == 10,
            "02 shortcut spawns inside the hall without completing the library puzzle");
        if (!library || !hall) yield break;
        Check(!library.Inspect(CourtyardLibraryArrival.Station.Crypt), "Locked library exit rejects departure");
        hall.State.libraryMap = hall.State.libraryDiary = hall.State.libraryUnlocked = true;
        hall.Save();
        var puzzle = FindObjectOfType<LibraryHallPuzzle>();
        if (puzzle) puzzle.Unlock();
        library.ClosePage();
        Check(library.Inspect(CourtyardLibraryArrival.Station.Crypt), "Unlocked library exit loads the Crypt");
        yield return SceneReady<CryptChapter>(DemoChapterRun.CryptScene);
        var crypt = FindObjectOfType<CryptChapter>();
        Check(crypt && !crypt.progress.infected && crypt.progress.committedC == 10, "04 receives the Human hidden corruption without infecting early");
        if (!crypt) yield break;
        Check(crypt.GetComponent<NavMeshAgent>().isOnNavMesh, "04 has a live navigation surface");
        yield return Capture("04-crypt");
        float await04 = Time.realtimeSinceStartup + 32f;
        while (!crypt.CanBeginAction && Time.realtimeSinceStartup < await04) yield return null;
        Check(crypt.CanBeginAction, "04 arrival gives control back before the return trip");
        string returnSlot = CourtyardSave.Slot;
        crypt.Interact("return");
        yield return SceneReady<CourtyardChapter>(CourtyardLibraryConnection.FormalScene);
        hall = FindObjectOfType<CourtyardChapter>();
        if (!hall) yield break;
        library = FindObjectOfType<CourtyardLibraryArrival>();
        float settle = Time.realtimeSinceStartup + 2.5f;
        while (Time.realtimeSinceStartup < settle) yield return null;
        Check(hall.State.libraryComplete && hall.State.libraryUnlocked && returnSlot == CourtyardSave.Slot &&
              library.UsesFormalHallControls, "04 returns to the same solved library save");
        var north = hall.libraryConnection.continuousHall.TransformPoint(new Vector3(20.65f,0,28f));
        var walker = hall.GetComponent<NavMeshAgent>();
        var path = new NavMeshPath();
        bool route = NavMesh.SamplePosition(north,out var tile,1f,walker.areaMask) && walker.CalculatePath(tile.position,path) &&
            path.status == NavMeshPathStatus.PathComplete;
        Check(route, $"Solved maze is traversable from the restored entrance ({path.status})");
        if (route)
        {
            walker.speed=12f; walker.stoppingDistance=.1f; walker.isStopped=false;
            walker.SetPath(path);
            float travelUntil = Time.realtimeSinceStartup + 22f;
            while(Vector3.Distance(walker.transform.position,tile.position) > .45f && Time.realtimeSinceStartup < travelUntil) yield return null;
            Check(Vector3.Distance(walker.transform.position,tile.position) < .5f, "Returning hunter reaches north gate on foot");
        }
        else if (NavMesh.SamplePosition(north,out tile,1f,walker.areaMask))
        {
            // Diagnose the interaction independently if the path to it was broken.
            walker.Warp(tile.position);
            yield return null;
        }
        bool repeat = library.TryInspectNearby() && DemoGameplayGate.Traveling;
        Check(repeat, "E at the already visited crypt gate travels again");
        if (repeat)
        {
            yield return SceneReady<CryptChapter>(DemoChapterRun.CryptScene);
            Check(CourtyardSave.Slot == returnSlot && FieldNotesJournal.Ensure().Has("room02.crypt"),
                "Round trip preserves slot and gate journal entry");
        }

        yield return Launch(4);
        crypt = FindObjectOfType<CryptChapter>();
        Check(crypt && !crypt.progress.infected && crypt.progress.resumeRoom == 4, "04 shortcut starts before infection");
        if (crypt && RunStorage.Isolated) yield return CheckInfection(crypt);
        yield return Launch(5);
        crypt = FindObjectOfType<CryptChapter>();
        Check(crypt && crypt.progress.infected && crypt.progress.echoAttuned && crypt.progress.burstEquipped && crypt.progress.resumeRoom == 5,
            "05 shortcut starts in the Blood Burst preparation area");
        if (!crypt) yield break;
        var presentation = Camera.main.GetComponent<DemoPresentation>();
        if (presentation && presentation.IsPlaying) presentation.Skip();
        // Wait through the real chapter reveal before exercising either exit condition.
        float waitStart = Time.realtimeSinceStartup;
        bool revealBlocked = CinematicChapterReveal.BlocksInput;
        while (!crypt.CanBeginAction && Time.realtimeSinceStartup - waitStart < 22f) yield return null;
        Check(crypt.CanBeginAction, $"05 accepts input after reveal (initial reveal block={revealBlocked}, waited {Time.realtimeSinceStartup - waitStart:F2}s)");
        yield return Capture("05-ritual-hall");
        crypt.Interact("exit");
        Check(SceneManager.GetActiveScene().name == DemoChapterRun.CryptScene && !DemoGameplayGate.Traveling,
            "05 exit remains gated before guardian, fragment and testimony");
        if (RunStorage.Isolated)
        {
            yield return CheckRitual(crypt);
            if (!crypt.progress.cleared || !crypt.progress.fragment || !crypt.progress.survivorHeard)
            {
                Check(false, "05 ritual prerequisites were not fulfilled");
                yield break;
            }
        }
        else
        {
            crypt.progress.cleared = crypt.progress.fragment = crypt.progress.survivorHeard = true;
            crypt.progress.phase = "Cleared";
        }
        // Fixed cross-chapter handoff values make a dropped or clamped field visible.
        crypt.progress.committedC = 42;
        crypt.progress.bp = 16;
        crypt.progress.potions = 1;
        crypt.GetComponent<DemoHealth>().RestoreChapterHealth(73);
        Check(crypt.CanBeginAction, $"05 is interactive before testing transfer ({crypt.Action}, {DemoPresentation.Active}, {crypt.SessionBlocked})");
        crypt.Interact("exit");
        yield return SceneReady<Room06Chapter>(DemoChapterRun.ChapelScene);
        var chapel = FindObjectOfType<Room06Chapter>();
        Check(chapel && chapel.Story.State.committedC == 42 && chapel.Story.State.bp == 16 &&
            chapel.Story.State.hp == 73 && chapel.Story.State.potions == 1 && CourtyardSave.Read().ritualFragment,
            "05 exit passes HP, BP, committed corruption, potions and fragment to Room 06");
        if (!chapel) yield break;
        Check(NavMesh.SamplePosition(chapel.Hunter.position, out _, 2f, NavMesh.AllAreas),
            "Room 06 runtime navigation reaches the hunter spawn");
        yield return Capture("06-chapel");

        yield return Launch(6);
        chapel = FindObjectOfType<Room06Chapter>();
        Check(chapel && chapel.Story.State.committedC == 30 && !chapel.Story.State.mistUnlocked,
            "06 shortcut starts with infected stats before the Blood Mist lesson");
        if (!chapel) yield break;
        chapel.Story.Close();
        chapel.Story.Interact("throne");
        Check(!DemoGameplayGate.Traveling, "06 north exit requires its seal and guardian");
        var state = chapel.Story.State;
        state.mistUnlocked = state.bloodB = state.sealBroken = true;
        state.clearedEncounters = Room06StoryState.AllEncounters;
        state.committedC = 36;
        state.hp = 68;
        state.bp = 14;
        chapel.Story.Interact("throne");
        chapel.Story.Choose(0);
        yield return SceneReady<ThroneRoomDirector>(DemoChapterRun.FinaleScene);
        var finale = FindObjectOfType<ThroneRoomDirector>();
        Check(finale && finale.startingCorruption == 36 && finale.player.health == 68 && finale.player.blood == 14 &&
            finale.fragmentsCollected == 1, "06 exit passes live state and one legitimate fragment to the finale");
        if (!finale) yield break;
        yield return Capture("08-throne-room");
        Invoke(finale, "EndOpeningDialogue");
        Invoke(finale, "TryReturnToChapel");
        yield return SceneReady<Room06Chapter>(DemoChapterRun.ChapelScene);
        chapel = FindObjectOfType<Room06Chapter>();
        Check(chapel && chapel.Story.State.sealBroken && chapel.Story.State.committedC == 36 &&
            chapel.Hunter.position.z > 35f, "08 return preserves chapel progress and arrives at its north exit");

        yield return Launch(8);
        finale = FindObjectOfType<ThroneRoomDirector>();
        Check(finale && finale.startingCorruption == 22 && finale.fragmentsCollected == 1 &&
            !finale.FinalArenaLocked, "08 shortcut starts in preparation with an isolated run");
        Check(PlayerPrefs.GetString("Demo.LatestCourtyardRun") == latest, "Test launches do not overwrite the formal Continue slot");
        if (RunStorage.Isolated)
            Check(CourtyardSave.TryReadLatestRun(out _,out var previous) && previous.hp == 73,
                "Campaign Continue survives all isolated shortcut tests");
        if (!finale) yield break;
        Invoke(finale, "EndOpeningDialogue");
        float readyDeadline = Time.realtimeSinceStartup + 22f;
        while (finale.InteractionLocksPlayer && Time.realtimeSinceStartup < readyDeadline) yield return null;
        Check(!finale.InteractionLocksPlayer, "08 altar approach waits for the camera and title");
        var body = finale.player.GetComponent<CharacterController>();
        body.enabled = false;
        finale.player.transform.position = finale.preparationAltar.position + Vector3.back * 1.5f;
        body.enabled = true;
        finale.TryBeginFinale(finale.player);
        Check(finale.IsAltarInteraction && !finale.FinalArenaLocked, "08 first interaction opens confirmation without locking");
        float until = Time.realtimeSinceStartup + 6;
        while (Camera.main.GetComponent<ThroneRoomCamera>().IsTransitioning && Time.realtimeSinceStartup < until)
            yield return null;
        yield return null;
        finale.TryBeginFinale(finale.player);
        Check(finale.FinalArenaLocked, "08 preparation confirmation saves the arena lock");
        SceneManager.LoadSceneAsync(DemoChapterRun.FinaleScene);
        yield return null;
        yield return SceneReady<ThroneRoomDirector>(DemoChapterRun.FinaleScene);
        finale = FindObjectOfType<ThroneRoomDirector>();
        Check(finale && finale.FinalArenaLocked && !finale.StanceChosen,
            "Reload after sealing the arena resumes the unfinished stance dialogue");
    }

    IEnumerator Launch(int chapter)
    {
        Check(DemoChapterRun.StartTest(chapter), $"Launch chapter {chapter:00}");
        scratchSlots.Add(CourtyardSave.Slot);
        var target = DemoChapterRun.SceneFor(chapter);
        float until = Time.realtimeSinceStartup + 23;
        while ((DemoGameplayGate.Traveling || SceneManager.GetActiveScene().name != target) && Time.realtimeSinceStartup < until)
            yield return null;
        for (int i = 0; i < 4; i++) yield return null;
        Check(SceneManager.GetActiveScene().name == target, $"Scene loaded for {chapter:00}");
    }

    IEnumerator SceneReady<T>(string scene) where T : Component
    {
        float until = Time.realtimeSinceStartup + 28;
        while ((DemoGameplayGate.Traveling || SceneManager.GetActiveScene().name != scene || !FindObjectOfType<T>()) &&
               Time.realtimeSinceStartup < until) yield return null;
        for (int i = 0; i < 4; i++) yield return null;
        Check(SceneManager.GetActiveScene().name == scene && FindObjectOfType<T>(), $"Scene ready: {scene}");
        if (scene == DemoChapterRun.ChapelScene || scene == DemoChapterRun.CryptScene || scene == DemoChapterRun.FinaleScene)
        {
            int missing = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true))
                .Sum(x => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(x.gameObject));
            Check(missing == 0, $"{scene}: serialized components have scripts ({missing} missing)");
        }
    }

    IEnumerator InspectEntrance(string region, float duration)
    {
        if (!Environment.GetCommandLineArgs().Contains("-vh-audit-views")) yield break;
        var cam = Camera.main;
        var player = FindObjectOfType<DemoMovement>();
        var meshes = FindObjectsOfType<MeshRenderer>();
        float start = Time.realtimeSinceStartup;
        for (float sec=.15f;sec<duration;sec+=.82f)
        {
            while (Time.realtimeSinceStartup-start < sec) yield return null;
            string name=region+"-"+Mathf.RoundToInt(sec*100).ToString("0000");
            yield return Capture(name);
            Debug.Log($"QA VIEW {name} player={player.transform.position} camera={cam.transform.position} forward={cam.transform.forward}");
            var ray=cam.ViewportPointToRay(new Vector3(.45f,.52f,0));
            foreach (var m in meshes)
            {
                if (!m || !m.enabled || !m.bounds.IntersectRay(ray,out var dist) || dist>6f) continue;
                if(!m.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh)continue;
                var title=m.name;
                for(var t=m.transform.parent;t!=null;t=t.parent) title=t.name+"/"+title;
                Debug.Log($"QA NEAR {name} {dist:F2} {title} mesh={mf.sharedMesh.name} center={m.bounds.center} size={m.bounds.size}");
            }
        }
    }

    IEnumerator Capture(string name)
    {
        int end = Time.frameCount + 4;
        while (Time.frameCount < end) yield return null;
        Camera camera = Camera.main;
        if (!camera) yield break;
        var saved = camera.targetTexture;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(960, 600, 24);
        var pixels = new Texture2D(960, 600, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 960, 600), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Evidence + "/" + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = saved;
            RenderTexture.ReleaseTemporary(target);
            Destroy(pixels);
        }
    }

    static object Invoke(object target, string method, params object[] args)
    {
        return target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }

    void Check(bool value, string description)
    {
        if (value) passes++; else failures++;
        string line = (value ? "PASS " : "FAIL ") + description;
        report.Add(line);
        Debug.Log("CHAPTER INTEGRATION " + line);
    }
}
