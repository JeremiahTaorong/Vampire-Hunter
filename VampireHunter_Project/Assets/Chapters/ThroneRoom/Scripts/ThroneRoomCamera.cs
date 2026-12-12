using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace VampireHunter.Finale
{

[DefaultExecutionOrder(-10)]
public class ThroneRoomCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 7.5f, -8f);
    public Vector3 lookAhead = new Vector3(0f, 2f, 6.5f);
    public float smooth = 6f;
    public float touchMoveSensitivity = 0.012f;
    public float mouseMoveSensitivity = 0.12f;
    public float scrollMoveSensitivity = 1.5f;

    [Header("Camera safety bounds")]
    public float minimumHorizontalDistance = 8f;
    public float maximumHorizontalDistance = 32f;
    public float minimumHeight = 3.5f;
    public float maximumHeight = 12.5f;

    public bool IsInspectingAltar { get; private set; }
    public bool IsFramingMentor { get; private set; }
    public bool IsFramingEntryGate { get; private set; }
    public bool IsTransitioning { get; private set; }
    const float TransitionDuration=0.65f;
    float transitionStarted, savedFov, savedNearClip;
    Vector3 transitionPosition, inspectionPosition, destination;
    Quaternion transitionRotation, inspectionRotation, destinationRotation;
    float transitionFov,destinationFov;
    Camera view;
    readonly Dictionary<Renderer,ShadowCastingMode> hiddenRenderers=new Dictionary<Renderer,ShadowCastingMode>();

    public void EnterAltarView(Transform altar)
    {
        if(altar==null||target==null||IsInspectingAltar)return;
        kick=kickVelocity=Vector3.zero;fovKick=0;
        view=GetComponent<Camera>();
        savedFov=view.fieldOfView;savedNearClip=view.nearClipPlane;
        Transform surface=altar.Find("Altar dark work surface");
        Vector3 focus=surface!=null?surface.position:altar.position+Vector3.up*0.8f;
        inspectionPosition=target.position+Vector3.up*1.58f;
        Vector3 toward=focus-target.position;toward.y=0f;
        if(toward.sqrMagnitude>0.01f)target.rotation=Quaternion.LookRotation(toward);
        inspectionRotation=Quaternion.LookRotation(focus-inspectionPosition,Vector3.up);
        foreach(Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            hiddenRenderers[renderer]=renderer.shadowCastingMode;
            renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
        }
        IsInspectingAltar=true;
        view.nearClipPlane=0.045f;
        StartTransition(inspectionPosition,inspectionRotation,54f);
    }

    bool showingStandoff;
    Vector3 shotFrom, shotTo, shotFocus;
    float shotStarted, shotDuration;
    GameObject entryShotLighting;
    Light entryPassageLight;
    ThroneRoomEntryGate framedEntryGate;
    float entryGateImpactAt;
    const float EntryPassageIntensity = 4.75f;

    public void ShowEntryGate(ThroneRoomEntryGate entryGate, float titleDuration)
    {
        Transform gate = entryGate.transform;
        // The gate's local forward points into the hall.
        Vector3 focus = gate.TransformPoint(new Vector3(0f, 2.44f, 0.55f));
        Vector3 from = gate.TransformPoint(new Vector3(2.85f, 0.96f, 6.2f));
        Vector3 to = gate.TransformPoint(new Vector3(2.36f, 0.79f, 5.18f));
        entryGateImpactAt = float.NegativeInfinity;
        framedEntryGate = entryGate;
        IsFramingEntryGate = true;
        SetCinematicShot(focus, from, to, 50f, titleDuration + 3.36f);
        entryShotLighting = new GameObject("Entrance shot lighting");
        entryShotLighting.transform.SetParent(gate, false);
        Light warm = MakeEntryShotLight("Hall torch bounce", new Vector3(2.4f, 3.25f, 3.2f),
            new Color(1f, 0.62f, 0.35f), 4.45f, 10f);
        warm.type = LightType.Spot;
        warm.spotAngle = 96f;
        warm.transform.rotation = Quaternion.LookRotation(focus - warm.transform.position);
        entryPassageLight = MakeEntryShotLight("Passage cool light", new Vector3(-0.7f, 2.3f, -2.15f),
            new Color(0.48f, 0.68f, 1f), EntryPassageIntensity, 8f);
    }

    public void ReactToEntryGateImpact()
    {
        if (IsFramingEntryGate) entryGateImpactAt = Time.unscaledTime;
    }

    void ApplyEntryGateImpact(ref Vector3 position, ref Vector3 focus)
    {
        float age = Time.unscaledTime - entryGateImpactAt;
        if (age >= 0.32f) return;

        float recoil = Mathf.Sin(age * 52f) * Mathf.Exp(-age * 15f);
        position += ((position - focus).normalized * 0.14f + Vector3.up * 0.09f) * recoil;
        focus += Vector3.up * (0.13f * recoil);
    }

    public void ShowMentorConversation(Transform mentor, float fieldOfView)
    {
        if (target == null || mentor == null) return;
        Vector3 focus = mentor.position + mentor.forward * 0.55f + Vector3.up * 1.28f;
        Vector3 desired = focus + mentor.forward * 4.5f + mentor.right * 1.62f + Vector3.up * 0.43f;
        SetConversationShot(focus - Vector3.up * 0.23f, desired,
            desired - mentor.right * 0.36f - mentor.forward * 0.19f, fieldOfView);
    }

    public void ShowArrivalConversation(Transform mentor)
    {
        if (target == null || mentor == null) return;
        Vector3 axis = Vector3.ProjectOnPlane(mentor.position - target.position, Vector3.up).normalized;
        if (axis.sqrMagnitude < 0.01f) axis = target.forward;
        Vector3 side = Vector3.Cross(Vector3.up, axis);
        Vector3 focus = Vector3.Lerp(target.position, mentor.position, 0.3f) + Vector3.up * 1.47f;
        Vector3 from = target.position - axis * 3.45f + side * 2.05f + Vector3.up * 2.17f;
        SetConversationShot(focus, from, from + axis * 0.29f, 54f);
    }

    public void ShowHunterConversation()
    {
        if (target == null) return;
        Vector3 focus = target.position + Vector3.up * 1.43f;
        Vector3 from = focus + target.forward * 2.8f + target.right * 1.17f + Vector3.up * 0.21f;
        SetConversationShot(focus, from, from - target.right * 0.21f, 43f);
    }

    void SetConversationShot(Vector3 focus, Vector3 from, Vector3 to, float fieldOfView)
    {
        EndEntryGateShot();
        IsFramingMentor = true;
        SetCinematicShot(focus, from, to, fieldOfView, 7f);
    }

    Light MakeEntryShotLight(string label, Vector3 localPosition, Color color, float intensity, float range)
    {
        var light = new GameObject(label).AddComponent<Light>();
        light.transform.SetParent(entryShotLighting.transform, false);
        light.transform.localPosition = localPosition;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    void EndEntryGateShot()
    {
        IsFramingEntryGate = false;
        if (entryShotLighting == null) return;
        entryShotLighting.SetActive(false);
        Destroy(entryShotLighting);
        entryShotLighting = null;
        entryPassageLight = null;
        framedEntryGate = null;
    }

    void SetCinematicShot(Vector3 focus, Vector3 from, Vector3 to, float fieldOfView, float duration)
    {
        IsInspectingAltar = IsTransitioning = false;
        RestorePlayerVisibility();
        shotFocus = focus;
        shotFrom = AvoidGeometry(focus, from);
        shotTo = AvoidGeometry(focus, to);
        shotStarted = Time.unscaledTime;
        shotDuration = duration;
        SetStableView(shotFrom, shotFocus, fieldOfView);
    }

    public void EndMentorConversation()
    {
        if (!IsFramingMentor && !IsFramingEntryGate) return;
        IsFramingMentor = false;
        EndEntryGateShot();
        followedPosition = target.position;
        DesiredView(out Vector3 position, out Vector3 focus, out float fov);
        SetStableView(position, focus, fov);
    }

    void SetStableView(Vector3 position, Vector3 focus, float fov)
    {
        stablePosition = position;
        stableRotation = Quaternion.LookRotation(focus - position);
        stableFov = fov;
        transform.SetPositionAndRotation(stablePosition, stableRotation);
        view.fieldOfView = fov;
    }

    public void ShowStandoff(Transform mentor)
    {
        framingBloodPact = false;
        IsInspectingAltar = IsFramingMentor = IsTransitioning = false;
        if (MouseLookActive) SetMouseCaptured(false);
        EndEntryGateShot();
        RestorePlayerVisibility();
        Vector3 focus = (target.position + mentor.position) * 0.5f + Vector3.up * 1.05f;
        Vector3 position = AvoidGeometry(focus, focus + target.right * 4.8f - target.forward * 2.15f + Vector3.up * 0.65f);
        SetStableView(position, focus, 46f);
        followedPosition = target.position;
        orbitYaw = target.eulerAngles.y;
        showingStandoff = true;
    }

    bool framingBloodPact;
    bool framingAwakening;
    Vector3 awakeningReturnFrom;
    Quaternion awakeningReturnRotation;
    float awakeningReturnFov;

    public void BeginAwakeningShot()
    {
        framingAwakening = true;
        kick = kickVelocity = Vector3.zero;
        fovKick = parryFraming = lockAimYaw = 0f;
        orbitYaw = target.eulerAngles.y;
        movementYawOffset = 0f;
    }

    public void FrameAwakening(Vector3 position, Vector3 focus, float fov)
    {
        SetStableView(AvoidGeometry(focus, position), focus, fov);
    }

    public void BeginAwakeningReturn()
    {
        awakeningReturnFrom = stablePosition;
        awakeningReturnRotation = stableRotation;
        awakeningReturnFov = stableFov;
    }

    public void FrameAwakeningReturn(float weight)
    {
        DesiredView(out Vector3 position, out Vector3 focus, out float fov);
        stablePosition = AvoidGeometry(PlayerAnchor, Vector3.Lerp(awakeningReturnFrom, position, weight));
        stableRotation = Quaternion.Slerp(awakeningReturnRotation, Quaternion.LookRotation(focus - position), weight);
        stableFov = Mathf.Lerp(awakeningReturnFov, fov, weight);
        transform.SetPositionAndRotation(stablePosition, stableRotation);
        view.fieldOfView = stableFov;
    }

    public void FinishAwakeningShot()
    {
        followedPosition = target.position;
        DesiredView(out Vector3 position, out Vector3 focus, out float fov);
        SetStableView(position, focus, fov);
        framingAwakening = false;
    }

    public void ShowBloodPact()
    {
        if (target == null) return;
        IsFramingMentor = false;
        EndEntryGateShot();
        framingBloodPact = true;
        Vector3 focus = target.TransformPoint(new Vector3(0.08f, 1.09f, 0.16f));
        Vector3 from = focus + target.right * 1.67f + target.forward * 3.55f + Vector3.up * 0.62f;
        Vector3 to = from - target.right * 0.24f - target.forward * 0.38f - Vector3.up * 0.11f;
        SetCinematicShot(focus, from, to, 43f, 2.52f);
    }

    public void EndStandoff()
    {
        if (!showingStandoff) return;
        showingStandoff = false;
        DesiredView(out Vector3 position, out Vector3 focus, out float fov, true);
        StartTransition(position, Quaternion.LookRotation(focus - position), fov);
    }

    public void ExitAltarView()
    {
        if(!IsInspectingAltar)return;
        IsInspectingAltar=false;
        DesiredView(out Vector3 position,out Vector3 focus,out float fov);
        StartTransition(position,Quaternion.LookRotation(focus-position),savedFov);
    }

    void StartTransition(Vector3 position,Quaternion rotation,float fov)
    {
        transitionPosition=transform.position;transitionRotation=transform.rotation;
        destination=position;destinationRotation=rotation;
        transitionFov=view.fieldOfView;destinationFov=fov;
        transitionStarted=Time.unscaledTime;IsTransitioning=true;
    }

    void RestorePlayerVisibility()
    {
        foreach(var entry in hiddenRenderers)if(entry.Key!=null)entry.Key.shadowCastingMode=entry.Value;
        hiddenRenderers.Clear();
        if(view!=null && savedNearClip>0f)view.nearClipPlane=savedNearClip;
    }

    void OnDisable()
    {
        if (MouseLookActive) SetMouseCaptured(false);
        EndEntryGateShot();
        RestorePlayerVisibility();
        if (hunterRim != null) hunterRim.enabled = false;
        if (mentorRim != null) mentorRim.enabled = false;
    }

    void OnDestroy()
    {
        if (hunterRim != null) Destroy(hunterRim.gameObject);
        if (mentorRim != null) Destroy(mentorRim.gameObject);
    }

    void Start()
    {
        view=GetComponent<Camera>();
        opponent=FindObjectOfType<ThroneRoomBoss>();
        director=FindObjectOfType<ThroneRoomDirector>();
        followedPosition = target.position;
        DesiredView(out Vector3 position,out Vector3 focus,out float fov);
        stablePosition=position;stableRotation=Quaternion.LookRotation(focus-position);
        transform.SetPositionAndRotation(stablePosition,stableRotation);stableFov=fov;view.fieldOfView=fov;
    }

    [Header("Third person duel camera")]
    public float explorationDistance=4.8f;
    public float duelDistance = 5.4f;
    public float shoulderOffset=1.35f;
    public float orbitPitch=12f;
    public float orbitSensitivity=2.5f;
    public float impactScale=1f;
    public bool IsLocked => lockEnabled && IsDuel;
    public Transform LockedTarget => IsLocked ? opponent.transform : null;
    public Vector3 LastImpactOffset { get; private set; }
    public float ImpactFovOffset => fovKick;
    ThroneRoomBoss opponent;
    ThroneRoomDirector director;
    Light hunterRim, mentorRim;
    float duelStarted, parryFraming;
    float bloodLockBreakTime = float.NegativeInfinity;
    float deflectionCloseUntil = float.NegativeInfinity;
    Vector3 brokenSealPoint, deflectionPoint;
    bool lockEnabled, wasDuel;
    bool wantsMouseCapture = true;
    public bool MouseLookActive { get; private set; }

    void Update()
    {
        if (target == null || (director != null && director.InteractionLocksPlayer))
        {
            if (MouseLookActive) SetMouseCaptured(false);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Tab)) wantsMouseCapture = !wantsMouseCapture;
        if (Input.GetMouseButtonDown(2) && IsDuel)
        {
            SetLock(!IsLocked);
            wantsMouseCapture = true;
        }

        if (MouseLookActive != wantsMouseCapture ||
            (wantsMouseCapture && Cursor.lockState != CursorLockMode.Locked))
            SetMouseCaptured(wantsMouseCapture);
    }

    void SetMouseCaptured(bool captured)
    {
        MouseLookActive = captured;
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }
    float orbitYaw,lockAimYaw,lockYawVelocity,fovKick,stableFov;
    Vector3 followedPosition,stablePosition,kick,kickVelocity;
    Quaternion stableRotation;
    const float MinimumFollowClearance = 2.2f;
    static readonly float[] ClearanceAngles = { 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 180f };
    bool IsDuel => opponent!=null && opponent.CombatActive && opponent.IsAlive && director!=null && director.stage==ThroneRoomDirector.ChapterStage.BossFight;

    public void SetLock(bool enabled)
    {
        lockEnabled=enabled;
    }

    // Per-camera spring: no global time-scale changes, no change to hitboxes or movement.
    public void Pulse(Vector3 contact,float strength=0.6f,float fov=-2f)
    {
        if(!IsDuel || IsInspectingAltar || IsTransitioning || impactScale<=0)return;
        Vector3 direction=transform.InverseTransformDirection(contact-transform.position).normalized;
        float side=direction.x>=0?1:-1;
        kickVelocity+=new Vector3(-side*0.70f,0.30f,-1.60f)*strength*impactScale;
        kickVelocity=Vector3.ClampMagnitude(kickVelocity,5f);
        fovKick=Mathf.Clamp(fov*impactScale*0.55f,-3f,3.5f);
    }

    public void FrameBloodLockBreak(Vector3 point)
    {
        brokenSealPoint = point;
        bloodLockBreakTime = Time.unscaledTime;
        Pulse(point, 0.8f, 0f);
    }

    public void FrameDeflection(Vector3 point)
    {
        if (!IsDuel) return;
        deflectionPoint = point;
        deflectionCloseUntil = Time.unscaledTime + 0.095f;
        Pulse(point, 0.87f, -2.15f);
    }

    float movementYawOffset;

    public void AlignMovementToView()
    {
        Vector3 forward = Vector3.ProjectOnPlane(stableRotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude > 0.001f)
            movementYawOffset = Mathf.DeltaAngle(orbitYaw, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
    }

    public Vector3 MovementDirection(Vector3 input)
    {
        // Pan and impact offset the view, but only a player-controlled orbit turns the input axes.
        float yaw = orbitYaw + movementYawOffset;
        return Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(input, 1f);
    }

    void AdjustZoom(float scroll)
    {
        if (scroll == 0f) return;
        if (IsLocked) duelDistance = Mathf.Clamp(duelDistance - scroll * 1.6f, 4.3f, 8.2f);
        else explorationDistance = Mathf.Clamp(explorationDistance - scroll * 2f, 3.8f, 7f);
    }

    void UpdateLockAim(Vector3 cameraPosition, Vector3 playerFocus, float dt)
    {
        if (IsLocked)
        {
            lockAimYaw = 0f;
            return;
        }
        lockAimYaw = Mathf.Lerp(lockAimYaw, 0f, 1f - Mathf.Exp(-7f * dt));
    }

    void DesiredView(out Vector3 position,out Vector3 focus,out float fov, bool enteringDuel = false)
    {
        bool locked = enteringDuel || IsLocked;
        Vector3 forward = Quaternion.Euler(0f, orbitYaw, 0f) * Vector3.forward;
        Vector3 anchor = PlayerAnchor;
        float distance = locked ? duelDistance : explorationDistance;
        float pitch = orbitPitch + (locked ? 3f : 0f);
        float rise = Mathf.Tan(pitch * Mathf.Deg2Rad) * distance;
        float shoulder = locked ? shoulderOffset * 1.5f : shoulderOffset;
        fov = locked ? 62f : 58f;
        focus = anchor + forward * (locked ? 0.9f : 0.55f);
        if (IsLocked && opponent != null)
            focus = Vector3.Lerp(focus, opponent.transform.position + Vector3.up * 1.15f, 0.7f);
        position = anchor - forward * (distance - 0.55f) + Vector3.Cross(Vector3.up, forward) * shoulder + Vector3.up * rise;
        position.x=Mathf.Clamp(position.x,-16.8f,16.8f);
        position.z=Mathf.Clamp(position.z,-16.8f,16.6f);
        position.y=Mathf.Max(position.y,target.position.y+0.75f);
        Vector3 clear = ClearFollowPosition(position);
        if (locked)
        {
            float desiredDistance = Vector3.Distance(anchor, position);
            float availableDistance = Vector3.Distance(anchor, clear);
            if (desiredDistance > 0.01f)
                fov += 4f * Mathf.InverseLerp(0.85f, 0.40f, availableDistance / desiredDistance);
        }
        position = clear;
    }

    Vector3 PlayerAnchor => target.position + Vector3.up * 1.30f;

    bool NeedsFollowClearance(Vector3 position) =>
        (position - PlayerAnchor).sqrMagnitude < MinimumFollowClearance * MinimumFollowClearance;

    Vector3 ClearFollowPosition(Vector3 desired)
    {
        Vector3 anchor = PlayerAnchor;
        Vector3 proposed = AvoidGeometry(anchor, desired);
        if (!NeedsFollowClearance(proposed)) return proposed;

        // Look around the obstruction before letting the camera move inside the hunter.
        Vector3 offset = desired - anchor;
        Vector3 furthest = proposed;
        foreach (float angle in ClearanceAngles)
        {
            Vector3 candidate = AvoidGeometry(anchor, anchor + Quaternion.AngleAxis(angle, Vector3.up) * offset);
            if (!NeedsFollowClearance(candidate)) return candidate;
            if ((candidate - anchor).sqrMagnitude > (furthest - anchor).sqrMagnitude) furthest = candidate;
        }
        return furthest;
    }

    Vector3 AvoidGeometry(Vector3 focus,Vector3 desired)
    {
        Vector3 delta=desired-focus;
        float length=delta.magnitude;
        if(length<0.01f)return desired;
        float clear=length;
        foreach(RaycastHit hit in Physics.SphereCastAll(focus,0.22f,delta/length,length,~0,QueryTriggerInteraction.Ignore))
        {
            Transform t=hit.collider.transform;
            if(t.IsChildOf(target) || (opponent!=null&&t.IsChildOf(opponent.transform)))continue;
            clear=Mathf.Min(clear,Mathf.Max(0.4f,hit.distance-0.12f));
        }
        return focus+delta/length*clear;
    }

    void LateUpdate()
    {
        if(target==null || showingStandoff || framingAwakening || FieldNotesJournal.BlocksInput || DemoPauseMenu.BlocksInput)return;
        if (IsFramingMentor || IsFramingEntryGate || framingBloodPact)
        {
            float slide = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, shotDuration, Time.unscaledTime - shotStarted));
            Vector3 cinematicPosition = Vector3.Lerp(shotFrom, shotTo, slide);
            Vector3 cinematicFocus = shotFocus;
            if (IsFramingEntryGate)
            {
                if (entryPassageLight != null && framedEntryGate != null)
                    entryPassageLight.intensity = Mathf.Lerp(EntryPassageIntensity, 1.35f, framedEntryGate.Closure * framedEntryGate.Closure);
                ApplyEntryGateImpact(ref cinematicPosition, ref cinematicFocus);
            }
            SetStableView(cinematicPosition, cinematicFocus, stableFov);
            return;
        }
        if(IsTransitioning)
        {
            followedPosition = target.position;
            float t=Mathf.Clamp01((Time.unscaledTime-transitionStarted)/TransitionDuration);
            float ease=Mathf.SmoothStep(0,1,t);
            transform.SetPositionAndRotation(Vector3.Lerp(transitionPosition,destination,ease),Quaternion.Slerp(transitionRotation,destinationRotation,ease));
            view.fieldOfView=Mathf.Lerp(transitionFov,destinationFov,ease);
            if(t>=1)
            {
                IsTransitioning=false;
                stablePosition=transform.position;stableRotation=transform.rotation;stableFov=view.fieldOfView;
                if(!IsInspectingAltar)RestorePlayerVisibility();
            }
            return;
        }
        if(IsInspectingAltar){transform.SetPositionAndRotation(inspectionPosition,inspectionRotation);return;}
        if (IsDuel && !wasDuel) duelStarted = Time.unscaledTime;
        if (!IsDuel) lockEnabled = false;
        wasDuel=IsDuel;
        UpdateDuelLighting();
        Vector2 look = Vector2.zero;
        if (MouseLookActive && (director == null || !director.InteractionLocksPlayer))
        {
            look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * orbitSensitivity;
            if (!IsLocked) orbitYaw += look.x;
            orbitPitch = Mathf.Clamp(orbitPitch - look.y, 6f, 32f);
            if (!IsLocked) AdjustZoom(Input.mouseScrollDelta.y);
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (IsLocked && opponent != null)
        {
            Vector3 toOpponent = opponent.transform.position - target.position;
            toOpponent.y = 0f;
            if (toOpponent.sqrMagnitude > 0.25f)
            {
                float targetYaw = Mathf.Atan2(toOpponent.x, toOpponent.z) * Mathf.Rad2Deg;
                orbitYaw = Mathf.SmoothDampAngle(orbitYaw, targetYaw, ref lockYawVelocity, 0.06f, 540f, dt);
            }
            movementYawOffset = 0f;
        }
        else lockYawVelocity = 0f;
        DesiredView(out Vector3 desired,out Vector3 focus,out float baseFov);
        bool deflectionContact = IsDuel && Time.unscaledTime < deflectionCloseUntil;
        bool parryBeat = IsDuel && (opponent.ParryFocusActive || deflectionContact);
        parryFraming = Mathf.MoveTowards(parryFraming, parryBeat ? 1f : 0f, dt * (parryBeat ? 9f : 5.4f));
        if (parryFraming > 0f && opponent != null)
        {
            Vector3 centre = (target.position + opponent.transform.position) * 0.5f + Vector3.up * 1.25f;
            if (deflectionContact) centre = Vector3.Lerp(centre, deflectionPoint, 0.45f);
            Vector3 axis = Vector3.ProjectOnPlane(opponent.transform.position - target.position,Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up,axis);
            if (Vector3.Dot(desired - centre,side) < 0f) side = -side;
            Vector3 close = centre + side * 2.9f - axis * 2.0f + Vector3.up * 0.53f;
            desired = Vector3.Lerp(desired,AvoidGeometry(centre,close),parryFraming);
            focus = Vector3.Lerp(focus,centre,parryFraming);
            baseFov = Mathf.Lerp(baseFov,42f,parryFraming);
        }
        float blend=1-Mathf.Exp(-(IsLocked ? 14f : smooth)*dt);
        // Carry the rig with the player immediately. Damping applies to orbit, zoom and obstacle clearance.
        stablePosition += target.position - followedPosition;
        followedPosition = target.position;
        stablePosition=Vector3.Lerp(stablePosition,desired,blend);
        stablePosition=AvoidGeometry(PlayerAnchor,stablePosition);
        if (NeedsFollowClearance(stablePosition)) stablePosition = ClearFollowPosition(desired);
        UpdateLockAim(stablePosition, focus, dt);
        Quaternion rotation=Quaternion.AngleAxis(lockAimYaw,Vector3.up)*Quaternion.LookRotation(focus-stablePosition);
        stableRotation=Quaternion.Slerp(stableRotation,rotation,1-Mathf.Exp(-(IsLocked ? 18f : 10f)*dt));
        float remaining=dt;
        while(remaining>0)
        {
            float sub=Mathf.Min(remaining,0.008f);
            kickVelocity+=(-kick*240f-kickVelocity*25f)*sub;
            kick+=kickVelocity*sub;remaining-=sub;
        }
        kick=Vector3.ClampMagnitude(kick,0.25f);
        fovKick*=Mathf.Exp(-11f*dt);
        LastImpactOffset=kick;
        stableFov=Mathf.Lerp(stableFov,baseFov,blend);
        Vector3 renderedPosition = stablePosition + stableRotation * kick;
        Quaternion renderedRotation = stableRotation * Quaternion.Euler(kick.y * 4f, 0f, -kick.x * 5f);
        float renderedFov = stableFov + fovKick;
        if (IsLocked && look.sqrMagnitude < 0.001f && !parryBeat)
            ComposeBloodLockBreak(focus, ref renderedPosition, ref renderedRotation, ref renderedFov);
        Vector3 clearPosition = AvoidGeometry(PlayerAnchor, renderedPosition);
        if (NeedsFollowClearance(clearPosition)) clearPosition = stablePosition;
        transform.SetPositionAndRotation(clearPosition, renderedRotation);
        view.fieldOfView=Mathf.Clamp(renderedFov,52f - 12f * parryFraming,75f);
    }

    void ComposeBloodLockBreak(Vector3 followFocus, ref Vector3 position, ref Quaternion rotation, ref float fov)
    {
        float age = Time.unscaledTime - bloodLockBreakTime;
        if (age >= 0.57f) return;

        float strength = Mathf.SmoothStep(0f, 1f, age / 0.12f)
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.57f, age)));
        Vector3 back = Vector3.ProjectOnPlane(stablePosition - PlayerAnchor, Vector3.up).normalized;
        position += (back * 0.91f + Vector3.up * 0.43f) * strength;
        Vector3 aim = Vector3.Lerp(followFocus, brokenSealPoint + Vector3.up * 0.24f, 0.25f);
        rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(aim - position), strength);
        fov += 3.4f * strength;
    }

    void UpdateDuelLighting()
    {
        if (!IsDuel)
        {
            if (hunterRim != null) hunterRim.enabled = false;
            if (mentorRim != null) mentorRim.enabled = false;
            return;
        }

        if (hunterRim == null)
            hunterRim = CreateRimLight(target, "Hunter Cool Rim", new Vector3(1.1f, 2.05f, 0.6f));
        if (mentorRim == null)
            mentorRim = CreateRimLight(opponent.transform, "Elias Warm Rim", new Vector3(0.9f, 2.15f, 0.2f));

        float fade = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - duelStarted) / 0.8f);
        bool bloodForm = opponent.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening;
        hunterRim.enabled = mentorRim.enabled = true;
        hunterRim.color = new Color(0.48f, 0.68f, 1f);
        mentorRim.color = bloodForm ? new Color(1f, 0.22f, 0.20f) : new Color(1f, 0.63f, 0.34f);
        hunterRim.intensity = 1.45f * fade;
        mentorRim.intensity = (bloodForm ? 2.1f : 1.7f) * fade;
    }

    static Light CreateRimLight(Transform actor, string name, Vector3 offset)
    {
        var source = new GameObject(name);
        source.transform.SetParent(actor, false);
        source.transform.localPosition = offset;
        Light rim = source.AddComponent<Light>();
        rim.type = LightType.Point;
        rim.range = 3.6f;
        rim.shadows = LightShadows.None;
        return rim;
    }
}
}
