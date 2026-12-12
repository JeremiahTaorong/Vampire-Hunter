using System;
using UnityEngine;
using UnityEngine.AI;
using VampireCombatTest;
using Room06Duel;

public sealed partial class Room06Motion
{
    public Room06Combat ChapterCombat { get; private set; }
    public Room06Story ChapterStory { get; private set; }
    public CombatFighter Fighter { get; private set; }
    public CombatArena ChapterArena { get; private set; }
    public CombatFighter Target => ChapterArena && ChapterArena.Locked ? ChapterArena.Locked : (lockedTarget && lockedTarget.IsAlive ? lockedTarget.Fighter : null);
    public bool IsLocked => ChapterArena ? ChapterArena.Locked : (duelCamera && duelCamera.IsLocked);
    public bool HasPath => corners != null && corner < corners.Length;
    public Vector3 AimPoint => transform.position + facing * 3f;
    public Func<RaycastHit, bool> InteractClick;
    public Func<bool> InputBlocked, PointerBlocked;
    public ThroneRoomPresentation Presentation => null;
    public float RangedCooldown => Mathf.Max(0, rangedCooldown);
    public float ParryCooldown => Mathf.Max(0, nextParry - Time.time);
    public float BurstCooldown => Mathf.Max(0, bloodBurstCooldown);
    public int CounterCharges => Time.time < counterEffectsUntil ? counterEffectsLeft : 0;
    public bool NativeBusy => IsLeaping || (Fighter && (Fighter.State == CombatState.Roll || Fighter.State == CombatState.Hurt || Fighter.State == CombatState.Attack || Fighter.State == CombatState.Dead));
    Vector3? manualOverride;
    Vector3[] corners;
    int corner;
    float pathRebuildAt;
    bool pursue;
    NavMeshPath chapterPath;
    bool captured, uiReleased;
    float lookAfter;
    const string LeapClip = "Chapel Jump Chop";
    const float LeapDuration = .60f, LeapHeight = .82f;
    float leapElapsed, leapGroundY;
    bool IsLeaping => leapElapsed > 0f;
    public bool IsAirborne => IsLeaping && transform.position.y > leapGroundY + .15f;

    internal void BindLeap(AnimationClip clip)
    {
        if (!clip || Fighter.motion.Find(LeapClip) != null) return;
        var entries = Fighter.motion.library;
        Array.Resize(ref entries, entries.Length + 1);
        entries[entries.Length - 1] = new MotionEntry { key = LeapClip, clip = clip };
        Fighter.motion.library = entries;
    }

    public bool StartLeap()
    {
        if (!Fighter || !Fighter.Alive || !Fighter.weapon || !Fighter.weapon.equipped || !controller ||
            IsLeaping || (Fighter.State != CombatState.Free && Fighter.State != CombatState.Recovery) ||
            ChapterCombat.ChannelActive || (InputBlocked != null && InputBlocked()) ||
            Fighter.motion.Find(LeapClip) == null) return false;
        Stop();
        Fighter.moveInput = Vector3.zero;
        Fighter.SetGuardHeld(false);
        parryUntil = -1f;
        leapGroundY = transform.position.y;
        leapElapsed = .001f;
        Fighter.Gesture(LeapClip, .06f, rate: Fighter.motion.Length(LeapClip) / LeapDuration);
        return true;
    }

    void TickLeap(float dt)
    {
        leapElapsed = Mathf.Min(LeapDuration, leapElapsed + dt);
        float phase = leapElapsed / LeapDuration;
        float elevation = leapGroundY + LeapHeight * 4f * phase * (1f - phase) - transform.position.y;
        var collision = controller.Move(Vector3.up * elevation);
        if (phase < 1f && !(phase > .5f && (collision & CollisionFlags.Below) != 0)) return;
        leapElapsed = 0;
        if (!Fighter.Alive || (Fighter.State != CombatState.Intro && Fighter.State != CombatState.Free)) return;
        var target = ChapterCombat.Target;
        if (!target) return;
        Vector3 toward = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
        if (toward.magnitude <= 2.15f && Vector3.Angle(transform.forward, toward) <= 75f &&
            ChapterCombat.VisibleBetween(transform.position, target.transform.position))
        {
            var duelTarget = target.GetComponent<Room06DuelTarget>();
            if (duelTarget) duelTarget.TakeDamage(22f);
        }
    }

