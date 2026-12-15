using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector : MonoBehaviour
{
    public enum ChapterStage { Preparation, FinalDialogue, BossFight, Ending, Defeated }

    public ChapterStage stage = ChapterStage.Preparation;
    public ThroneRoomPlayer player;
    public ThroneRoomBoss boss;
    public Transform preparationAltar;
    public ThroneRoomEntryGate entryGate;

    [Header("Standalone route setup")]
    [Range(0, 3)] public int fragmentsCollected = 3;
    [Range(0f, 100f)] public float startingCorruption = 22f;
    [Range(0f, 100f)] public float fallenThreshold = 80f;
    public bool preBossPermanentFallen;

    public bool FinalArenaLocked { get; private set; }
    public bool AcceptedPower { get; private set; }
    public bool StanceChosen { get; private set; }
    public bool IsEnding => stage == ChapterStage.Ending;
    public float EffectiveCorruption => Mathf.Clamp(startingCorruption + pendingCorruption, 0f, 100f);
    public bool TemporaryFallen => !FallenBeforeDialogue && stage == ChapterStage.BossFight && EffectiveCorruption >= fallenThreshold;
    public bool IsFallen => FallenBeforeDialogue || TemporaryFallen;
    public int AltarVow { get; private set; }
    bool temporaryFallenAnnounced;

    int startingPotions = 2;
    float pendingCorruption;
    float messageTimer;
    bool lockConfirmationOpen;
    bool returningToCombat;
    float duelFade;
    int interactionOpenedFrame=-1,lastAdvanceFrame=-1;
    ThroneRoomCamera chapterCamera;
    bool NeedsMistLoadout => CourtyardSave.HasSelectedRun && !FinalArenaLocked && !IsFallen &&
        !UnifiedGameState.LoadCurrent().ActiveSlotBIsBlood();
    public bool IsAltarInteraction => lockConfirmationOpen || stage==ChapterStage.FinalDialogue || returningToCombat;
    public bool InteractionLocksPlayer => stage == ChapterStage.Defeated
        || IsEnding || IsOpeningDialogue || IsAltarInteraction || IsAwakeningCinematic || FieldNotesJournal.BlocksInput || DemoPauseMenu.BlocksInput || SkillLoadoutOverlay.BlocksInput
        || CinematicChapterReveal.BlocksInput || Time.frameCount == interactionOpenedFrame || (chapterCamera != null && chapterCamera.IsTransitioning);
    int loreCluesRead;
    string message = "The mentor waits beneath the throne.";
    string endingTitle = "";

    void Start()
    {
        if (!GetComponent<DemoPauseMenu>()) gameObject.AddComponent<DemoPauseMenu>();
        if (player == null) player = FindObjectOfType<ThroneRoomPlayer>();
        if (boss == null) boss = FindObjectOfType<ThroneRoomBoss>();
        if (player != null) player.director = this;
        if (boss != null)
        {
            boss.director = this;
            boss.player = player;
            boss.enabled = true;
        }
        if(preparationAltar!=null && preparationAltar.GetComponent<ThroneRoomAltarGlow>()==null)
            preparationAltar.gameObject.AddComponent<ThroneRoomAltarGlow>();
        chapterCamera=Camera.main!=null?Camera.main.GetComponent<ThroneRoomCamera>():null;
        duelKey = CreateDuelLight("Arena Key Light", new Vector3(-3.8f, 4.6f, -3.3f),
            new Vector3(0f, 1.2f, 1.8f), new Color(1f, 0.76f, 0.56f), 86f);
        duelRim = CreateDuelLight("Arena Rim Light", new Vector3(4.9f, 3.5f, 4.2f),
            new Vector3(0f, 1.35f, -1f), new Color(0.52f, 0.71f, 1f), 96f);
        atmosphere = ThroneRoomAtmosphere.Create(transform);
        if (CourtyardSave.HasSelectedRun)
        {
            var run = CourtyardSave.Read();
            var unified = UnifiedGameState.LoadCurrent();
            if (run.ritualFragment) unified.fragmentCrypt = true;
            fragmentsCollected = unified.FragmentCount;
            var notes = FieldNotesJournal.Ensure();
            notes.Record("room08.arrival");
            foreach (var marker in FindObjectsOfType<ThroneRoomLoreMarker>())
                if (notes.Has("room08.lore." + marker.markerId)) { marker.MarkRead(); loreCluesRead++; }
            fallenThreshold = HunterRules.FallenThreshold;
            AltarVow = unified.chapelAltarVow;
            startingPotions = Mathf.Clamp(unified.potions, 0, HunterRules.MaxPotions);
            if (run.arrival != null && run.resumeChapter == 8)
            {
                startingCorruption = run.arrival.committedC;
                preBossPermanentFallen = run.arrival.permanentFallen;
                startingPotions = Mathf.Clamp(run.arrival.potions, 0, HunterRules.MaxPotions);
                if (run.arrival.altarVow != 0) AltarVow = run.arrival.altarVow;
                if (player)
                {
                    player.ApplyFormStats(AltarVow, false, preBossPermanentFallen);
                    player.potions = startingPotions;
                    player.RestoreArrival(run.arrival.hp, run.arrival.bp);
                }
            }
            else if (player)
            {
                player.ApplyFormStats(AltarVow, false, preBossPermanentFallen);
                player.potions = startingPotions;
            }
        }
        else if (player)
        {
            player.ApplyFormStats(AltarVow, false, preBossPermanentFallen);
            player.potions = startingPotions;
        }
        if (preBossPermanentFallen || startingCorruption >= fallenThreshold)
        {
            preBossPermanentFallen = true;
            startingCorruption = 100f;
        }
        if (RestoreLockedFinale()) return;
        if (entryGate != null) entryGate.SetClosed(false, immediate: true);
        if (stage == ChapterStage.Preparation) BeginPreparation();
    }

    float retryAvailableAt;
    Light duelKey, duelRim;
    ThroneRoomAtmosphere atmosphere;
    float duelLightBlend;

    Light CreateDuelLight(string name, Vector3 position, Vector3 target, Color color, float angle)
    {
        var lamp = new GameObject(name).AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        lamp.type = LightType.Spot;
        lamp.range = 16f;
        lamp.spotAngle = angle;
        lamp.color = color;
        lamp.intensity = 0f;
        lamp.enabled = false;
        return lamp;
    }

    void UpdateDuelLighting()
    {
        float target = stage == ChapterStage.BossFight || stage == ChapterStage.Defeated ? 1f : 0f;
        duelLightBlend = Mathf.MoveTowards(duelLightBlend, target, Time.unscaledDeltaTime * 1.8f);
        duelKey.intensity = 1.75f * duelLightBlend;
        duelRim.intensity = 2.1f * duelLightBlend;
        duelKey.enabled = duelRim.enabled = duelLightBlend > 0f;
    }

    void Update()
    {
        if (openingDialoguePending && stage != ChapterStage.Preparation) EndOpeningDialogue();
        UpdateDuelLighting();
        if (atmosphere != null)
            atmosphere.UpdatePhase(stage == ChapterStage.BossFight || stage == ChapterStage.Defeated,
                boss != null && boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening
                    && (!IsAwakeningCinematic || awakening.HasErupted));
        if (stage == ChapterStage.Ending)
        {
            if (endingCinematicQueued) StartEndingCinematic();
            return;
        }
        if (stage == ChapterStage.Defeated)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) RetryDuel();
            return;
        }
        if (FieldNotesJournal.BlocksInput || DemoPauseMenu.BlocksInput || SkillLoadoutOverlay.BlocksInput) return;
        messageTimer -= Time.deltaTime;

        if(returningToCombat || Time.frameCount==interactionOpenedFrame)return;
        if(chapterCamera!=null && chapterCamera.IsTransitioning)return;
        if (IsOpeningDialogue || stage == ChapterStage.FinalDialogue)
        {
            UpdateMentorDialogue();
            return;
        }
        if(stage==ChapterStage.Preparation)
        {
            if (!lockConfirmationOpen && !FinalArenaLocked && Input.GetKeyDown(KeyCode.L))
            {
                OpenFieldLoadout();
                return;
            }
            if (!lockConfirmationOpen && !FinalArenaLocked && Input.GetKeyDown(KeyCode.Alpha3))
            {
                var unified = UnifiedGameState.LoadCurrent();
                unified.infected = true;
                unified.committedC = Mathf.RoundToInt(startingCorruption);
                unified.permanentFallen = preBossPermanentFallen;
                if (unified.TryUsePurificationRelic(false, out int reduced, out string en, out string zh))
                {
                    UnifiedGameState.SaveCurrent();
                    SavePreparation();
                    ShowMessage(unified.AshReceipt(reduced));
                }
                else ShowMessage(CourtyardText.Get(en, zh));
                return;
            }
            if (!lockConfirmationOpen && !FinalArenaLocked && entryGate != null && player != null)
            {
                entryGate.OpenOnApproach(player.transform.position);
                if (CanReturnToChapel && Input.GetKeyDown(KeyCode.E)) { TryReturnToChapel(); return; }
            }
            if(lockConfirmationOpen && Input.GetKeyDown(KeyCode.Escape))CancelAltarInspection();
            else if(lockConfirmationOpen && Input.GetKeyDown(KeyCode.E))TryBeginFinale(player);
        }
    }

    internal void OpenFieldLoadout()
    {
        if (stage != ChapterStage.Preparation || FinalArenaLocked || InteractionLocksPlayer) return;
        var unified = UnifiedGameState.LoadCurrent();
        unified.infected = true;
        unified.holyWaterUnlocked = true;
        unified.silverDashUnlocked = true;
        unified.bloodBurstUnlocked = true;
        unified.bloodMistUnlocked = true;
        unified.committedC = Mathf.RoundToInt(startingCorruption);
        unified.permanentFallen = preBossPermanentFallen;
        if (player) unified.potions = player.potions;
        UnifiedGameState.SaveCurrent();
        SkillLoadoutOverlay.Ensure().Open(false, SavePreparation);
    }

    // Until the altar is sealed, Continue restores the arrival snapshot, not a duel checkpoint.
    internal void SavePreparation()
    {
        if (FinalArenaLocked) return;
        var bag = UnifiedGameState.LoadCurrent();
        startingCorruption = bag.committedC;
        if (!CourtyardSave.HasSelectedRun) return;
        var run = CourtyardSave.Read();
        if (run.resumeChapter != 8 || run.arrival == null) return;
        run.arrival.committedC = bag.committedC;
        run.arrival.purificationRelics = bag.purificationRelics;
        run.arrival.slotAIsBlood = bag.slotAIsBlood;
        run.arrival.slotBIsBlood = bag.slotBIsBlood;
        run.fieldNotes = FieldNotesJournal.Ensure().ExportRecords();
        run.Write();
    }

    bool CanReturnToChapel => CourtyardSave.HasSelectedRun && stage == ChapterStage.Preparation &&
        !FinalArenaLocked && !IsOpeningDialogue && !lockConfirmationOpen && entryGate && player &&
        entryGate.InReturnRange(player.transform.position);

    void TryReturnToChapel()
    {
        var unified = UnifiedGameState.LoadCurrent();
        DemoChapterRun.Travel(6, new DemoChapterHandoff
        {
            hp = player.health, bp = player.blood, committedC = Mathf.RoundToInt(startingCorruption),
            potions = player.potions, purificationRelics = unified.purificationRelics,
            altarVow = AltarVow, infected = true, permanentFallen = preBossPermanentFallen,
            burstEquipped = true, mistUnlocked = true,
            slotAIsBlood = unified.slotAIsBlood, slotBIsBlood = unified.slotBIsBlood
        });
    }

    public void CancelAltarInspection()
    {
        if(stage!=ChapterStage.Preparation||!lockConfirmationOpen)return;
        lockConfirmationOpen=false;
        finaleSaveError = null;
        if(chapterCamera!=null)chapterCamera.ExitAltarView();
        ShowMessage("The return route remains open. You can still prepare.");
    }

    System.Collections.IEnumerator ReturnToCombat(bool showPact = false)
    {
        returningToCombat=true;
        yield return FadeDuel(duelFade, 1f, 0.35f);
        stage = ChapterStage.BossFight;
        boss.GetComponent<ThroneRoomPresentation>().StandInArena();
        player.FaceMentor(boss.transform);
        if (showPact)
        {
            player.GetComponent<ThroneRoomPresentation>().BeginBloodPactTransfer();
            if (chapterCamera != null) chapterCamera.ShowBloodPact();
            yield return null;
            yield return FadeDuel(1f, 0f, 0.28f);
            yield return new WaitForSecondsRealtime(2.02f);
            yield return FadeDuel(0f, 1f, 0.23f);
        }
        if (chapterCamera != null) chapterCamera.ShowStandoff(boss.transform);
        yield return null;
        yield return FadeDuel(1f, 0f, 0.55f);
        yield return new WaitForSecondsRealtime(1.2f);
        if (chapterCamera != null)
        {
            chapterCamera.EndStandoff();
            while (chapterCamera.IsTransitioning) yield return null;
        }
        returningToCombat = false;
        if (player.blood < ThroneRoomPlayer.BloodDashCost)
            player.GainBlood(ThroneRoomPlayer.BloodDashCost - player.blood);
        if(boss!=null)boss.BeginCombat();
        ShowDuelOpening();
    }

    void ShowDuelOpening()
    {
        var line = AcceptedPower
            ? FallenBeforeDialogue
                ? ("You know what the blood can take. Now see what it can give.", "Duel/AcceptFallen")
                : ("You understand now. Let me show you what our strength can do.", "Duel/Accept")
            : FallenBeforeDialogue
                ? ("Still holding to that vow? You know what the blood has taken.", "Duel/RefuseFallen")
                : ("Then prove your old vows can survive this power.", "Duel/Refuse");
        ShowSpokenMessage(line.Item1, Elias, line.Item2);
    }

    System.Collections.IEnumerator FadeDuel(float from, float to, float duration)
    {
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < duration)
        {
            duelFade = Mathf.SmoothStep(from, to, (Time.unscaledTime - start) / duration);
            yield return null;
        }
        duelFade = to;
    }

    public void TryBeginFinale(ThroneRoomPlayer caller)
    {
        if (caller == null || stage != ChapterStage.Preparation || IsOpeningDialogue || returningToCombat
            || CinematicChapterReveal.BlocksInput || Time.frameCount == interactionOpenedFrame || Time.frameCount == lastAdvanceFrame) return;
        if(chapterCamera!=null && chapterCamera.IsTransitioning)return;
        lastAdvanceFrame=Time.frameCount;

        if (preparationAltar == null || Vector3.Distance(caller.transform.position, preparationAltar.position) > 3.4f)
        {
            ShowMessage("Move close to the preparation altar to inspect it.");
            return;
        }

        if (NeedsMistLoadout)
        {
            ShowMessage(CourtyardText.Get("Use L to equip Blood Mist Dash in slot C before sealing the arena.",
                "按 L 打开装配，将 C 槽换为血雾冲刺，才能在决战中击破血锁。"));
            return;
        }
        if (!lockConfirmationOpen)
        {
            StopChapterVoice();
            lockConfirmationOpen = true;
            interactionOpenedFrame=Time.frameCount;
            caller.SuspendForAltar();
            if(chapterCamera!=null)chapterCamera.EnterAltarView(preparationAltar);
            return;
        }

        if (!SaveFinale(CaptureFinale(FinaleStance.Undecided))) return;
        FinalArenaLocked = true;
        if (entryGate != null) entryGate.SetClosed(true);
        lockConfirmationOpen = false;
        stage = ChapterStage.FinalDialogue;
        dialogueLine = 0;
        interactionOpenedFrame = Time.frameCount;
        FrameFinalDialogue();
    }

    public bool TryInspectNearbyLore(ThroneRoomPlayer caller)
    {
        if (stage != ChapterStage.Preparation || caller == null || InteractionLocksPlayer) return false;
        ThroneRoomLoreMarker nearest = null;
        float nearestDistance = float.MaxValue;
        ThroneRoomLoreMarker[] markers = FindObjectsOfType<ThroneRoomLoreMarker>();
        foreach (ThroneRoomLoreMarker marker in markers)
        {
            if (marker == null || !marker.CanReadFrom(caller.transform)) continue;
            float distance = Vector3.Distance(caller.transform.position, marker.transform.position);
            if (distance < nearestDistance)
            {
                nearest = marker;
                nearestDistance = distance;
            }
        }
        if (nearest == null) return false;

        if (!nearest.HasBeenRead)
        {
            nearest.MarkRead();
            FieldNotesJournal.Ensure().Record("room08.lore." + nearest.markerId);
            loreCluesRead++;
            ShowSpokenMessage(nearest.text, nearest.title, "Lore/" + nearest.markerId);
        }
        else
        {
            ShowMessage("You have already studied: " + nearest.title + ".");
        }
        return true;
    }

    public void AddPendingCorruption(float amount)
    {
        if (FallenBeforeDialogue || TemporaryFallen) return;
        pendingCorruption = Mathf.Clamp(pendingCorruption + amount, 0f, 100f - startingCorruption);
        if (EffectiveCorruption >= fallenThreshold && !temporaryFallenAnnounced)
        {
            temporaryFallenAnnounced = true;
            if (player != null) player.ApplyFormStats(AltarVow, true, false);
            ShowMessage(CourtyardText.Get(
                "Temporary Fallen — Blood form active, potions disabled, Max BP +" + HunterRules.TemporaryFallenMaxBPBonus + ".",
                "临时堕落触发——血形态激活、禁用药剂、血能上限 +" + HunterRules.TemporaryFallenMaxBPBonus + "。"));
        }
    }

    public void ShowMessage(string text, string speaker = null)
    {
        message = text;
        messageSpeaker = speaker;
        messageTimer = Mathf.Clamp(1.2f + text.Length / 19f, 4.5f, 12f);
    }

    public void HandlePlayerDefeated(ThroneRoomPlayer defeatedPlayer)
    {
        if (stage != ChapterStage.BossFight || defeatedPlayer != player) return;
        StopChapterVoice();
        stage = ChapterStage.Defeated;
        retryAvailableAt = Time.unscaledTime + 0.7f;
        pendingCorruption = 0f;
        temporaryFallenAnnounced = false;
        if (player != null) player.ApplyFormStats(AltarVow, false, preBossPermanentFallen);
        defeatedPlayer.StopAllCoroutines();
        if (boss != null) boss.EndCombatOnDefeat();
        foreach (var bolt in FindObjectsOfType<ThroneRoomSilverBolt>()) Destroy(bolt.gameObject);
    }

    void RetryDuel()
    {
        if (stage != ChapterStage.Defeated || Time.unscaledTime < retryAvailableAt) return;
        player.ResetForRetry();
        boss.ResetForRetry();
        player.FaceMentor(boss.transform);
        stage = ChapterStage.BossFight;
        ShowDuelOpening();
    }

    internal static FinaleEnding DecideEnding(bool fallenAtAltar, bool accepted, bool fallenAtVictory, int fragments)
    {
        if (fallenAtAltar) return FinaleEnding.TooLate;
        if (accepted) return FinaleEnding.Inheritance;
        return !fallenAtVictory && fragments == 3 ? FinaleEnding.Humanity : FinaleEnding.TooLate;
    }

    public void ResolveVictory()
    {
        if (stage != ChapterStage.BossFight || !StanceChosen || boss == null || boss.IsAlive) return;
        StopChapterVoice();
        bool fallenAfterCommit = FallenBeforeDialogue || EffectiveCorruption >= fallenThreshold;
        FinaleEnding ending = DecideEnding(FallenBeforeDialogue, AcceptedPower, fallenAfterCommit, fragmentsCollected);
        pendingVictory = CaptureFinale(AcceptedPower ? FinaleStance.Accept : FinaleStance.Reject, ending, fallenAfterCommit);
        stage = ChapterStage.Ending;
        player.StopAllCoroutines();
        foreach (var bolt in FindObjectsOfType<ThroneRoomSilverBolt>()) Destroy(bolt.gameObject);
        SaveVictory();
    }

    bool showControls;

    void OnGUI()
    {
        if (FieldNotesJournal.IsOpen || FieldNotesJournal.IsClosing || DemoPauseMenu.IsOpen) return;
        if (IsAwakeningCinematic)
        {
            DrawAwakeningCinematic();
            return;
        }
        if (returningToCombat || arrivalSequence != null)
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            Fill(screen, new Color(0f, 0f, 0f, duelFade));
            return;
        }
        if (IsOpeningDialogue || stage == ChapterStage.FinalDialogue)
        {
            DrawMentorDialogue();
            return;
        }
        if (lockConfirmationOpen)
        {
            DrawAltarConfirmation();
            return;
        }
        if (stage == ChapterStage.Ending)
        {
            DrawFinaleEnding();
            return;
        }
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.H) showControls = !showControls;
        Matrix4x4 oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = Screen.width / scale, height = Screen.height / scale;
        bool duel = stage == ChapterStage.BossFight && boss != null;
        GUIStyle small = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = new Color(0.78f, 0.8f, 0.83f) } };
        if (stage == ChapterStage.Defeated)
        {
            Panel(new Rect(0, 0, width, height), 0.72f);
            GUI.matrix = oldMatrix;
            bool lostInBloodPhase = boss != null && boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening;
            Rect actions = lostInBloodPhase
                ? DrawCaption("Defeated", "Dash across the red line with C, then close in and left-click to attack.", Screen.height * 0.26f, 1)
                : DrawCaption(null, "Defeated", Screen.height * 0.38f, 1);
            GUI.enabled = Time.unscaledTime >= retryAvailableAt;
            float buttonWidth = Mathf.Min(actions.width, CaptionButtonWidth);
            if (DrawCaptionButton(new Rect(actions.center.x - buttonWidth * 0.5f, actions.y, buttonWidth, CaptionButtonHeight),
                "Enter  ·  Retry duel")) RetryDuel();
            GUI.enabled = true;
            return;
        }
        if (duel) DrawDuelHud(width, height, scale);
        if (showControls && !InteractionLocksPlayer)
        {
            Panel(new Rect(24, height - 246, 560, 169), 0.88f);
            GUI.Label(new Rect(42, height - 234, 525, 145), FinaleText.T("WASD Move · Shift Sprint · Mouse Look · Tab Toggle mouse capture\nLMB Attack · RMB Deflect / Hold Guard · Space Roll · MMB Target lock\nF Sword · R Sword Combo · K Silver Bolt · X Leap · T Torch (preparation)\nQ Blood Burst · C Mist Dash · E Interact · J Journal · Esc Pause"), new GUIStyle(small) { font = FinaleText.ChineseFont });
        }
        GUI.matrix = oldMatrix;
        if (player != null && stage != ChapterStage.Defeated)
            DrawUnifiedFinaleChrome(duel);
        if (duel && !InteractionLocksPlayer) DrawCombatPrompts(scale);
        else if (stage == ChapterStage.Preparation && player != null && preparationAltar != null
            && Vector3.Distance(player.transform.position, preparationAltar.position) < 3.4f)
            DrawAltarHint();
        else if (stage == ChapterStage.Preparation && CanReturnToChapel)
            DrawPrompt("E  —  Return to the chapel", Screen.width * 0.5f, Screen.height * 0.72f, Ivory);

        DrawChapterMessage(duel, scale);
    }

    void DrawUnifiedFinaleChrome(bool duel)
    {
        float yaw = chapterCamera ? chapterCamera.transform.eulerAngles.y
            : (Camera.main ? Camera.main.transform.eulerAngles.y : player.transform.eulerAngles.y);
        int effC = Mathf.CeilToInt(EffectiveCorruption);
        int fallenThr = Mathf.RoundToInt(fallenThreshold);
        var meters = new[]
        {
            new ChapterHudRenderer.ResourceMeter
            {
                Label = CourtyardText.Get($"Stamina {Mathf.CeilToInt(player.StaminaFraction * 100f)}/100", $"体力 {Mathf.CeilToInt(player.StaminaFraction * 100f)}/100"),
                Fraction = player.StaminaFraction,
                Fill = new Color(.70f, .60f, .27f),
                Track = new Color(.12f, .10f, .07f, .85f)
            },
            new ChapterHudRenderer.ResourceMeter
            {
                Label = CourtyardText.Get($"BP {player.blood}/{player.maxBlood}", $"血能 {player.blood}/{player.maxBlood}"),
                Fraction = player.blood / (float)Mathf.Max(1, player.maxBlood),
                Fill = new Color(.35f, .52f, .80f),
                Track = new Color(.08f, .11f, .18f, .85f)
            },
            new ChapterHudRenderer.ResourceMeter
            {
                Label = CourtyardText.Get($"C {effC}/{fallenThr}", $"腐化 {effC}/{fallenThr}"),
                Fraction = effC / (float)Mathf.Max(1, fallenThr),
                Fill = effC >= fallenThr ? new Color(.84f, .24f, .28f) : new Color(.64f, .36f, .78f),
                Track = new Color(.14f, .08f, .16f, .85f)
            }
        };
        bool mist = player.SlotBUsesBlood;
        bool burst = player.SlotAUsesBlood;
        int dashCost = mist ? HunterRules.BloodMistCost : 0;
        int attackCost = burst ? HunterRules.BloodBurstCost : 0;
        string ResourceHint(int cost) => !duel ? CourtyardText.Get("In combat", "战斗中使用")
            : player.blood < cost ? CourtyardText.Get($"Need {cost} BP", $"需 {cost} 血能")
            : cost == 0 ? CourtyardText.Get("Ready", "就绪")
            : CourtyardText.Get($"Ready · {cost} BP", $"就绪 · {cost} 血能");
        var skills = new[]
        {
            new ChapterHudRenderer.SkillCard
            {
                Label = mist ? CourtyardText.Get("C · Mist Dash", "C · 血雾冲刺") : CourtyardText.Get("C · Silver Dash", "C · 银光冲刺"),
                Cooldown = player.SlotBCooldown,
                MaxCooldown = mist ? HunterRules.BloodMistCooldown : HunterRules.SilverDashCooldown,
                ReadyText = ResourceHint(dashCost),
                Available = duel && player.blood >= dashCost
            },
            new ChapterHudRenderer.SkillCard
            {
                Label = burst ? CourtyardText.Get("Q · Blood Burst", "Q · 血爆") : CourtyardText.Get("Q · Holy Water", "Q · 圣水"),
                Cooldown = player.SlotACooldown,
                MaxCooldown = burst ? HunterRules.BloodBurstCooldown : HunterRules.HolyWaterCooldown,
                ReadyText = ResourceHint(attackCost),
                Available = duel && player.blood >= attackCost
            },
            new ChapterHudRenderer.SkillCard
            {
                Label = CourtyardText.Get("K · Silver Bolt", "K · 银弩箭"),
                Cooldown = player.RangedCooldownRemaining,
                MaxCooldown = 0.82f,
                ReadyText = CourtyardText.Get("Ready", "就绪"),
                Available = player.RangedCooldownRemaining <= 0.05f
            },
            new ChapterHudRenderer.SkillCard
            {
                Label = CourtyardText.Get("R · Sword Combo", "R · 剑术连招"),
                Cooldown = player.ComboCooldownRemaining,
                MaxCooldown = ThroneRoomPlayer.ComboCooldown,
                ReadyText = CourtyardText.Get("36 stamina", "36 体力"),
                Available = duel && player.ComboAvailable
            }
        };
        string objective = duel
            ? (boss != null && boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening
                ? CourtyardText.Get("Blood Awakening — Dash across red lines [C], deflect [RMB], defeat Elias Voss", "血源觉醒 — 以 [C] 冲破红线，[右键] 弹反并击败 Elias Voss")
                : CourtyardText.Get("Confront Elias Voss — Deflect strikes [RMB] and counter [LMB]", "与 Elias Voss 决战 — 按 [右键] 弹反斩击，趁机用 [左键] 反击"))
            : NeedsMistLoadout
                ? CourtyardText.Get("Equip Blood Mist Dash [L] before approaching the altar", "按 [L] 装配血雾冲刺，再前往祭坛")
                : CourtyardText.Get($"Final preparation (Cure fragments {fragmentsCollected}/3) — Approach altar [E]", $"解药碎片 {fragmentsCollected}/3   ·   [E] 查看祭坛，或从入口返回礼拜堂");
        string controlHint = CourtyardText.Get(
            "WASD Move  ·  LMB Attack  ·  RMB Deflect / Hold to Guard  ·  Space Roll  ·  E Interact  ·  H Controls  ·  J Journal",
            "WASD 移动  ·  左键 攻击  ·  右键 弹反 / 长按格挡  ·  空格 翻滚  ·  E 交互  ·  H 操作说明  ·  J 调查日志");
        ChapterHudRenderer.DrawChrome(
            player.health, player.maxHealth,
            objective,
            controlHint,
            yaw,
            meters,
            skills,
            null,
            showJournal: true,
            hideCompass: duel);
    }

    void ChooseStance(bool accepted)
    {
        if (StanceChosen || !IsAwaitingStance || CinematicChapterReveal.BlocksInput || Time.frameCount == interactionOpenedFrame) return;
        if (!SaveFinale(CaptureFinale(accepted ? FinaleStance.Accept : FinaleStance.Reject))) return;
        StopChapterVoice();
        AcceptedPower = accepted;
        StanceChosen = true;
        StartCoroutine(ReturnToCombat(accepted));
    }

    static void Panel(Rect rect, float alpha)
    {
        Color previous = GUI.color;
        GUI.color = new Color(0.035f, 0.039f, 0.047f, alpha);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    static void CompactMeter(Rect rect, float value, float maximum, Color fill)
    {
        Panel(rect, 0.9f);
        Color previous = GUI.color;
        GUI.color = fill;
        GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * Mathf.Clamp01(value / Mathf.Max(1f, maximum)), rect.height - 2), Texture2D.whiteTexture);
        GUI.color = previous;
    }

}
}
