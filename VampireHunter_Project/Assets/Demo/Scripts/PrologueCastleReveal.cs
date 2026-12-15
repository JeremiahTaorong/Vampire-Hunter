using UnityEngine;
using UnityEngine.AI;
using VampireCombatTest;

[DefaultExecutionOrder(40)]
internal sealed class PrologueCastleReveal : MonoBehaviour
{
    internal const float Duration = 12.25f;
    static PrologueCastleReveal active;
    static int releasedFrame = -1;
    internal static bool IsPlaying => active;
    internal static bool BlocksInput => IsPlaying || Time.frameCount <= releasedFrame;

    DemoPrologueFlow flow;
    DemoCamera follow;
    Camera view;
    CombatFighter hunter;
    NavMeshAgent agent;
    Transform head;
    Transform arrival;
    AudioSource score;
    Vector3 actor, gate, toward, side, originalPosition, returnPosition;
    Quaternion originalRotation, returnRotation;
    float started, originalFov, elapsed;
    bool cameraWasEnabled;
    bool returnPrepared, advanced;

    internal void Begin(DemoPrologueFlow owner, Transform entrance, Transform arrivalPoint)
    {
        if (active || !TryGetComponent(out DemoMovement movement) || !movement.viewCamera ||
            !movement.viewCamera.TryGetComponent(out follow) || !TryGetComponent(out FormalCombat combat) ||
            !combat.Hunter || !combat.Hunter.Alive) return;

        flow = owner;
        hunter = combat.Hunter;
        agent = GetComponent<NavMeshAgent>();
        arrival = arrivalPoint;
        head = hunter.motion.actor.GetBoneTransform(HumanBodyBones.Head);
        view = movement.viewCamera;
        actor = transform.position;
        gate = entrance.position;
        toward = Vector3.ProjectOnPlane(gate - actor, Vector3.up).normalized;
        side = Vector3.Cross(Vector3.up, toward);
        originalPosition = view.transform.position;
        originalRotation = view.transform.rotation;
        originalFov = view.fieldOfView;
        cameraWasEnabled = follow.enabled;

        active = this;
        started = Time.unscaledTime;
        elapsed = 0f;
        returnPrepared = advanced = false;
        movement.TakeManualControl();
        hunter.StandForConversation(gate);
        follow.enabled = false;

        var ambience = Resources.Load<AudioClip>("ChapterReveal/PrologueAmbience");
        if (!ambience) return;
        score = gameObject.AddComponent<AudioSource>();
        score.clip = ambience;
        score.volume = 0f;
        score.Play();
    }

    void LateUpdate()
    {
        if (active != this) return;
        elapsed = Time.unscaledTime - started;
        if (elapsed >= Duration)
        {
            RestoreCamera(true);
            return;
        }

        if (score) score.volume = .23f * Ease(.2f, 2.5f, elapsed) * (1f - Ease(9.5f, Duration, elapsed));
        hunter.EvaluateVisual(Time.unscaledDeltaTime);
        if (head) head.rotation = Quaternion.AngleAxis(-18f * Ease(.65f, 2.35f, elapsed),
            hunter.transform.right) * head.rotation;

        if (elapsed < 3.65f)
        {
            float rise = Ease(.45f, 3.6f, elapsed);
            Vector3 lead = actor - toward * Mathf.Lerp(3.5f, 2.65f, rise) - side * Mathf.Lerp(1.16f, .8f, rise)
                + Vector3.up * Mathf.Lerp(1.48f, 4.4f, rise);
            Vector3 focus = actor + Vector3.up * 1.45f + toward * Mathf.Lerp(1.2f, 20f, rise)
                + Vector3.up * (7f * rise);
            Quaternion rotation = Quaternion.LookRotation(focus - lead);
            float entry = Ease(0f, .42f, elapsed);
            view.transform.SetPositionAndRotation(Vector3.Lerp(originalPosition, lead, entry),
                Quaternion.Slerp(originalRotation, rotation, entry));
            view.fieldOfView = Mathf.Lerp(originalFov, 47f, entry);
        }
        else if (elapsed < 8.65f)
        {
            // Arc around the façade facing the playable approach, then cut to the actual entry gate.
            float sweep = Ease(3.65f, 8.65f, elapsed);
            Vector3 center = gate + toward * 23f;
            Vector3 radius = Quaternion.AngleAxis(Mathf.Lerp(-38f, 27f, sweep), Vector3.up) * -toward;
            Vector3 eye = center + radius * Mathf.Lerp(130f, 116f, sweep) + Vector3.up * Mathf.Lerp(49f, 54f, sweep);
            Frame(eye, center + Vector3.up * 35f, 48f);
        }
        else if (elapsed < 11.15f)
        {
            float push = Ease(8.65f, 11.15f, elapsed);
            // The last section of the playable road enters the gate from the southwest.
            var gateApproach = new Vector3(1f, 0f, .1405f).normalized;
            Vector3 eye = gate - gateApproach * Mathf.Lerp(11.2f, 6.9f, push)
                + Vector3.up * Mathf.Lerp(3.6f, 2.3f, push);
            Frame(eye, gate + gateApproach * 2f + Vector3.up * 1.75f, 48f);
        }
        else
        {
            PrepareReturn();
            view.transform.SetPositionAndRotation(returnPosition, returnRotation);
            view.fieldOfView = originalFov;
        }
    }