    public void Bind(CombatFighter hero, CombatArena arena, Camera camera, Room06Combat combat, Room06Story story)
    {
        Fighter = hero; ChapterArena = arena; ChapterCombat = combat; ChapterStory = story;
        director = combat.Context;
        cameraTransform = camera ? camera.transform : null;
        duelCamera = camera ? camera.GetComponent<Room06Camera>() : null;
        if (duelCamera) duelCamera.enabled = false;
        controller = GetComponent<CharacterController>();
        presentationPose = GetComponent<ThroneRoomPresentation>();
        if (presentationPose) presentationPose.enabled = false;
        chapterPath = new NavMeshPath();
        Fighter.enabled = true;
        if (Fighter.motion) Fighter.motion.enabled = true;
        if (Fighter.weapon) Fighter.weapon.enabled = true;
        Fighter.IncomingDamageOverride = null;
        CaptureCursor(false);
    }

    public DemoCamera DemoView { get; private set; }
    public void BindDemoCamera(DemoCamera cam) => DemoView = cam;
    public void CaptureCursor(bool value)
    {
        if (DemoView)
        {
            if (value) DemoView.CaptureMouse();
            else DemoView.ReleaseMouse(false);
            captured = value;
            return;
        }
        if (value && !captured) lookAfter = Time.unscaledTime + .08f;
        captured = value;
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
    }

