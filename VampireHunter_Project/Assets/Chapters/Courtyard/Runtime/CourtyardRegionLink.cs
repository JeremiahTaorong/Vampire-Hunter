using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
// Opt-in by scene name: adds an actual doorway link without rewriting the existing prologue scene.
public sealed class CourtyardRegionLink : MonoBehaviour
{
    public const string DeliveryScene = "Courtyard_Presentation_PrologueLighting";
    public const string PrologueScene="PrologueSettlement_TerracedInteriors";
    public const string OrbitPrologueScene = "Prologue_CastleVista";
    public const string OrbitCourtyardScene = "Courtyard_Orbit";
    public static bool IsPrologue(string scene) => scene == PrologueScene || scene == OrbitPrologueScene;
    public static bool IsCourtyard(string scene) => scene == DeliveryScene || IsOrbitCourtyard(scene);
    public static bool IsOrbitCourtyard(string scene) =>
        scene == OrbitCourtyardScene || scene == CourtyardLibraryConnection.FormalScene;

    public Transform overlookExit;
    string Destination => gameObject.scene.name == OrbitPrologueScene ? CourtyardLibraryConnection.FormalScene : DeliveryScene;
    public bool IsAvailable => flow && flow.Current==DemoPrologueFlow.Stage.Complete;
    static bool returningFromCourtyard;
    DemoPrologueFlow flow;bool loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetReturnState() => returningFromCourtyard = false;

    public static bool ReturningFromCourtyard => returningFromCourtyard;
    public static void PreparePrologueReturn() => returningFromCourtyard = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install() {SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
    static void Loaded(Scene scene,LoadSceneMode mode) {
        if(!IsPrologue(scene.name))return;
        var flow=FindObjectOfType<DemoPrologueFlow>();
        if (!flow) return;
        var link = flow.GetComponent<CourtyardRegionLink>();
        if (!link) link = flow.gameObject.AddComponent<CourtyardRegionLink>();
        link.Initialize();
    }
    void Initialize() {
        flow=GetComponent<DemoPrologueFlow>();
        if(!returningFromCourtyard)
        {
            // Starting from the prologue is a fresh run. Keep previous runs on disk.
            CourtyardSave.Slot = CourtyardSave.NewRunSlot();
            FieldNotesJournal.Ensure().NewGame();
            return;
        }
        returningFromCourtyard=false;
        var state=CourtyardSave.Read();
        if(!state.prologueComplete)return;
        flow.ResumeCompletedRegion(state.hp);FieldNotesJournal.Ensure().RestoreRecords(state.fieldNotes);
        var reveal=GetComponent<CinematicChapterReveal>();if(reveal){reveal.enabled=false;Destroy(reveal);}
        if(Exit && NavMesh.SamplePosition(Exit.position,out var point,4,NavMesh.AllAreas))GetComponent<NavMeshAgent>().Warp(point.position);
    }
    void Update() {
        if(IsAvailable && !loading && !PrologueNarrative.BlocksInput && !EvidenceInspection.IsOpen && Time.frameCount > EvidenceInspection.BlockWorldInputThroughFrame && NearDoor() && Input.GetKeyDown(KeyCode.E))EnterCourtyard();
    }
    Transform Exit => overlookExit ? overlookExit : flow.mentorClue ? flow.mentorClue.transform : null;
    bool NearDoor() => Exit && Vector3.Distance(transform.position, Exit.position) < (overlookExit ? 3f : 5f);
    public bool EnterCourtyard() {
        if(!IsAvailable||loading||(overlookExit && !NearDoor())||!Application.CanStreamedLevelBeLoaded(Destination))return false;
        var state=CourtyardSave.Read();state.prologueComplete=true;state.resumeChapter=1;state.hp=GetComponent<DemoHealth>().Health;state.fieldNotes=FieldNotesJournal.Ensure().ExportRecords();state.Write();
        if (Destination == CourtyardLibraryConnection.FormalScene) CourtyardSave.RememberRun();
        LoadCourtyard();
        return true;
    }
    internal bool HasSavedRun => Destination == CourtyardLibraryConnection.FormalScene &&
        CourtyardSave.TryReadLatestRun(out _, out _);

    internal bool ContinueSavedRun()
    {
        if (loading || Destination != CourtyardLibraryConnection.FormalScene) return false;
        if (!DemoChapterRun.Continue()) return false;
        loading = true;
        return true;
    }

    void LoadCourtyard()
    {
        GetComponent<DemoMovement>().TakeManualControl();
        loading = true;
        var transit=SceneManager.LoadSceneAsync(Destination);
        if(transit==null){loading=false;return;}
        DemoGameplayGate.Traveling=true;
        transit.completed+=_=>{DemoGameplayGate.Traveling=false;DemoGameplayGate.DrainInput();};
        ChapterPassage.Cross(transit,1);
    }

    GUIStyle arrivalPrompt;
    void OnGUI()
    {
        if (loading || !IsAvailable || PrologueNarrative.BlocksInput || EvidenceInspection.IsOpen ||
            DemoPauseMenu.BlocksInput || FieldNotesJournal.BlocksInput || !NearDoor()) return;
        if (arrivalPrompt == null)
        {
            arrivalPrompt = StoryUi.Text(21, true);
            arrivalPrompt.alignment = TextAnchor.MiddleCenter;
            arrivalPrompt.normal.textColor = new Color(.97f,.91f,.80f);
            if (CourtyardText.Chinese) arrivalPrompt.font = CourtyardText.ChineseFont;
        }
        string prompt = loading ? CourtyardText.Get("Entering the courtyard…", "正在进入庭院……") :
            overlookExit ? CourtyardText.Get("E   ·   Open the castle gates", "E   ·   推开城堡大门") :
            CourtyardText.Get("E   ·   Follow the ridge into the courtyard", "E   ·   沿山脊进入庭院");
        Matrix4x4 previous = GUI.matrix;
        float scale = Mathf.Min(Screen.width/1440f, Screen.height/810f);
        GUI.matrix = previous * Matrix4x4.TRS(new Vector3(Screen.width*.5f, Screen.height-111*scale,0),
            Quaternion.identity, Vector3.one*scale);
        float width = Mathf.Max(248f, arrivalPrompt.CalcSize(new GUIContent(prompt)).x + 52);
        StoryUi.Fill(new Rect(-.5f*width,-24,width,48),new Color(.024f,.019f,.023f,.9f));
        StoryUi.Fill(new Rect(-.5f*width,-24,width,1),new Color(.75f,.60f,.39f,.71f));
        GUI.Label(new Rect(-.5f*width,-24,width,48),prompt,arrivalPrompt);
        GUI.matrix = previous;
    }
}
