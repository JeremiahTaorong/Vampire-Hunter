using UnityEngine;

public partial class DemoCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 10, -10);

    [Header("Orbit view")]
    public bool orbit;
    public float startYaw = 90f;
    public float startPitch = 10f;
    public float startDistance = 5.8f;
    public float maxDistance = 9f;
    public Vector3 shoulder = new Vector3(.45f, 1.48f, .35f);
    const float MinDistance = 3.2f;
    const float CameraRadius = .24f;
    readonly RaycastHit[] obstacles = new RaycastHit[32];
    float yaw, pitch, distance, boom, hallDistance;
    CourtyardLibraryConnection libraryConnection;
    Transform libraryCameraTarget;
    Transform passagePlane, oppositePlane;
    float passageHalfWidth, oppositeHalfWidth;
    // Doorway art can be in front of a solid navigation boundary. Keep the
    // live third-person camera on the room side without blocking travel or rays.
    internal void SetPassagePlane(Transform gate,float halfWidth)
    {
        if (passagePlane && passagePlane!=gate)
        {
            oppositePlane=passagePlane;
            oppositeHalfWidth=passageHalfWidth;
        }
        passagePlane=gate;passageHalfWidth=halfWidth;
    }
    public float LibraryPullback => hallDistance;
    bool initialized, captured, pointerInside, resumeCaptureAfterBlock;
    Vector2 lastPointer;
    internal VampireCombatTest.CombatArena ChapterCombat;
    public System.Func<bool> ExternalInputBlocked, ExternalPointerBlocked;
    internal System.Func<bool> ExternalPoseOwned;
    float lockYawVelocity, captureGraceUntil;

    public bool MouseLookActive => captured && (Application.isEditor || Cursor.lockState == CursorLockMode.Locked);

    public bool OrbitInputBlocked => CourtyardPresentation.BlocksInput || CourtyardLibraryReveal.BlocksInput ||
        PrologueNarrative.BlocksInput || FieldNotesJournal.BlocksInput ||
        EvidenceInspection.IsOpen || Time.frameCount <= EvidenceInspection.BlockWorldInputThroughFrame ||
        (ExternalInputBlocked != null && ExternalInputBlocked());

    public Vector2 ConnectionView => new Vector2(initialized ? yaw : startYaw, initialized ? pitch : startPitch);

    public void RestoreConnectionView(float heading, float elevation, bool capture)
    {
        ResetOrbit();
        yaw = heading;
        pitch = elevation;
        captured = capture;
    }

    public void ResetOrbit()
    {
        yaw = startYaw;
        pitch = startPitch;
        distance = startDistance;
        boom = 0f;
        initialized = true;
    }

    public void GetOrbitPose(out Vector3 position, out Quaternion rotation)
    {
        if (!initialized) ResetOrbit();
        rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * shoulder.y;
        Vector3 frame = Quaternion.Euler(0f, yaw, 0f) * new Vector3(shoulder.x, 0f, shoulder.z);
        Vector3 travel = frame - rotation * Vector3.forward * Mathf.Min(maxDistance, distance + hallDistance);
        Vector3 direction = travel.normalized;
        float limit = travel.magnitude;
        int count = Physics.SphereCastNonAlloc(pivot, CameraRadius, direction, obstacles, limit,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform hit = obstacles[i].collider.transform;
            if (hit.IsChildOf(target) || hit.GetComponentInParent<DemoEnemy>() || hit.GetComponentInParent<VampireCombatTest.CombatFighter>()) continue;
            limit = Mathf.Min(limit, obstacles[i].distance - .10f);
        }
        LimitAtDoor(passagePlane,passageHalfWidth,pivot,direction,ref limit);
        LimitAtDoor(oppositePlane,oppositeHalfWidth,pivot,direction,ref limit);
        limit = Mathf.Max(.12f, limit);
        boom = boom <= 0f || limit < boom ? limit : Mathf.MoveTowards(boom, limit, Time.unscaledDeltaTime * 9f);
        position = pivot + direction * boom;
    }

    static void LimitAtDoor(Transform gate,float halfWidth,Vector3 pivot,Vector3 direction,ref float limit)
    {
        if(!gate)return;
        float slope=Vector3.Dot(direction,gate.forward);
        float near=Vector3.Dot(gate.position-pivot,gate.forward);
        if(slope<=.001f || near<-.1f || near>=limit*slope+.56f)return;
        float length=Mathf.Max(.12f,(near-.56f)/slope);
        float lateral=Vector3.Dot(pivot+direction*length-gate.position,gate.right);
        if(Mathf.Abs(lateral)<halfWidth+.65f)limit=Mathf.Min(limit,length);
    }

    void LateUpdate()
    {
        if (!target) return;
        if (UpdateConversationShot()) return;
        if (!orbit)
        {
            transform.position = target.position + offset;
            transform.LookAt(target.position);
            return;
        }

        if (!initialized) ResetOrbit();
        UpdateMouseLook();
        if (ExternalPoseOwned?.Invoke() == true) return;
        var locked = ChapterCombat ? ChapterCombat.Locked : null;
        if (locked && !ChapterCombat.hero.SteeringAttack && !OrbitInputBlocked && !DemoPauseMenu.IsOpen)
        {
            var delta = locked.transform.position - target.position;
            if (delta.x * delta.x + delta.z * delta.z > .04f)
                yaw = Mathf.SmoothDampAngle(yaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg,
                    ref lockYawVelocity, .18f, 300f, Time.unscaledDeltaTime);
        }
        else lockYawVelocity = 0;

        if (DemoPauseMenu.IsOpen)
        {
            ReleaseMouse(true);
            return;
        }
        if (libraryCameraTarget != target)
        {
            libraryCameraTarget = target;
            libraryConnection = target.TryGetComponent(out CourtyardChapter chapter) ? chapter.libraryConnection : null;
        }
        float pullback = libraryConnection && libraryConnection.ContainsHallPosition(target.position) ? 2.2f : 0f;
        hallDistance = Mathf.MoveTowards(hallDistance, pullback, Time.unscaledDeltaTime * 3.5f);
        GetOrbitPose(out Vector3 position, out Quaternion rotation);
        transform.SetPositionAndRotation(position, rotation);
    }

    void UpdateMouseLook()
    {
        if (OrbitInputBlocked || DemoChapterLauncher.IsOpen || CinematicChapterReveal.BlocksInput ||
            PrologueCastleReveal.BlocksInput || !Application.isFocused)
        {
            bool preserve = Application.isFocused && (captured || resumeCaptureAfterBlock ||
                FieldNotesJournal.BlocksInput || PrologueNarrative.BlocksInput || EvidenceInspection.IsOpen);
            ReleaseMouse(preserve);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ReleaseMouse(resumeCaptureAfterBlock || captured);
            return;
        }
        if (captured && !MouseLookActive && Time.unscaledTime > captureGraceUntil) ReleaseMouse(false);

        if (!MouseLookActive && resumeCaptureAfterBlock)
        {
            resumeCaptureAfterBlock = false;
            CaptureMouse();
        }

        bool toggle = Input.GetKeyDown(KeyCode.Tab);
        if (MouseLookActive)
        {
            if (toggle)
            {
                ReleaseMouse(false);
                return;
            }
            Vector2 look = Application.isEditor ? EditorPointerMotion() :
                new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 3.2f;
            if (!ChapterCombat || !ChapterCombat.Locked || ChapterCombat.hero.SteeringAttack)
                yaw = Mathf.Repeat(yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -23f, 52f);
            if (!ChapterCombat || !ChapterCombat.Locked)
                distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * .58f, MinDistance, maxDistance);
        }
        else if (toggle || (Input.GetMouseButtonDown(0) &&
            ((target.TryGetComponent(out DemoMovement movement) && movement.WorldPointerAvailable()) ||
             (ChapterCombat && (ExternalPointerBlocked == null || !ExternalPointerBlocked())))))
        {
            CaptureMouse();
        }

        if (Input.GetKeyDown(KeyCode.V))
        {
            yaw = ChapterCombat && ChapterCombat.hero ? ChapterCombat.hero.transform.eulerAngles.y : target.eulerAngles.y;
            pitch = startPitch;
        }
    }

    Vector2 EditorPointerMotion()
    {
        // In the Game view, absolute pointer positions also work without native cursor lock.
        Vector2 current = Input.mousePosition;
        bool inside = current.x >= 0f && current.y >= 0f && current.x < Screen.width && current.y < Screen.height;
        Vector2 motion = inside && pointerInside ? (current - lastPointer) * .18f : Vector2.zero;
        lastPointer = current;
        pointerInside = inside;
        return motion;
    }

    public void CaptureMouse()
    {
        resumeCaptureAfterBlock = false;
        captured = true;
        captureGraceUntil = Time.unscaledTime + .35f;
        if (!Application.isEditor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    internal void ReleaseMouse(bool preserveForUi = false)
    {
        pointerInside = false;
        if (preserveForUi) resumeCaptureAfterBlock = true;
        else resumeCaptureAfterBlock = false;
        if (!captured) return;
        captured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDisable()
    {
        EndConversationShot();
        ReleaseMouse();
    }
    void OnApplicationFocus(bool focused) { if (!focused) ReleaseMouse(); }
}
