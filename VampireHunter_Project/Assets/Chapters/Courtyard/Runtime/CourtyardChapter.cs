using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
public sealed class CourtyardChapter : MonoBehaviour, IDemoChapterHealthHandler
{
    public DemoEnemy thrall, beast;
    public Transform spawn;
    public Collider entranceBarrier, libraryBarrier;
    public string libraryScene = "LibraryHall_IntegrationStub";
    public CourtyardSave State {get; private set;}
    public bool CombatActive {get; private set;}
    public string message="The courtyard lies quiet under the mist. Search for Elias's tracks.";
    CourtyardPresentation presentation;
    public DemoHealth PlayerHealth => health;
    public CourtyardInteraction Nearby => nearby;
    internal CourtyardInteraction[] Interactions => interactions;
    public bool IsInteractionCompleted(CourtyardInteraction.Kind kind)
    {
        if (State == null) return false;
        return kind switch
        {
            CourtyardInteraction.Kind.Evidence => State.evidence,
            CourtyardInteraction.Kind.Tally => !UsesThreeClues || State.tally,
            CourtyardInteraction.Kind.Inscription => State.inscription,
            CourtyardInteraction.Kind.Checkpoint => State.checkpoint == "room01.entrance" || State.checkpoint == "room01.chapel",
            CourtyardInteraction.Kind.LibraryDoor => openedContinuousLibrary || (IsDelivery && State.courtyardConclusion && !RequiresLibraryDoorInteraction),
            CourtyardInteraction.Kind.CureFragment => UnifiedGameState.LoadCurrent().fragmentCourtyard,
            CourtyardInteraction.Kind.PurificationRelic => UnifiedGameState.LoadCurrent().HasClaimed("room01.purification_relic"),
            _ => false
        };
    }
    public CourtyardLibraryConnection libraryConnection;
    bool openedContinuousLibrary, libraryRevealPlayed;
    bool IsFormalConnection => libraryConnection && libraryConnection.IsFormal;
    bool UsesPersistentSave => !libraryConnection || libraryConnection.CanWriteRun;
    public bool RequiresLibraryDoorInteraction => libraryConnection && libraryConnection.IsContinuous && !openedContinuousLibrary;
    bool IsDelivery => libraryConnection || CourtyardRegionLink.IsCourtyard(gameObject.scene.name);
    public Transform Objective { get; private set; }
    [SerializeField] GameObject courtyardVillagerModel;
    internal GameObject CourtyardVillagerModel => courtyardVillagerModel;
    public bool UsesThreeClues => libraryConnection || gameObject.scene.name == CourtyardRegionLink.OrbitCourtyardScene;
    public bool StoryOnly => UsesThreeClues && !IsFormalConnection;
    public bool CanConfirmInvestigation => UsesThreeClues && State != null && State.cleared &&
        State.evidence && State.tally && State.inscription && !State.courtyardConclusion && !loading && !health.IsDead;
    public bool LibraryOpen => State != null && State.inscription && (!IsDelivery || State.courtyardConclusion);
    CourtyardInvestigationScene investigation;
    public bool HolyWaterUnlocked => !StoryOnly && (!IsDelivery || (State!=null && (State.holyWaterUnlocked || State.cleared)));
    public bool SilverDashUnlocked => !StoryOnly && State != null && State.silverDashUnlocked;
    public float HolyCooldown => movement && movement.Combat ? movement.Combat.HolyWaterCooldown : Mathf.Max(0, holyReady-Time.time);
    public float SilverCooldown => movement && movement.Combat ? movement.Combat.SilverDashCooldown : 0f;
    CourtyardInteraction[] interactions;
    bool hasChapel, returningFromCrypt;
    Vector3 chapel;
    Vector3 thrallStart,beastStart; DemoHealth health; DemoMovement movement;
    CourtyardInteraction nearby; bool loading; float holyReady;
    void Start() {
        health=GetComponent<DemoHealth>(); movement=GetComponent<DemoMovement>();
        State = libraryConnection ? libraryConnection.RunProgress : CourtyardSave.Read();
        if (IsFormalConnection && CourtyardSave.HasSelectedRun && State.resumeChapter == 2 && State.arrivalPending)
        {
            returningFromCrypt = State.libraryUnlocked && (State.arrivedFrom == 4 || State.arrivedFrom == 5);
            State.arrivalPending = false;
            State.arrivedFrom = 0;
            State.Write();
        }
#if UNITY_EDITOR
        bool eastBridgeTest = libraryConnection && libraryConnection.StartsAtEastBridge;
        if (eastBridgeTest)
        {
            State.cleared = true;
            State.evidence = true;
            State.inscription = true;
            State.tally = true;
            State.courtyardConclusion = true;
            State.courtyardIntroSeen = true;
        }
#endif
        openedContinuousLibrary = IsFormalConnection && State.libraryEntranceOpened;
        health.RestoreHealth(State.hp);
        FieldNotesJournal.Ensure().RestoreRecords(State.fieldNotes);
        thrall.Died+=EnemyDefeated; beast.Died+=EnemyDefeated;
        foreach(var listener in GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
        foreach(var camera in GetComponentsInChildren<Camera>(true)) { camera.enabled=false; camera.tag="Untagged"; }
        var sceneCamera=Camera.main;
        GetComponent<SharedPlayerChapterBinding>().Bind(sceneCamera);
        if(IsDelivery && sceneCamera) {
            var sceneListener=sceneCamera.GetComponent<AudioListener>();
            if(!sceneListener)sceneListener=sceneCamera.gameObject.AddComponent<AudioListener>();
            sceneListener.enabled=true;
        }
        thrallStart=thrall.transform.position; beastStart=beast.transform.position;
        if (StoryOnly) State.cleared = true;
        if (UsesThreeClues)
        {
            if (State.cleared) message = "Investigate the silver marks at the chapel.";
            investigation = CourtyardInvestigationScene.Install(this);
        }
        ConfigureEnemies(); SetLocks(false);
        if (IsFormalConnection && !StoryOnly && State != null)
        {
            bool changed = false;
            if (!State.holyWaterUnlocked) { State.holyWaterUnlocked = true; changed = true; }
            if (State.holyWaterUnlocked) FieldNotesJournal.Ensure().Record("room01.holywater");
            if ((State.cleared || State.evidence) && !State.silverDashUnlocked)
            {
                State.silverDashUnlocked = true;
                changed = true;
            }
            if (State.silverDashUnlocked) FieldNotesJournal.Ensure().Record("room01.silverdash");
            if (changed) Save();
        }
        if (movement && movement.Combat)
            movement.Combat.SetSkillsUnlocked(HolyWaterUnlocked, SilverDashUnlocked);
        interactions=FindObjectsOfType<CourtyardInteraction>();
        if(IsDelivery) {
            libraryScene=CourtyardLibraryArrival.SceneName;
            hasChapel=TryChapel(out chapel);
            if(hasChapel) InstallCheckpointTrigger();
            var agent = GetComponent<NavMeshAgent>();
            bool restoredHall = IsFormalConnection && State.destination == CourtyardLibraryConnection.HallCheckpoint &&
                LibraryOpen && openedContinuousLibrary && TryRestoreHallCheckpoint(agent);
            if (!restoredHall && UsesPersistentSave && State.checkpoint == "room01.chapel" && hasChapel)
                agent.Warp(chapel);
            if (!libraryConnection && investigation != null && State.destination == gameObject.scene.name && LibraryOpen &&
                GetComponent<NavMeshAgent>().Warp(investigation.LibraryArrival))
            {
                State.destination = "";
                Save();
            }
#if UNITY_EDITOR
            if (eastBridgeTest)
                StartEastBridgeTest(agent, sceneCamera);
#endif
            presentation=gameObject.AddComponent<CourtyardPresentation>();
            presentation.Initialize(this);
        }
    }
    T GetComponentInScene<T>() where T : Component
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            var component = root.GetComponentInChildren<T>();
            if (component) return component;
        }
        return null;
    }

