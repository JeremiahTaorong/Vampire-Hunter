using UnityEngine;
using VampireCombatTest;
using Room06Duel;
using ChapelDuelTarget = Room06DuelTarget;
using ChapelDuelCamera = Room06Camera;

[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-20)]
public sealed partial class Room06Motion : MonoBehaviour
{
    public float moveSpeed = 4.4f;
    public float dodgeSpeed = 8.5f;
    public float dodgeDuration = 0.28f;
    public float bloodDashDistance = 3f;
    public float attackRange = 1.9f;
    public float attackDamage = 16f;
    public int maxHealth { get => ChapterStory ? ChapterStory.MaxHP : 100;  }
    public int maxBlood { get => ChapterStory ? ChapterStory.MaxBP : 60;  }
    public int health { get => ChapterStory ? ChapterStory.State.hp : 100; set { if (ChapterStory) ChapterStory.State.hp = value; } }
    public int blood { get => ChapterStory ? ChapterStory.State.bp : 40; set { if (ChapterStory) ChapterStory.State.bp = value; } }

    public ThroneRoomDirector director;
    public ChapelDuelTarget boss => ChapterCombat && ChapterCombat.Target ? ChapterCombat.Target.GetComponent<Room06DuelTarget>() : null;
    public Transform cameraTransform;

    CharacterController controller;
    ThroneRoomPresentation presentationPose;
    Vector3 clickDestination;
    bool clickMoveActive;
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
    int touchTapFingerId = -1;
    Vector2 touchTapStart;

