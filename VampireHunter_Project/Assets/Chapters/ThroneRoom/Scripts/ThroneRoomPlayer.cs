using UnityEngine;
using VampireCombatTest;

namespace VampireHunter.Finale
{

[RequireComponent(typeof(CharacterController))]
public class ThroneRoomPlayer : MonoBehaviour
{
    public float moveSpeed = 4.4f;
    public float dodgeSpeed = 8.5f;
    public float dodgeDuration = 0.28f;
    public float bloodDashDistance = 7.5f;
    public float attackRange = 1.9f;
    public float attackDamage = 16f;
    public int maxHealth = HunterRules.BaseMaxHP;
    public int maxBlood = HunterRules.BaseMaxBP;
    public int health = HunterRules.BaseMaxHP;
    public int blood = 40;
    public int potions = 2;
    int altarVow;
    float bloodMistCooldown;
    float regenCooldown;
    float holyWaterCooldown;
    float silverDashCooldown;
    enum HealChannel { None, Potion, Regen }
    HealChannel activeChannel;
    float channelEndAt;
    bool burstWindingUp;
    bool mistDashing;

    public ThroneRoomDirector director;
    public ThroneRoomBoss boss;
    public Transform cameraTransform;

    CharacterController controller;
    ThroneRoomPresentation presentationPose;
    public const float ComboCooldown = 5f;
    const float ComboStaminaCost = 36f;
    const int ComboStrikes = 3;
    float comboReadyAt;
    int comboSequence = -1;
    bool ComboInProgress => comboSequence >= 0 && comboSequence == attackSequence;
    float stamina = 100f;
    float staminaSpentAt = -10f;
    bool swordDrawn = true;
    bool guardHeld;
    bool guardExhausted;
    float attackCooldown;
    float rangedCooldown;
    int attackSequence;
    int lastMeleeSequence = -1, bufferedSequence = -1;
    float parryUntil = -1f, nextParry;
    float dodgeTimer;
    float dodgeCooldown;
    Vector3 dodgeDirection;
    Vector3 hitRecoilDirection;
    float hitRecoilStarted = -10f;
    float hitRecoilDistance;
    float invulnerableTimer;
    float bloodBurstCooldown;
    float counterEffectsUntil;
    int counterEffectsLeft;
    Vector3 previousManual, manualVelocity;
    Vector3 facing = Vector3.forward;
    const float DeflectArc = 75f;
    const float MeleeArc = 80f;
    Quaternion actionTurnStart, actionTurnTarget;
    float actionTurnStarted, actionTurnDuration;
    bool actionTurnUsesRealTime;
    int turningSequence = -1;
    public float ComboCooldownRemaining => Mathf.Max(0f, comboReadyAt - Time.time);
    public float StaminaFraction => stamina / 100f;
    public bool ComboAvailable => swordDrawn && stamina >= ComboStaminaCost && ComboCooldownRemaining <= 0f;

    public bool IsInvulnerable => invulnerableTimer > 0f;
    public Vector3 Facing => facing;
    public bool IsDodging => dodgeTimer>0;
    public float BloodBurstCooldownRemaining => Mathf.Max(0f, bloodBurstCooldown);
    public float BloodMistCooldownRemaining => Mathf.Max(0f, bloodMistCooldown);
    public float RegenCooldownRemaining => Mathf.Max(0f, regenCooldown);
    public bool IsChannelingHeal => activeChannel != HealChannel.None;
    public float RangedCooldownRemaining => Mathf.Max(0f, rangedCooldown);
    ThroneRoomCamera duelCamera;

    public void ApplyFormStats(int vow, bool temporaryFallen, bool permanentFallen)
    {
        altarVow = vow;
        maxHealth = HunterRules.ComputeMaxHP(vow, permanentFallen);
        maxBlood = HunterRules.ComputeMaxBP(vow, temporaryFallen, permanentFallen);
        health = Mathf.Clamp(health, 0, maxHealth);
        // F33: Clamp excess BP when exiting Temporary Fallen.
        blood = Mathf.Clamp(blood, 0, maxBlood);
    }

    float DamageMultiplier => HunterRules.ComputeDamageMultiplier(
        altarVow,
        director != null && director.IsFallen,
        director != null && director.preBossPermanentFallen);

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        presentationPose=GetComponent<ThroneRoomPresentation>();
    }

    bool arrivalRestored;
    internal void RestoreArrival(int hp, int bp)
    {
        health = Mathf.Clamp(hp, 1, maxHealth);
        blood = Mathf.Clamp(bp, 0, maxBlood);
        arrivalRestored = true;
    }

    void Start()
    {
        if (director == null) director = FindObjectOfType<ThroneRoomDirector>();
        if (boss == null) boss = FindObjectOfType<ThroneRoomBoss>();
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if(cameraTransform!=null)duelCamera=cameraTransform.GetComponent<ThroneRoomCamera>();
        if (!arrivalRestored) health = maxHealth;

        AttachHeldTorchToHand();
    }

    void AttachHeldTorchToHand()
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        Transform torch = null;
        foreach (Transform child in children)
        {
            if (child.name == "Hunter Handheld Torch") torch = child;
        }

        if (torch == null) return;

