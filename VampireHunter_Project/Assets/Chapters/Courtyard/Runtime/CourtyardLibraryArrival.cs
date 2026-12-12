using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;

public sealed class CourtyardLibraryArrival : MonoBehaviour
{
    public const string SceneName = "LibraryHall_Presentation_Detail";
    public enum Station { Map, Diary, Reset, Drive, Crypt, Seal }
    [SerializeField] bool architecturalPreview;
    public CourtyardLibraryConnection connection;
    readonly Transform[] anchors = new Transform[6];
    Vector3 entrance;
    DemoHealth health;
    DemoMovement movement;
    LibraryHallPuzzle puzzle;
    LibraryShelfClicker shelves;
    CourtyardSave progress;
    bool reading;
    internal bool IsReadingPage => reading;
    bool introStarted;
    float readFrame;
    string page, copy;
    Font defaultFont;
    static string T(string en,string zh)=>CourtyardText.Get(en,zh);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Prepare;
        SceneManager.sceneLoaded += Prepare;
    }

    static void Prepare(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName) return;
        var player = FindObjectOfType<DemoMovement>();
        if (player && !player.GetComponent<CourtyardLibraryArrival>())
            player.gameObject.AddComponent<CourtyardLibraryArrival>();
    }

    void Start()
    {
        entrance = transform.position;
        health = GetComponent<DemoHealth>();
        movement = GetComponent<DemoMovement>();
        puzzle = FindObjectOfType<LibraryHallPuzzle>();
        shelves = GetComponent<LibraryShelfClicker>();
        progress = connection ? connection.RunProgress :
            architecturalPreview ? new CourtyardSave() : CourtyardSave.Read();
        if(progress.destination==SceneName)health.RestoreHealth(progress.hp);
        if (!architecturalPreview) FieldNotesJournal.Ensure().RestoreRecords(progress.fieldNotes);
        defaultFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var names=new[] {"B_LayoutMap","C_DiaryI","J_ResetLever","G_ArchiveDrive","I_CryptDoor","S_BloodSeal"};
        for(int i=0;i<names.Length;i++) {
            var item=GameObject.Find(names[i]);
            if(item)anchors[i]=item.transform;
        }
        if (anchors[(int)Station.Drive] && anchors[(int)Station.Crypt])
        {
            Vector3 openerLocal = anchors[(int)Station.Crypt].localPosition + new Vector3(-2.3f, 0f, -0.9f);
            anchors[(int)Station.Drive].localPosition = openerLocal;
            var driveVisual = GameObject.Find("ArchiveDrive_G");
            if (driveVisual)
            {
                if (driveVisual.transform.parent == anchors[(int)Station.Drive].parent)
                    driveVisual.transform.localPosition = openerLocal;
                else
                    driveVisual.transform.position = anchors[(int)Station.Drive].position;
            }
        }
        if(!anchors[(int)Station.Seal]) {
            var seal=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            seal.name=names[(int)Station.Seal];
            Vector3 sealPosition = new Vector3(architecturalPreview ? 40.18f : 39f, 1.7f, 22.4f);
            seal.transform.rotation = Quaternion.Euler(0, 0, 90);
            if (connection && connection.IsContinuous)
            {
                seal.transform.SetParent(connection.continuousHall, false);
                seal.transform.localPosition = sealPosition;
            }
            else seal.transform.position = sealPosition;
            seal.transform.localScale=new Vector3(1.08f,.08f,1.08f);
            Destroy(seal.GetComponent<Collider>());
            var renderer=seal.GetComponent<Renderer>();
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader) {
                var material=new Material(shader);
                material.color=new Color(.22f,.028f,.037f);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor",new Color(.31f,.019f,.028f));
                renderer.material=material;
            }
            anchors[(int)Station.Seal]=seal.transform;
        }
        if(!puzzle)return;
        puzzle.requireArchiveDrive=true;
        foreach(var moving in new[] {puzzle.r1.transform,puzzle.r2.transform,puzzle.r3.transform,puzzle.doorLeft,puzzle.doorRight}) {
            foreach(var collider in moving.GetComponentsInChildren<BoxCollider>()) {
                var obstacle=collider.gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape=NavMeshObstacleShape.Box;
                obstacle.center=collider.center;
                obstacle.size=collider.size;
                obstacle.carving=true;
                obstacle.carvingMoveThreshold=.05f;
                obstacle.carvingTimeToStationary=.15f;
            }
        }
        if (architecturalPreview && !connection) {
            var navigation = FindObjectOfType<Unity.AI.Navigation.NavMeshSurface>();
            var agent = GetComponent<NavMeshAgent>();
            agent.enabled = false;
            navigation.BuildNavMesh();
            if (NavMesh.SamplePosition(entrance, out var floor, 1f, agent.areaMask))
                transform.position = floor.position;
            agent.enabled = true;
            if (!agent.isOnNavMesh)
                Debug.LogError("Cathedral library preview: the entrance is outside the rebuilt NavMesh.");
        }
        if(progress.libraryUnlocked) {
            if (puzzle.r1 && !puzzle.r1.isOpen) puzzle.r1.Toggle();
            if (puzzle.r2 && puzzle.r2.isOpen) puzzle.r2.Toggle();
            if (puzzle.r3 && puzzle.r3.isOpen) puzzle.r3.Toggle();
            puzzle.Unlock();
        }
    }

    void Update()
    {
        if(progress==null || CinematicChapterReveal.BlocksInput || DemoPauseMenu.BlocksInput ||
            FieldNotesJournal.BlocksInput || !CanUseHall())return;
        if (TryPlayArrival()) return;
        if(reading) {
            if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Escape)) ClosePage();
            return;
        }
        if(!connection && NearEntrance() && Input.GetKeyDown(KeyCode.Escape)) {ReturnToCourtyard();return;}
        if (Time.frameCount <= readFrame) return;
        if (Input.GetKeyDown(KeyCode.E)) TryInspectNearby();
        else if (Input.GetKeyDown(KeyCode.Q)) TryRotateNearby();
    }

    bool TryPlayArrival()
    {
        if (!connection || !connection.IsFormal || introStarted || progress.libraryIntroSeen ||
            !progress.libraryEntranceOpened || progress.libraryMap || progress.libraryDiary || progress.libraryUnlocked)
            return false;
#if UNITY_EDITOR
        if (connection.StartsAtEastBridge) return false;
#endif
        Transform hall = connection.continuousHall;
        if (hall.InverseTransformPoint(transform.position).z > 4f) return false;
        return PlayArrivalReveal();
    }

    public bool PlayArrivalReveal()
    {
        if (!connection || !connection.IsFormal || introStarted || progress == null || progress.libraryIntroSeen ||
            !progress.libraryEntranceOpened || progress.libraryMap || progress.libraryDiary || progress.libraryUnlocked)
            return false;
#if UNITY_EDITOR
        if (connection.StartsAtEastBridge) return false;
#endif
        Transform hall = connection.continuousHall;
        if (!hall) return false;
        introStarted = true;
        CinematicChapterReveal.Begin(gameObject, "THE LIBRARY", "CHAPTER II", () =>
        {
            progress.libraryIntroSeen = true;
            Save();
        }, entranceHeading: hall.eulerAngles.y);
        return true;
    }

    public bool TryInspectNearby()
    {
        int nearby = Nearby();
        if (nearby >= 0) return Inspect((Station)nearby);
        if (connection && connection.IsFormal) return false;
        if (shelves && shelves.NearbyShelf() is LibraryShelfPivot shelf) return shelf.Toggle();
        return !connection && NearEntrance() && progress.returnScene == CourtyardRegionLink.OrbitCourtyardScene &&
            ReturnToCourtyard();
    }

    public bool TryRotateNearby()
    {
        return connection && connection.IsFormal && CanUseHall() && !reading &&
            shelves && shelves.NearbyShelf() is LibraryShelfPivot shelf && shelf.Toggle();
    }

    public bool UsesFormalHallControls => connection && connection.IsFormal && CanUseHall();

    bool CanUseHall() => !connection || !connection.IsContinuous || connection.ContainsHallPosition(transform.position);

    bool IsStationCompleted(Station s)
    {
        return s switch
        {
            Station.Map => progress != null && progress.libraryMap,
            Station.Diary => progress != null && progress.libraryDiary,
            Station.Crypt => progress != null && progress.libraryComplete,
            Station.Seal => FieldNotesJournal.Ensure().Has("room02.seal"),
            _ => false
        };
    }

    int Nearby()
    {
        int result=-1;
        float best=3.4f*3.4f;
        for(int i=0;i<anchors.Length;i++) {
            if(!anchors[i] || IsStationCompleted((Station)i))continue;
            var delta=anchors[i].position-transform.position;
            delta.y=0;
            if(delta.sqrMagnitude>=best)continue;
            best=delta.sqrMagnitude;
            result=i;
        }
        return result;
    }

    public Transform Anchor(Station station)=>anchors[(int)station];
    public bool Inspect(Station station)
    {
        switch(station) {
            case Station.Map:
                progress.libraryMap=true;
                FieldNotesJournal.Ensure().Record("room02.map");
                Show(T("Elias's layout","Elias Voss 的布局图"), T(
                    "M = 2A + B\nA = [ 0  4  4 | 4  4  0 | 4  0  4 ]\nB = [ 0  1  1 | 1  1  0 | 1  1  1 ]",
                    "M = 2A + B\n\nA = [ 0  4  4 ]      B = [ 0  1  1 ]\n    [ 4  4  0 ]          [ 1  1  0 ]\n    [ 4  0  4 ]          [ 1  1  1 ]"));
                break;
            case Station.Diary:
                progress.libraryDiary=true;
                FieldNotesJournal.Ensure().Record("room02.diary");
                Show(T("Elias's diary","埃利亚斯的日记"),T(
                    "I came to destroy the source beneath this castle. Then I saw what its blood does to an open wound. If a hunter could control it, how many lives might we spare?",
                    "我本是来摧毁城堡下的血之源，却亲眼看见它如何封合伤口。倘若猎人能够约束这股力量，又能救下多少人？"));
                break;
            case Station.Reset:
                if(!puzzle || progress.libraryUnlocked)return false;
                foreach(var shelf in new[] {puzzle.r1,puzzle.r2,puzzle.r3})
                    if(shelf && shelf.isOpen && !shelf.IsAnimating)shelf.Toggle();
                Show(T("Reset lever","复位拉杆"),T("The shelves return to their starting bays.","书架回到各自的起始位置。"));
                return true;
            case Station.Drive:
                if(!puzzle || !progress.libraryMap || !progress.libraryDiary || (!progress.libraryUnlocked && !puzzle.ShelvesInPosition)) {
                    Show(T("Door opener","开门装置"),T("Read the layout and diary, and align the three shelves using M = 2A + B before using the door opener.",
                        "请先查阅布局图与日记，按 M = 2A + B 摆正三道书架后，再启动开门装置。"));
                    return false;
                }
                progress.libraryUnlocked=true;
                puzzle.Unlock();
                Show(T("Door opener","开门装置"),T("The mechanism opens the crypt passage to the north.","机关已启动，北端通往第三章墓穴的大门缓缓敞开。"));
                break;
            case Station.Crypt:
                if(!progress.libraryUnlocked) {
                    Show(T("Crypt passage","墓穴通道"),T("The door opener on the left still holds this gate closed.","大门左侧的开门装置尚未启动，此门仍处于锁定状态。"));
                    return false;
                }
                progress.libraryComplete=true;
                FieldNotesJournal.Ensure().Record("room02.crypt");
                Save();
                if (connection && connection.CanWriteRun && DemoChapterRun.Travel(4, null))
                    return true;
                Show(T("Library investigation complete","图书馆调查完成"),T("Elias's diary points below the castle. The crypt passage is open.",
                    "埃利亚斯的日记指向城堡地下。墓穴通道已开启。"));
                return true;
            case Station.Seal:
                FieldNotesJournal.Ensure().Record("room02.seal");
                Save();
                Show(T("Blood seal","血印"),T("The archive behind this wall collapsed long ago. A margin note mentions a spare cure vial hidden in a quiet corner of the ruined courtyard.",
                    "墙后的旧血库早已坍塌封死。页边批注提到，一份备用的解药碎片被藏在了庭院废墟的角落里。"));
                return false;
        }
        Save();
        return true;
    }

    void Show(string heading,string text)
    {
        page=heading;
        copy=text;
        reading=true;
        movement.TakeManualControl();
        movement.enabled=false;
        var clicker=GetComponent<LibraryShelfClicker>();
        if(clicker)clicker.enabled=false;
    }

    public void ClosePage()
    {
        reading=false;
        movement.enabled=true;
        var clicker=GetComponent<LibraryShelfClicker>();
        if(clicker)clicker.enabled=true;
        readFrame=Time.frameCount;
    }

    bool NearEntrance() => (transform.position - entrance).sqrMagnitude < 16;

    void Save()
    {
        progress.hp=Mathf.Max(1,health.Health);
        progress.fieldNotes=FieldNotesJournal.Ensure().ExportRecords();
        if (!architecturalPreview && (!connection || connection.CanWriteRun)) progress.Write();
    }

    public bool ReturnToCourtyard()
    {
        if (architecturalPreview || connection) return false;
        string courtyard = progress.returnScene == CourtyardRegionLink.OrbitCourtyardScene
            ? CourtyardRegionLink.OrbitCourtyardScene : CourtyardRegionLink.DeliveryScene;
        if(!Application.CanStreamedLevelBeLoaded(courtyard))return false;
        progress.destination=courtyard;
        Save();
        enabled=false;
        movement.TakeManualControl();
        SceneManager.LoadSceneAsync(courtyard);
        return true;
    }

    void OnGUI()
    {
        if(progress==null || CinematicChapterReveal.IsPlaying || DemoPauseMenu.BlocksInput ||
            FieldNotesJournal.BlocksInput || !CanUseHall())return;

        string goal=!progress.libraryMap || !progress.libraryDiary ? T("Find the layout and Elias's diary.","寻找布局图和 Elias Voss 的日记。") :
            !progress.libraryUnlocked ? T("Solve M = 2A + B on the layout to set the three shelves, then use the door opener left of the north gate.","根据布局图中的 M = 2A + B 调整三道书架，然后启动墓穴门左侧的开门装置。") :
            T("Reach the crypt passage.","前往北端墓穴通道（进入第三章）。");

        if (reading)
        {
            var prevM = GUI.matrix;
            int prevD = GUI.depth;
            float s = Screen.width / 2048f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.depth = -20;
            Rect box = StoryUi.ConversationPanel();
            float x = box.x + 36f, optionsX = box.xMax - 610f, textWidth = optionsX - x - 55f;
            var titleStyle = StoryUi.Text(20, false, true);
            if (CourtyardText.Chinese && CourtyardText.ChineseFont) titleStyle.font = CourtyardText.ChineseFont;
            GUI.Label(new Rect(x, box.y + 23f, textWidth, 28f), page, titleStyle);
            StoryUi.Rule(new Rect(x, box.y + 54f, 125f, 1f));
            var bodyStyle = StoryUi.Text(27);
            if (CourtyardText.Chinese && CourtyardText.ChineseFont) bodyStyle.font = CourtyardText.ChineseFont;
            while (bodyStyle.fontSize > 18 && bodyStyle.CalcHeight(new GUIContent(copy), textWidth) > 124f) bodyStyle.fontSize--;
            GUI.Label(new Rect(x, box.y + 66f, textWidth, 124f), copy, bodyStyle);
            StoryUi.Rule(new Rect(optionsX - 25f, box.y + 23f, 1f, 158f));
            Font font = CourtyardText.Chinese ? CourtyardText.ChineseFont : null;
            if (StoryUi.Choice(new Rect(optionsX, box.y + 19f, 550f, 46f), T("Continue    [ Enter / Esc ]", "继续    [ 回车 / Esc ]"), true, font: font))
                ClosePage();
            if (GUI.Button(new Rect(box.xMax - 48f, box.y + 10f, 35f, 28f), "×", StoryUi.Text(27, true)))
                ClosePage();
            GUI.depth = prevD;
            GUI.matrix = prevM;
            return;
        }

        float heading = movement && movement.viewCamera ? movement.viewCamera.transform.eulerAngles.y : 0f;
        var combat = GetComponent<VampireCombatTest.FormalCombat>();
        var skills = new System.Collections.Generic.List<ChapterHudRenderer.SkillCard>();
        if (combat && combat.HolyWaterUnlocked)
            skills.Add(new ChapterHudRenderer.SkillCard
            {
                Label = T("Q  ·  HOLY WATER", "Q  ·  圣水"),
                Cooldown = combat.HolyWaterCooldown,
                MaxCooldown = VampireCombatTest.CombatFighter.HolyWaterCooldownDuration,
                Available = true
            });
        if (combat && combat.SilverDashUnlocked)
            skills.Add(new ChapterHudRenderer.SkillCard
            {
                Label = T("C  ·  SILVER DASH", "C  ·  银光冲刺"),
                Cooldown = combat.SilverDashCooldown,
                MaxCooldown = VampireCombatTest.CombatFighter.SilverDashCooldownDuration,
                Available = true
            });

        string controls = (movement && movement.MouseLookActive)
            ? T("LMB Strike   Hold RMB Guard   Space Dodge   R Combo   F Sword   T Torch   E Inspect   Q Shelf   J Notes   Esc Pause",
                "左键 攻击   长按右键 防御   空格 翻滚   R 重击   F 收拔剑   T 火把   E 调查   Q 旋转书架   J 调查日志   Esc 暂停")
            : T("Click or Tab to look   WASD Move   E Inspect   Q Shelf   T Torch   J Field Notes   Esc Pause",
                "点击或 Tab 转向   WASD 移动   E 调查   Q 旋转书架   T 火把   J 调查日志   Esc 暂停");

        ChapterHudRenderer.DrawChrome(
            health ? health.Health : 100,
            health ? health.maxHealth : 100,
            goal,
            controls,
            heading,
            skills: skills.Count > 0 ? skills.ToArray() : null);

        // World-space objective diamond + interaction prompt matching Courtyard
        Camera cam = movement && movement.viewCamera ? movement.viewCamera : Camera.main;
        if (cam)
        {
            var prevM = GUI.matrix;
            var prevC = GUI.color;
            int prevD = GUI.depth;
            float s = Screen.width / 2048f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.depth = -20;

            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                if (!a || IsStationCompleted((Station)i)) continue;
                if (Vector3.Distance(transform.position, a.position) > 22f) continue;
                StoryUi.DrawWorldDiamondMarker(cam, a.position, CourtyardText.Chinese ? CourtyardText.ChineseFont : defaultFont);
            }

            int nearby = Nearby();
            if (nearby >= 0 && anchors[nearby])
            {
                string promptName = (Station)nearby switch
                {
                    Station.Map => T("Layout Map", "布局图"),
                    Station.Diary => T("Elias's Diary", "Elias Voss 的日记"),
                    Station.Reset => T("Reset Lever", "复位拉杆"),
                    Station.Drive => T("Door Opener", "开门装置"),
                    Station.Crypt => T("Crypt Gate", "墓穴大门"),
                    Station.Seal => T("Blood Seal", "血印"),
                    _ => T("Inspect", "调查")
                };
                StoryUi.InteractionPrompt(cam, anchors[nearby].position + Vector3.up * .85f,
                    "[ E ]  " + promptName, 300f, CourtyardText.Chinese ? CourtyardText.ChineseFont : defaultFont);
            }
            else if (shelves && shelves.NearbyShelf() is LibraryShelfPivot shelf)
            {
                StoryUi.InteractionPrompt(cam, shelf.transform.position + Vector3.up * 1.6f,
                    T("[ Q ]  Rotate Shelf", "[ Q ]  旋转书架"), 280f, CourtyardText.Chinese ? CourtyardText.ChineseFont : defaultFont);
            }

            GUI.color = prevC;
            GUI.depth = prevD;
            GUI.matrix = prevM;
        }
    }
}