    void PrepareReturn()
    {
        if (returnPrepared) return;
        returnPrepared = true;

        // The fade after the gate shot covers the time spent walking the first stretch of road.
        if (arrival && agent && agent.isOnNavMesh &&
            NavMesh.SamplePosition(arrival.position, out var road, 1.5f, agent.areaMask))
        {
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(road.position, gate, agent.areaMask, path) &&
                path.status == NavMeshPathStatus.PathComplete)
                advanced = agent.Warp(road.position);
        }

        Vector3 heading = advanced ? arrival.forward : toward;
        hunter.StandForConversation(transform.position + heading);
        follow.RestoreConnectionView(Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, follow.startPitch, false);
        follow.GetOrbitPose(out returnPosition, out returnRotation);
    }

    void Frame(Vector3 position, Vector3 focus, float fov)
    {
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        view.fieldOfView = fov;
    }

    static float Ease(float start, float end, float time) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

    static float Dip(float time, float cut, float width) =>
        1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(time - cut) / width);

    void OnGUI()
    {
        if (active != this || Event.current.type != EventType.Repaint) return;
        int depth = GUI.depth;
        GUI.depth = -120;
        float bar = Screen.height * .075f * Ease(0f, .45f, elapsed) * (1f - Ease(11.4f, Duration, elapsed));
        StoryUi.Fill(new Rect(0f, 0f, Screen.width, bar), Color.black);
        StoryUi.Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);

        string subtitle = elapsed < .55f ? ""
            : elapsed < 3.65f ? CourtyardText.Get("Elias came through here. His trail climbs the ridge.", "Elias Voss 曾经过这里，他的踪迹直上山脊。")
            : elapsed < 8.65f ? CourtyardText.Get("The drag marks end here. The keep is the only way forward.", "拖拽痕迹到此为止，前方唯一的去路只有这座古堡。")
            : elapsed < 11.12f ? CourtyardText.Get("If he's still behind those walls, I want the truth from him.", "如果他还在这堵高墙之后，我要亲口问出真相。") : "";
        if (subtitle.Length > 0)
        {
            var style = StoryUi.Text(Mathf.RoundToInt(Screen.height * .033f), true);
            float y = Screen.height * .867f;
            var line = new Rect(Screen.width * .175f, y, Screen.width * .65f, Screen.height * .055f);
            var shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0, 0, 0, .85f);
            GUI.Label(new Rect(line.x + 1, line.y + 2, line.width, line.height), subtitle, shadow);
            GUI.Label(line, subtitle, style);
        }
        float handoffFade = Ease(10.85f, 11.1f, elapsed) * (1f - Ease(11.27f, 11.8f, elapsed));
        float fade = Mathf.Max(.65f * Dip(elapsed, 3.65f, .34f), .56f * Dip(elapsed, 8.65f, .26f), handoffFade);
        if (fade > 0f) StoryUi.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, fade));
        GUI.depth = depth;
    }

    void RestoreCamera(bool completed)
    {
        if (active != this) return;
        if (completed) PrepareReturn();
        else if (advanced && agent && agent.isOnNavMesh) agent.Warp(actor);
        if (view)
        {
            view.fieldOfView = originalFov;
            view.transform.SetPositionAndRotation(completed ? returnPosition : originalPosition,
                completed ? returnRotation : originalRotation);
        }
        if (follow) follow.enabled = cameraWasEnabled;
        if (score)
        {
            score.Stop();
            Destroy(score);
        }

        active = null;
        releasedFrame = Time.frameCount;
        if (completed && flow) flow.FinishMentorStory();
    }

    void OnDisable() => RestoreCamera(false);
}
