using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Session codex presented as an interactive antique leather-and-vellum hunter's grimoire.
[DefaultExecutionOrder(50)]
public sealed partial class FieldNotesJournal : MonoBehaviour
{
    public static FieldNotesJournal Instance { get; private set; }
    public static bool IsOpen => Instance && Instance.open;
    public static bool IsClosing => Instance && Instance.closing;
    public static bool BlocksInput => IsOpen || (Instance && (Instance.closing || Time.frameCount <= Instance.blockFrame));

    readonly HashSet<string> discovered = new HashSet<string>();
    readonly List<string> chronology = new List<string>();
    string dirtySlot;
    readonly HashSet<string> unread = new HashSet<string>();

    public bool Concluded { get; private set; }
    public bool WrongAttempt { get; private set; }
    public bool LibraryConcluded => Has("room02.conclusion");
    public bool LibraryWrongAttempt { get; private set; }
    public int UnreadCount => unread.Count;
    public bool HasAnyDeductionReady => PrologueChoicesReady || CourtyardChoicesReady || LibraryChoicesReady;

    bool open;
    bool closing;
    bool closeSkipTome;
    bool wrongCourtyardChoice;

    CourtyardChapter courtyard;
    DemoInvestigation prologue;
    CourtyardLibraryArrival library;
    VampireHunter.Crypt.CryptChapter crypt;
    Room06Chapter chapel;
    VampireHunter.Finale.ThroneRoomDirector throne;
    VampireCombatTest.FormalCombat combat;
    LibraryHallPuzzle puzzle;

    bool PrologueChoicesReady
    {
        get
        {
            if (!prologue) prologue = FindObjectOfType<DemoInvestigation>();
            return prologue && prologue.CanDeduce && !Concluded &&
                Has("emblem") && Has("trail") && Has("witness");
        }
    }

    bool CourtyardChoicesReady
    {
        get
        {
            if (!courtyard) courtyard = FindObjectOfType<CourtyardChapter>();
            return courtyard && courtyard.CanConfirmInvestigation;
        }
    }

    bool LibraryChoicesReady
    {
        get
        {
            if (!library) library = FindObjectOfType<CourtyardLibraryArrival>();
            return InLibraryHall && Has("room02.map") && Has("room02.diary") &&
                !LibraryConcluded && !Has("room02.crypt");
        }
    }

    bool InLibraryHall => library && library.UsesFormalHallControls;
    bool ShowCourtyardEntry => courtyard != null || Has("room01.silver") || Has("room01.runes") ||
        Has("room01.tally") || Has("room01.warning") || Has("room01.ash") || Has("room01.fragment") ||
        Has("room01.silverdash") || Has("room01.conclusion");
    bool ShowLibraryEntry => InLibraryHall || Has("room02.open") || Has("room02.map") || Has("room02.diary") ||
        Has("room02.seal") || Has("room02.crypt") || Has("room02.conclusion");
    bool ShowCryptEntry => crypt != null || Has("room04.arrival") || Has("room04.seal") || Has("room04.echo") ||
        Has("room05.fragment") || Has("room05.witness") || Has("room04.cloth") || Has("room04.chains") || Has("room05.record");
    bool ShowRitualEntry => (crypt && crypt.CurrentRoom == 5) || Has("room05.arrival") || Has("room05.cleared") ||
        Has("room05.fragment") || Has("room05.witness") || Has("room05.record");
    bool ShowChapelEntry => chapel != null || Has("room06.arrival") || Has("room06.fragment") || Has("room06.ash") || Has("room06.record") || Has("room06.mist") ||
        Has("room06.seal") || Has("room06.altar") || Has("room06.complete");
    bool ShowThroneEntry => throne != null || Has("room08.arrival") || Has("room08.stance") || Has("room08.victory");
    bool ShowArsenalEntry => combat != null || courtyard != null || Has("room01.holywater") ||
        Has("room01.silverdash") || Has("forest");

    int blockFrame;
    float savedTime;
    RenderTexture backdrop;
    bool backdropCaptured;
    bool openRustlePlayed;
    float tomeDelay;
    VampireCombatTest.CombatFighter readingHunter;
    Camera readingCam;
    DemoCamera readingFollow;
    Vector3 savedCamPos, targetCamPos;
    Quaternion savedCamRot, targetCamRot;
    float savedCamFov;
    GameObject propBookRoot;
    Transform propLeftCover, propRightCover;
    readonly List<Material> propMaterials = new List<Material>();
    // Preserved private field name for FieldNotesVerification reflection compatibility.
    string selected = "mission";
    string feedback = "";
    Vector2 rightPageScroll;
    float rightPageHeight = 640f;

