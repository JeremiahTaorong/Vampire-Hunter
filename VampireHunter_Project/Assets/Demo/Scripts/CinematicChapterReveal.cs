using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.Rendering;

// Unscaled chapter presentation: world animation continues, only gameplay input is locked.
public sealed class CinematicChapterReveal : MonoBehaviour
{
    public static CinematicChapterReveal Active {get;private set;}
    public static bool IsPlaying => Active && !Active.finished;
    public static bool BlocksInput => IsPlaying || Time.frameCount == releasedFrame;
    static int releasedFrame = -1;
    public const float Duration=5.2f;
    public float Elapsed => finished ? Duration : elapsed;
    public float TitleAlpha => titles?titles.alpha:0;
    public bool Finished => finished;
    public bool LiveBlurReady => capturedFrame && blurred && blurImage && blur;
    Canvas canvas;
    CanvasGroup titles;
    RawImage blurImage,shade;
    RectTransform headline;
    Font font;
    GameObject root;
    Camera sceneCamera;
    DemoCamera followCamera;
    Vector3 cameraBasePosition,cameraStartPosition;
    Quaternion cameraBaseRotation,cameraStartRotation;
    bool cameraOverridden,followCameraWasEnabled;
    Behaviour externalCameraRig;
    bool externalCameraWasEnabled, directHunterWalk;
    const float CameraStartDistance=3.15f,CameraStartHeight=1.75f,CameraStartSide=.8f,CameraArcLift=.7f;
    public bool CameraOverridden => cameraOverridden;
    public bool CameraStartApplied {get;private set;}
    public Vector3 CameraBasePosition => cameraBasePosition;
    public Vector3 CameraStartPosition => cameraStartPosition;
    public float CameraBlend => EvaluateCameraBlend(Elapsed);
    RenderTexture capture,blurred;
    Material blur;
    AudioSource audioSource;
    VampireHunter.Crypt.CryptChapter cryptChapter;
    bool sessionSuspended;
    float elapsed,lastCapture=-100;
    int lastWidth,lastHeight;
    bool finished, captureRegistered, capturedFrame;
    bool isPrologue = true;
    bool useExistingShot;
    DemoPresentation timeline;
    string title = "THE VANISHING", subtitle = "PROLOGUE";
    Action onFinished;
    CourtyardChapter courtyard;
    CourtyardEntranceCinematic courtyardCinematic;
    NavMeshAgent agent;
    VampireCombatTest.CombatFighter hunter;
    Vector3 walkDirection;
    NavMeshPath walkPath;
    float walkSpeed, walkAcceleration, walkStoppingDistance;
    bool walking;
    float originalFov;
    float? entranceHeading;
    bool titleEnded;
    const float WalkStart = .12f, WalkEnd = 2.18f;
    float walkEnd = WalkEnd, walkDistance = 2.4f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        Active = null;
        releasedFrame = -1;
    }

    internal static void Begin(GameObject player, string title, string subtitle, Action completed,
        CourtyardChapter courtyard = null, float? entranceHeading = null)
    {
        var reveal = player.AddComponent<CinematicChapterReveal>();
        reveal.isPrologue = false;
        reveal.title = title;
        reveal.subtitle = subtitle;
        reveal.onFinished = completed;
        reveal.courtyard = courtyard;
        reveal.entranceHeading = entranceHeading;
        if (!courtyard)
        {
            reveal.walkEnd = 4.6f;
            reveal.walkDistance = 5.2f;
        }
        Active = reveal;
    }

    // Chapters with their own entrance camera can use the same title and live blur.
    internal static CinematicChapterReveal BeginOverScene(GameObject owner, string title, string subtitle, DemoPresentation timeline = null)
    {
        var reveal = owner.AddComponent<CinematicChapterReveal>();
        reveal.isPrologue = false;
        reveal.useExistingShot = true;
        reveal.timeline = timeline;
        reveal.title = title;
        reveal.subtitle = subtitle;
        Active = reveal;
        return reveal;
    }

    public static float EvaluateTitleAlpha(float seconds)
    {
        if(seconds<.6f||seconds>=Duration)return 0;
        if(seconds<1.8f)return Mathf.SmoothStep(0,1,(seconds-.6f)/1.2f);
        if(seconds<4)return 1;
        return 1-Mathf.SmoothStep(0,1,(seconds-4)/1.2f);
    }
    public static float EvaluateBackground(float seconds){return seconds<.6f?Mathf.SmoothStep(0,1,seconds/.6f):seconds<4?1:1-Mathf.SmoothStep(0,1,(seconds-4)/1.2f);}
    public static float EvaluateCameraBlend(float seconds){if(seconds<=.6f)return 0;if(seconds>=4)return 1;return Mathf.SmoothStep(0,1,(seconds-.6f)/3.4f);}
    public Vector3 EvaluateCameraPosition(float seconds)
    {
        float blend=EvaluateCameraBlend(seconds);
        Vector3 position=Vector3.Lerp(cameraStartPosition,cameraBasePosition,blend);
        position.y+=Mathf.Sin(Mathf.PI*blend)*CameraArcLift;
        return position;
    }
    public Quaternion EvaluateCameraRotation(float seconds)=>Quaternion.Slerp(cameraStartRotation,cameraBaseRotation,EvaluateCameraBlend(seconds));
    System.Collections.IEnumerator Start()
    {
        while (DemoChapterLauncher.IsOpen) yield return null;
        if (isPrologue && FieldNotesJournal.Ensure().Has("prologue-reveal"))
        {
            finished = true;
            yield break;
        }
        Active = this;
        cryptChapter = GetComponent<VampireHunter.Crypt.CryptChapter>();
        var movement = useExistingShot ? null : GetComponent<DemoMovement>();
        if (movement)
        {
            movement.TakeManualControl();
            sceneCamera = movement.viewCamera;
        }
        if(!sceneCamera)sceneCamera=Camera.main;
        if (!useExistingShot) PrepareWalk(movement);
        if (CourtyardText.Chinese)
        {
            if (!useExistingShot)
            {
                if (isPrologue) { title = "边境失踪案"; subtitle = "序章"; }
                else if (courtyard) { title = "荒废庭院"; subtitle = "第一章"; }
                else if (title == "THE LIBRARY") { title = "藏书大厅"; subtitle = "第二章"; }
            }
            // Keep oversized chapter glyphs out of the shared menu/HUD atlas.
            font = Resources.Load<Font>("ChapterReveal/VigilChapter");
            if (!font || !System.Array.TrueForAll((title + subtitle).ToCharArray(), c => font.HasCharacter(c)))
                font = CourtyardText.ChineseFont;
        }
        else font=Resources.Load<Font>("ChapterReveal/BebasNeue-Regular");
        if(!font){Debug.LogError("Chapter reveal font unavailable.");Finish();yield break;}
        if (!useExistingShot) SetupCinematicCamera();
        root=new GameObject("Cinematic Chapter Reveal",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30000;
        var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        blurImage=Image("Live scene blur",root.transform);Full(blurImage.rectTransform);blurImage.raycastTarget=true;
        shade=Image("Twenty-five percent black veil",root.transform);Full(shade.rectTransform);shade.color=Color.clear;
        var titleRoot=new GameObject("Titles / CanvasGroup",typeof(RectTransform),typeof(CanvasGroup));titleRoot.transform.SetParent(root.transform,false);Full((RectTransform)titleRoot.transform);titles=titleRoot.GetComponent<CanvasGroup>();titles.alpha=0;titles.blocksRaycasts=false;
        var head=new GameObject("Tracked chapter title",typeof(RectTransform));head.transform.SetParent(titleRoot.transform,false);headline=(RectTransform)head.transform;
        headline.anchorMin=new Vector2(.19f,.425f);
        headline.anchorMax=new Vector2(.81f,.575f);
        headline.offsetMin=headline.offsetMax=Vector2.zero;
        Canvas.ForceUpdateCanvases();LayoutLetters();
        AddSubtitle(titleRoot.transform);
        var inspection=FindObjectOfType<EvidenceInspection>();
        Shader shader = inspection && inspection.blurShader ? inspection.blurShader : Shader.Find("Hidden/Demo/EvidenceBlur");
        if (shader && shader.isSupported) blur = new Material(shader);
        SetupRenderTextures();
        if (sceneCamera)
        {
            CameraCaptureBridge.AddCaptureAction(sceneCamera, CaptureBlur);
            captureRegistered = true;
        }
        var clip=timeline ? null : Resources.Load<AudioClip>("ChapterReveal/PrologueAmbience");if(clip){audioSource=gameObject.AddComponent<AudioSource>();audioSource.clip=clip;audioSource.volume=.22f;audioSource.spatialBlend=0;audioSource.playOnAwake=false;audioSource.Play();}
    }
    static RawImage Image(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform),typeof(RawImage));go.transform.SetParent(parent,false);return go.GetComponent<RawImage>();}
    static void Full(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
    void LayoutLetters()
    {
        foreach(Transform child in headline)Destroy(child.gameObject);
        // uGUI multiplies dynamic font sizes by canvas.scaleFactor. Keep the
        // raster size bounded even during the initial Retina layout and resize.
        float pixels = Mathf.Max(1f, canvas.scaleFactor);
        int size = Mathf.Clamp(Mathf.FloorToInt(192f / pixels), 1, 128);
        float height = Mathf.Min(headline.rect.height * .90f, 275f);
        font.RequestCharactersInTexture(title, size, FontStyle.Normal);
        var widths = new float[title.Length];
        float natural = 0;
        for (int i = 0; i < title.Length; i++)
        {
            font.GetCharacterInfo(title[i], out var info, size);
            widths[i] = Mathf.Max(1, info.advance);
            natural += widths[i];
        }
        float zoom = Mathf.Min(height / size, headline.rect.width * .91f / Mathf.Max(1, natural));
        float gap = (headline.rect.width - natural * zoom) / Mathf.Max(1, title.Length - 1);
        float x = 0;
        for (int i = 0; i < title.Length; i++)
        {
            float width = widths[i] * zoom;
            if (title[i] != ' ')
            {
                var go = new GameObject(title[i].ToString(), typeof(RectTransform), typeof(Text));
                go.transform.SetParent(headline, false);
                var label = go.GetComponent<Text>();
                label.font = font;
                label.fontSize = size;
                label.text = title[i].ToString();
                label.color = new Color32(232,222,208,255);
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.raycastTarget = false;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0,.5f);
                rect.sizeDelta = new Vector2(widths[i]+30, size*1.6f);
                rect.localScale = Vector3.one * zoom;
                rect.anchoredPosition = new Vector2(x + width*.5f,0);
            }
            x += width + gap;
        }
        Debug.Log($"Chapter title {title} font={font.name} raster={size*pixels:F0}");
        lastWidth=Screen.width;lastHeight=Screen.height;
    }
    void AddSubtitle(Transform parent)
    {
        var group=new GameObject(subtitle,typeof(RectTransform));group.transform.SetParent(parent,false);var rect=(RectTransform)group.transform;rect.anchorMin=new Vector2(.355f,.635f);rect.anchorMax=new Vector2(.645f,.69f);rect.offsetMin=rect.offsetMax=Vector2.zero;
        if (CourtyardText.Chinese)
        {
            var go = new GameObject(subtitle, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(group.transform, false);
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = 36;
            label.text = subtitle;
            label.color = new Color32(232, 222, 208, 255);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            Full((RectTransform)go.transform);
        }
        else
        {
            for(int i=0;i<subtitle.Length;i++){var go=new GameObject(subtitle[i].ToString(),typeof(RectTransform),typeof(Text));go.transform.SetParent(group.transform,false);var label=go.GetComponent<Text>();label.font=font;label.fontSize=42;label.text=subtitle[i].ToString();label.color=new Color32(232,222,208,255);label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;var child=(RectTransform)go.transform;child.anchorMin=new Vector2((float)i/subtitle.Length,0);child.anchorMax=new Vector2((i+1f)/subtitle.Length,1);child.offsetMin=child.offsetMax=Vector2.zero;}
        }
        foreach(bool right in new[]{false,true}){var rule=Image("Quiet chapter rule",parent);rule.raycastTarget=false;rule.color=new Color(232/255f,222/255f,208/255f,.38f);var line=rule.rectTransform;line.anchorMin=new Vector2(right?.68f:.20f,.660f);line.anchorMax=new Vector2(right?.80f:.32f,.660f);line.offsetMin=Vector2.zero;line.offsetMax=new Vector2(0,1);}
    }
    void SetupRenderTextures()
    {
        ReleaseTextures();capture=new RenderTexture(Mathf.Max(320,Screen.width/3),Mathf.Max(180,Screen.height/3),24);blurred=new RenderTexture(capture.width,capture.height,0);blurImage.texture=blurred;
    }
    void LateUpdate()
    {
        if (DemoChapterLauncher.IsOpen) return;
        if(finished||!root)return;
        // The crypt requires an explicit resume after focus returns. Keep the title,
        // walk and completion callback frozen until that session pause is released.
        if (timeline && !timeline.IsPlaying) { Finish(); return; }
        bool suspended = cryptChapter && (cryptChapter.SessionBlocked || (!timeline && Time.timeScale <= 0f));
        if (sessionSuspended != suspended)
        {
            sessionSuspended = suspended;
            canvas.enabled = !suspended;
            if (audioSource)
            {
                if (suspended) audioSource.Pause();
                else audioSource.UnPause();
            }
        }
        if (suspended) return;
        // Keep fades and the walk legible if the first rendered frames hitch during scene loading.
        if(timeline)
        {
            // The chapter presentation owns pause, skip, and the unscaled clock.
            elapsed = timeline.Progress * Duration / .38f;
        }
        else elapsed += Mathf.Min(Time.unscaledDeltaTime, .12f);
        if (!isPrologue && !DemoGameplayGate.InputBlocked && Input.GetKeyDown(KeyCode.Escape)) { Finish(); return; }
        if (elapsed >= Duration)
        {
            if (!titleEnded)
            {
                titleEnded = true;
                titles.alpha = 0f;
                blurImage.gameObject.SetActive(false);
                shade.color = Color.clear;
                if (courtyard && sceneCamera)
                    courtyardCinematic = new CourtyardEntranceCinematic(courtyard, sceneCamera, root.transform);
            }
            if (courtyardCinematic == null || courtyardCinematic.Tick(elapsed - Duration,
                    cameraBasePosition, cameraBaseRotation, originalFov)) Finish();
            return;
        }
        WalkOn(elapsed);
        if (hunter) UpdateGameplayCameraPose();
        ApplyCamera(elapsed);
        titles.alpha=EvaluateTitleAlpha(elapsed);float strength=EvaluateBackground(elapsed)*(timeline?.60f:1f);shade.color=new Color(0,0,0,.25f*strength);blurImage.color=new Color(1,1,1,strength);
        if(lastWidth!=Screen.width||lastHeight!=Screen.height){Canvas.ForceUpdateCanvases();LayoutLetters();SetupRenderTextures();}
    }
    void PrepareWalk(DemoMovement movement)
    {
        var cryptDriver = GetComponent<VampireHunter.Crypt.CryptCombatDriver>();
        hunter = cryptDriver ? cryptDriver.Fighter : (movement && movement.Combat ? movement.Combat.Hunter : GetComponent<VampireCombatTest.CombatFighter>());
        agent = GetComponent<NavMeshAgent>();
        if (!hunter) return;
        directHunterWalk = cryptDriver != null || (movement == null && hunter != null);
        if (directHunterWalk)
        {
            walkDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (walkDirection.sqrMagnitude < .01f) walkDirection = Vector3.forward;
            hunter.StandForConversation(transform.position + walkDirection * 4f);
            return;
        }
        if (!agent || !agent.isOnNavMesh) return;
        var follow = sceneCamera ? sceneCamera.GetComponent<DemoCamera>() : null;
        if (follow && entranceHeading.HasValue)
            follow.RestoreConnectionView(entranceHeading.Value, follow.ConnectionView.y, follow.MouseLookActive);
        walkDirection = Quaternion.Euler(0f, follow ? follow.ConnectionView.x : transform.eulerAngles.y, 0f) * Vector3.forward;
        Vector3 start = agent.nextPosition;
        float[] distances = walkDistance > 2.5f ? new[] { walkDistance, 4.0f, 3.2f, 2.4f } : new[] { walkDistance };
        bool found = false;
        foreach (float dist in distances)
        {
            foreach (float angle in new[] { 0f, -28f, 28f, -55f, 55f })
            {
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * walkDirection;
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(start + direction * dist, out var floor, .65f, agent.areaMask) ||
                    agent.Raycast(floor.position, out _) || !agent.CalculatePath(floor.position, path) ||
                    path.status != NavMeshPathStatus.PathComplete || path.corners.Length != 2) continue;
                walkDirection = Vector3.ProjectOnPlane(floor.position - start, Vector3.up).normalized;
                walkPath = path;
                found = true;
                break;
            }
            if (found) break;
        }
        // Follow the actual walkable aisle instead of turning into the south wall.
        if (entranceHeading.HasValue && found && follow)
            follow.RestoreConnectionView(Mathf.Atan2(walkDirection.x, walkDirection.z) * Mathf.Rad2Deg,
                follow.ConnectionView.y, follow.MouseLookActive);
        hunter.StandForConversation(transform.position + walkDirection * 4f);
    }

    void WalkOn(float elapsed)
    {
        if (!hunter) return;
        if (directHunterWalk)
        {
            if (elapsed < WalkStart || elapsed >= walkEnd)
            {
                hunter.PlayChapterPose("Idle", Time.unscaledDeltaTime);
                return;
            }
            if (hunter.body && hunter.body.enabled)
                hunter.body.Move(walkDirection * 1.38f * Time.unscaledDeltaTime);
            else
                transform.position += walkDirection * 1.38f * Time.unscaledDeltaTime;
            hunter.PlayChapterPose("Walk", Time.unscaledDeltaTime);
            return;
        }
        if (walkPath == null || elapsed < WalkStart || elapsed >= walkEnd || !agent.isOnNavMesh)
        {
            StopWalk();
            hunter.PlayChapterPose("Idle", Time.unscaledDeltaTime);
            return;
        }
        if (!walking)
        {
            walkSpeed = agent.speed;
            walkAcceleration = agent.acceleration;
            walkStoppingDistance = agent.stoppingDistance;
            if (!agent.SetPath(walkPath)) { walkPath = null; return; }
            agent.speed = 1.38f;
            agent.acceleration = 5.2f;
            agent.stoppingDistance = .04f;
            walking = true;
        }
        hunter.PlayChapterPose(agent.hasPath ? "Walk" : "Idle", Time.unscaledDeltaTime);
    }

    void StopWalk()
    {
        if (!walking) return;
        walking = false;
        if (!agent) return;
        if (agent.isOnNavMesh) agent.ResetPath();
        agent.speed = walkSpeed;
        agent.acceleration = walkAcceleration;
        agent.stoppingDistance = walkStoppingDistance;
    }
    // Capture the camera's normal URP output without submitting a second render.
    void CaptureBlur(RenderTargetIdentifier source, CommandBuffer commands)
    {
        if (finished || titleEnded || sessionSuspended || !capture || !blurred || Time.unscaledTime - lastCapture < .066f) return;
        lastCapture = Time.unscaledTime;
        commands.Blit(source, capture);
        if (blur) commands.Blit(capture, blurred, blur);
        else commands.Blit(capture, blurred);
        capturedFrame = true;
    }

    void StopCapture()
    {
        if (!captureRegistered) return;
        CameraCaptureBridge.RemoveCaptureAction(sceneCamera, CaptureBlur);
        captureRegistered = false;
    }
    void SetupCinematicCamera()
    {
        if(!sceneCamera)return;
        originalFov = sceneCamera.fieldOfView;
        followCamera=sceneCamera.GetComponent<DemoCamera>();
        if(followCamera)followCameraWasEnabled=followCamera.enabled;
        if(!followCamera || !followCameraWasEnabled)
        {
            externalCameraRig = sceneCamera.GetComponent("Room06Camera") as Behaviour;
            if (externalCameraRig) externalCameraWasEnabled = externalCameraRig.enabled;
        }
        Transform target=followCamera&&followCamera.target?followCamera.target:transform;
        Vector3 offset=followCamera&&followCameraWasEnabled?followCamera.offset:sceneCamera.transform.position-target.position;
        cameraBasePosition=target.position+offset;
        Vector3 toTarget=target.position-cameraBasePosition;
        cameraBaseRotation=toTarget.sqrMagnitude>.001f?Quaternion.LookRotation(toTarget,Vector3.up):sceneCamera.transform.rotation;
        if(followCamera && followCameraWasEnabled && followCamera.orbit)
            followCamera.GetOrbitPose(out cameraBasePosition, out cameraBaseRotation);
        Vector3 forward=walkDirection.sqrMagnitude > .01f ? walkDirection : Vector3.ProjectOnPlane(transform.forward,Vector3.up);
        if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
        forward.Normalize();
        if (externalCameraRig)
        {
            cameraBasePosition = transform.position - forward * 4.4f + Vector3.up * 2.15f;
            cameraBaseRotation = Quaternion.LookRotation((transform.position + Vector3.up * 1.3f) - cameraBasePosition, Vector3.up);
        }
        Vector3 side=Vector3.Cross(Vector3.up,forward);
        // The entry shrine stands on the right of the courtyard approach.
        if (gameObject.scene.name == CourtyardLibraryConnection.FormalScene && !entranceHeading.HasValue)
            side = -side;
        Vector3 probe=transform.position+Vector3.up*1.15f-forward*.55f;
        Vector3 start=transform.position+Vector3.up*CameraStartHeight-forward*CameraStartDistance+side*CameraStartSide;
        Vector3 direction=(start-probe).normalized;float length=Vector3.Distance(probe,start),nearest=length;
        foreach(var hit in Physics.RaycastAll(probe,direction,length,~0,QueryTriggerInteraction.Ignore))
            if(hit.collider.transform!=transform&&!hit.collider.transform.IsChildOf(transform)&&hit.distance<nearest)nearest=hit.distance;
        if(nearest<length)start=probe+direction*Mathf.Max(.6f,nearest-.3f);
        Vector3 look=transform.position+Vector3.up*1.2f+forward*1.7f+side*.25f;
        cameraStartPosition=start;cameraStartRotation=Quaternion.LookRotation(look-start,Vector3.up);
        reducedMotion = RunStorage.ReducedMotion;
        if (reducedMotion) { cameraStartPosition = cameraBasePosition; cameraStartRotation = cameraBaseRotation; }
        cameraOverridden=true;CameraStartApplied=true;
        if(followCamera)followCamera.enabled=false;
        if(externalCameraRig)externalCameraRig.enabled=false;
        sceneCamera.transform.SetPositionAndRotation(cameraStartPosition,cameraStartRotation);
    }
    void UpdateGameplayCameraPose()
    {
        if (followCamera && followCameraWasEnabled && followCamera.target)
        {
            if (followCamera.orbit) followCamera.GetOrbitPose(out cameraBasePosition, out cameraBaseRotation);
            return;
        }
        if (externalCameraRig)
        {
            Vector3 forward = walkDirection.sqrMagnitude > .01f ? walkDirection : Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            forward.Normalize();
            cameraBasePosition = transform.position - forward * 4.4f + Vector3.up * 2.15f;
            cameraBaseRotation = Quaternion.LookRotation((transform.position + Vector3.up * 1.3f) - cameraBasePosition, Vector3.up);
        }
    }
    bool reducedMotion;
    void ApplyCamera(float elapsed)
    {
        if(!cameraOverridden||!sceneCamera)return;
        if (reducedMotion) sceneCamera.transform.SetPositionAndRotation(cameraBasePosition, cameraBaseRotation);
        else sceneCamera.transform.SetPositionAndRotation(EvaluateCameraPosition(elapsed),EvaluateCameraRotation(elapsed));
    }
    void RestoreCamera()
    {
        if(!cameraOverridden)return;
        cameraOverridden=false;
        if(sceneCamera)
        {
            sceneCamera.fieldOfView = originalFov;
            sceneCamera.transform.SetPositionAndRotation(cameraBasePosition,cameraBaseRotation);
        }
        if(followCamera)followCamera.enabled=followCameraWasEnabled;
        if(externalCameraRig)externalCameraRig.enabled=externalCameraWasEnabled;
    }
    void Finish()
    {
        finished=true;if(Active==this)Active=null;
        StopCapture();
        if (!isPrologue) releasedFrame = Time.frameCount;
        if (courtyardCinematic != null) courtyardCinematic.Dispose();
        StopWalk();
        if (hunter) hunter.PlayChapterPose("Idle", .16f);
        RestoreCamera();
        if (isPrologue)
        {
            FieldNotesJournal.Ensure().Record("prologue-reveal");
            var narrative=GetComponent<PrologueNarrative>();if(narrative)narrative.BeginOpeningContext();
        }
        if(audioSource){audioSource.Stop();Destroy(audioSource);}if(root){root.SetActive(false);Destroy(root);}ReleaseTextures();if(blur){Destroy(blur);blur=null;}
        onFinished?.Invoke();
        if (!isPrologue) Destroy(this);
    }
    void ReleaseTextures(){if(capture){capture.Release();Destroy(capture);}if(blurred){blurred.Release();Destroy(blurred);}capture=null;blurred=null;}
    void OnDestroy()
    {
        StopCapture();
        courtyardCinematic?.Dispose();
        StopWalk();
        RestoreCamera();
        if (Active == this) Active = null;
        if (root) Destroy(root);
        if (audioSource) Destroy(audioSource);
        ReleaseTextures();
        if (blur) Destroy(blur);
    }
}
