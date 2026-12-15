using System;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace VampireHunter.Crypt
{
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(DemoMovement), typeof(DemoHealth))]
    public sealed partial class CryptChapter : MonoBehaviour, IDemoChapterHooks, IDemoTimedCombatHooks, IDemoInputHooks
    {
        public CryptProgress progress = new CryptProgress();
        public CryptElite elite;
        public GameObject arenaGate, fragmentObject, sealGlow, essenceVisual;
        GothicBloodEssence guardianEssenceFx;
        public Transform preInfectionSpawn, postInfectionSpawn, preparationSpawn, essencePoint;
        public string saveDirectoryOverride;
        [NonSerialized] public string saveRootOverride;
        public Material pulseMaterial;
        public Material bloodCoreMaterial;
        public Material telegraphMaterial;
        public GameObject echoGate;
        public CryptRitualPulse ritual;
        public CryptSetPieces setPieces;
        public CryptPerception perception;
        public bool autoLoad = true;
        string notice; public string Notice { get => notice ?? CourtyardText.Get("Explore the crypt and inspect the ancient seal.","深入地下墓穴，调查古代血印。"); private set => notice=value; }
        public string Action { get; private set; }
        public bool ModalOpen => modalTitle != null;
        public bool CompletionOpen { get; private set; }
        public bool PreparationOpen => menu;
        internal int CurrentRoom => progress.echoAttuned && transform.position.z > 33.5f ? 5 : 4;
        public bool InBattlePreparationArea
        {
            get
            {
                if(!preparationSpawn || !arenaGate || !agent || Vector3.Distance(transform.position,preparationSpawn.position)>=7)return false;
                var barrier=arenaGate.GetComponent<BoxCollider>();
                if(!barrier)return false;
                // Collider.bounds is empty while the gate is inactive; use its authored local box.
                float side=Vector3.Dot(preparationSpawn.position-barrier.transform.position,barrier.transform.forward)>=0?1:-1;
                Vector3 insideFace=barrier.transform.TransformPoint(barrier.center+Vector3.forward*(barrier.size.z*.5f*side));
                return Vector3.Dot(transform.position-insideFace,barrier.transform.forward*side)>agent.radius+.05f;
            }
        }
        public string NavigationNotice => Time.unscaledTime<navigationNoticeUntil?navigationNotice:null;
        public string InterruptNotice => Time.time < interruptNoticeUntil
            ? (doubleBreak ? "SHIELD SHATTERED / RITUAL INTERRUPTED" : "RITUAL INTERRUPTED — source silenced") : null;
        public bool CanBeginAction => CombatActionReady && !DemoGameplayGate.InputBlocked && health && !health.IsDead && !BlocksActions && movement && !movement.IsDodging;
        bool CanRequestAction => CombatActionReady && !SessionBlocked && !DemoGameplayGate.InputBlocked && health && !health.IsDead && !menu && !ModalOpen && !EvidenceInspection.IsOpen && movement && !movement.IsDodging && (string.IsNullOrEmpty(Action) || Action=="Basic Attack");
        public bool BasicAttackPending => Action=="Basic Attack" && !released;
        public bool CombatActionReady => !GetComponent<CryptCombatDriver>() || GetComponent<CryptCombatDriver>().ChapterActionReady;
        public bool InspectingMotion {get;private set;}
        public void SetMotionInspection(bool value){InspectingMotion=value;ApplyPause();}
        float presentationProgress=-1;
        public float ActionProgress => string.IsNullOrEmpty(Action)?0:Action=="Infection" && presentationProgress>=0?presentationProgress:Mathf.Clamp01((Time.time-actionStarted)/Mathf.Max(.01f,actionDuration));
        public bool BlocksActions => SessionBlocked || DemoGameplayGate.WorldBlocked || DemoPauseMenu.BlocksInput || FieldNotesJournal.BlocksInput || SkillLoadoutOverlay.BlocksInput || CinematicChapterReveal.BlocksInput || CryptEntranceCinematic.BlocksInput || !string.IsNullOrEmpty(Action) || ModalOpen || menu || EvidenceInspection.IsOpen;
        public bool BurstReady => Time.time >= burstReadyAt;
        public Vector3 Aim { get; set; }
        DemoMovement movement;
        DemoHealth health;
        NavMeshAgent agent;
        DemoEnemy basicTarget;
        GameObject burstAim;
        public bool HasBurstAim => burstAim && burstAim.activeSelf;
        string navigationNotice;
        float navigationNoticeUntil,interruptNoticeUntil;
        float releaseAt, finishAt, burstReadyAt, regenerationReadyAt,actionStarted,actionDuration,previousTimeScale;
        bool ownsPause;
        bool doubleBreak;
        bool released, menu;
        string modalTitle, modalText;
        internal string ModalTitle => modalTitle;
        Texture2D backdrop;
        GUIStyle titleStyle, textStyle, smallStyle;
        readonly Color gold = new Color(.8f,.66f,.4f), red = new Color(.72f,.15f,.19f);
        public bool DevelopmentSession { get; private set; }
        public bool DevelopmentEntriesEnabled {
            get {
#if UNITY_EDITOR
                return true;
#elif DEVELOPMENT_BUILD
                return Array.IndexOf(Environment.GetCommandLineArgs(),"--crypt-dev-tools")>=0;
#else
                return false;
#endif
            }
        }
        public string SaveDirectory => string.IsNullOrEmpty(saveDirectoryOverride) ? Path.Combine(string.IsNullOrEmpty(saveRootOverride)?Path.Combine(RunStorage.Root,"CryptPrototype"):saveRootOverride,DevelopmentSession?"Development":"") : saveDirectoryOverride;
        string SavePath => Path.Combine(SaveDirectory,"crypt-v1.json");

        void Start()
        {
            CryptVault.Install();
            movement = GetComponent<DemoMovement>(); health = GetComponent<DemoHealth>(); agent = GetComponent<NavMeshAgent>();
            movement.NavigationFailed+=OnNavigationFailed;
            CryptEffects.Template=pulseMaterial;
            CryptEffects.BloodTemplate=bloodCoreMaterial;
            CryptEffects.TelegraphTemplate=telegraphMaterial;
            if (string.IsNullOrEmpty(saveDirectoryOverride) && string.IsNullOrEmpty(saveRootOverride))
                saveRootOverride = DemoChapterRun.DirectoryFor("Crypt");
            bool loaded = autoLoad && Load();
            if (autoLoad && CourtyardSave.HasSelectedRun)
                RestoreFromRun(loaded);
            if (autoLoad && CourtyardSave.HasSelectedRun && !SaveRecoveryRequired && progress.cleared)
            {
                var inventory = UnifiedGameState.LoadCurrent();
                if (progress.fragment && inventory.ClaimRelic(UnifiedGameState.RitualVial)) UnifiedGameState.SaveCurrent();
                progress.fragment |= inventory.fragmentCrypt;
            }
            SyncPresentationStore();
            health.RestoreChapterHealth(progress.savedHP);
            ApplyWorld();
            // Only an active journey overrides a checkpoint. Continue and retries
            // restore the saved room even when the last exit was through a door.
            if (autoLoad)
            {
                if (ChapterPassage.Descending && !SaveRecoveryRequired) Warp(preInfectionSpawn.position);
                else if (ChapterPassage.FromChapel && progress.cleared && !SaveRecoveryRequired)
                {
                    transform.rotation=Quaternion.Euler(0,180,0);
                    var gate=FindInteractableTransform("exit");
                    Vector3 arrival=gate ? gate.position : new Vector3(0,0,60.55f);
                    arrival.y=preparationSpawn.position.y;
                    Warp(arrival+Vector3.back*2.3f);
                }
                else RestoreSavedLocation();
            }
            BuildSouthEntranceDoor();
            if (fragmentObject)
            {
                foreach (var r in fragmentObject.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                // The placeholder is a non-uniformly scaled crystal. Keep its interaction
                // bounds, but give the new vial a true world-space aspect ratio.
                var vial = GothicRelicModels.CreateCureFragment(fragmentObject.transform, Vector3.zero, false, 1.05f);
                var basis = fragmentObject.transform.lossyScale;
                vial.transform.localScale = new Vector3(1.05f / Mathf.Max(.001f, Mathf.Abs(basis.x)),
                    1.05f / Mathf.Max(.001f, Mathf.Abs(basis.y)), 1.05f / Mathf.Max(.001f, Mathf.Abs(basis.z)));
                var view = fragmentObject.GetComponent<CryptInteractionView>() ?? fragmentObject.AddComponent<CryptInteractionView>();
                view.visual = vial;
            }
            if (essenceVisual)
            {
                foreach (var r in essenceVisual.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var l in essenceVisual.GetComponentsInChildren<Light>(true)) l.enabled = false;
                guardianEssenceFx = GothicBloodEssence.Create(essenceVisual.transform, Vector3.zero, true, 1.15f);
            }
            // The full crypt scene owns its own tracked, skippable entrance. Only
            // preview scenes without that presenter need a separate entrance.
            var sequence = movement.viewCamera ? movement.viewCamera.GetComponent<CryptCinematics>() : null;
            if (!progress.infected && progress.checkpoint == 0 && !sequence)
            {
                CryptEntranceCinematic.Begin(this);
                CinematicChapterReveal.BeginOverScene(gameObject, CourtyardText.Get("THE CRYPT","地下墓穴"),
                    CourtyardText.Get("CHAPTER III","第三章"));
            }
            FieldNotesJournal.Ensure().Record("room04.arrival");
            if (progress.infected) FieldNotesJournal.Ensure().Record("room04.seal");
            if (progress.echoAttuned) FieldNotesJournal.Ensure().Record("room04.echo");
            if (progress.foundCloth) FieldNotesJournal.Ensure().Record("room04.cloth");
            if (progress.foundChains) FieldNotesJournal.Ensure().Record("room04.chains");
            if (progress.resumeRoom == 5 || progress.cleared) FieldNotesJournal.Ensure().Record("room05.arrival");
            if (progress.cleared) FieldNotesJournal.Ensure().Record("room05.cleared");
            if (progress.fragment) FieldNotesJournal.Ensure().Record("room05.fragment");
            if (progress.survivorHeard) FieldNotesJournal.Ensure().Record("room05.witness");
            Notice=ProgressNotice();
        }

        void RestoreFromRun(bool loaded)
        {
            var run = CourtyardSave.Read();
            var departure = DemoChapterRun.Arrival(run.resumeChapter);
            if ((!loaded || ChapterPassage.Descending) && !SaveRecoveryRequired)
            {
                progress.savedHP = run.hp;
                if (!loaded) progress.committedC = run.hiddenCommittedC;
            }
            if (departure == null || SaveRecoveryRequired || (run.resumeChapter != 4 && run.resumeChapter != 5)) return;
            progress.savedHP = Mathf.Clamp(departure.hp, 1, 100);
            progress.committedC = departure.committedC;
            progress.bp = departure.bp;
            progress.potions = departure.potions;
            progress.infected = departure.infected;
            progress.permanentFallen = departure.permanentFallen;
            progress.burstEquipped = departure.burstEquipped;
            if (progress.infected)
            {
                progress.checkpoint = 1;
                if (run.resumeChapter == 5)
                {
                    progress.echoAttuned = true;
                    progress.resumeRoom = 5;
                }
            }
            health.RestoreChapterHealth(progress.savedHP);
            Save();
            if (!SaveWriteFailed) DemoChapterRun.ClearArrival(run.resumeChapter);
        }

        void BuildSouthEntranceDoor()
        {
            var boundary = GameObject.Find("Return to library");
            if (!boundary) return;
            if (boundary.transform.Find("GothicSouthDoor")) return;
            var kit = FindObjectOfType<CryptUtilityPropSet>();
            if (!kit || !kit.exitDoor) return;
            // Use only the meshes and materials of the corresponding north arch.
            // The original interaction marker retains its range, scripts and scale.
            var root = new GameObject("GothicSouthDoor").transform;
            root.SetPositionAndRotation(new Vector3(0,.025f,.24f),Quaternion.Euler(0,180,0));
            root.SetParent(boundary.transform,true);
            foreach (var source in kit.exitDoor.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!source.sharedMesh || !source.TryGetComponent(out MeshRenderer renderer)) continue;
                var piece = new GameObject(source.name).transform;
                piece.SetParent(root,false);
                piece.localPosition = kit.exitDoor.transform.InverseTransformPoint(source.transform.position);
                piece.localRotation = Quaternion.Inverse(kit.exitDoor.transform.rotation)*source.transform.rotation;
                piece.localScale = source.transform.lossyScale;
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
            }
            if(root.childCount==0){Destroy(root.gameObject);return;}
            if(boundary.TryGetComponent(out MeshRenderer marker))marker.enabled=false;
            if(Camera.main && Camera.main.TryGetComponent(out DemoCamera orbit))
            {
                orbit.SetPassagePlane(root,4.2f);
                orbit.SetPassagePlane(kit.exitDoor.transform,3.2f);
            }
            var lamp=new GameObject("Light left on the stair").AddComponent<Light>();
            lamp.transform.SetParent(root,false);
            lamp.transform.localPosition=new Vector3(.97f,1.86f,-1);
            lamp.type=LightType.Point;lamp.range=4.2f;lamp.intensity=4.8f;lamp.color=new Color(1,.57f,.31f);
            lamp.shadows=LightShadows.None;
        }

        bool TravelTo(int chapter)
        {
            Save();
            if (SaveWriteFailed || SaveRecoveryRequired) return false;
            return DemoChapterRun.Travel(chapter, new DemoChapterHandoff
            {
                hp = health.Health, bp = progress.bp, committedC = progress.committedC,
                potions = progress.potions, infected = progress.infected,
                permanentFallen = progress.permanentFallen, burstEquipped = progress.burstEquipped
            }, progress.fragment);
        }
        void OnNavigationFailed(string reason){navigationNotice=reason+" Try another approach or investigate the sealed passage.";navigationNoticeUntil=Time.unscaledTime+4;}
        public bool BlocksWorldClick(Vector2 point)
        {
            return !CanRequestAction || IsHudPoint(point);
        }
        void Update()
        {
            if(SessionBlocked){ProcessSessionInput();return;}
            if (DemoGameplayGate.InputBlocked || EvidenceInspection.IsOpen || Time.frameCount <= EvidenceInspection.BlockWorldInputThroughFrame) return;
            ReadAndProcessInput();
            if (health.IsDead) return;
            if (guardianEssenceFx && essenceVisual && essenceVisual.activeInHierarchy)
            {
                var drv = GetComponent<CryptCombatDriver>();
                float hold = drv ? drv.AbsorbHoldProgress : 0f;
                bool absorbing = Action == "Essence";
                float visualProgress = absorbing ? Mathf.Lerp(0.30f, 1f, ActionProgress) : hold * 0.30f;
                guardianEssenceFx.SetAbsorbing(visualProgress > 0.005f ? transform : null, visualProgress);
            }
            if (!string.IsNullOrEmpty(Action))
            {
                if (Action == "Blood Burst" && !released && progress.InCombat && elite && elite.gameObject.activeSelf)
                {
                    Aim = elite.transform.position;
                    if (burstAim) burstAim.transform.position = Aim + Vector3.up * .04f;
                }
                if (!released && Time.time >= releaseAt) ReleaseAction();
                if (Time.time >= finishAt) { Action = null; GetComponent<HunterGameplayAnimator>()?.SetState("Idle"); }
                return;
            }
            if (BlocksActions) return;
            int room=CurrentRoom;
            if(!progress.InCombat && progress.resumeRoom!=room)
            {
                progress.resumeRoom=room;
                if (room == 5) FieldNotesJournal.Ensure().Record("room05.arrival");
                Save();
            }
            if (progress.infected && !progress.cleared && transform.position.z > 23 && progress.checkpoint < 1) { progress.checkpoint = 1; Save(); }
        }
        void BeginAction(string name, float release, float duration)
        {
            GetComponent<CryptCombatDriver>()?.SuspendForChapter();
            ClearBurstAim();
            if(name=="Basic Attack" || name=="Hit") {if(agent.isOnNavMesh && agent.hasPath)agent.ResetPath();}
            else movement.TakeManualControl();
            Action = name; released = false;
            actionStarted=Time.time;actionDuration=duration;
            releaseAt = Time.time + release; finishAt = Time.time + duration;
            GetComponent<HunterGameplayAnimator>()?.SetState(name=="Basic Attack"?"Attack":name=="Hit"?"Hit":"Interaction");
        }
        public bool TryBeginBasicAttack(DemoEnemy target)
        {
            if(!CanBeginAction || target!=movement.Target || !movement.CanHitTarget(target))return false;
            if(RejectUnstartedGuardian(target))return false;
            basicTarget=target;
            float duration=Mathf.Max(.2f,movement.attackInterval);
            BeginAction("Basic Attack",duration*.4f,duration);return true;
        }
        public bool TryCancelBasicAttack()
        {
            if(Action!="Basic Attack" || menu || ModalOpen || EvidenceInspection.IsOpen || health.IsDead)return false;
            Action=null;basicTarget=null;GetComponent<HunterGameplayAnimator>()?.SetState("Idle");return true;
        }
        public bool TryBurst(Vector3 point)
        {
            if(RejectPreparationBurst(point))return false;
            var status=GetSkillStatus(CryptSkill.BloodBurst);
            if(!status.Available){Notice=status.Reason;return false;}
            Vector3 delta = point - transform.position; delta.y = 0;
            if (delta.magnitude > 8 || Physics.Linecast(transform.position + Vector3.up, point + Vector3.up * .2f, out var obstruction) && !obstruction.collider.GetComponent<DemoEnemy>())
            { Notice = "Aim at visible ground within 8 metres."; return false; }
            if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(delta);
            TryCancelBasicAttack();
            Aim = point; BeginAction("Blood Burst", .5f, .85f); burstAim=CryptEffects.AimTelegraph(Aim,3.2f,.5f); return true;
        }
        public bool TryHeal(bool blood)
        {
            var status=GetSkillStatus(blood?CryptSkill.Regeneration:CryptSkill.Potion);
            if(!status.Available){Notice=status.Reason;return false;}
            TryCancelBasicAttack();BeginAction(blood ? "Regeneration" : "Potion", 1.2f, 1.35f); return true;
        }
        public bool EssenceInRange => progress.infected && progress.cleared && !progress.essenceConsumed && !progress.essenceExpired &&
            essencePoint && Vector3.Distance(transform.position,essencePoint.position)<2.5f;
        public bool EssenceVisible => EssenceInRange && !Physics.Linecast(transform.position+Vector3.up,
            essencePoint.position+Vector3.up*.6f,1<<8,QueryTriggerInteraction.Ignore);
        public bool TryAbsorb()
        {
            if(!CanRequestAction || !EssenceInRange)return false;
            if(!EssenceVisible){Notice="The essence is behind an obstacle. Move around it before absorbing.";return false;}
            TryCancelBasicAttack();
            BeginAction("Essence",1.4f,1.5f);return true;
        }
        void ReleaseAction()
        {
            released = true;
            switch (Action)
            {
                case "Basic Attack":
                    if(basicTarget && movement.Target==basicTarget && movement.CanHitTarget(basicTarget))basicTarget.TakeDamage(10);
                    basicTarget=null;break;
                case "Infection":
                    if (progress.Infect()) { FieldNotesJournal.Ensure().Record("room04.seal"); Notice = "The walls have veins. Follow their heartbeat back through the tombs."; GetComponent<CryptSoundscape>()?.Cue("infection"); Save(); }
                    ApplyWorld(); break;
                case "Blood Burst":
                    ClearBurstAim();
                    if (progress.InCombat && elite && elite.gameObject.activeSelf)
                        Aim = elite.transform.position;
                    if(RejectPreparationBurst(Aim))break;
                    int beforeCorruption=progress.EffectiveC;
                    if (!progress.PayBlood(CryptProgress.BurstCost,CryptProgress.BurstCorruption)) break;
                    int paidCorruption=progress.EffectiveC-beforeCorruption;
                    burstReadyAt = Time.time + 3;
                    CryptEffects.Burst(Aim,new Color(.8f,.025f,.04f));
                    GetComponent<CryptSoundscape>()?.Cue("burst");
                    bool interrupted=ritual && ritual.TryInterrupt(Aim);
                    bool shieldBroken = elite && elite.gameObject.activeSelf &&
                        (progress.InCombat || Vector3.Distance(Aim,elite.transform.position) <= 3.2f) && elite.ReceiveBurst(30);
                    if (interrupted)
                    {
                        doubleBreak = shieldBroken;
                        interruptNoticeUntil = Time.time + 6;
                        if (doubleBreak && setPieces)
                            setPieces.ShowDoubleBreak(elite.transform.position + Vector3.up, ritual.transform.position + Vector3.up * .7f);
                    }
                    if (!progress.cleared)
                        Notice = (interrupted ? "Ritual interrupted. Blood Burst:" : "Blood Burst released:") + " -20 BP / +" + paidCorruption + " Corruption.";
                    Save();
                    break;
                case "Potion":
                    GetComponent<CryptSoundscape>()?.Cue("heal");progress.potions--; health.RestoreChapterHealth(health.Health + (progress.infected ? 25 : 45)); Save(); break;
                case "Regeneration":
                    if (progress.PayBlood(15,5)) { GetComponent<CryptSoundscape>()?.Cue("regeneration");health.RestoreChapterHealth(health.Health + (progress.Fallen ? 45 : 35)); regenerationReadyAt=Time.time+6; } Save(); break;
                case "Essence":
                    if (!progress.essenceConsumed && !progress.essenceExpired)
                    {
                        GetComponent<CryptSoundscape>()?.Cue("absorb");
                        GothicBloodEssence.PlayBurst(essencePoint ? essencePoint.position + Vector3.up * .65f : transform.position, transform, true);
                        progress.essenceConsumed = true; progress.GainBP(8); health.RestoreChapterHealth(health.Health+35); ApplyWorld(); Save();
                    }
                    Notice = "Essence absorbed. No Corruption gained."; break;
            }
        }
        public void OnPerfectDodge()
        {
            if (!progress.infected) return;
            progress.GainBP(6);
            Notice = CourtyardText.Get("Perfect dodge! +6 BP.","完美闪避！血能 +6 BP。");
            Save();
        }
        public void OnPlayerDamaged()
        {
            if (health.IsDead) { if(setPieces)setPieces.ResetTransient();ClearBurstAim();Action = null;basicTarget=null; menu = false; CloseModal(); Notice = GetComponent<CryptCombatDriver>()?"Defeated. Press Enter to return to the checkpoint.":"Defeated. Press R to return to the checkpoint.";return; }
            if(Action=="Infection")return;
            if(GetComponent<CryptCombatDriver>()){ClearBurstAim();Action=null;basicTarget=null;return;}
            if(!released && !string.IsNullOrEmpty(Action))Notice="Interrupted before release. No resource cost.";
            basicTarget=null;BeginAction("Hit",.18f,.18f);
        }
        public void TickHealthInput() { if (!SessionBlocked && !DemoGameplayGate.InputBlocked && health.IsDead && Input.GetKeyDown(GetComponent<CryptCombatDriver>()?KeyCode.Return:KeyCode.R)) Retry(); }
        public void Interact(string id)
        {
            if (!CanBeginAction) return;
            switch (id)
            {
                case "seal":
                    if (progress.infected) { Notice = ProgressNotice(); return; }
                    BeginAction("Infection", 3, 4.8f); if(!movement.viewCamera.GetComponent<CryptCinematics>())CryptEffects.Burst(transform.position,new Color(.6f,.04f,.07f)); GetComponent<CryptSoundscape>()?.Cue("infection");
                    PlayExistingInfection();break;
                case "cloth": progress.foundCloth=true;FieldNotesJournal.Ensure().Record("room04.cloth");Save();OpenModal("A HUNTER'S TORN CLOTH", "A strip of familiar black fabric caught beneath the fallen stones.\n\nSomeone passed this way recently. The old seals were disturbed from within.");break;
                case "chains": progress.foundChains=true;FieldNotesJournal.Ensure().Record("room04.chains");Save();OpenModal("CHAINS WITHOUT PRISONERS", "The iron is worn bright where hands pulled against it. Small belongings lie among the links.\n\nThe missing villagers were brought down alive.");break;
                case "echo":
                    if(!progress.infected)break;
                    if (setPieces && setPieces.PassageOpening) break;
                    if(progress.echoAttuned){Notice=ProgressNotice();break;}
                    progress.echoAttuned = true;
                    FieldNotesJournal.Ensure().Record("room04.echo");
                    if (setPieces) setPieces.OpenPassage();
                    ApplyWorld();
                    Save();
                    if (setPieces) Notice = "The old seal answers. Follow the light toward the northern gate.";
                    else OnPassageOpened();
                    break;
                case "checkpoint":
                    bool used=progress.infected?progress.afterCheckpointUsed:progress.beforeCheckpointUsed;
                    if(!used){if(progress.infected){progress.afterCheckpointUsed=true;progress.checkpoint=1;}else progress.beforeCheckpointUsed=true;health.RestoreChapterHealth(health.Health+20);Save();}
                    Notice = "Checkpoint recorded. Already used supplies do not return."; break;
                case "preparation": SetMenu(true); break;
                case "start": BeginBattle(); break;
                case "fragment":
                    if (progress.TakeFragment())
                    {
                        var inventory = UnifiedGameState.LoadCurrent();
                        FieldNotesJournal.Ensure().Record("room05.fragment");
                        Save();
                        ApplyWorld();
                        string lead = inventory.fragmentCourtyard
                            ? CourtyardText.Get("The seals on the two vials match. The formula is still incomplete.",
                                "这只药瓶和庭院那一只的封印相同。配方还缺一份。")
                            : CourtyardText.Get("The mark on the vial matches the silver cuts in the courtyard. I should look again among the ruins.",
                                "瓶上的印记与庭院废墟里的银痕相同。也许该回那里再找一找。");
                        if (inventory.FragmentCount == 3) lead = CourtyardText.Get("The three pieces are together.", "三份解药碎片已经集齐。");
                        OpenModal(CourtyardText.Get("CURE FRAGMENT   ", "解药碎片   ") + inventory.CureCount,
                            CourtyardText.Get("Beneath the altar, a sealed vial bearing Elias's mark. He was looking for a cure.\n\n",
                                "祭坛下的密封药瓶上刻着 Elias 的印记。原来，他也曾寻找解药。\n\n") + lead + "\n\n" + CryptText.T(ObjectiveText));
                    }
                    break;
                case "survivor":
                    if (!progress.cleared) { Notice = "The ritual guardian is still watching."; break; }
                    progress.survivorHeard = true; FieldNotesJournal.Ensure().Record("room05.witness"); Save();
                    OpenModal("A VOICE IN THE DARK", "Most of us never left the altar. A few were kept alive.\n\nThere was a hunter here. He knew the symbols. I thought he had come to save us.\n\nFind his records. Please."); break;
                case "record": FieldNotesJournal.Ensure().Record("room05.record"); OpenModal("ELIAS VOSS — FIELD NOTES", "I once thought the first use would be the last.\n\nThe seal answers living blood. Do not mistake its gift for freedom. The cost remains, even when the pain has passed."); break;
                case "exit":
                    if (!progress.cleared) Notice = "Defeat the ritual guardian before leaving.";
                    else if (!progress.fragment) Notice = "Recover the antidote fragment from the altar.";
                    else if (!progress.survivorHeard) Notice = "Speak to the survivor on the right.";
                    else
                    {
                        if (TravelTo(6)) break;
                        OpenModal(CourtyardText.Get("North passage", "北侧通道"),
                            CourtyardText.Get("The crossing failed. Check the save and try again.", "暂时无法前往礼拜堂。请检查存档后再试。"));
                    }
                    break;
                case "return":
                    if (!TravelTo(2)) Notice = "The Library route is unavailable.";
                    break;
            }
        }
        public bool BeginBattle()
        {
            if(SessionBlocked || DemoGameplayGate.InputBlocked || CinematicChapterReveal.BlocksInput)return false;
            if(!progress.echoAttuned){Notice="Follow the revealed veins back to the old seal first.";return false;}
            if(!InBattlePreparationArea){Notice="Enter the ritual hall and its preparation area before beginning the fight.";return false;}
            var arrival=movement.viewCamera.GetComponent<CryptCinematics>();
            if(autoLoad && arrival && !arrival.GuardianSeen && !progress.cleared && !progress.InCombat && progress.echoAttuned)
            {
                if(menu)SetMenu(false);
                if(arrival.PlayGuardian()){Notice="Prepare before approaching the ritual.";return false;}
            }
            if (!string.IsNullOrEmpty(Action) || ModalOpen || EvidenceInspection.IsOpen || health.IsDead || movement.IsDodging) return false;
            if (!progress.BeginCombat()) { Notice = "Equip Blood Burst before beginning the ritual fight."; return false; }
            progress.resumeRoom = 5;
            menu = false; arenaGate.SetActive(true); elite.gameObject.SetActive(true); elite.ResetEncounter();
            CombatPresence.Threat(elite.transform,true,true);
            ApplyPause();if(ritual)ritual.ResetEncounter();
            Notice = "Break the blood shield with Q. Basic hits restore a little BP, even against the shield.";
            Save(); return true;
        }
        public void OnPassageOpened() => Notice = "The northern passage is open. Continue north to the ritual hall.";
        void PlayExistingInfection()
        {
            var presentation=movement.viewCamera.GetComponent<DemoPresentation>();
            if(!presentation)return;
            var animator=GetComponentInChildren<Animator>();var mode=animator?animator.updateMode:AnimatorUpdateMode.Normal;
            System.Action restore=()=>{if(!this)return;presentationProgress=-1;Action=null;if(animator)animator.updateMode=mode;GetComponent<HunterGameplayAnimator>()?.SetState("Idle");};
            var cinematic=movement.viewCamera.GetComponent<CryptCinematics>();
            if(cinematic && cinematic.PlayInfection(t=>
            {
                presentationProgress=t;if(t>=7f/CryptCinematics.InfectionSeconds && !released)ReleaseAction();
            },()=>{if(!released)ReleaseAction();restore();},restore))return;
            bool playing=presentation.Play("crypt.infection.v1",4.8f,t=>
            {
                presentationProgress=t;
                if(t>=3f/4.8f && !released)ReleaseAction();
            },()=>{if(!released)ReleaseAction();restore();},()=>restore(),true);
            if(playing){if(animator)animator.updateMode=AnimatorUpdateMode.UnscaledTime;presentation.Subtitle="The seal awakens...";}
        }
        public void Cleared()
        {
            if(!progress.cleared && elite)
            {
                Vector3 drop=elite.transform.position;
                if(NavMesh.SamplePosition(drop,out var sample,2,NavMesh.AllAreas))drop=sample.position;
                progress.hasEssencePosition=true;progress.essenceX=drop.x;progress.essenceY=drop.y;progress.essenceZ=drop.z;
                ApplyEssencePosition();
            }
            progress.Win();
            if (progress.cleared)
            {
                progress.fragment |= UnifiedGameState.LoadCurrent().fragmentCrypt;
                FieldNotesJournal.Ensure().Record("room05.cleared");
            }
            arenaGate.SetActive(false); fragmentObject.SetActive(!progress.fragment);
            if(essenceVisual)essenceVisual.SetActive(!progress.essenceConsumed && !progress.essenceExpired);
            Notice = "Ritual silenced. Speak to the survivor and recover the antidote fragment."; Save();
            if(ritual)ritual.ResetEncounter();
            if(ritual)ritual.gameObject.SetActive(false);
        }
        public void Retry()
        {
            if(SessionBlocked)return;
            bool returnToPreparation = progress.echoAttuned &&
                (progress.InCombat || CurrentRoom == 5);
            if (setPieces) setPieces.ResetTransient();
            ClearBurstAim();
            navigationNoticeUntil=interruptNoticeUntil=0;
            Action=null; basicTarget=null;menu=false; CloseModal(); burstReadyAt=regenerationReadyAt=0; progress.Fail(); health.RestoreForRetry(); movement.ResetAfterFailure();
            progress.resumeRoom = returnToPreparation ? 5 : 4;
            ApplyWorld();
            RestoreSavedLocation();
            Save();
            Notice = returnToPreparation
                ? CourtyardText.Get("Back at the ritual hall. Prepare to fight again.", "已返回血祭大厅。准备好后可再次挑战守卫。")
                : "Checkpoint restored. Infection and permanent consumptions retained.";
        }
        public void SetPreset(int index)
        {
            if(SessionBlocked || DemoGameplayGate.WorldBlocked)return;
            if(index<0 || index>4)throw new ArgumentOutOfRangeException(nameof(index));
            if(!DevelopmentSession && string.IsNullOrEmpty(saveDirectoryOverride))Save();
            DevelopmentSession=true;
            SyncPresentationStore();
            ClearBurstAim();
            navigationNoticeUntil=interruptNoticeUntil=0;
            Action=null;basicTarget=null; menu=false; CloseModal(); progress=CryptProgress.Preset(index); health.RestoreForRetry(); movement.ResetAfterFailure(); burstReadyAt=regenerationReadyAt=0;
            if (setPieces) setPieces.ResetTransient(true);
            Warp(index > 0 ? preparationSpawn.position : preInfectionSpawn.position); ApplyWorld(); Save();
            Notice="Development preset loaded. Normal play progress is protected.";
        }
        public void ReturnToNormalSave()
        {
            if(SessionBlocked || !DevelopmentSession || DemoGameplayGate.WorldBlocked)return;
            ClearBurstAim();Action=null;basicTarget=null;menu=false;CloseModal();
            DevelopmentSession=false;progress=new CryptProgress();Load();
            if (setPieces) setPieces.ResetTransient(true);
            SyncPresentationStore();
            health.RestoreChapterHealth(progress.savedHP);movement.ResetAfterFailure();
            GetComponent<CryptCombatDriver>()?.HealthRestored(health.Health,true);
            burstReadyAt=regenerationReadyAt=0;navigationNoticeUntil=interruptNoticeUntil=0;
            ApplyWorld();RestoreSavedLocation();
            Notice=SaveRecoveryRequired?"Your normal save could not be read.":"Normal play save restored.";
            ApplyPause();
        }
        public void Warp(Vector3 point)
        {
            if (NavMesh.SamplePosition(point,out var sample,3,NavMesh.AllAreas)){agent.Warp(sample.position);GetComponent<CryptCombatDriver>()?.Teleport(sample.position);}
        }
        public void RestoreSavedLocation()
        {
            Warp(progress.infected?(progress.resumeRoom==5?preparationSpawn.position:postInfectionSpawn.position):preInfectionSpawn.position);
        }
        void SyncPresentationStore()
        {
            var presentation=movement && movement.viewCamera?movement.viewCamera.GetComponent<DemoPresentation>():null;
            if(presentation)
            {
                presentation.SaveDirectoryOverride=Path.Combine(SaveDirectory,"Presentations");
                presentation.GetComponent<CryptCinematics>()?.RefreshWatchedState();
            }
        }
        public void ApplyWorld()
        {
            ApplyEssencePosition();
            if (arenaGate) arenaGate.SetActive(progress.InCombat);
            if (fragmentObject) fragmentObject.SetActive(progress.cleared && !progress.fragment);
            if (sealGlow) sealGlow.SetActive(!progress.infected);
            if(echoGate)echoGate.SetActive(!progress.echoAttuned || (setPieces && setPieces.PassageOpening));
            if(setPieces)setPieces.SyncPassage();
            if(perception)perception.Apply();
            if(ritual)ritual.gameObject.SetActive(!progress.cleared);
            if(ritual && !progress.InCombat)ritual.ResetEncounter();
            if(essenceVisual)essenceVisual.SetActive(progress.cleared && !progress.essenceConsumed && !progress.essenceExpired);
            if (elite) { elite.gameObject.SetActive(!progress.cleared); if (!progress.cleared) elite.ResetEncounter(); }
        }
        void ApplyEssencePosition()
        {
            Vector3 drop=progress.hasEssencePosition?new Vector3(progress.essenceX,progress.essenceY,progress.essenceZ):new Vector3(0,0,45);
            if(essencePoint)essencePoint.position=drop;
            if(essenceVisual)essenceVisual.transform.position=drop+Vector3.up*.65f;
        }
        void OnApplicationQuit() { if (health) Save(); }
        public void OpenModal(string title,string text)
        {
            CompletionOpen=false;
            GetComponent<CryptCombatDriver>()?.CloseInspection();
            modalTitle=title; modalText=text; movement.TakeManualControl();
            if(!GetComponent<CryptCombatDriver>())GetComponent<HunterGameplayAnimator>()?.SetState("Idle");
            if(backdrop) Destroy(backdrop);
            // Batch validation has no presented screen buffer to capture.
            backdrop=Application.isBatchMode?null:ScreenCapture.CaptureScreenshotAsTexture();
            ApplyPause();
        }
        public void CloseModal() { if(ModalOpen)GetComponent<CryptCombatDriver>()?.ReturnToView(); CompletionOpen=false;modalTitle=null; modalText=null; if(backdrop) Destroy(backdrop); backdrop=null;ApplyPause(); }
        void SetMenu(bool value)
        {
            if(value && (SessionBlocked || health.IsDead))return;
            var combat=GetComponent<CryptCombatDriver>();
            if(value)combat?.CloseInspection();
            menu=value;movement.TakeManualControl();
            // Pausing must preserve committed strikes, hit de-duplication and their remaining motion.
            if(!combat)GetComponent<HunterGameplayAnimator>()?.SetState("Idle");
            ApplyPause();
        }
        public bool TogglePreparation()
        {
            if(SessionBlocked || health.IsDead || DemoGameplayGate.InputBlocked || ModalOpen || EvidenceInspection.IsOpen)return false;
            if(Action=="Basic Attack")TryCancelBasicAttack();
            if(!string.IsNullOrEmpty(Action))return false;
            SetMenu(!menu);return true;
        }
        void ApplyPause()
        {
            bool paused=menu || ModalOpen || SessionBlocked || InspectingMotion;
            GetComponent<CryptSoundscape>()?.RefreshPause();
            if(paused)GetComponent<CryptCombatDriver>()?.PauseImmediately();
            if(paused && !ownsPause && !DemoPresentation.Active){previousTimeScale=Time.timeScale;ownsPause=true;Time.timeScale=0;}
            else if(!paused && ownsPause){ownsPause=false;Time.timeScale=previousTimeScale;}
        }
        void ClearBurstAim(){if(burstAim){burstAim.SetActive(false);Destroy(burstAim);}burstAim=null;}
        void OnDestroy() { ReleaseSessionPause();ClearBurstAim();if(movement)movement.NavigationFailed-=OnNavigationFailed;if(backdrop) Destroy(backdrop);if(ownsPause)Time.timeScale=previousTimeScale; }

        void OnGUI()
        {
            if(health && DrawSessionOverlay())return;
            if (DemoPauseMenu.BlocksInput || FieldNotesJournal.BlocksInput || SkillLoadoutOverlay.BlocksInput ||
                CinematicChapterReveal.IsPlaying || CryptEntranceCinematic.IsPlaying) return;
            if (!health || DemoPresentation.Active || EvidenceInspection.IsOpen) return;

            if(titleStyle==null)
            {
                titleStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=30,fontStyle=FontStyle.Bold,wordWrap=true};
                textStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=18,wordWrap=true};
                smallStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=16,wordWrap=true};
            }

            // Build unified Prologue/Courtyard HUD data
            var meters = new System.Collections.Generic.List<ChapterHudRenderer.ResourceMeter>();
            if (progress.infected)
            {
                meters.Add(new ChapterHudRenderer.ResourceMeter
                {
                    Label = CourtyardText.Get("BP  ","血能  ") + $"{progress.bp} / {progress.MaxBP}",
                    Fraction = progress.bp / (float)Mathf.Max(1, progress.MaxBP),
                    Fill = new Color(.31f, .38f, .57f),
                    Track = new Color(.08f, .09f, .14f)
                });
                string stateTag = progress.permanentFallen ? CourtyardText.Get("Fallen","永久堕落") : progress.TemporaryFallen ? CourtyardText.Get("Temporary fall","临时堕落") : CourtyardText.Get("Infected","已感染");
                meters.Add(new ChapterHudRenderer.ResourceMeter
                {
                    Label = CourtyardText.Get("Corruption  ","腐化  ") + $"{progress.EffectiveC} / 100 · {stateTag}",
                    Fraction = progress.EffectiveC / 100f,
                    Fill = new Color(.57f, .38f, .64f),
                    Track = new Color(.14f, .08f, .16f)
                });
            }
            var combat = GetComponent<CryptCombatDriver>();
            if (combat && combat.Arena && combat.Arena.InCombat)
            {
                meters.Add(new ChapterHudRenderer.ResourceMeter
                {
                    Label = CourtyardText.Get("Stamina  ","体力  ") + $"{Mathf.CeilToInt(combat.Fighter.stamina)}",
                    Fraction = combat.Fighter.stamina / 100f,
                    Fill = new Color(.38f, .58f, .43f),
                    Track = new Color(.08f, .12f, .09f)
                });
            }

            var skills = new System.Collections.Generic.List<ChapterHudRenderer.SkillCard>();
            if (progress.infected)
            {
                var burst = GetSkillStatus(CryptSkill.BloodBurst);
                skills.Add(new ChapterHudRenderer.SkillCard
                {
                    Label = CourtyardText.Get("Q  ·  Blood Burst","Q  ·  血爆"),
                    Cooldown = burst.CooldownRemaining,
                    MaxCooldown = burst.CooldownDuration,
                    ReadyText = progress.burstEquipped ? CryptText.T(burst.Status) : CourtyardText.Get("Unequipped [P]","未装备 [P 准备]"),
                    Available = burst.Available
                });
            }
            var potion = GetSkillStatus(CryptSkill.Potion);
            skills.Add(new ChapterHudRenderer.SkillCard
            {
                Label = CourtyardText.Get("1  ·  Potion ×","1  ·  药剂 ×") + $"{progress.potions}",
                Cooldown = potion.CooldownRemaining,
                MaxCooldown = potion.CooldownDuration,
                ReadyText = CryptText.T(potion.Status),
                Available = potion.Available
            });
            if (progress.infected)
            {
                var regen = GetSkillStatus(CryptSkill.Regeneration);
                skills.Add(new ChapterHudRenderer.SkillCard
                {
                    Label = CourtyardText.Get("2  ·  Regenerate BP","2  ·  血能再生"),
                    Cooldown = regen.CooldownRemaining,
                    MaxCooldown = regen.CooldownDuration,
                    ReadyText = CryptText.T(regen.Status),
                    Available = regen.Available
                });
            }

            string activeNotice = InterruptNotice != null ? CryptText.T(InterruptNotice)
                : RitualHint != null ? CryptText.T(RitualHint)
                : NavigationNotice != null ? CryptText.T(NavigationNotice)
                : ShowMemoryHud ? CryptText.T("A trace of the villagers. They were led north.")
                : ritual && ritual.Warning ? CryptText.T("RITUAL PULSE — leave the marked ground")
                : !string.IsNullOrEmpty(Notice) ? CryptText.T(Notice) : null;

            float heading = Camera.main ? Camera.main.transform.eulerAngles.y : 0f;
            ChapterHudRenderer.DrawChrome(
                health.Health,
                100,
                CryptText.T(ObjectiveText).Replace('\n', ' '),
                CryptText.T(CompactControls),
                heading,
                meters.Count > 0 ? meters.ToArray() : null,
                skills.ToArray(),
                activeNotice);

            // Overlay bars & modals in 2048px virtual space using StoryUi style
            var prevM = GUI.matrix;
            float scale = Screen.width / 2048f;
            float vh = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.skin.button.font = CryptText.ChineseFont;
            GUI.skin.button.fontSize = 20;

            if (ShowActionHud)
            {
                Rect actRect = new Rect(774f, vh - 210f, 500f, 76f);
                StoryUi.Panel(actRect);
                var actStyle = StoryUi.Text(22, true, true);
                actStyle.font = CryptText.ChineseFont;
                GUI.Label(new Rect(actRect.x + 20f, actRect.y + 12f, actRect.width - 40f, 30f),
                    CryptText.T(Action == "Infection" ? "The seal awakens..." : Action + "..."), actStyle);
                ChapterHudRenderer.Bar(new Rect(actRect.x + 36f, actRect.y + 52f, actRect.width - 72f, 6f), new Color(.19f, .07f, .08f));
                ChapterHudRenderer.Bar(new Rect(actRect.x + 36f, actRect.y + 52f, (actRect.width - 72f) * ActionProgress, 6f), new Color(.72f, .15f, .19f));
            }
            if (ShowGuardianHud)
            {
                Rect gRect = new Rect(694f, 102f, 660f, 76f);
                StoryUi.Panel(gRect);
                var gStyle = StoryUi.Text(20, true, true);
                gStyle.font = CryptText.ChineseFont;
                GUI.Label(new Rect(gRect.x + 20f, gRect.y + 10f, gRect.width - 40f, 26f),
                    CryptText.T(elite.Shielded ? "RITUAL GUARDIAN  /  BLOOD SHIELD" : "RITUAL GUARDIAN  /  SHIELD BROKEN"), gStyle);
                ChapterHudRenderer.Bar(new Rect(gRect.x + 40f, gRect.y + 44f, gRect.width - 80f, 8f), new Color(.19f, .07f, .08f));
                ChapterHudRenderer.Bar(new Rect(gRect.x + 40f, gRect.y + 44f, (gRect.width - 80f) * elite.HealthFraction, 8f), new Color(.72f, .15f, .19f));
            }
            if (Action == "Infection")
            {
                GUI.color = new Color(.18f, .015f, .025f, Mathf.Sin(ActionProgress * Mathf.PI) * .25f);
                GUI.DrawTexture(new Rect(0, 0, 2048f, vh), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (menu) DrawPreparation(vh);
            if (health.IsDead)
            {
                Rect dRect = new Rect(644f, vh * .35f, 760f, 220f);
                StoryUi.Panel(dRect);
                StoryUi.GoldLine(new Rect(dRect.x + 280f, dRect.y + 84f, 200f, 2f));
                var dTitle = StoryUi.Text(30, true, true);
                dTitle.font = CryptText.ChineseFont;
                GUI.Label(new Rect(dRect.x + 40f, dRect.y + 34f, dRect.width - 80f, 44f), CryptText.T("THE CRYPT CLAIMED YOU"), dTitle);
                if (StoryUi.Choice(new Rect(dRect.x + 140f, dRect.y + 126f, dRect.width - 280f, 48f),
                    CryptText.T(GetComponent<CryptCombatDriver>() ? "Return to checkpoint / Enter" : "Return to checkpoint / R"),
                    true, font: CryptText.ChineseFont))
                    Retry();
            }
            if (ModalOpen)
            {
                StoryUi.Fill(new Rect(0, 0, 2048f, vh), new Color(.01f, .008f, .006f, .76f));
                var modalRect = new Rect(444f, vh * .20f, 1160f, 580f);
                StoryUi.Panel(modalRect);
                StoryUi.GoldLine(new Rect(modalRect.x + 48f, modalRect.y + 92f, 220f, 2f));
                var mTitle = StoryUi.Text(28, false, true);
                mTitle.font = CryptText.ChineseFont;
                var mBody = StoryUi.Text(23);
                mBody.font = CryptText.ChineseFont;
                GUI.Label(new Rect(modalRect.x + 48f, modalRect.y + 38f, modalRect.width - 96f, 46f), CryptText.T(modalTitle), mTitle);
                GUI.Label(new Rect(modalRect.x + 48f, modalRect.y + 120f, modalRect.width - 96f, 330f), CryptText.T(modalText), mBody);
                if (CompletionOpen)
                {
                    if (StoryUi.Choice(new Rect(modalRect.x + 48f, modalRect.yMax - 84f, 490f, 48f),
                        CryptText.T("Continue exploring / Esc"), true, font: CryptText.ChineseFont)) CloseModal();
                    if (StoryUi.Choice(new Rect(modalRect.xMax - 538f, modalRect.yMax - 84f, 490f, 48f),
                        CryptText.T("End playtest"), false, font: CryptText.ChineseFont)) EndPlaytest();
                }
                else if (StoryUi.Choice(new Rect(modalRect.x + 280f, modalRect.yMax - 84f, modalRect.width - 560f, 48f),
                    CryptText.T("Close / Esc"), true, font: CryptText.ChineseFont))
                    CloseModal();
            }

            GUI.matrix = prevM;
            DrawWorldMarkers();
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
            DrawSaveNotice();
        }

        Transform CurrentObjectiveTarget()
        {
            if (health && health.IsDead) return null;
            if (!progress.infected) return sealGlow ? sealGlow.transform : FindInteractableTransform("seal");
            if (!progress.echoAttuned) return FindInteractableTransform("echo") ?? (echoGate ? echoGate.transform : null);
            if (CurrentRoom == 4) return preparationSpawn ? preparationSpawn : FindInteractableTransform("preparation");
            if (progress.InCombat) return elite ? elite.transform : null;
            if (!progress.cleared) return FindInteractableTransform("start") ?? preparationSpawn;
            if (!progress.fragment) return fragmentObject ? fragmentObject.transform : FindInteractableTransform("fragment");
            if (!progress.survivorHeard) return FindInteractableTransform("survivor");
            return FindInteractableTransform("exit");
        }

        Transform FindInteractableTransform(string clueId)
        {
            foreach (var item in FindObjectsOfType<DemoInteractable>())
                if (item && item.isActiveAndEnabled && (item.clueId == clueId || item.clueId == "crypt_" + clueId))
                    return item.transform;
            return null;
        }

        internal bool IsInteractionCompleted(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            switch (id)
            {
                case "cloth": return progress.foundCloth;
                case "chains": return progress.foundChains;
                case "seal": return progress.infected;
                case "echo": return !progress.infected || progress.echoAttuned || (setPieces && setPieces.PassageOpening);
                case "start": return progress.InCombat || progress.cleared;
                case "fragment": return !progress.cleared || progress.fragment;
                case "survivor": return !progress.cleared || progress.survivorHeard;
                case "record": return FieldNotesJournal.Ensure().Has("room05.record");
                case "preparation": return progress.cleared;
                default: return false;
            }
        }

        void DrawWorldMarkers()
        {
            if (BlocksActions || health.IsDead || ModalOpen || menu) return;
            var cam = Camera.main;
            if (!cam) return;
            var prevMatrix = GUI.matrix;
            var prevColor = GUI.color;
            int prevDepth = GUI.depth;
            float scale = Screen.width / 2048f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -25;

            var objTarget = CurrentObjectiveTarget();
            foreach (var item in FindObjectsOfType<DemoInteractable>())
            {
                if (!item || !item.isActiveAndEnabled) continue;
                var action = item.GetComponent<CryptInteractable>();
                if (!action || action.action == "return" || action.action == "checkpoint") continue;
                if (IsInteractionCompleted(action.action)) continue;

                float dist = Vector3.Distance(transform.position, item.transform.position);
                if (dist > 22f && item.transform != objTarget) continue;
                Vector3 sp = cam.WorldToScreenPoint(item.transform.position + Vector3.up * 1.45f);
                if (sp.z <= 0f) continue;

                float vx = sp.x / scale;
                float vy = (Screen.height - sp.y) / scale;
                bool isMain = item.transform == objTarget;
                var markerStyle = new GUIStyle(GUI.skin.label)
                {
                    font = CryptText.ChineseFont,
                    fontSize = isMain ? 26 : 18,
                    alignment = TextAnchor.MiddleCenter
                };
                GUI.color = isMain ? new Color(1f, .86f, .42f, .95f) : new Color(.85f, .82f, .72f, .70f);
                GUI.Label(new Rect(vx - 30f, vy - 20f, 60f, 40f), isMain ? "◆" : "◇", markerStyle);
                if (isMain)
                {
                    markerStyle.fontSize = 16;
                    GUI.Label(new Rect(vx - 110f, vy - 44f, 220f, 24f),
                        CryptText.T(item.evidenceText), markerStyle);
                }
            }

            var driver = GetComponent<CryptCombatDriver>();
            if (driver)
            {
                var nearby = driver.NearestInteraction();
                if (nearby)
                {
                    var d = nearby.GetComponent<DemoInteractable>();
                    if (d)
                        StoryUi.InteractionPrompt(cam, d.transform.position + Vector3.up * (nearby.action == "fragment" ? .38f : .85f),
                            "[ E ]  " + (nearby.action == "fragment" ? CourtyardText.Get("Take cure fragment", "拾取解药碎片") :
                                CryptText.T(d.evidenceText)), 320f, CryptText.ChineseFont);
                }
                else if ((driver.EssenceNearby || Action == "Essence") && essencePoint && !progress.essenceConsumed && !progress.essenceExpired)
                {
                    GothicHoldPromptUi.Draw(cam, essencePoint.position, CourtyardText.Get("Absorb guardian essence","吸收守卫精华"),
                        driver.AbsorbHoldProgress, Action == "Essence", ActionProgress, CryptText.ChineseFont);
                }
            }

            GUI.color = prevColor;
            GUI.depth = prevDepth;
            GUI.matrix = prevMatrix;
        }
        void EndPlaytest()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        void DrawPreparation(float vh)
        {
            StoryUi.Fill(new Rect(0, 0, 2048f, vh), new Color(.01f, .008f, .006f, .72f));
            var rect = new Rect(494f, vh * .16f, 1060f, 640f);
            StoryUi.Panel(rect);
            StoryUi.GoldLine(new Rect(rect.x + 48f, rect.y + 92f, 220f, 2f));
            var pTitle = StoryUi.Text(28, false, true); pTitle.font = CryptText.ChineseFont;
            var pBody = StoryUi.Text(22); pBody.font = CryptText.ChineseFont;
            var pSmall = StoryUi.Text(18); pSmall.font = CryptText.ChineseFont;
            GUI.Label(new Rect(rect.x + 48f, rect.y + 36f, rect.width - 96f, 46f), CryptText.T("PREPARATION / CONTROLS"), pTitle);
            GUI.Label(new Rect(rect.x + 48f, rect.y + 114f, rect.width - 96f, 92f), CryptText.T(PreparationGuidance), pBody);
            GUI.Label(new Rect(rect.x + 48f, rect.y + 216f, rect.width - 96f, 118f), CryptText.T(FullControls), pSmall);

            float by = rect.y + 360f;
            if (!progress.InCombat && progress.infected)
            {
                if (StoryUi.Choice(new Rect(rect.x + 48f, by, rect.width - 96f, 52f),
                    CryptText.T(progress.burstEquipped ? "Blood Burst equipped — click to unequip" : "Equip Blood Burst"),
                    !progress.burstEquipped, font: CryptText.ChineseFont))
                {
                    progress.burstEquipped = !progress.burstEquipped;
                    var u = UnifiedGameState.LoadCurrent();
                    if (progress.burstEquipped) u.bloodBurstUnlocked = true;
                    u.slotAIsBlood = progress.burstEquipped;
                    UnifiedGameState.SaveCurrent();
                    Save();
                }
                by += 64f;
            }
            if (!progress.InCombat && progress.infected && !progress.cleared && InBattlePreparationArea)
            {
                if (StoryUi.Choice(new Rect(rect.x + 48f, by, rect.width - 96f, 52f),
                    CryptText.T("Begin ritual fight"), true, font: CryptText.ChineseFont))
                    BeginBattle();
                by += 64f;
            }
            if (StoryUi.Choice(new Rect(rect.x + 48f, rect.yMax - 82f, rect.width - 96f, 52f),
                CryptText.T("Return to the crypt"), false, font: CryptText.ChineseFont))
                SetMenu(false);
        }
        void Panel(Rect rect) { GUI.color=new Color(.025f,.03f,.04f,.94f);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white; }
        void Bar(Rect rect,float amount,Color color){var tint=GUI.color;GUI.color=new Color(.12f,.12f,.14f,tint.a);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=new Color(color.r,color.g,color.b,color.a*tint.a);GUI.DrawTexture(new Rect(rect.x,rect.y,rect.width*Mathf.Clamp01(amount),rect.height),Texture2D.whiteTexture);GUI.color=tint;}
    }
}