#if UNITY_EDITOR
    void StartEastBridgeTest(NavMeshAgent agent, Camera sceneCamera)
    {
        var facade = GetComponentInScene<CourtyardLibraryFacade>();
        if (!facade) return;
        var door = facade.transform;
        var approach = door.TransformPoint(new Vector3(0, 0, -1.45f));
        if (!NavMesh.SamplePosition(approach, out var point, .85f, agent.areaMask) || !agent.Warp(point.position))
        {
            Debug.LogError("East bridge test: the library entrance is outside the NavMesh.");
            return;
        }
        transform.rotation = Quaternion.Euler(0, door.eulerAngles.y, 0);
        if (sceneCamera && sceneCamera.TryGetComponent(out DemoCamera orbit))
            orbit.RestoreConnectionView(door.eulerAngles.y, orbit.startPitch, false);
        Debug.Log("East bridge test: spawned at the library door.");
    }
#endif

    bool TryRestoreHallCheckpoint(NavMeshAgent agent)
    {
        var hall = libraryConnection.continuousHall;
        if (returningFromCrypt)
        {
            var gate = GameObject.Find("From_Crypt");
            var approach = gate ? gate.transform.position - hall.forward * 1.5f : hall.TransformPoint(new Vector3(22,0,26));
            if (NavMesh.SamplePosition(approach, out var north, 1.25f, agent.areaMask) && agent.Warp(north.position))
            {
                // Look down the transverse aisle, clear of the shelves in front of the gate.
                transform.rotation = Quaternion.LookRotation(-hall.right - hall.forward * .2f);
                if(Camera.main && Camera.main.TryGetComponent(out DemoCamera reverse))
                    reverse.RestoreConnectionView(transform.eulerAngles.y,reverse.startPitch,false);
                return true;
            }
        }
        var entrance = hall.TransformPoint(new Vector3(21f, 0f, 1.5f));
        if (!NavMesh.SamplePosition(entrance, out var point, .65f, agent.areaMask) || !agent.Warp(point.position))
            return false;
        transform.rotation = hall.rotation;
        var camera = Camera.main;
        if (camera && camera.TryGetComponent(out DemoCamera orbit))
            orbit.RestoreConnectionView(hall.eulerAngles.y, orbit.startPitch, false);
        return true;
    }

    void ConfigureEnemies() {
        foreach(var e in new[]{thrall,beast}) {
            e.gameObject.SetActive(!State.cleared); e.enabled=false;
            e.GetComponent<CourtyardEnemyAttack>().ResetAttack();
            e.SetCombatActive(false);
            if(e==beast)e.GetComponent<Collider>().enabled=false;
        }
    }
    void SetLocks(bool locked) {
        CombatActive=locked;
        entranceBarrier.enabled=locked;
        libraryBarrier.enabled = locked || !LibraryOpen || RequiresLibraryDoorInteraction;
        if (libraryConnection && libraryConnection.IsContinuous &&
            libraryBarrier.TryGetComponent(out NavMeshObstacle doorObstacle))
            doorObstacle.enabled = libraryBarrier.enabled;
        investigation?.SetLibraryOpen(!libraryBarrier.enabled);
    }
    void Update() {
        if(DemoGameplayGate.Traveling)return;
        bool inHall = libraryConnection && libraryConnection.ContainsHallPosition(transform.position);
        if (IsFormalConnection && State != null && !loading && !health.IsDead)
        {
            bool atHallCheckpoint = State.destination == CourtyardLibraryConnection.HallCheckpoint;
            if (inHall != atHallCheckpoint)
            {
                State.destination = inHall ? CourtyardLibraryConnection.HallCheckpoint : "";
                Save();
            }
        }
        if (inHall)
        {
            nearby = null;
            return;
        }
        if (IsFormalConnection && State != null && State.courtyardConclusion && !libraryRevealPlayed &&
            !FieldNotesJournal.BlocksInput && !CourtyardPresentation.BlocksInput && !DemoPauseMenu.BlocksInput &&
            !openedContinuousLibrary && investigation != null)
        {
            libraryRevealPlayed = true;
            var facade = GetComponentInScene<CourtyardLibraryFacade>();
            if (facade) CourtyardLibraryReveal.Begin(this, facade.transform);
        }
        if(State==null || loading || DemoPauseMenu.BlocksInput || CourtyardPresentation.BlocksInput || CourtyardLibraryReveal.BlocksInput || health.IsDead || EvidenceInspection.IsOpen || FieldNotesJournal.BlocksInput) return;
        if(!State.cleared) {
            if(!CombatActive && Vector3.Distance(transform.position,thrallStart)<9) {
                SetLocks(true); thrall.enabled = !thrall.Combat;
                thrall.GetComponent<CourtyardEnemyAttack>().active = true;
                thrall.SetCombatActive(true);
                message="Blood Thrall  ·  LMB to strike. Watch its swing and dodge with Space.";
            }
            if(CombatActive && (movement.IsDodging || !thrall.IsAlive) && !HolyWaterUnlocked) {
                State.holyWaterUnlocked=true;
                FieldNotesJournal.Ensure().Record("room01.holywater");
                if (movement.Combat) movement.Combat.SetSkillsUnlocked(true, SilverDashUnlocked);
                Save();
                if(presentation)presentation.Notify("Holy Water ready  ·  Aim at the ground near an enemy and press Q.",
                    "圣水可用 · 瞄准敌人脚边地面按 Q 投掷。",8);
            }
            if(CombatActive && !thrall.IsAlive && !StoryOnly && !State.silverDashUnlocked) {
                UnlockSilverDash(true);
            }
            if(CombatActive && !thrall.IsAlive && beast.IsAlive) {
                var attack = beast.GetComponent<CourtyardEnemyAttack>();
                if (!attack.active)
                {
                    attack.active = true;
                    if (!beast.Combat) beast.GetComponent<Collider>().enabled = true;
                    beast.SetCombatActive(true);
                    CombatPresence.Threat(beast.transform,true);
                }
                message="Blood Beast  ·  Wait out its crouch and dodge, or break the pounce with Holy Water [Q].";
            }
        }
        nearby=null;float best=float.MaxValue;
        Objective=State.cleared ? null : thrall.IsAlive ? thrall.transform : beast.transform;
        foreach(var item in interactions) {
            if (!item || !item.isActiveAndEnabled) continue;
            if (State.cleared && item.kind == ObjectiveKind() && !IsInteractionCompleted(item.kind))
                Objective=item.transform;
            if (IsInteractionCompleted(item.kind)) continue;
            float d=Vector3.Distance(transform.position,item.transform.position);
            if(d<item.range && d<best) {nearby=item;best=d;}
        }
        if(presentation && hasChapel && State.cleared && State.checkpoint!="room01.chapel" &&
            (transform.position-chapel).sqrMagnitude<2.4f*2.4f) {
            ActivateChapelCheckpoint();
        }
        if(nearby && Input.GetKeyDown(KeyCode.E)) Interact(nearby.kind);
        if(!movement.UsesChapterCombat && Input.GetKeyDown(KeyCode.Q)) UseHolyWater();
    }
    CourtyardInteraction.Kind? ObjectiveKind()
    {
        if (!State.evidence) return CourtyardInteraction.Kind.Evidence;
        if (LibraryOpen) return CourtyardInteraction.Kind.LibraryDoor;
        if (UsesThreeClues && !State.tally) return CourtyardInteraction.Kind.Tally;
        if (!State.inscription) return CourtyardInteraction.Kind.Inscription;
        return UsesThreeClues ? (CourtyardInteraction.Kind?)null : CourtyardInteraction.Kind.LibraryDoor;
    }

    bool IsNear(CourtyardInteraction.Kind kind) => System.Array.Exists(interactions, item =>
        item.kind == kind && Vector3.Distance(transform.position, item.transform.position) < item.range);

    public void EnemyDefeated() {
        // DemoEnemy sends this before disabling its GameObject; Health is already zero.
        if(State.cleared || thrall.IsAlive || beast.IsAlive) return;
        State.cleared=true;SetLocks(false);Save();
        message="The courtyard is clear. Inspect the silver marks near the ruined chapel.";
    }
    public bool Interact(CourtyardInteraction.Kind kind) {
        if(State==null || CombatActive || loading || health.IsDead) {return Tell("Deal with the creatures first.","先解决眼前的怪物。");}
        if (UsesThreeClues && (kind != CourtyardInteraction.Kind.ReturnDoor || IsFormalConnection) &&
            !IsNear(kind)) return false;
        switch(kind) {
            case CourtyardInteraction.Kind.Checkpoint:
                if(State.checkpoint!="room01.chapel")State.checkpoint="room01.entrance"; Save(); message="Entrance checkpoint saved."; return true;
            case CourtyardInteraction.Kind.Evidence:
                if(!State.cleared) {return Tell("Clear the courtyard before turning your back to inspect the wall.","先清场，再转身查墙上的痕迹。");}
                State.evidence=true;
                if(presentation)presentation.ReadEvidence();
                if (IsFormalConnection && !StoryOnly && !State.silverDashUnlocked)
                    UnlockSilverDash(false);
                Save();message="Elias's silver blade left these marks.";return true;
            case CourtyardInteraction.Kind.Tally:
                if (!UsesThreeClues || !State.cleared || !State.evidence)
                    return Tell("Check the ruined chapel's marks first.", "先去查看破败礼拜堂里的银痕。");
                State.tally = true;
                FieldNotesJournal.Ensure().Record("room01.tally");
                presentation.ReadTally();
                Save();
                return true;
            case CourtyardInteraction.Kind.Inscription:
                if(IsDelivery && !System.Array.Exists(interactions,item=>item.kind==kind &&
                    Vector3.Distance(transform.position,item.transform.position)<=item.range))
                    return Tell("Climb the main stair to the mausoleum terrace to read the stone.","沿着主楼梯走上陵墓高台再读碑文。");
                if(!State.evidence) {return Tell("Inspect the chapel combat marks before climbing to the tomb.","先查看礼拜堂的战斗痕迹。");}
                State.inscription=true;SetLocks(false);
                if (UsesThreeClues) FieldNotesJournal.Ensure().Record("room01.trailmark");
                if(presentation)presentation.ReadWarning();
                Save();message="If you reach this place, do not trust everything you see. — Elias Voss";return true;
            case CourtyardInteraction.Kind.LibraryDoor:
                if (libraryConnection && LibraryOpen)
                {
                    if (RequiresLibraryDoorInteraction)
                    {
                        openedContinuousLibrary = true;
                        var facade = GetComponentInScene<CourtyardLibraryFacade>();
                        if (IsFormalConnection)
                        {
                            State.libraryEntranceOpened = true;
                            Save();
                        }
                        if (facade)
                        {
                            facade.AnimateOpen(1.6f, () =>
                            {
                                if (TryGetComponent(out CourtyardLibraryArrival arrival))
                                    arrival.PlayArrivalReveal();
                            });
                        }
                        SetLocks(false);
                    }
                    return true;
                }
                if (UsesThreeClues && !LibraryOpen)
                {
                    if (!State.cleared) return Tell("The courtyard isn't safe yet.", "庭院尚未清净。");
                    if (!State.evidence) return Tell("Start at the ruined chapel.", "先去破败礼拜堂查看。");
                    if (!State.tally) return Tell("Check the upper arcade to the west.", "去西侧二楼回廊看看。");
                    if (!State.inscription) return Tell("Read the warning stone atop the mausoleum.", "去陵墓顶层阅读石碑警告。");
                    return Tell("Open Field Notes [J] to piece the clues together.", "按 J 打开调查日志整理线索。");
                }
                if(!State.inscription) {return Tell("Read the mausoleum warning before heading east.","先读完陵墓上的警告。");}
                if(presentation && !State.courtyardConclusion) {presentation.ReadWarning(); return false;}
                if(!Application.CanStreamedLevelBeLoaded(libraryScene)) {message="Library scene is not installed in this build.";return false;}
                State.returnScene=SceneManager.GetActiveScene().name;State.destination=libraryScene; Save(); StartCoroutine(Transition());return true;
            case CourtyardInteraction.Kind.ReturnDoor:
                if (!UsesPersistentSave) return false;
                string prologue = CourtyardRegionLink.IsOrbitCourtyard(gameObject.scene.name)
                    ? CourtyardRegionLink.OrbitPrologueScene : CourtyardRegionLink.PrologueScene;
                if(!Application.CanStreamedLevelBeLoaded(prologue)) {message="Prologue scene is not installed in this build.";return false;}
                State.prologueComplete=true;State.returnScene=SceneManager.GetActiveScene().name;Save();loading=true;movement.TakeManualControl();movement.enabled=false;CourtyardRegionLink.PreparePrologueReturn();SceneManager.LoadSceneAsync(prologue);return true;
            case CourtyardInteraction.Kind.CureFragment:
                {
                    var unified = UnifiedGameState.LoadCurrent();
                    if (!unified.ClaimRelic(UnifiedGameState.CourtVial)) return false;
                    UnifiedGameState.SaveCurrent();
                    FieldNotesJournal.Ensure().Record("room01.fragment");
                    foreach (var it in interactions)
                        if (it && it.kind == CourtyardInteraction.Kind.CureFragment)
                            it.GetComponentInChildren<GothicRelicVisual>(true)?.SetTaken(true);
                    Save();
                    nearby = null;
                    Tell("Cure fragment  " + unified.CureCount + "   ·   See the journal [J].",
                        "拾得解药碎片  " + unified.CureCount + "   ·   已记入手札 [J]。");
                    return true;
                }
            case CourtyardInteraction.Kind.PurificationRelic:
                {
                    var unified = UnifiedGameState.LoadCurrent();
                    if (!unified.ClaimRelic(UnifiedGameState.CourtAsh)) return false;
                    UnifiedGameState.SaveCurrent();
                    FieldNotesJournal.Ensure().Record("room01.ash");
                    foreach (var it in interactions)
                        if (it && it.kind == CourtyardInteraction.Kind.PurificationRelic)
                            it.GetComponentInChildren<GothicRelicVisual>(true)?.SetTaken(true);
                    Save();
                    nearby = null;
                    Tell("Consecrated ash  ×" + unified.purificationRelics + "   ·   Stored in your pack [J].",
                        "拾得洁净圣灰   ·   现有 " + unified.purificationRelics + " 份，详情见手札 [J]。");
                    return true;
                }
        }
        return false;
    }
    bool Tell(string english,string chinese) {
        message=english;
        if(presentation)presentation.Notify(english,chinese);
        return false;
    }
    IEnumerator Transition() {
        loading=true;movement.TakeManualControl();movement.enabled=false;
        if(presentation)yield return presentation.Complete();
        var operation=SceneManager.LoadSceneAsync(libraryScene);
        while(!operation.isDone) yield return null;
    }
    public bool UseHolyWater() => AimHolyWater(Cursor.lockState == CursorLockMode.Locked
        ? new Vector2(Screen.width * .5f, Screen.height * .5f) : (Vector2)Input.mousePosition);
    public bool AimHolyWater(Vector2 position) {
        if(!HolyWaterUnlocked)return Tell("Dodge during the fight with the Thrall to ready Holy Water.","在与血仆交手时闪避一次以备好圣水。");
        if(Time.time<holyReady || health.IsDead || movement.IsDodging || !movement.viewCamera) return false;
        if(!Physics.Raycast(movement.viewCamera.ScreenPointToRay(position),out var hit,200,movement.groundMask,
                QueryTriggerInteraction.Ignore))
            return Tell("Throw Holy Water onto solid ground.","请将圣水瞄准可落脚的地面。");
        if(Vector3.Distance(transform.position,hit.point)>8)
            return Tell("Too far to throw.","超出投掷距离。");
        return CastHolyWater(hit.point);
    }
    public bool CastHolyWater(Vector3 point) {
        if(!HolyWaterUnlocked || Time.time<holyReady || health.IsDead || movement.IsDodging || Vector3.Distance(transform.position,point)>8) return false;
        // Human Skill A prototype: mouse-ground target, no BP or C. Numeric balance remains tunable.
        holyReady=Time.time+6;
        if(presentation) {
            presentation.HolyImpact(point);
            if(!State.holyWaterPracticed) {
                State.holyWaterPracticed=true;
                Save();
                presentation.Notify("Holy Water  ·  The splash staggers anything caught inside.","圣水 · 溅射可打断范围内的敌人。",5);
            }
        }
        foreach(var e in new[]{thrall,beast}) if(e && e.IsAlive && e.GetComponent<CourtyardEnemyAttack>().active && e.gameObject.activeInHierarchy && Vector3.Distance(e.transform.position,point)<2.5f &&
            (!Physics.Linecast(point+Vector3.up*.5f,e.transform.position+Vector3.up*.5f,out var hit) || hit.collider.GetComponentInParent<DemoEnemy>()==e)) {if (!e.Combat) e.GetComponent<CourtyardEnemyAttack>().Stun(.75f);e.TakeDamage(15);}
        message="Holy Water — 6 second cooldown."; return true;
    }
    public bool RetryAtCheckpoint() {
        if(State==null || loading) return false;
        Vector3 position=spawn.position;
        if(State.checkpoint=="room01.chapel" && hasChapel)position=chapel;
        if(!GetComponent<NavMeshAgent>().Warp(position)) return false;
        holyReady=0;
        var guard=GetComponent<CourtyardGuard>();
        if(guard)guard.ResetGuard();
        health.RestoreForRetry(); movement.ResetAfterFailure();
        if(!State.cleared) {
            thrall.gameObject.SetActive(true);beast.gameObject.SetActive(true);
            thrall.ResetForRetry(thrallStart);beast.ResetForRetry(beastStart);
            ConfigureEnemies();
        }
        SetLocks(false);
        Save();
        message=State.checkpoint=="room01.chapel" ? "Returned to the chapel checkpoint." : "Returned to the entrance checkpoint.";
        if(presentation)presentation.Notify("Returned to checkpoint","已返回检查点");
        return true;
    }
    void InstallCheckpointTrigger() {
        var beacon=new GameObject("Chapel checkpoint trigger");
        beacon.layer=2; // Ignore Raycast keeps the trigger out of click-to-move and holy-water targeting.
        beacon.transform.position=chapel+Vector3.up*.55f;
        var sphere=beacon.AddComponent<SphereCollider>();
        sphere.radius=2.4f;
        sphere.isTrigger=true;
        var body=beacon.AddComponent<Rigidbody>();
        body.isKinematic=true;
        body.useGravity=false;
        beacon.AddComponent<CourtyardCheckpoint>().Chapter=this;
    }
    public bool ConfirmInvestigation() {
        if (State == null || !State.inscription || !State.evidence || (UsesThreeClues && !CanConfirmInvestigation)) return false;
        State.courtyardConclusion=true;
        if (!State.hiddenCCourtyardConclusion)
        {
            State.hiddenCCourtyardConclusion=true;
            State.hiddenCommittedC+=5;
        }
        FieldNotesJournal.Ensure().Record("room01.conclusion");
        SetLocks(CombatActive);
        Save();
        return true;
    }

    internal void MarkHolyWaterPracticed()
    {
        if (State == null || State.holyWaterPracticed) return;
        State.holyWaterPracticed = true;
        Save();
        if (presentation)
            presentation.Notify("Holy Water  ·  The splash slows and staggers enemies caught inside.",
                "圣水 · 溅射可对范围内敌人造成减速与硬直。", 5);
    }

    void UnlockSilverDash(bool notify)
    {
        if (State == null || State.silverDashUnlocked) return;
        State.silverDashUnlocked = true;
        FieldNotesJournal.Ensure().Record("room01.silverdash");
        if (movement && movement.Combat)
            movement.Combat.SetSkillsUnlocked(HolyWaterUnlocked, true);
        Save();
        if (notify && presentation)
            presentation.Notify("Silver Dash ready  ·  Aim at an enemy or direction and press C to dash.",
                "银光冲刺可用 · 指向敌人或地面方向按 C 冲刺。", 8);
    }
    public void ActivateChapelCheckpoint() {
        if(State==null || !State.cleared || health.IsDead || State.checkpoint=="room01.chapel")return;
        State.checkpoint="room01.chapel";
        Save();
        if(presentation)presentation.Notify("Chapel checkpoint saved","礼拜堂检查点已保存");
    }
    bool TryChapel(out Vector3 position) {
        foreach(var item in interactions) {
            if(item.kind==CourtyardInteraction.Kind.Evidence &&
                NavMesh.SamplePosition(item.transform.position,out var hit,3,NavMesh.AllAreas)) {
                position=hit.position;
                return true;
            }
        }
        position=spawn.position;
        return false;
    }
    public void Save() {State.hp=Mathf.Max(1,health.Health);State.fieldNotes=FieldNotesJournal.Ensure().ExportRecords();if(UsesPersistentSave)State.Write();}
    void OnApplicationQuit() {if(!DemoGameplayGate.Traveling && State!=null && health && !health.IsDead) Save();}
    void OnGUI() {
        if(State==null || presentation) return;
        GUI.Box(new Rect(18,18,Mathf.Min(760,Screen.width-36),95),"CHAPTER I · THE ABANDONED COURTYARD\nHP "+(health?health.Health:0)+" / 100     HUMAN\n"+message+"\nWASD / click · Space: Dodge · Q: Holy Water · E: Inspect");
        if(nearby) GUI.Box(new Rect(Screen.width/2-180,Screen.height-65,360,36),"E — "+nearby.prompt);
    }
}