        // This imported rig's hand bone is offset from its rendered model and
        // has a very large scale. Follow the player root at the authored hand
        // position so the torch stays beside the hand instead of flying away.
        torch.SetParent(transform, false);
        torch.localScale = Vector3.one;
        torch.localPosition = new Vector3(-0.38f, 0.98f, 0.16f);
        torch.localRotation = Quaternion.Euler(0f, 0f, -12f);

        foreach (ParticleSystem particles in torch.GetComponentsInChildren<ParticleSystem>(true))
        {
            string effectName = particles.gameObject.name.ToLowerInvariant();
            if (effectName.Contains("smoke") || effectName.Contains("spark"))
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.gameObject.SetActive(false);
                continue;
            }

            ParticleSystem.MainModule main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.prewarm = false;
            main.startDelay = 0f;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Play(true);
        }
    }

    void Update()
    {
        if ((director != null && director.InteractionLocksPlayer) || health <= 0)
        {
            ClearGuard();
            return;
        }
        float dt = Time.deltaTime;
        attackCooldown -= dt;
        rangedCooldown -= dt;
        bloodBurstCooldown -= dt;
        bloodMistCooldown -= dt;
        regenCooldown -= dt;
        holyWaterCooldown -= dt;
        silverDashCooldown -= dt;
        dodgeCooldown -= dt;
        invulnerableTimer -= dt;

        if (activeChannel != HealChannel.None)
        {
            ClearGuard();
            manualVelocity = Vector3.zero;
            if (Time.time >= channelEndAt) CompleteHealChannel();
            return;
        }

        Vector3 manual = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        bool manualMove = manual.sqrMagnitude > 0.02f;
        if (duelCamera != null && manualMove && Vector3.Dot(previousManual, manual) <= 0f)
            duelCamera.AlignMovementToView();
        previousManual = manual;
        float hitAge = Time.time - hitRecoilStarted;
        bool staggering = hitAge - dt < 0.22f;
        if (staggering || dodgeTimer > 0f) manualVelocity = Vector3.zero;
        if (staggering)
        {
            float moved = Mathf.SmoothStep(0f, 1f, hitAge / 0.22f);
            float previous = Mathf.SmoothStep(0f, 1f, (hitAge - dt) / 0.22f);
            controller.Move(hitRecoilDirection * (hitRecoilDistance * (moved - previous)));
        }
        else if ((manualMove || manualVelocity.sqrMagnitude > 0.0001f) && dodgeTimer<=0)
        {
            MoveManually(manual);
        }
        UpdateFacing(dt);

        if (Input.GetKeyDown(KeyCode.Space)) StartDodge();
        if (Input.GetKeyDown(KeyCode.F)) ToggleSword();
        if (Input.GetKeyDown(KeyCode.T) && presentationPose != null) presentationPose.ToggleTorch();
        bool combatMouse = duelCamera != null && duelCamera.MouseLookActive && !Input.GetKeyDown(KeyCode.Tab);
        UpdateGuard(combatMouse && Input.GetMouseButton(1), dt);
        if (combatMouse && Input.GetMouseButtonDown(0)) MeleeAttack();
        if (bufferedSequence == attackSequence && attackCooldown <= 0f)
        {
            bufferedSequence = -1;
            MeleeAttack();
        }
        if (combatMouse && Input.GetKeyDown(KeyCode.R)) StartSwordCombo();
        if (Input.GetKeyDown(KeyCode.X)) StartLeap();
        if (Input.GetKeyDown(KeyCode.K)) RangedAttack();
        if (Input.GetKeyDown(KeyCode.C)) TriggerSlotB();
        if (Input.GetKeyDown(KeyCode.Q)) TriggerSlotA();
        if (Input.GetKeyDown(KeyCode.Alpha1)) TryStartHealChannel(HealChannel.Potion);
        if (Input.GetKeyDown(KeyCode.Alpha2)) TryStartHealChannel(HealChannel.Regen);
        if (Input.GetKeyDown(KeyCode.E) && director != null)
        {
            if (!director.TryInspectNearbyLore(this)) director.TryBeginFinale(this);
        }

        if (dodgeTimer > 0f)
        {
            float previous = Mathf.SmoothStep(0f, 1f, 1f - dodgeTimer / dodgeDuration);
            dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            float moved = Mathf.SmoothStep(0f, 1f, 1f - dodgeTimer / dodgeDuration);
            controller.Move(dodgeDirection * (dodgeSpeed * dodgeDuration * 0.74f * (moved - previous)));
        }

    }

    bool HasTargetFocus => boss != null && duelCamera != null && duelCamera.LockedTarget == boss.transform;

    Vector3 OpponentOffset => boss != null && boss.CombatActive && boss.IsAlive
        ? Vector3.ProjectOnPlane(boss.transform.position - transform.position, Vector3.up)
        : Vector3.zero;

    void UpdateFacing(float dt)
    {
        if (turningSequence == attackSequence)
        {
            float now = actionTurnUsesRealTime ? Time.unscaledTime : Time.time;
            float weight = Mathf.SmoothStep(0f, 1f, (now - actionTurnStarted) / actionTurnDuration);
            transform.rotation = Quaternion.Slerp(actionTurnStart, actionTurnTarget, weight);
            if (weight >= 1f) turningSequence = -1;
            return;
        }

        if (dodgeTimer > 0f || (presentationPose != null &&
            (presentationPose.IsAttacking || presentationPose.IsDodging || presentationPose.IsReacting))) return;

        if (HasTargetFocus && OpponentOffset.sqrMagnitude > 0.01f)
            facing = OpponentOffset.normalized;
        if (facing.sqrMagnitude < 0.01f) return;

        Quaternion target = Quaternion.LookRotation(facing);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 780f * dt);
    }

    void TurnForAction(Vector3 direction, float duration, bool useRealTime = false)
    {
        if (direction.sqrMagnitude < 0.01f) return;
        facing = direction.normalized;
        turningSequence = attackSequence;
        actionTurnStart = transform.rotation;
        actionTurnTarget = Quaternion.LookRotation(facing);
        actionTurnDuration = duration;
        actionTurnUsesRealTime = useRealTime;
        actionTurnStarted = useRealTime ? Time.unscaledTime : Time.time;
    }

    void MoveManually(Vector3 input)
    {
        Vector3 move = CameraRelative(Vector3.ClampMagnitude(input, 1f));
        if (HasTargetFocus && OpponentOffset.sqrMagnitude > 0.01f)
            facing = OpponentOffset.normalized;
        else if (move.sqrMagnitude > 0.001f && !guardHeld)
            facing = move.normalized;
        float speed = presentationPose != null && presentationPose.IsAttacking ? moveSpeed * 0.32f : moveSpeed;
        bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (guardHeld && !IsDodging) speed = CombatFighter.GuardMoveSpeed;
        else if (sprint && (presentationPose == null || !presentationPose.IsAttacking)) speed *= 1.5f;
        if (duelCamera != null && duelCamera.IsLocked && boss != null)
        {
            Vector3 toward = Vector3.ProjectOnPlane(boss.transform.position - transform.position, Vector3.up).normalized;
            float advance = Mathf.Clamp01(Vector3.Dot(move, toward));
            speed *= Mathf.Lerp(0.67f, 1f, advance);
        }
        float acceleration = input.sqrMagnitude > 0f ? 26f : 36f;
        if (presentationPose != null && presentationPose.Airborne) acceleration *= 0.35f;
        manualVelocity = Vector3.MoveTowards(manualVelocity, move * speed, acceleration * Time.deltaTime);
        controller.Move(manualVelocity * Time.deltaTime);
    }

    Vector3 CameraRelative(Vector3 input)
    {
        if(duelCamera!=null)return duelCamera.MovementDirection(input);
        if (cameraTransform == null) return input;
        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();
        return Vector3.ClampMagnitude(forward * input.z + right * input.x, 1f);
    }

    public void FaceMentor(Transform mentor)
    {
        SetSwordDrawn(true);
        Vector3 forward = -mentor.forward;
        controller.enabled = false;
        transform.position = mentor.position - forward * 3.8f;
        facing = forward;
        transform.rotation = Quaternion.LookRotation(facing);
        controller.enabled = true;
    }

    public void SuspendForAltar()
    {
        manualVelocity = Vector3.zero;
        ClearGuard();
        dodgeTimer = 0f;
        attackSequence++;
        hitRecoilStarted = -10f;
        StopAllCoroutines();
        if(presentationPose!=null)presentationPose.CancelAttack();
    }

    void ToggleSword()
    {
        if (ComboInProgress || attackCooldown > 0f || IsDodging ||
            (presentationPose != null && (presentationPose.IsAttacking || presentationPose.IsReacting || presentationPose.InLeap)))
            return;
        SetSwordDrawn(!swordDrawn);
    }

    void SetSwordDrawn(bool drawn)
    {
        swordDrawn = drawn;
        ClearGuard();
        if (presentationPose != null) presentationPose.SetSwordVisible(drawn);
    }

    void ClearGuard()
    {
        guardHeld = false;
        parryUntil = -1f;
        if (presentationPose != null) presentationPose.SetHeldGuard(false);
    }

    void UpdateGuard(bool pressed, float deltaTime)
    {
        if (!pressed)
        {
            guardExhausted = false;
            ClearGuard();
        }
        bool ready = pressed && !guardExhausted && swordDrawn && stamina > 0f && !IsDodging &&
            (presentationPose == null || (!presentationPose.IsAttacking && !presentationPose.IsReacting && !presentationPose.InLeap));
        if (ready && !guardHeld && Input.GetMouseButtonDown(1)) StartParry();
        guardHeld = ready;
        if (guardHeld)
        {
            SpendStamina(CombatFighter.GuardDrain * deltaTime);
            if (stamina <= 0f)
            {
                guardExhausted = true;
                ClearGuard();
            }
        }
        else if (Time.time - staminaSpentAt >= 0.6f)
            stamina = Mathf.Min(100f, stamina + 20f * deltaTime);
        if (presentationPose != null) presentationPose.SetHeldGuard(guardHeld);
    }

    void SpendStamina(float amount)
    {
        stamina = Mathf.Max(0f, stamina - amount);
        staminaSpentAt = Time.time;
    }

    public bool BlockMelee(Transform attacker)
    {
        if (!guardHeld || IsDodging || health <= 0) return false;
        Vector3 incoming = Vector3.ProjectOnPlane(attacker.position - transform.position, Vector3.up);
        if (Vector3.Angle(transform.forward, incoming) > DeflectArc) return false;
        bool enoughStamina = stamina >= CombatFighter.GuardImpactCost;
        SpendStamina(CombatFighter.GuardImpactCost);
        if (stamina <= 0f)
        {
            guardExhausted = true;
            ClearGuard();
        }
        if (enoughStamina)
            ThroneRoomCombatImpact.Spawn(presentationPose != null ? presentationPose.GuardContactPoint : transform.position + Vector3.up, false);
        return enoughStamina;
    }

    void StartLeap()
    {
        if (!CanStartAttack() || presentationPose == null || boss == null || !boss.CombatActive || !boss.IsAlive) return;
        if (swordDrawn) presentationPose.BeginLeap(Vector3.zero);
    }

    void StartDodge()
    {
        Vector3 input=CameraRelative(new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")));
        Vector3 fallback=boss!=null&&boss.CombatActive?(transform.position-boss.transform.position):facing;
        if (input.sqrMagnitude > 0.01f) DodgeInDirection(input);
        else BeginDodge(fallback, false);
    }

    void DodgeInDirection(Vector3 direction) => BeginDodge(direction, true);

    void BeginDodge(Vector3 direction, bool turnIntoRoll)
    {
        if ((presentationPose != null && presentationPose.InLeap) || health<=0 || dodgeCooldown>0f || (director!=null&&director.InteractionLocksPlayer)) return;
        hitRecoilStarted = -10f;
        attackSequence++;
        ThroneRoomPresentation pose=GetComponent<ThroneRoomPresentation>();
        if(pose!=null)pose.CancelAttack();
        direction.y=0;
        dodgeDirection=direction.sqrMagnitude>0.01f?direction.normalized:-facing;
        manualVelocity = Vector3.zero;
        ClearGuard();
        dodgeTimer = dodgeDuration;
        dodgeCooldown = dodgeDuration+0.24f;
        invulnerableTimer = 0.34f;
        if (pose != null) pose.PlayDodge(dodgeDirection, dodgeDuration);
        if (turnIntoRoll) TurnForAction(dodgeDirection, dodgeDuration * 0.62f);
    }

    public const int BloodDashCost = HunterRules.BloodMistCost;
    bool UsesBloodPact => director != null && director.StanceChosen && director.AcceptedPower;

    // Keep the skill cards and the command handlers on the same source of truth.
    public bool SlotAUsesBlood
    {
        get
        {
            var state = UnifiedGameState.LoadCurrent();
            return (director && director.IsFallen) || state.ActiveSlotAIsBlood() || !state.CanUseHolyA;
        }
    }

    public bool SlotBUsesBlood
    {
        get
        {
            // Older checkpoints could already be sealed with Silver Dash equipped.
            // The arena requires Mist. Leave the player's saved loadout untouched.
            if (director && (director.IsFallen || director.FinalArenaLocked)) return true;
            var state = UnifiedGameState.LoadCurrent();
            return state.ActiveSlotBIsBlood() || !state.CanUseHolyB;
        }
    }

    public float SlotACooldown => SlotAUsesBlood ? BloodBurstCooldownRemaining : Mathf.Max(0, holyWaterCooldown);
    public float SlotBCooldown => SlotBUsesBlood ? BloodMistCooldownRemaining : Mathf.Max(0, silverDashCooldown);

    void TriggerSlotA()
    {
        if (SlotAUsesBlood) BloodBurst();
        else CastHolyWater();
    }

    void TriggerSlotB()
    {
        if (SlotBUsesBlood) BloodMistDash();
        else CastSilverDash();
    }

    void TryStartHealChannel(HealChannel kind)
    {
        if (activeChannel != HealChannel.None || mistDashing || burstWindingUp || dodgeTimer > 0f || health <= 0) return;
        if (health >= maxHealth) { director?.ShowMessage(CourtyardText.Get("Health is already full.", "生命值已满。")); return; }
        bool fallen = director != null && director.IsFallen;
        if (kind == HealChannel.Potion)
        {
            if (fallen) { director?.ShowMessage(CourtyardText.Get("Potions are disabled in Fallen form.", "堕落形态下无法饮用普通药剂。")); return; }
            if (potions <= 0) { director?.ShowMessage(CourtyardText.Get("No potions remain.", "药剂已用尽。")); return; }
            activeChannel = HealChannel.Potion;
            channelEndAt = Time.time + HunterRules.PotionChannelDuration;
            ClearGuard();
            director?.ShowMessage(CourtyardText.Get("Drinking potion...", "正在饮用药剂……"));
        }
        else if (kind == HealChannel.Regen)
        {
            if (regenCooldown > 0f) { director?.ShowMessage(CourtyardText.Get("Blood regeneration is cooling down.", "血能再生冷却中。")); return; }
            if (blood < HunterRules.RegenCost) { director?.ShowMessage(CourtyardText.Get("Not enough BP for Blood Regeneration.", "血能不足，无法施放血能再生。")); return; }
            activeChannel = HealChannel.Regen;
            channelEndAt = Time.time + HunterRules.RegenChannelDuration;
            ClearGuard();
            director?.ShowMessage(CourtyardText.Get("Channeling blood regeneration...", "正在引导血能再生……"));
        }
    }

    void CompleteHealChannel()
    {
        HealChannel done = activeChannel;
        activeChannel = HealChannel.None;
        bool fallen = director != null && director.IsFallen;
        if (done == HealChannel.Potion)
        {
            if (fallen || potions <= 0) return;
            potions--;
            int heal = HunterRules.ComputePotionHeal(true);
            health = Mathf.Min(maxHealth, health + heal);
            var unified = UnifiedGameState.LoadCurrent();
            unified.potions = potions;
            UnifiedGameState.SaveCurrent();
            director?.ShowMessage(CourtyardText.Get("Potion consumed · HP +" + heal, "已饮用药剂 · 生命 +" + heal));
        }
        else if (done == HealChannel.Regen)
        {
            if (blood < HunterRules.RegenCost) return;
            blood -= HunterRules.RegenCost;
            regenCooldown = HunterRules.RegenCooldown;
            if (!fallen) director?.AddPendingCorruption(HunterRules.RegenCorruption);
            int heal = HunterRules.ComputeRegenHeal(fallen);
            health = Mathf.Min(maxHealth, health + heal);
            director?.ShowMessage(CourtyardText.Get("Blood regeneration · HP +" + heal, "血能再生完成 · 生命 +" + heal));
        }
    }

    void CastHolyWater()
    {
        if (director == null || boss == null || !boss.CombatActive || !boss.IsAlive) return;
        if (dodgeTimer > 0f || mistDashing || burstWindingUp || holyWaterCooldown > 0f) return;
        int sequence = ++attackSequence;
        StartCoroutine(WindupAndCastHolyWater(sequence));
    }

    System.Collections.IEnumerator WindupAndCastHolyWater(int sequence)
    {
        burstWindingUp = true;
        float started = Time.time;
        while (Time.time - started < HunterRules.HolyWaterWindup)
        {
            if (sequence != attackSequence || health <= 0 || dodgeTimer > 0f) { burstWindingUp = false; yield break; }
            yield return null;
        }
        burstWindingUp = false;
        if (sequence != attackSequence || health <= 0 || boss == null || !boss.CombatActive || !boss.IsAlive) yield break;
        holyWaterCooldown = HunterRules.HolyWaterCooldown;
        ThroneRoomDuelBurst.GroundWave(transform.position, new Color(0.55f, 0.88f, 1f, 1.35f), HunterRules.HolyWaterRadius + 1.4f, 0.34f);
        if (HorizontalDistance(transform.position, boss.transform.position) <= HunterRules.HolyWaterRadius + 1.6f)
            boss.TakeDamage(HunterRules.HolyWaterDamage * DamageMultiplier);
        director.ShowMessage(CourtyardText.Get("Holy Water · 0 BP · 0 C", "圣水 · 0 血能 · 0 腐化"));
    }

    void CastSilverDash()
    {
        if (director == null || boss == null || !boss.CombatActive || !boss.IsAlive) return;
        if (dodgeTimer > 0f || mistDashing || silverDashCooldown > 0f) return;
        silverDashCooldown = HunterRules.SilverDashCooldown;
        Vector3 direction = CameraRelative(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")));
        if (direction.sqrMagnitude < 0.01f) direction = (boss.transform.position - transform.position).normalized;
        direction.y = 0f; direction.Normalize();
        StartCoroutine(SmoothDashCoroutine(direction, HunterRules.SilverDashDistance, HunterRules.SilverDashDuration, HunterRules.SilverDashInvuln, HunterRules.SilverDashDamage, false));
    }

    void BloodMistDash()
    {
        if (director == null || boss == null || !boss.CombatActive || !boss.IsAlive) return;
        if (dodgeTimer > 0f || mistDashing || bloodMistCooldown > 0f || (presentationPose != null && (presentationPose.IsReacting || presentationPose.InLeap))) return;
        if (blood < BloodDashCost) { director.ShowMessage("Not enough BP for Blood Mist Dash."); return; }
        attackSequence++;
        ThroneRoomPresentation pose = GetComponent<ThroneRoomPresentation>();
        if (pose != null) pose.CancelAttack();
        blood -= BloodDashCost;
        bloodMistCooldown = HunterRules.BloodMistCooldown;
        if (!director.IsFallen) director.AddPendingCorruption(HunterRules.BloodMistCorruption);
        Vector3 direction = CameraRelative(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")));
        if (direction.sqrMagnitude < 0.01f) direction = (boss.transform.position - transform.position).normalized;
        direction.y = 0f;
        direction.Normalize();
        director.ShowMessage("BP −" + BloodDashCost + (director.IsFallen ? "" : "  ·  Corruption +" + HunterRules.BloodMistCorruption));
        StartCoroutine(SmoothDashCoroutine(direction, HunterRules.BloodMistDistance, HunterRules.BloodMistDuration, HunterRules.BloodMistInvuln, HunterRules.BloodMistDamage, true));
    }

    System.Collections.IEnumerator SmoothDashCoroutine(Vector3 direction, float distance, float duration, float invuln, float baseDamage, bool isBloodMist)
    {
        mistDashing = true;
        facing = direction;
        invulnerableTimer = Mathf.Max(invulnerableTimer, invuln);
        Vector3 start = transform.position;
        bool damagedBoss = false;
        float elapsed = 0f;
        while (elapsed < duration && health > 0)
        {
            float dt = Time.deltaTime;
            float next = Mathf.Min(duration, elapsed + dt);
            float step = distance * ((next - elapsed) / duration);
            controller.Move(direction * step);
            elapsed = next;
            if (!damagedBoss && boss != null && boss.CombatActive && boss.IsAlive &&
                HorizontalDistance(transform.position, boss.transform.position) <= HunterRules.BloodMistHitRadius + 0.55f)
            {
                damagedBoss = true;
                boss.TakeDamage(baseDamage * DamageMultiplier);
            }
            yield return null;
        }
        ThroneRoomDuelBurst.BloodDash(start, transform.position);
        if (isBloodMist && boss != null) boss.TryBreakBloodLock(start, transform.position);
        mistDashing = false;
    }

    void BloodBurst()
    {
        if (director == null || boss == null || !boss.CombatActive || !boss.IsAlive) return;
        if (dodgeTimer > 0f || mistDashing || burstWindingUp || (presentationPose != null && (presentationPose.IsAttacking || presentationPose.IsReacting))) return;
        if (bloodBurstCooldown > 0f) return;
        if (blood < HunterRules.BloodBurstCost) { director.ShowMessage("Not enough BP for Blood Burst."); return; }
        int sequence = ++attackSequence;
        StartCoroutine(WindupAndReleaseBloodBurst(sequence));
    }

    System.Collections.IEnumerator WindupAndReleaseBloodBurst(int sequence)
    {
        burstWindingUp = true;
        float started = Time.time;
        while (Time.time - started < HunterRules.BloodBurstWindup)
        {
            if (sequence != attackSequence || health <= 0 || dodgeTimer > 0f)
            {
                // R46/R47: Interrupted before Release => zero BP, zero C, zero CD.
                burstWindingUp = false;
                yield break;
            }
            yield return null;
        }
        burstWindingUp = false;
        if (sequence != attackSequence || health <= 0 || boss == null || !boss.CombatActive || !boss.IsAlive) yield break;
        if (blood < HunterRules.BloodBurstCost) yield break;
        blood -= HunterRules.BloodBurstCost;
        bloodBurstCooldown = HunterRules.BloodBurstCooldown;
        bool empowered = UsesBloodPact;
        int corruption = empowered ? HunterRules.BloodBurstPactCorruption : HunterRules.BloodBurstCorruption;
        if (!director.IsFallen) director.AddPendingCorruption(corruption);
        ThroneRoomDuelBurst.GroundWave(transform.position, new Color(1f, 0.09f, 0.28f, 1.55f), HunterRules.BloodBurstRadius, 0.39f);
        if (empowered)
            ThroneRoomDuelBurst.GroundWave(transform.position, new Color(1f, 0.48f, 0.24f, 1.14f), 4.4f, 0.29f);
        if (HorizontalDistance(transform.position, boss.transform.position) <= HunterRules.BloodBurstRadius + 0.5f)
            boss.TakeDamage((empowered ? HunterRules.BloodBurstPactDamage : HunterRules.BloodBurstDamage) * DamageMultiplier);
        director.ShowMessage((empowered ? "Empowered Blood Burst" : "Blood Burst") + $" · BP −{HunterRules.BloodBurstCost}" + (director.IsFallen ? "" : $" · Corruption +{corruption}"));
    }

    public bool CanParry => swordDrawn && !guardExhausted && stamina > 0f && (presentationPose == null || !presentationPose.InLeap) && CanStartAttack() && Time.time >= nextParry && boss != null && boss.CombatActive && boss.IsAlive;
    public bool ParryRaised => Time.time < parryUntil;

    public bool CanFaceToDeflect(Transform attacker)
    {
        Vector3 toward = Vector3.ProjectOnPlane(attacker.position - transform.position, Vector3.up);
        return (HasTargetFocus && attacker == boss.transform) || Vector3.Angle(transform.forward, toward) <= DeflectArc;
    }

    void StartParry()
    {
        if (!CanParry) return;
        parryUntil = Time.time + 0.22f;
        nextParry = Time.time + 0.65f;
        attackCooldown = 0.34f;
        if (HasTargetFocus) TurnForAction(OpponentOffset, 0.11f, useRealTime: true);
    }

    public bool DeflectMelee(Transform attacker)
    {
        if (!guardHeld || Time.time >= parryUntil || IsDodging || health <= 0) return false;
        Vector3 toward = Vector3.ProjectOnPlane(attacker.position - transform.position,Vector3.up);
        if (Vector3.Angle(transform.forward, toward) > DeflectArc) return false;
        parryUntil = -1f;
        attackCooldown = 0.08f;
        counterEffectsUntil = Time.time + 1.5f;
        counterEffectsLeft = 2;
        Vector3 contact = presentationPose != null ? presentationPose.GuardContactPoint : transform.position + Vector3.up;
        Vector3 edge = presentationPose != null ? presentationPose.BladeDirection : transform.right;
        var attackPose = attacker.GetComponent<ThroneRoomPresentation>();
        if (presentationPose != null && attackPose != null)
        {
            Vector3 attackingBlade = attackPose.BladePointNear(presentationPose.BladePointNear(contact));
            Vector3 guardBlade = presentationPose.BladePointNear(attackingBlade);
            if ((guardBlade - attackingBlade).sqrMagnitude < 0.36f * 0.36f)
                contact = (guardBlade + attackingBlade) * 0.5f;
        }
        ThroneRoomCombatImpact.Deflect(contact, edge);
        ThroneRoomDuelBurst.ParryRing(contact, toward);
        return true;
    }

    bool CanStartAttack()
    {
        return health>0 && !ComboInProgress && !guardHeld && dodgeTimer<=0f && attackCooldown<=0f && (presentationPose==null||(!presentationPose.IsReacting&&!presentationPose.IsDodging)) && (director==null||!director.InteractionLocksPlayer) &&
            (director==null || (director.stage!=ThroneRoomDirector.ChapterStage.FinalDialogue && !director.IsEnding));
    }

    Vector3 AimAttack(bool steerWithCamera = false)
    {
        Vector3 target = HasTargetFocus ? OpponentOffset : Vector3.zero;
        Vector3 heading = target.sqrMagnitude > 0.01f ? target.normalized
            : steerWithCamera && cameraTransform != null
                ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized : facing;
        TurnForAction(heading, 0.14f);
        return heading;
    }

    void StartSwordCombo()
    {
        if (!CanStartAttack() || !ComboAvailable || presentationPose == null || presentationPose.InLeap ||
            boss == null || !boss.CombatActive || !boss.IsAlive) return;
        SpendStamina(ComboStaminaCost);
        comboReadyAt = Time.time + ComboCooldown;
        StartCoroutine(SwordCombo());
    }

    System.Collections.IEnumerator SwordCombo()
    {
        for (int strike = 0; strike < ComboStrikes; strike++)
        {
            int sequence = ++attackSequence;
            comboSequence = sequence;
            bufferedSequence = -1;
            attackCooldown = ThroneRoomPresentation.MeleeDuration + 0.02f;
            yield return ResolveHunterCut(sequence, true);
            while (sequence == attackSequence && attackCooldown > 0f) yield return null;
            if (sequence != attackSequence || health <= 0 || boss == null || !boss.IsAlive || !boss.CombatActive) yield break;
        }
        comboSequence = -1;
    }

    void MeleeAttack()
    {
        if (!swordDrawn) return;
        if (!CanStartAttack())
        {
            if (lastMeleeSequence == attackSequence && attackCooldown > 0f && attackCooldown <= 0.20f
                && presentationPose != null && presentationPose.IsAttacking && !presentationPose.IsReacting)
                bufferedSequence = attackSequence;
            return;
        }
        bufferedSequence = -1;
        attackCooldown=ThroneRoomPresentation.MeleeDuration+0.02f;
        int sequence=++attackSequence;
        lastMeleeSequence = sequence;
        StartCoroutine(ResolveHunterCut(sequence, false));
    }

    System.Collections.IEnumerator ResolveHunterCut(int sequence, bool combo)
    {
        Vector3 heading = AimAttack(combo);
        bool counter = counterEffectsLeft > 0 && Time.time < counterEffectsUntil;
        if (counter) counterEffectsLeft--;
        if (presentationPose != null) presentationPose.PlayHunterAttack(blood: UsesBloodPact, counter: counter);
        Vector3 toward = OpponentOffset;
        float distance = toward.magnitude;
        bool aimingAtMentor = distance > 0.01f && Vector3.Angle(heading, toward) <= MeleeArc;
        if (aimingAtMentor && distance <= attackRange + 0.25f)
            boss.PrepareMeleeGuard(ThroneRoomPresentation.MeleeContact);
        Vector3 step = aimingAtMentor && distance <= attackRange + 0.15f
            ? toward.normalized * Mathf.Clamp(distance - 1.18f, 0f, 0.36f)
            : Vector3.zero;
        float turnAngle = Vector3.Angle(transform.forward, heading);
        float stepStart = Mathf.Lerp(0.055f, 0.115f, Mathf.InverseLerp(35f, 160f, turnAngle));
        yield return ResolveMeleeStrike(sequence, counter, step, stepStart);
    }

    System.Collections.IEnumerator ResolveMeleeStrike(int sequence, bool counter, Vector3 step, float stepStart)
    {
        float started = Time.time;
        float advanced = 0f;
        do
        {
            yield return null;
            if (sequence != attackSequence || health <= 0) yield break;
            float eased = Mathf.SmoothStep(0f, 1f, (Time.time - started - stepStart) / (0.215f - stepStart));
            if (step.sqrMagnitude > 0f && eased > advanced)
                controller.Move(step * (eased - advanced));
            advanced = eased;
        } while (Time.time - started < ThroneRoomPresentation.MeleeContact);
        if(sequence!=attackSequence||health<=0||boss==null||!boss.IsAlive||!boss.CombatActive)yield break;
        Vector3 delta=boss.transform.position-transform.position;delta.y=0f;
        if(delta.magnitude>attackRange+0.15f || Vector3.Angle(transform.forward,delta)>MeleeArc)yield break;
        Vector3 contact = boss.transform.position + Vector3.up * 1.15f - delta.normalized * 0.38f;
        ThroneRoomPresentation defender = boss.GetComponent<ThroneRoomPresentation>();
        bool silverCounter = counter && director != null && director.StanceChosen && !UsesBloodPact;
        bool hit = boss.TakeDamage((attackDamage + (silverCounter ? 4f : 0f)) * DamageMultiplier);
        if (!hit && defender != null) contact = defender.GuardContactPoint;
        ThroneRoomCombatImpact.Spawn(contact,hit);
        if(hit)
        {
            if (counter && presentationPose != null) presentationPose.ShowCounterImpact(contact, delta);
            GainBlood(5);
            // A clean hit can flow into the return cut during recovery.
            attackCooldown = Mathf.Min(attackCooldown, 0.29f);
        }
        else
        {
            bufferedSequence = -1;
            hitRecoilDirection = -transform.forward;
            hitRecoilStarted = Time.time;
            hitRecoilDistance = 0.16f;
            if(presentationPose!=null)presentationPose.PlayWeaponDeflection();
        }
    }

    void RangedAttack()
    {
        if(!CanStartAttack()||rangedCooldown>0f)return;
        attackCooldown=0.56f;
        rangedCooldown=0.82f;
        int sequence=++attackSequence;
        Vector3 heading = AimAttack();
        Vector3 toward = OpponentOffset;
        bool assist = toward.sqrMagnitude > 0.01f && (HasTargetFocus || Vector3.Angle(heading, toward) <= 9f);
        if (presentationPose != null) presentationPose.PlayRangedAttack();
        StartCoroutine(ReleaseSilverBolt(sequence, assist ? boss : null));
    }

    System.Collections.IEnumerator ReleaseSilverBolt(int sequence, ThroneRoomBoss aimedTarget)
    {
        yield return new WaitForSeconds(ThroneRoomPresentation.RangedContact);
        if(sequence!=attackSequence||health<=0)yield break;
        Vector3 start=transform.position+Vector3.up*1.3f+transform.forward*0.55f+transform.right*0.2f;
        Vector3 end = aimedTarget != null && aimedTarget.CombatActive && aimedTarget.IsAlive
            ? aimedTarget.transform.position + Vector3.up * 1.15f : start + transform.forward * 18f;
        GameObject bolt = new GameObject("Silver Hunter Bolt");
        bolt.AddComponent<ThroneRoomSilverBolt>().Launch(start, end, aimedTarget, director, 10f);
    }

    public void TakeDamage(int amount)
    {
        if (IsInvulnerable || health <= 0) return;
        counterEffectsLeft = 0;
        activeChannel = HealChannel.None;
        burstWindingUp = false;
        ClearGuard();
        ThroneRoomPresentation presentation=GetComponent<ThroneRoomPresentation>();
        attackSequence++;
        if(presentation!=null)presentation.PlayDirectionalHit(boss!=null?boss.transform.position:transform.position+transform.forward);
        if (boss != null && boss.CombatActive && amount >= 10)
        {
            hitRecoilDirection = Vector3.ProjectOnPlane(transform.position - boss.transform.position, Vector3.up).normalized;
            if (hitRecoilDirection.sqrMagnitude < 0.01f) hitRecoilDirection = -transform.forward;
            hitRecoilStarted = Time.time;
            hitRecoilDistance = amount >= 18 ? 0.74f : 0.43f;
        }
        ThroneRoomCombatImpact.Spawn(transform.position+Vector3.up*1.1f, true,amount>=18?1.05f:0.65f);
        int previous=health;
        health = Mathf.Max(0, health - amount);
        CombatPresence.Hit(transform,boss?boss.transform:null,previous-health,amount>=18,health==0,false);
        if (health == 0 && director != null) director.HandlePlayerDefeated(this);
    }

    public void GainBlood(int amount)
    {
        blood = Mathf.Clamp(blood + amount, 0, maxBlood);
    }

    public void RefillBlood(int amount)
    {
        GainBlood(amount);
        if (director != null) director.ShowMessage("Blood reserve collected · BP +" + amount);
    }

    public void ResetForRetry()
    {
        if (presentationPose != null) presentationPose.ResetLeap();
        StopAllCoroutines();
        counterEffectsLeft = 0;
        nextParry = 0f;
        ClearGuard();
        stamina = 100f;
        guardExhausted = false;
        comboReadyAt = 0f;
        SetSwordDrawn(true);
        manualVelocity = Vector3.zero;
        attackSequence++;
        comboSequence = -1;
        attackCooldown = rangedCooldown = bloodMistCooldown = regenCooldown = holyWaterCooldown = silverDashCooldown = 0f;
        activeChannel = HealChannel.None;
        burstWindingUp = false;
        mistDashing = false;
        health = maxHealth;
        blood = Mathf.Clamp(Mathf.RoundToInt(maxBlood * HunterRules.RespawnBloodFraction), HunterRules.BloodMistCost, maxBlood);
        dodgeTimer = 0f;
        hitRecoilStarted = -10f;
        dodgeCooldown=0f;
        invulnerableTimer = 0f;
        transform.position = new Vector3(0f, 0f, -8f);
    }

    public void RepositionForBloodAwakening()
    {
        counterEffectsLeft = 0;
        if (presentationPose != null) presentationPose.ResetLeap();
        if (controller != null) controller.enabled = false;
        transform.position = new Vector3(0f, 0f, -4.2f);
        facing = Vector3.forward;
        transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
        if (controller != null) controller.enabled = true;
        invulnerableTimer = Mathf.Max(invulnerableTimer, 1.2f);
        hitRecoilStarted = -10f;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
}