    public bool IsInvulnerable => invulnerableTimer > 0f || (Fighter && Fighter.IsInvulnerable);
    public Vector3 Facing => transform.forward;
    public bool IsDodging => Fighter ? Fighter.State == CombatState.Roll : dodgeTimer > 0;
    ChapelDuelCamera duelCamera;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        presentationPose = GetComponent<ThroneRoomPresentation>();
        if (presentationPose) presentationPose.enabled = false;
    }

    void Start()
    {
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform != null) duelCamera = cameraTransform.GetComponent<Room06Camera>();
        if (duelCamera && !DemoView) duelCamera.enabled = false;
    }

    void Update()
    {
        if (!ChapterCombat || !Fighter) return;
        bool blocked = health <= 0 || Time.timeScale <= 0f || (InputBlocked != null && InputBlocked()) || (director != null && director.InteractionLocksPlayer);
        if (!DemoView)
        {
            if (blocked && !uiReleased)
            {
                uiReleased = true;
                CaptureCursor(false);
            }
            else if (!blocked && uiReleased)
            {
                uiReleased = false;
                CaptureCursor(true);
            }
        }
        if (blocked || Time.deltaTime <= 0f)
        {
            if (Fighter)
            {
                Fighter.moveInput = Vector3.zero;
                Fighter.sprint = false;
                Fighter.SetGuardHeld(false);
            }
            return;
        }

        float dt = Time.deltaTime;
        attackCooldown -= dt;
        rangedCooldown -= dt;
        bloodBurstCooldown -= dt;
        dodgeCooldown -= dt;
        invulnerableTimer -= dt;

        if (IsLeaping)
        {
            TickLeap(dt);
            return;
        }

        if (!DemoView && Input.GetKeyDown(KeyCode.Tab)) CaptureCursor(!captured);
        bool mouseCaptured = DemoView ? DemoView.MouseLookActive : captured;
        bool pointerUI = !mouseCaptured && PointerBlocked != null && PointerBlocked();
        if (Input.GetMouseButtonDown(2) && ChapterArena && !pointerUI)
        {
            ChapterArena.ToggleTargetLock();
            CaptureCursor(true);
        }
        float wheel = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(wheel) > 0.01f && ChapterArena && ChapterArena.Locked) ChapterArena.ScrollTargets(wheel);
        if (!DemoView && mouseCaptured && Time.unscaledTime >= lookAfter && ChapterArena)
            ChapterArena.ApplyLook(new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));

        Vector3 manual = manualOverride ?? new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
        bool manualMove = manual.sqrMagnitude > 0.02f;
        if (manualMove)
        {
            clickMoveActive = false;
            corners = null;
            float yaw = ChapterArena ? ChapterArena.CameraYaw : (cameraTransform ? cameraTransform.eulerAngles.y : transform.eulerAngles.y);
            Fighter.moveInput = Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(manual, 1f);
            facing = Fighter.moveInput.normalized;
        }
        else if (HasPath)
        {
            FollowChapterPath(dt);
        }
        else
        {
            Fighter.moveInput = Vector3.zero;
        }
        Fighter.sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        Fighter.target = ChapterArena ? ChapterArena.Locked : null;

        bool guardHeld = mouseCaptured && !pointerUI && Input.GetMouseButton(1);
        if (mouseCaptured && !pointerUI && Input.GetMouseButtonDown(1))
            parryUntil = Time.time + 0.28f;
        Fighter.SetGuardHeld(guardHeld);

        if (Input.GetMouseButtonDown(0) && !pointerUI)
        {
            if (!mouseCaptured)
            {
                if (!HandleWorldClick(Input.mousePosition))
                    CaptureCursor(true);
            }
            else
            {
                Fighter.Request(CombatCommand.Light);
            }
        }
        if (Input.GetKeyDown(KeyCode.Space)) Fighter.Request(CombatCommand.Roll);
        if (Input.GetKeyDown(KeyCode.X)) StartLeap();
        if (Input.GetKeyDown(KeyCode.F)) Fighter.Request(CombatCommand.Equip);
        if (Input.GetKeyDown(KeyCode.T) && Fighter.weapon) Fighter.weapon.ToggleTorch();
        if (Input.GetKeyDown(KeyCode.K)) RangedAttack();
        if (Input.GetKeyDown(KeyCode.C))
        {
            var unified = UnifiedGameState.LoadCurrent();
            bool useBloodB = ChapterStory && (ChapterStory.Fallen || (ChapterStory.State.mistUnlocked && unified.ActiveSlotBIsBlood(ChapterStory.TemporaryFallen)));
            if (!useBloodB && unified.CanUseHolyB)
                Fighter.TryStartSilverDash(Fighter.moveInput.sqrMagnitude > 0.05f ? Fighter.moveInput.normalized : transform.forward);
            else
                BloodMistDash();
        }
        if (Input.GetKeyDown(KeyCode.Q))
        {
            var unified = UnifiedGameState.LoadCurrent();
            bool useBloodA = ChapterStory && (ChapterStory.Fallen || unified.ActiveSlotAIsBlood(ChapterStory.TemporaryFallen));
            if (!useBloodA && unified.CanUseHolyA)
                Fighter.TryStartHolyWater(AimPoint);
            else
                BloodBurst();
        }
        if (mouseCaptured && !pointerUI && Input.GetKeyDown(KeyCode.R)) Fighter.Request(CombatCommand.Special);
        if (Input.GetKeyDown(KeyCode.Alpha1)) ChapterCombat.TryHeal(false);
        if (Input.GetKeyDown(KeyCode.Alpha2)) ChapterCombat.TryHeal(true);
        if (Input.GetKeyDown(KeyCode.Alpha3) && ChapterStory)
        {
            var unified = UnifiedGameState.LoadCurrent();
            unified.infected = true;
            unified.committedC = ChapterStory.State.committedC;
            unified.permanentFallen = ChapterStory.State.permanentFallen;
            if (unified.TryUsePurificationRelic(ChapterStory.State.combatInProgress, out int reduced, out string en, out string zh))
            {
                ChapterStory.State.committedC = unified.committedC;
                UnifiedGameState.SaveCurrent();
                ChapterStory.Save();
                ChapterStory.Notify(Room06Localization.Pick("Purified -" + reduced + " Corruption.", "已使用洁净圣灰，清除 " + reduced + " 点腐化。"));
            }
            else ChapterStory.Notify(Room06Localization.Pick(en, zh));
        }
    }

    void LateUpdate()
    {
        if (!ChapterCombat || !ChapterArena || health <= 0 || Time.timeScale <= 0f) return;
        if ((InputBlocked != null && InputBlocked()) || (director != null && director.InteractionLocksPlayer)) return;
        ChapterArena.TickChapterCamera(Time.deltaTime);
    }

    bool HandleWorldClick(Vector2 screenPoint)
    {
        if (!cameraTransform) return false;
        Ray ray = cameraTransform.GetComponent<Camera>().ScreenPointToRay(screenPoint);
        if (Physics.Raycast(ray, out var hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            if (InteractClick != null && InteractClick(hit)) return true;
        }
        return false;
    }

    ChapelDuelTarget lockedTarget;

    bool HasTargetFocus => boss != null && (lockedTarget == boss ||
        (duelCamera != null && duelCamera.LockedTarget == boss.transform));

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

        if (dodgeTimer > 0f || facing.sqrMagnitude < 0.01f || (presentationPose != null &&
            (presentationPose.IsAttacking || presentationPose.IsGuarding ||
             presentationPose.IsDodging || presentationPose.IsReacting))) return;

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
        corners = null; corner = 0; pursue = false; clickMoveActive = false;
        if (!IsLocked) lockedTarget = null;
        Vector3 move = CameraRelative(Vector3.ClampMagnitude(input, 1f));
        if (move.sqrMagnitude > 0.001f) facing = move.normalized;
        float speed = presentationPose != null && presentationPose.IsAttacking ? moveSpeed * 0.32f : moveSpeed;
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
        clickMoveActive=false;lockedTarget=null;dodgeTimer=0f;attackSequence++;
        hitRecoilStarted = -10f;
        StopAllCoroutines();
        if(presentationPose!=null)presentationPose.CancelAttack();
    }

    void ProcessTouchTap()
    {
        if (Input.touchCount != 1)
        {
            touchTapFingerId = -1;
            return;
        }

        Touch touch = Input.GetTouch(0);
        if (touch.phase == TouchPhase.Began)
        {
            touchTapFingerId = touch.fingerId;
            touchTapStart = touch.position;
            return;
        }

        if (touch.fingerId != touchTapFingerId) return;
        if (touch.phase == TouchPhase.Ended)
        {
            if ((touch.position - touchTapStart).sqrMagnitude < 400f)
                HandleScreenClick(touch.position);
            touchTapFingerId = -1;
        }
        else if (touch.phase == TouchPhase.Canceled)
        {
            touchTapFingerId = -1;
        }
    }

    void HandleScreenClick(Vector2 screenPosition)
    {
        if (Camera.main == null || (PointerBlocked != null && PointerBlocked())) return;
        Ray ray = Camera.main.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out var hit, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) return;
        var enemy = hit.collider.GetComponentInParent<VampireCombatTest.CombatFighter>();
        if (enemy && enemy != Fighter && enemy.Alive) { SelectEnemy(enemy); return; }
        if (InteractClick != null && InteractClick(hit)) return;
        if (!hit.transform.IsChildOf(transform)) Approach(hit.point);
    }

    public void StartDodge()
    {
        Vector3 input=CameraRelative(new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")));
        Vector3 fallback=boss!=null&&boss.CombatActive?(transform.position-boss.transform.position):facing;
        if (input.sqrMagnitude > 0.01f) DodgeInDirection(input);
        else BeginDodge(fallback, false);
    }

    public void DodgeInDirection(Vector3 direction) => BeginDodge(direction, true);

    void BeginDodge(Vector3 direction, bool turnIntoRoll)
    {
        if ((presentationPose != null && presentationPose.InLeap) || health<=0 || dodgeCooldown>0f || (director!=null&&director.InteractionLocksPlayer)) return;
        hitRecoilStarted = -10f;
        attackSequence++;
        ThroneRoomPresentation pose=GetComponent<ThroneRoomPresentation>();
        if(pose!=null)pose.CancelAttack();
        direction.y=0;
        dodgeDirection=direction.sqrMagnitude>0.01f?direction.normalized:-facing;
        clickMoveActive=false;
        manualVelocity = Vector3.zero;
        parryUntil = -1f;
        dodgeTimer = dodgeDuration;
        dodgeCooldown = dodgeDuration+0.24f;
        invulnerableTimer = 0.34f;
        if (pose != null) pose.PlayDodge(dodgeDirection, dodgeDuration);
        if (turnIntoRoll) TurnForAction(dodgeDirection, dodgeDuration * 0.62f);
    }

    public const int BloodDashCost = 20;
    bool UsesBloodPact => director != null && director.StanceChosen && director.AcceptedPower;

    void BloodMistDash()
    {
        Vector3 direction = CameraRelative(manualOverride ?? new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")));
        if (direction.sqrMagnitude < .01f) direction = HasTargetFocus ? OpponentOffset : facing;
        TryBloodMist(direction);
    }

    void BloodBurst() { TryBloodBurst(); }

    public bool CanParry => Fighter && Fighter.Alive && (Fighter.State == CombatState.Free || Fighter.State == CombatState.Recovery || Fighter.GuardActive) && Time.time >= nextParry && boss != null && boss.CombatActive && boss.IsAlive;
    public bool ParryRaised => (Fighter && Fighter.GuardActive) || Time.time < parryUntil;

    public bool CanFaceToDeflect(Transform attacker)
    {
        if (!attacker) return false;
        Vector3 toward = Vector3.ProjectOnPlane(attacker.position - transform.position, Vector3.up);
        return (HasTargetFocus && attacker == boss.transform) || Vector3.Angle(transform.forward, toward) <= DeflectArc;
    }

    public void StartParry()
    {
        if (!CanParry) return;
        parryUntil = Time.time + 0.22f;
        nextParry = Time.time + 0.65f;
        attackCooldown = 0.34f;
        if (HasTargetFocus) TurnForAction(OpponentOffset, 0.11f, useRealTime: true);
        if (presentationPose != null) presentationPose.PrepareGuard(0.34f);
    }

    public bool DeflectMelee(Transform attacker)
    {
        bool guarding = (Fighter && Fighter.GuardActive) || Time.time < parryUntil;
        if (!guarding || IsDodging || health <= 0 || attacker == null) return false;
        Vector3 toward = Vector3.ProjectOnPlane(attacker.position - transform.position, Vector3.up);
        if (Vector3.Angle(transform.forward, toward) > DeflectArc) return false;
        parryUntil = -1f;
        counterEffectsUntil = Time.time + 1.5f;
        counterEffectsLeft = 2;
        Vector3 contact = transform.position + Vector3.up * 1.15f + transform.forward * 0.65f;
        ThroneRoomCombatImpact.Deflect(contact, transform.right);
        ThroneRoomDuelBurst.ParryRing(contact, toward);
        var deflected = attacker.GetComponent<Room06DuelTarget>();
        if (deflected) deflected.DeflectedByPlayer();
        ChapterCombat.EmitFeedback("guard", contact);
        return true;
    }

    bool CanStartAttack()
    {
        return health > 0 && !IsDodging && attackCooldown <= 0f && (director == null || !director.InteractionLocksPlayer) &&
            (director == null || (director.stage != ThroneRoomDirector.ChapterStage.FinalDialogue && !director.IsEnding));
    }

    Vector3 AimAttack()
    {
        Vector3 target = HasTargetFocus ? OpponentOffset : Vector3.zero;
        Vector3 heading = target.sqrMagnitude > 0.01f ? target.normalized : facing;
        TurnForAction(heading, 0.14f);
        return heading;
    }

    public void MeleeAttack()
    {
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
        Vector3 heading = AimAttack();
        bool counter = counterEffectsLeft > 0 && Time.time < counterEffectsUntil;
        if (counter) counterEffectsLeft--;
        if (presentationPose != null) presentationPose.PlayHunterAttack(blood: UsesBloodPact, counter: counter);
        ChapterCombat.EmitFeedback("swing", transform.position);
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
        StartCoroutine(ResolveMeleeStrike(sequence, counter, step, stepStart));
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
        if(delta.magnitude>attackRange+0.15f || Vector3.Angle(transform.forward,delta)>MeleeArc || !ChapterCombat.VisibleBetween(transform.position,boss.transform.position))yield break;
        Vector3 contact = boss.transform.position + Vector3.up * 1.15f - delta.normalized * 0.38f;
        ThroneRoomPresentation defender = boss.GetComponent<ThroneRoomPresentation>();
        bool silverCounter = counter && director != null && director.StanceChosen && !UsesBloodPact;
        bool hit = boss.TakeDamage(attackDamage + (silverCounter ? 4f : 0f));
        if (!hit && defender != null) contact = defender.GuardContactPoint;
        ThroneRoomCombatImpact.Spawn(contact,hit);
        if(hit)
        {
            if (counter && presentationPose != null) presentationPose.ShowCounterImpact(contact, delta);
            GainBlood(5);
            ChapterCombat.EmitFeedback("hit", contact);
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

    public void RangedAttack()
    {
        if(!CanStartAttack()||rangedCooldown>0f)return;
        attackCooldown=0.56f;
        rangedCooldown=0.82f;
        int sequence=++attackSequence;
        Vector3 heading = AimAttack();
        Vector3 toward = OpponentOffset;
        bool assist = toward.sqrMagnitude > 0.01f && (HasTargetFocus || Vector3.Angle(heading, toward) <= 9f);
        if (presentationPose != null && presentationPose.enabled) presentationPose.PlayRangedAttack();
        else if (Fighter && Fighter.Alive) Fighter.Request(CombatCommand.Light);
        StartCoroutine(ReleaseSilverBolt(sequence, assist ? boss : null));
    }

    System.Collections.IEnumerator ReleaseSilverBolt(int sequence, ChapelDuelTarget aimedTarget)
    {
        yield return new WaitForSeconds(ThroneRoomPresentation.RangedContact);
        if(sequence!=attackSequence||health<=0)yield break;
        Vector3 start=transform.position+Vector3.up*1.3f+transform.forward*0.55f+transform.right*0.2f;
        Vector3 end = aimedTarget != null && aimedTarget.CombatActive && aimedTarget.IsAlive
            ? aimedTarget.transform.position + Vector3.up * 1.15f : start + transform.forward * 18f;
        GameObject bolt = new GameObject("Silver Hunter Bolt");
        bolt.AddComponent<ThroneRoomSilverBolt>().Launch(start, end, aimedTarget, director, 10f);
    }

    public void TakeDamage(int amount, Transform attacker = null)
    {
        if (IsInvulnerable || health <= 0) return;
        counterEffectsLeft = 0;
        parryUntil = -1f;
        if (attacker == null && boss != null) attacker = boss.transform;
        ThroneRoomCombatImpact.Spawn(transform.position + Vector3.up * 1.1f, true, amount >= 18 ? 1.05f : 0.65f);
        health = Mathf.Max(0, health - amount);
        ChapterCombat.CommitPlayerDamage(health, attacker ? attacker.GetComponent<VampireCombatTest.CombatFighter>() : null);
    }

    public void GainBlood(int amount)
    {
        blood = Mathf.Clamp(blood + amount, 0, maxBlood);
    }

    public void RefillBlood(int amount)
    {
        GainBlood(amount);
        if (director != null) director.ShowMessage(Room06Localization.Pick("Blood reserve collected · BP +", "吸收血能储备 · 血能 +") + amount);
    }

    public void ResetForRetry()
    {
        leapElapsed = 0;
        if (presentationPose != null) presentationPose.ResetChapterPose();
        StopAllCoroutines(); Stop(true); counterEffectsLeft = 0; nextParry = 0; parryUntil = -1;
        attackSequence++; attackCooldown = rangedCooldown = bloodBurstCooldown = dodgeCooldown = dodgeTimer = 0;
        invulnerableTimer = 0; hitRecoilStarted = -10; manualVelocity = Vector3.zero;
    }

    public void RepositionForBloodAwakening()
    {
        SuspendForAltar();
        if (presentationPose != null) presentationPose.ResetLeap();
        Teleport(new Vector3(0, 0, 24.5f));
        facing = Vector3.forward; transform.rotation = Quaternion.identity;
        invulnerableTimer = 1.2f;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