    GUIStyle cachedBodyStyle;
    GUIStyle cachedTitleStyle;
    GUIStyle cachedScriptStyle;
    GUIStyle cachedStampStyle;
    bool cachedChinese;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap() => Ensure();

    public static FieldNotesJournal Ensure()
    {
        if (!Instance)
        {
            var root = new GameObject("Field Notes / persistent session journal");
            Instance = root.AddComponent<FieldNotesJournal>();
        }
        return Instance;
    }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Remember("mission");
        SceneManager.activeSceneChanged += SceneChanged;
    }

    void OnDestroy()
    {
        if(survey)Destroy(survey);
        if (Instance != this) return;
        FinishClosingImmediate();
        open = false;
        ReleaseBookTextures();
        SceneManager.activeSceneChanged -= SceneChanged;
        Instance = null;
    }

    void SceneChanged(Scene before, Scene after)
    {
        FinishClosingImmediate();
        open = false;
        courtyard = null;
        prologue = null;
        library = null;
        crypt = null;
        chapel = null;
        throne = null;
        combat = null;
        puzzle = null;
        RefreshChapterContext();
        wrongCourtyardChoice = false;
        LibraryWrongAttempt = false;
    }

    bool Remember(string id)
    {
        if (string.IsNullOrEmpty(id) || !discovered.Add(id)) return false;
        chronology.Add(id);
        return true;
    }

    public string[] ExportRecords() => chronology.ToArray();

    public void RestoreRecords(string[] entries)
    {
        if (entries == null) return;
        foreach (var id in entries) Remember(id);
        Concluded |= Has("forest");
    }

    public bool Has(string id) => discovered.Contains(id);

    public void Record(string id)
    {
        if (!Remember(id)) return;
        if (ShouldTrackUnread(id)) unread.Add(id);
        if (CourtyardSave.HasSelectedRun && (id.StartsWith("room04.") || id.StartsWith("room05.") ||
            id.StartsWith("room06.") || id.StartsWith("room08."))) dirtySlot = CourtyardSave.Slot;
    }

    static bool ShouldTrackUnread(string id) =>
        id != "mission" && id != "prologue-reveal" && id != "room01.trailmark";

    public void NewGame()
    {
        FinishClosingImmediate();
        open = false;
        Time.timeScale = 1f;
        discovered.Clear();
        chronology.Clear();
        dirtySlot = null;
        unread.Clear();
        Remember("mission");
        Concluded = false;
        WrongAttempt = false;
        wrongCourtyardChoice = false;
        LibraryWrongAttempt = false;
        feedback = "";
        selected = "mission";
        lastRenderedSelected = "mission";
    }

    public void Toggle() { if (open) Close(); else Open(); }

    public void Open()
    {
        if (SkillLoadoutOverlay.BlocksInput || DemoGameplayGate.Traveling || DemoPauseMenu.BlocksInput || CourtyardPresentation.BlocksInput || CinematicChapterReveal.IsPlaying ||
            PrologueCastleReveal.BlocksInput || open || EvidenceInspection.IsOpen ||
            (PrologueNarrative.Instance && PrologueNarrative.Instance.HasPanel))
            return;
        var activeLibrary = FindObjectOfType<CourtyardLibraryArrival>();
        if (activeLibrary && activeLibrary.IsReadingPage) return;
        RefreshChapterContext();
        if (crypt && (crypt.ModalOpen || crypt.PreparationOpen || crypt.SessionBlocked || crypt.InspectingMotion)) return;
        if (chapel && chapel.Overlay) return;
        if (throne && throne.InteractionLocksPlayer) return;

        if (closing) FinishClosingImmediate();

        foreach (var player in FindObjectsOfType<DemoMovement>())
            player.TakeManualControl();

        RefreshChapterContext();
        SyncRelicNotes();
        if (requestChart) { selected="chart"; Survey(); }
        else SelectContextualArticle();
        MarkViewed(selected);
        rightPageScroll = Vector2.zero;
        if (throne && throne.boss) throne.boss.EndParryFocus();
        savedTime = Time.timeScale;
        Time.timeScale = 0f;
        open = true;
        backdropCaptured = false;
        openRustlePlayed = false;
        BeginReadingSequence();
        TriggerOpenAnimation();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        Time.timeScale = savedTime;
        blockFrame = Time.frameCount + 1;

        float elapsed = Time.realtimeSinceStartup - openAnimStart;
        bool has2DTome = elapsed >= tomeDelay;
        bool has3DClose = readingCam != null || readingHunter != null || propBookRoot != null;
        if (!has2DTome && !has3DClose)
        {
            FinishClosingImmediate();
            return;
        }

        closing = true;
        closeSkipTome = !has2DTome;
        closeAnimStart = Time.realtimeSinceStartup;
        if (has2DTome) PlayPageRustle(.26f);
    }

    void FinishClosingImmediate()
    {
        closing = false;
        closeSkipTome = false;
        EndReadingSequence();
        if (backdrop) { backdrop.Release(); Destroy(backdrop); backdrop = null; }
        blockFrame = Time.frameCount + 1;
    }

    static float Smooth01(float from, float to, float value)
        => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

    void BeginReadingSequence()
    {
        var player = FindObjectOfType<DemoMovement>();
        readingCam = player && player.viewCamera ? player.viewCamera : Camera.main;
        var cryptDriver = player ? player.GetComponent<VampireHunter.Crypt.CryptCombatDriver>() : null;
        readingHunter = combat && combat.Hunter ? combat.Hunter :
            (cryptDriver && cryptDriver.Fighter ? cryptDriver.Fighter :
            (player && player.Combat ? player.Combat.Hunter : null));

        if (readingCam != null)
        {
            savedCamPos = readingCam.transform.position;
            savedCamRot = readingCam.transform.rotation;
            savedCamFov = readingCam.fieldOfView;
        }

        bool canAnimate3D = readingCam != null && readingHunter != null && readingHunter.Alive &&
            readingHunter.motion != null && readingHunter.motion.actor != null && cryptDriver == null;
        tomeDelay = canAnimate3D ? HeadLowerDuration : 0f;
        if (!canAnimate3D)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            Capture();
            backdropCaptured = true;
            return;
        }

        readingHunter.StandForReading();
        if (readingCam.TryGetComponent(out DemoCamera dc) && dc.enabled)
        {
            readingFollow = dc;
            readingFollow.enabled = false;
            readingFollow.ReleaseMouse(true);
        }
        else
        {
            readingFollow = null;
        }

        ComputeReadingCameraPose(readingHunter, out targetCamPos, out targetCamRot);
        SpawnPropBook();
    }

    void EndReadingSequence()
    {
        DestroyPropBook();
        if (readingCam != null)
        {
            if (savedCamFov > 1f)
            {
                readingCam.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
                readingCam.fieldOfView = savedCamFov;
            }
            readingCam = null;
        }
        if (readingFollow != null)
        {
            readingFollow.enabled = true;
            readingFollow = null;
        }
        if (readingHunter != null && readingHunter.Alive && readingHunter.motion != null)
            readingHunter.EvaluateVisual(.02f);
        readingHunter = null;
    }

    void LateUpdate()
    {
        FlushLateChapterNotes();
        if (closing)
        {
            float closeElapsed = Time.realtimeSinceStartup - closeAnimStart;
            float tomeSpan = closeSkipTome ? 0f : CloseTomeDuration;
            bool has3D = readingCam != null || readingHunter != null || propBookRoot != null;
            float totalClose = has3D ? (tomeSpan + (CloseTotalDuration - CloseTomeDuration)) : tomeSpan;
            if (closeElapsed >= totalClose)
            {
                FinishClosingImmediate();
                return;
            }
            if (has3D)
            {
                float start3D = tomeSpan * .70f;
                float end3D = Mathf.Max(start3D + .20f, totalClose);
                float cBow = 1f - Smooth01(start3D, end3D, closeElapsed);
                float cPropOpen = 1f - Smooth01(start3D, start3D + .18f, closeElapsed);
                float cPropScale = 1f - Smooth01(end3D - .14f, end3D, closeElapsed);
                if (readingHunter != null && readingHunter.Alive && readingHunter.motion != null && readingHunter.motion.actor)
                {
                    readingHunter.EvaluateVisual(0f);
                    ApplyReadingPose(cBow, cPropOpen, cPropScale);
                }
                if (readingCam != null)
                {
                    float camT = 1f - Smooth01(start3D, end3D, closeElapsed);
                    readingCam.transform.SetPositionAndRotation(
                        Vector3.Lerp(savedCamPos, targetCamPos, camT),
                        Quaternion.Slerp(savedCamRot, targetCamRot, camT));
                    readingCam.fieldOfView = Mathf.Lerp(savedCamFov, 44f, camT);
                }
            }
            return;
        }

        if (!open || tomeDelay <= .01f) return;

        float elapsed = Time.realtimeSinceStartup - openAnimStart;
        float bow = Smooth01(.02f, .46f, elapsed);
        float propOpen = Smooth01(.16f, .52f, elapsed);

        if (readingHunter != null && readingHunter.Alive && readingHunter.motion != null && readingHunter.motion.actor)
        {
            readingHunter.EvaluateVisual(Time.unscaledDeltaTime);
            ApplyReadingPose(bow, propOpen, Smooth01(0f, .18f, elapsed));
        }

        if (readingCam != null && !backdropCaptured)
        {
            float camT = Smooth01(0f, .48f, elapsed);
            readingCam.transform.SetPositionAndRotation(
                Vector3.Lerp(savedCamPos, targetCamPos, camT),
                Quaternion.Slerp(savedCamRot, targetCamRot, camT));
            readingCam.fieldOfView = Mathf.Lerp(savedCamFov, 44f, camT);
        }

        if (elapsed >= tomeDelay && !backdropCaptured)
        {
            backdropCaptured = true;
            Capture();
            if (!openRustlePlayed)
            {
                openRustlePlayed = true;
                PlayPageRustle(.34f);
            }
        }
    }

    void ApplyReadingPose(float bow, float propOpen, float propScale)
    {
        var actor = readingHunter.motion.actor;
        Vector3 right = readingHunter.transform.right;
        Vector3 forward = readingHunter.transform.forward;

        Transform spine = actor.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = actor.GetBoneTransform(HumanBodyBones.UpperChest) ?? actor.GetBoneTransform(HumanBodyBones.Chest);
        Transform head = actor.GetBoneTransform(HumanBodyBones.Head);

        if (spine) spine.rotation = Quaternion.AngleAxis(5f * bow, right) * spine.rotation;
        if (chest) chest.rotation = Quaternion.AngleAxis(8f * bow, right) * chest.rotation;
        if (head) head.rotation = Quaternion.AngleAxis(29f * bow, right) * head.rotation;

        bool freeRightHand = !readingHunter.weapon || !readingHunter.weapon.equipped;
        Transform rHand = actor.GetBoneTransform(HumanBodyBones.RightHand);
        if (freeRightHand && bow > .001f)
        {
            Transform rUpper = actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rFore = actor.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (rUpper && rFore && rHand)
            {
                Vector3 currUpper = (rFore.position - rUpper.position).normalized;
                Vector3 desiredUpper = (forward * .46f - readingHunter.transform.up * .70f - right * .14f).normalized;
                if (currUpper.sqrMagnitude > .01f)
                {
                    var dUpper = Quaternion.FromToRotation(currUpper, desiredUpper);
                    rUpper.rotation = Quaternion.Slerp(Quaternion.identity, dUpper, .80f * bow) * rUpper.rotation;
                }
                Vector3 currFore = (rHand.position - rFore.position).normalized;
                Vector3 desiredFore = (forward * .56f + readingHunter.transform.up * .62f - right * .32f).normalized;
                if (currFore.sqrMagnitude > .01f)
                {
                    var dFore = Quaternion.FromToRotation(currFore, desiredFore);
                    rFore.rotation = Quaternion.Slerp(Quaternion.identity, dFore, .90f * bow) * rFore.rotation;
                }
            }
        }

        if (propBookRoot)
        {
            Vector3 torsoRef = chest ? chest.position : readingHunter.transform.position + Vector3.up * 1.18f;
            Vector3 fallbackPos = torsoRef + forward * Mathf.Lerp(.20f, .29f, bow) + Vector3.up * Mathf.Lerp(-.08f, .02f, bow);
            Vector3 basePos = fallbackPos;
            if (freeRightHand && rHand)
            {
                Vector3 handHold = rHand.position + forward * .03f + Vector3.up * .065f - right * .02f;
                basePos = Vector3.Lerp(fallbackPos, handHold, .86f * bow);
            }
            propBookRoot.transform.position = basePos;

            Vector3 pageFaceDir = (Vector3.up * .76f - forward * .56f + right * .12f).normalized;
            Vector3 spineUpDir = Vector3.ProjectOnPlane(forward * .80f + Vector3.up * .60f, pageFaceDir).normalized;
            if (spineUpDir.sqrMagnitude < .01f) spineUpDir = Vector3.up;
            propBookRoot.transform.rotation = Quaternion.LookRotation(pageFaceDir, spineUpDir);
            propBookRoot.transform.localScale = Vector3.one * Mathf.Lerp(.55f, 1.05f, propScale);

            float wingFold = Mathf.Lerp(78f, 24f, propOpen);
            if (propLeftCover) propLeftCover.localRotation = Quaternion.Euler(0f, wingFold, 0f);
            if (propRightCover) propRightCover.localRotation = Quaternion.Euler(0f, -wingFold, 0f);
        }
    }

    static void ComputeReadingCameraPose(VampireCombatTest.CombatFighter hunter, out Vector3 camPos, out Quaternion camRot)
    {
        Vector3 root = hunter.transform.position;
        Vector3 fwd = hunter.transform.forward;
        Vector3 right = hunter.transform.right;
        Vector3 pivot = root + Vector3.up * 1.32f;
        Vector3 lookTarget = root + fwd * .14f + Vector3.up * 1.24f;
        int solidMask = ~((1 << 2) | (1 << 9));

        float[] sideWeights = { .76f, -.76f, .18f };
        Vector3 bestPos = root + fwd * 1.72f + right * .76f + Vector3.up * 1.50f;
        float bestClearance = -1f;

        for (int i = 0; i < sideWeights.Length; i++)
        {
            Vector3 ideal = root + fwd * 1.72f + right * sideWeights[i] + Vector3.up * 1.50f;
            Vector3 ray = ideal - pivot;
            float dist = ray.magnitude;
            Vector3 candidate = ideal;
            float clearance = dist;
            if (Physics.SphereCast(pivot, .18f, ray / Mathf.Max(.001f, dist), out RaycastHit hit, dist, solidMask, QueryTriggerInteraction.Ignore))
            {
                clearance = Mathf.Max(.55f, hit.distance - .12f);
                candidate = pivot + (ray / Mathf.Max(.001f, dist)) * clearance;
            }
            if (clearance > bestClearance)
            {
                bestClearance = clearance;
                bestPos = candidate;
            }
            if (clearance >= dist - .05f) break;
        }

        camPos = bestPos;
        camRot = Quaternion.LookRotation(lookTarget - camPos, Vector3.up);
    }

    void SpawnPropBook()
    {
        DestroyPropBook();
        propBookRoot = new GameObject("HunterPropGrimoire");
        DontDestroyOnLoad(propBookRoot);

        Material CreateMat(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            propMaterials.Add(m);
            return m;
        }

        var leatherMat = CreateMat(new Color(.34f, .16f, .10f), .30f);
        var parchmentMat = CreateMat(new Color(.92f, .86f, .72f), .12f);
        var brassMat = CreateMat(new Color(.82f, .64f, .28f), .68f);

        GameObject AddBox(Transform parent, string n, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            var col = go.GetComponent<Collider>();
            if (col) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        AddBox(propBookRoot.transform, "Spine", Vector3.zero, new Vector3(.024f, .22f, .026f), leatherMat);
        AddBox(propBookRoot.transform, "BrassBandTop", new Vector3(0, .065f, -.002f), new Vector3(.028f, .016f, .029f), brassMat);
        AddBox(propBookRoot.transform, "BrassBandBot", new Vector3(0, -.065f, -.002f), new Vector3(.028f, .016f, .029f), brassMat);

        var leftPivot = new GameObject("LeftWingPivot").transform;
        leftPivot.SetParent(propBookRoot.transform, false);
        leftPivot.localPosition = new Vector3(-.009f, 0, 0);
        propLeftCover = leftPivot;
        AddBox(leftPivot, "LeftCover", new Vector3(-.044f, 0, 0), new Vector3(.088f, .22f, .009f), leatherMat);
        AddBox(leftPivot, "LeftPages", new Vector3(-.041f, 0, .009f), new Vector3(.080f, .202f, .014f), parchmentMat);

        var rightPivot = new GameObject("RightWingPivot").transform;
        rightPivot.SetParent(propBookRoot.transform, false);
        rightPivot.localPosition = new Vector3(.009f, 0, 0);
        propRightCover = rightPivot;
        AddBox(rightPivot, "RightCover", new Vector3(.044f, 0, 0), new Vector3(.088f, .22f, .009f), leatherMat);
        AddBox(rightPivot, "RightPages", new Vector3(.041f, 0, .009f), new Vector3(.080f, .202f, .014f), parchmentMat);
    }

    void DestroyPropBook()
    {
        if (propBookRoot)
        {
            Destroy(propBookRoot);
            propBookRoot = null;
        }
        propLeftCover = null;
        propRightCover = null;
        for (int i = 0; i < propMaterials.Count; i++)
            if (propMaterials[i]) Destroy(propMaterials[i]);
        propMaterials.Clear();
    }

    void RefreshChapterContext()
    {
        courtyard = FindObjectOfType<CourtyardChapter>();
        prologue = FindObjectOfType<DemoInvestigation>();
        library = FindObjectOfType<CourtyardLibraryArrival>();
        crypt = FindObjectOfType<VampireHunter.Crypt.CryptChapter>();
        chapel = FindObjectOfType<Room06Chapter>();
        throne = FindObjectOfType<VampireHunter.Finale.ThroneRoomDirector>();
        combat = FindObjectOfType<VampireCombatTest.FormalCombat>();
        puzzle = LibraryHallPuzzle.Instance;
    }

    void SelectContextualArticle()
    {
        if (throne) selected = "throne";
        else if (chapel) selected = "chapel";
        else if (crypt) selected = crypt.CurrentRoom == 5 ? "ritual" : "crypt";
        else if (InLibraryHall) selected = "library";
        else if (courtyard) selected = "courtyard";
        else selected = "mission";
    }

    static string ArticleFor(string id)
    {
        if (id == "trail" || id == "emblem" || id == "witness") return id;
        if (id == "room01.holywater" || id == "room01.silverdash") return "arsenal";
        if (id.StartsWith("room01.")) return "courtyard";
        if (id.StartsWith("room02.")) return "library";
        if (id.StartsWith("room04.")) return "crypt";
        if (id.StartsWith("room05.")) return "ritual";
        if (id.StartsWith("room06.")) return "chapel";
        if (id.StartsWith("room08.")) return "throne";
        return "mission";
    }

    public bool HasUnreadIn(string articleId)
    {
        foreach (string id in unread) if (ArticleFor(id) == articleId) return true;
        return false;
    }

    void MarkViewed(string articleId)
    {
        if (unread.Count != 0) unread.RemoveWhere(id => ArticleFor(id) == articleId);
    }

    void Update()
    {
        if (!courtyard && !prologue && !library && !crypt && !chapel && !throne)
            RefreshChapterContext();
        const KeyCode toggleKey = KeyCode.J;
        if(!chapel && Input.GetKeyDown(KeyCode.M) && !closing && !DemoPauseMenu.BlocksInput)
        {
            if(open && selected=="chart") Close();
            else if(open)SelectArticle("chart");
            else OpenChart();
            return;
        }
        if (open)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(toggleKey)) { Close(); return; }
            if (selected == "courtyard" && CourtyardChoicesReady)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) ResolveCourtyard(true);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) ResolveCourtyard(false);
            }
            else if (selected == "mission" && PrologueChoicesReady)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Resolve(true);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Resolve(false);
            }
            else if (selected == "library" && LibraryChoicesReady)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) ResolveLibrary(true);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) ResolveLibrary(false);
            }
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.RightArrow)) CycleArticle(1);
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow)) CycleArticle(-1);
        }
        else if (!closing && !CinematicChapterReveal.IsPlaying && !PrologueCastleReveal.IsPlaying &&
                 Input.GetKeyDown(toggleKey) && !EvidenceInspection.IsOpen &&
                 (!PrologueNarrative.Instance || !PrologueNarrative.Instance.HasPanel))
        {
            Open();
        }
    }

    public bool Resolve(bool forest)
    {
        if (!prologue) prologue = FindObjectOfType<DemoInvestigation>();
        if (!PrologueChoicesReady) return false;
        if (!forest)
        {
            WrongAttempt = true;
            prologue.Resolve(false);
            feedback = CourtyardText.Get("Nobody leaves a severed arm in the mud on their way out of town. Something hauled them toward the pines.", "逃难的人不会把断臂留在泥地里。是某种东西把他们拖进了松林。");
            return false;
        }
        return prologue.Resolve(true);
    }

    public bool ResolveCourtyard(bool eastBridge)
    {
        if (!open || !courtyard || !courtyard.CanConfirmInvestigation) return false;
        wrongCourtyardChoice = !eastBridge;
        if (!eastBridge || !courtyard.ConfirmInvestigation()) return false;
        Close();
        return true;
    }

    public bool ResolveLibrary(bool descendCrypt)
    {
        if (!open || !LibraryChoicesReady) return false;
        LibraryWrongAttempt = !descendCrypt;
        if (!descendCrypt) return false;
        Record("room02.conclusion");
        unread.Remove("room02.conclusion");
        if (courtyard) courtyard.Save();
        return true;
    }

    public void RecordConclusion()
    {
        rightPageScroll = Vector2.zero;
        Concluded = true;
        Remember("forest");
        feedback = CourtyardText.Get("Blood by the storehouse, drag marks under the trees, and a survivor who heard the body hauled away. Whatever took them went up the pine road.", "仓库旁的血迹、树林下的拖拽痕迹，再加上幸存者的目击证词——抓走村民的东西沿着松林山道上去了。");
    }

    string[] AllNavigableEntries()
    {
        var items = new System.Collections.Generic.List<string> { "mission" };
        foreach (var id in new[] { "trail", "emblem", "witness" })
            if (Has(id)) items.Add(id);
        if (ShowCourtyardEntry) items.Add("courtyard");
        if (ShowLibraryEntry) items.Add("library");
        if (ShowCryptEntry) items.Add("crypt");
        if (ShowRitualEntry) items.Add("ritual");
        if (ShowChapelEntry) items.Add("chapel");
        if (ShowThroneEntry) items.Add("throne");
        if(!chapel)items.Add("chart");
        items.Add("story");
        if (ShowArsenalEntry) items.Add("arsenal");
        items.Add("elias");
        if (Has("witness")) items.Add("villager");
        items.Add("village");
        if (Has("forest")) items.Add("forest");
        if (Has("mentor")) items.Add("castle");
        return items.ToArray();
    }

    void CycleArticle(int direction)
    {
        var items = AllNavigableEntries();
        int current = Mathf.Max(0, System.Array.IndexOf(items, selected));
        SelectArticle(items[(current + direction + items.Length) % items.Length], direction);
    }

    internal void SelectArticle(string id, int dirHint = 0)
    {
        if (id == selected) return;
        var items = AllNavigableEntries();
        int oldIdx = System.Array.IndexOf(items, selected);
        int newIdx = System.Array.IndexOf(items, id);
        if (newIdx < 0) return;
        int dir = dirHint != 0 ? dirHint : (newIdx >= oldIdx ? 1 : -1);
        selected = id;
        if(id=="chart")Survey();
        MarkViewed(id);
        rightPageScroll = Vector2.zero;
        TriggerPageFlip(dir);
    }

    void Capture()
    {
        if (crypt != null) return;
        var cam = Camera.main;
        var player = FindObjectOfType<DemoMovement>();
        if (player && player.viewCamera) cam = player.viewCamera;
        if (!cam) return;
        int w = Mathf.Max(320, Screen.width / 4), h = Mathf.Max(180, Screen.height / 4);
        backdrop = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var previous = cam.targetTexture;
        try { cam.targetTexture = backdrop; cam.Render(); }
        finally { cam.targetTexture = previous; }
        var source = FindObjectOfType<EvidenceInspection>();
        if (source && source.blurShader && source.blurShader.isSupported)
        {
            var material = new Material(source.blurShader);
            var temp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            try { for (int i = 0; i < 2; i++) { Graphics.Blit(backdrop, temp, material); Graphics.Blit(temp, backdrop, material); } }
            finally { RenderTexture.ReleaseTemporary(temp); Destroy(material); }
        }
    }

    void EnsureStyles()
    {
        bool zh = CourtyardText.Chinese;
        if (cachedBodyStyle != null && cachedChinese == zh) return;
        cachedChinese = zh;
        Font titleFont = zh
            ? (Font.CreateDynamicFontFromOSFont(new[] { "Songti SC", "STSong", "Hiragino Sans GB" }, 30) ?? CourtyardText.ChineseFont)
            : Font.CreateDynamicFontFromOSFont(new[] { "Luminari", "Trattatello", "Georgia" }, 30);
        Font scriptFont = zh
            ? (Font.CreateDynamicFontFromOSFont(new[] { "Songti SC", "STSong", "PingFang SC" }, 22) ?? CourtyardText.ChineseFont)
            : Font.CreateDynamicFontFromOSFont(new[] { "Apple Chancery", "Georgia" }, 22);
        Font bodyFont = zh && CourtyardText.ChineseFont
            ? CourtyardText.ChineseFont
            : Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Liberation Serif" }, 22);
        Font stampFont = zh && CourtyardText.ChineseFont
            ? CourtyardText.ChineseFont
            : (Resources.Load<Font>("ChapterReveal/BebasNeue-Regular") ??
               Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica" }, 18));

        cachedTitleStyle = new GUIStyle(GUI.skin.label)
        {
            font = titleFont ?? bodyFont,
            fontSize = 28,
            wordWrap = true,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = InkDark }
        };
        cachedScriptStyle = new GUIStyle(cachedTitleStyle)
        {
            font = scriptFont ?? bodyFont,
            fontSize = 20
        };
        cachedBodyStyle = new GUIStyle(cachedTitleStyle)
        {
            font = bodyFont,
            fontSize = 18
        };
        cachedStampStyle = new GUIStyle(cachedTitleStyle)
        {
            font = stampFont ?? bodyFont,
            fontSize = 12
        };
    }

    GUIStyle TitleInk(int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
    {
        EnsureStyles();
        return new GUIStyle(cachedTitleStyle) { fontSize = size, alignment = anchor, fontStyle = style, normal = { textColor = color } };
    }

    GUIStyle ScriptInk(int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        EnsureStyles();
        return new GUIStyle(cachedScriptStyle) { fontSize = size, alignment = anchor, normal = { textColor = color } };
    }

    GUIStyle BodyInk(int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
    {
        EnsureStyles();
        return new GUIStyle(cachedBodyStyle) { fontSize = size, alignment = anchor, fontStyle = style, normal = { textColor = color } };
    }

    GUIStyle StampInk(int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        EnsureStyles();
        return new GUIStyle(cachedStampStyle) { fontSize = size, alignment = anchor, normal = { textColor = color } };
    }

    GUIStyle Sans(int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        => BodyInk(size, color, anchor, style);

    void OnGUI()
    {
        if (!open && !closing) return;
        EnsureStyles();

        if (closing)
        {
            if (closeSkipTome) return;
            float closeElapsed = Time.realtimeSinceStartup - closeAnimStart;
            float closeT = Mathf.Clamp01(closeElapsed / CloseTomeDuration);
            if (closeT >= 1f) return;

            var cOld = GUI.matrix;
            var cCol = GUI.color;
            int cDepth = GUI.depth;
            GUI.depth = -100;
            GUI.matrix = Matrix4x4.identity;
            float cScrim = 1f - Smooth01(.08f, CloseTomeDuration, closeElapsed);
            if (backdrop)
            {
                GUI.color = new Color(1f, 1f, 1f, cScrim);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), backdrop, ScaleMode.StretchToFill);
            }
            StoryUi.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.012f, .009f, .007f, .78f * cScrim));
            GUI.color = Color.white;

            float cScale = Mathf.Min(Screen.width / 1600f, Screen.height / 985f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1600 * cScale) * .5f, (Screen.height - 985 * cScale) * .5f, 0),
                Quaternion.identity, new Vector3(cScale, cScale, 1));
            DrawTomeClosingSpread(closeT);
            GUI.matrix = cOld;
            GUI.color = cCol;
            GUI.depth = cDepth;
            return;
        }

        // Detect external/reflection changes to `selected` and trigger page flip cleanly
        if (lastRenderedSelected != selected)
        {
            MarkViewed(selected);
            rightPageScroll = Vector2.zero;
            TriggerPageFlip(1);
        }
        else
        {
            MarkViewed(selected);
        }

        float elapsed = Time.realtimeSinceStartup - openAnimStart;
        if (elapsed < tomeDelay) return;

        var old = GUI.matrix;
        var color = GUI.color;
        int depth = GUI.depth;
        GUI.depth = -100;
        GUI.matrix = Matrix4x4.identity;
        GUI.color = Color.white;

        float scrimT = Smooth01(tomeDelay, tomeDelay + .22f, elapsed);
        if (backdrop)
        {
            GUI.color = new Color(1f, 1f, 1f, scrimT);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), backdrop, ScaleMode.StretchToFill);
        }
        StoryUi.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.012f, .009f, .007f, .78f * scrimT));
        GUI.color = Color.white;

        float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 985f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1600 * scale) * .5f, (Screen.height - 985 * scale) * .5f, 0),
            Quaternion.identity, new Vector3(scale, scale, 1));

        DrawTomeSpreadAndEffects(out float contentAlpha);

        if (contentAlpha > .02f)
        {
            GUI.color = new Color(1f, 1f, 1f, contentAlpha);
            DrawLeftVersoPage();
            DrawRightRectoPage();
            GUI.color = Color.white;
        }

        DrawPageFlipOverlay();

        // Subtle candlelit table footer hint (outside the tome)
        GUI.Label(new Rect(BookOuter.x, BookOuter.yMax + 16, 760, 26),
            CourtyardText.Get("← / ↑ / ↓ / →  Turn Folio     ·     Scroll Wheel  Read Page",
                              "← / ↑ / ↓ / →  翻页     ·     滚轮  上下阅读"),
            StampInk(12, new Color(.78f, .72f, .59f, .82f)));
        Rect closeRect = new Rect(BookOuter.xMax - 190, BookOuter.yMax + 12, 190, 30);
        string closeHint = selected=="chart"?"M":"J";
        GUI.Label(closeRect, CourtyardText.Get($"[{closeHint} / ESC]  Close Tome", $"[{closeHint} / ESC]  合上古籍"),
            StampInk(13, new Color(.84f, .76f, .58f, .92f), TextAnchor.UpperRight));
        if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none)) Close();

        GUI.matrix = old;
        GUI.color = color;
        GUI.depth = depth;
    }

    static void DrawInkFrame(Rect r, Color c)
    {
        StoryUi.Fill(new Rect(r.x, r.y, r.width, 1.2f), c);
        StoryUi.Fill(new Rect(r.x, r.yMax - 1.2f, r.width, 1.2f), c);
        StoryUi.Fill(new Rect(r.x, r.y, 1.2f, r.height), c);
        StoryUi.Fill(new Rect(r.xMax - 1.2f, r.y, 1.2f, r.height), c);
    }
}