    // Test and accessibility entry uses exactly the same camera-relative movement pipeline.
    public void SetManualInput(Vector3? input) { manualOverride = input; }
    public void Stop(bool clearTarget = false)
    {
        corners = null; corner = 0; clickMoveActive = false; pursue = false; manualVelocity = Vector3.zero;
        if (clearTarget) { lockedTarget = null; if (Fighter) Fighter.target = null; }
    }
    public void Teleport(Vector3 position)
    {
        Stop(true);
        bool active = controller && controller.enabled;
        if (active) controller.enabled = false;
        transform.position = position;
        if (active) controller.enabled = true;
        Physics.SyncTransforms();
    }
    public bool Approach(Vector3 point)
    {
        if (!Fighter || !Fighter.Alive || NativeBusy || (InputBlocked != null && InputBlocked())) return false;
        Stop(true); return Route(point);
    }
    bool Route(Vector3 point)
    {
        if (chapterPath == null) chapterPath = new NavMeshPath();
        if (!NavMesh.SamplePosition(transform.position, out var start, 1f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(point, out var end, 1.5f, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, chapterPath) ||
            chapterPath.status == NavMeshPathStatus.PathInvalid) return false;
        corners = chapterPath.corners; corner = 1; clickMoveActive = true;
        return chapterPath.status == NavMeshPathStatus.PathComplete;
    }
    public void SelectEnemy(CombatFighter selected, bool chase = true)
    {
        Stop(); lockedTarget = selected && selected.Alive ? selected.GetComponent<Room06DuelTarget>() : null;
        Fighter.target = selected; pursue = chase && lockedTarget;
        if (lockedTarget) { facing = Vector3.ProjectOnPlane(lockedTarget.transform.position - transform.position, Vector3.up).normalized; pathRebuildAt = 0; }
    }
    void FollowChapterPath(float dt)
    {
        if (pursue && lockedTarget && lockedTarget.IsAlive)
        {
            Vector3 offset = Vector3.ProjectOnPlane(lockedTarget.transform.position - transform.position, Vector3.up);
            if (offset.magnitude < attackRange * .8f && ChapterCombat.VisibleBetween(transform.position, lockedTarget.transform.position))
            { corners = null; facing = offset.normalized; return; }
            if (Time.time >= pathRebuildAt)
            { Route(lockedTarget.transform.position - offset.normalized * 1.15f); pathRebuildAt = Time.time + .3f; }
        }
        while (HasPath && Vector3.ProjectOnPlane(corners[corner] - transform.position, Vector3.up).magnitude < .2f) corner++;
        if (!HasPath) return;
        Vector3 step = Vector3.ProjectOnPlane(corners[corner] - transform.position, Vector3.up);
        facing = step.normalized;
        if (Fighter && Fighter.enabled)
            Fighter.moveInput = facing;
        else
            controller.Move(Vector3.ClampMagnitude(step, moveSpeed * dt));
    }
    public bool Request(CombatCommand command)
    {
        if (!Fighter || !Fighter.Alive) return false;
        return Fighter.Request(command);
    }
    bool ReceiveAttack(CombatFighter attacker, float amount, bool heavy, bool unblockable)
    {
        if (health <= 0 || ChapterCombat.InputBlocked) return false;
        if (IsInvulnerable) { ChapterCombat.NotifyPerfectDodge(); return false; }
        if (!unblockable && attacker && DeflectMelee(attacker.transform)) return false;
        TakeDamage(Mathf.CeilToInt(amount), attacker ? attacker.transform : null);
        return true;
    }
    public bool TryBloodMist(Vector3 direction)
    {
        if (!ChapterCombat || health <= 0 || IsDodging || IsLeaping || (director != null && director.InteractionLocksPlayer) ||
            (presentationPose && (presentationPose.IsReacting || presentationPose.InLeap))) return false;
        direction.y = 0; if (direction.sqrMagnitude < .01f) direction = facing;
        if (!ChapterCombat.ResolveBloodMist(direction.normalized)) return false;
        attackSequence++; bufferedSequence = -1; parryUntil = -1; Stop();
        if (presentationPose) presentationPose.CancelAttack();
        facing = direction.normalized; invulnerableTimer = .16f;
        return true;
    }
    bool burstWindingUp;
    public bool TryBloodBurst()
    {
        if (!ChapterCombat || !ChapterCombat.CameraEncounterActive || !CanStartAttack() || burstWindingUp ||
            (presentationPose && presentationPose.IsAttacking) || bloodBurstCooldown > 0) return false;
        int cost = ChapterStory.BloodBurstCost;
        if (blood < cost) { director.ShowMessage(Room06Localization.Pick("Not enough BP for Blood Burst.", "血能不足，无法施放血潮。")); return false; }
        int sequence = ++attackSequence;
        StartCoroutine(WindupAndReleaseBloodBurst(sequence));
        return true;
    }

    System.Collections.IEnumerator WindupAndReleaseBloodBurst(int sequence)
    {
        burstWindingUp = true;
        Room06CombatEffect.Ring(transform.position, 1.1f, new Color(1f, .12f, .28f), HunterRules.BloodBurstWindup);
        float started = Time.time;
        while (Time.time - started < HunterRules.BloodBurstWindup)
        {
            if (sequence != attackSequence || health <= 0 || IsDodging || IsLeaping || (Fighter && Fighter.State == CombatState.Hurt))
            {
                // R46/R47: Interrupted before Release => zero BP, zero C, zero CD.
                burstWindingUp = false;
                yield break;
            }
            yield return null;
        }
        burstWindingUp = false;
        if (sequence != attackSequence || health <= 0 || !ChapterCombat || !ChapterCombat.CameraEncounterActive) yield break;
        int cost = ChapterStory.BloodBurstCost;
        if (blood < cost) yield break;
        bool empowered = UsesBloodPact;
        blood -= cost;
        bloodBurstCooldown = HunterRules.BloodBurstCooldown;
        int corruption = empowered ? HunterRules.BloodBurstPactCorruption : HunterRules.BloodBurstCorruption;
        director.AddPendingCorruption(corruption);
        ThroneRoomDuelBurst.GroundWave(transform.position, new Color(1f, .09f, .28f, 1.55f), HunterRules.BloodBurstRadius, .39f);
        if (empowered) ThroneRoomDuelBurst.GroundWave(transform.position, new Color(1f, .48f, .24f, 1.14f), 4.4f, .29f);
        float damage = ChapterCombat.ScalePlayerDamage(empowered ? HunterRules.BloodBurstPactDamage : HunterRules.BloodBurstDamage);
        foreach (var enemy in ChapterCombat.Enemies)
        {
            if (!enemy || !enemy.Alive || HorizontalDistance(transform.position, enemy.transform.position) > HunterRules.BloodBurstRadius ||
                !ChapterCombat.VisibleBetween(transform.position, enemy.transform.position)) continue;
            var target = enemy.GetComponent<Room06DuelTarget>();
            if (target) target.TakeDamage(damage);
        }
        ChapterCombat.EmitFeedback("blood", transform.position);
        director.ShowMessage(Room06Localization.Pick("Blood Burst · BP −" + cost, "血爆 · 血能 −" + cost));
    }
}
