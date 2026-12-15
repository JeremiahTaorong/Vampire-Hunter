using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VampireHunter.Finale
{

[DefaultExecutionOrder(250)]
public sealed class ThroneRoomEndingCinematic : MonoBehaviour
{
    public enum Route { Inheritance, Humanity, PermanentFallen, IncompleteCure }

    const float Duration = 11.4f;
    const float FirstNarration = 2.2f;
    const float SecondNarration = 7.2f;
    const float FadeOutEnd = Duration + 1.5f;
    const float TitleStart = FadeOutEnd + 0.55f;
    const float TitleEnd = TitleStart + 0.8f;
    static readonly Vector3 ThroneSeat = new Vector3(0f, 0.72f, 11.5f);
    static readonly Vector3 HunterAfterBattle = new Vector3(-0.92f, 0f, 1.45f);
    static readonly Vector3 EliasAfterBattle = new Vector3(0.65f, 0f, 2.75f);
    static readonly Vector3 TestCurePosition = new Vector3(-0.55f, 0.72f, 9.35f);
    static readonly Color Blood = new Color(1f, 0.12f, 0.20f);

    readonly List<Material> materials = new List<Material>();
    ThroneRoomPresentation hunter, elias;
    Camera view;
    ThroneRoomCamera gameplayCamera;
    ThroneRoomEntryGate entry;
    readonly List<Renderer> hiddenTerrace = new List<Renderer>();
    GameObject effects, dawnSet, vial, vialCap, dagger;
    GameObject[] shards;
    LineRenderer[] veins;
    Renderer throneSeal;
    MaterialPropertyBlock originalSeal, litSeal;
    readonly AudioClip[] narrationClips = new AudioClip[2];
    AudioSource narration, scoreSource;
    int spokenBeat;
    int sceneCullingMask;
    Light key, rim;
    Material causeway;
    Route route;
    float startTime, elapsed;
    bool openedDawn, skipRequested, shotFinished;

    public bool IsPlaying { get; private set; }
    public bool CanSkip => IsPlaying && elapsed < Duration;
    public bool ShowsEndingCard => elapsed >= FadeOutEnd;
    public float Fade => Mathf.Max(1f - Ease(0f, 0.55f, elapsed), Ease(Duration, FadeOutEnd, elapsed));
    public float TitleOpacity => Ease(TitleStart, TitleEnd, elapsed);

    public void Play(Route outcome, int fragments, ThroneRoomPresentation protagonist,
        ThroneRoomPresentation mentor, ThroneRoomCamera roomCamera, Transform entryGate)
    {
        if (protagonist == null || mentor == null || roomCamera == null) return;
        ClearSet();
        hunter = protagonist;
        elias = mentor;
        gameplayCamera = roomCamera;
        view = gameplayCamera.GetComponent<Camera>();
        if (view == null) return;

        gameplayCamera.enabled = false;
        sceneCullingMask = view.cullingMask;
        entry = entryGate ? entryGate.GetComponent<ThroneRoomEntryGate>() : null;
        route = outcome;
        effects = new GameObject("Ending cinematic set");
        effects.transform.SetParent(transform, false);
        key = MakeLight("Ending key", new Vector3(-2f, 3.8f, 0.1f), new Color(1f, 0.69f, 0.46f), 2.6f, 8f);
        rim = MakeLight("Ending rim", new Vector3(2.2f, 2.75f, 4.6f), new Color(0.48f, 0.63f, 1f), 1.85f, 7f);
        if (route == Route.Inheritance) PrepareThroneSeal();
        BuildProps(fragments);
        PlayScore();
        narration = ThroneRoomVoice.MakeSource(effects.transform, "Ending narration");
        narrationClips[0] = ThroneRoomVoice.Load("Ending/" + route + "01");
        narrationClips[1] = ThroneRoomVoice.Load("Ending/" + route + "02");
        spokenBeat = -1;
        elapsed = 0f;
        skipRequested = false;
        startTime = Time.unscaledTime;
        IsPlaying = true;
        enabled = true;
        StageAftermath();
    }

    public void Skip() => skipRequested = CanSkip;

    void FinishShot()
    {
        RestoreTerrace();
        view.cullingMask = 0;
        effects.SetActive(false);
        shotFinished = true;
    }

    public string Subtitle
    {
        get
        {
            if (elapsed < FirstNarration || elapsed >= Duration) return string.Empty;
            switch (route)
            {
                case Route.Inheritance:
                    return elapsed < SecondNarration ? "The Blood Source waited for a new master."
                        : "I swore to end this. Now it answers to me.";
                case Route.Humanity:
                    return elapsed < SecondNarration ? "Elias's hold on the blood was gone."
                        : "The blood changed me. It never got to choose who I became.";
                case Route.PermanentFallen:
                    return elapsed < SecondNarration ? "His hold was broken. The marks were still there."
                        : "The cure had come too late.";
                default:
                    return elapsed < SecondNarration ? "I never found enough to make the cure."
                        : "I left the throne behind. The infection came with me.";
            }
        }
    }

    void Update()
    {
        float now = Time.unscaledTime;
        if (CanSkip && (skipRequested || Input.GetKeyDown(KeyCode.Escape)))
        {
            skipRequested = false;
            startTime = now - FadeOutEnd;
            elapsed = FadeOutEnd;
        }
        else elapsed = Mathf.Min(TitleEnd, now - startTime);
        if (ShowsEndingCard)
        {
            if (!shotFinished) FinishShot();
            if (elapsed >= TitleEnd)
            {
                IsPlaying = false;
                enabled = false;
            }
            return;
        }
        if (elapsed >= Duration)
        {
            if (narration.isPlaying) narration.Stop();
            return;
        }

        UpdateNarration();

        if (elapsed < FirstNarration) StageAftermath();
        else if (route == Route.Inheritance) StageInheritance();
        else if (route == Route.Humanity && elapsed >= SecondNarration) StageDawn();
        else StageCureOrCorruption();
    }

    void UpdateNarration()
    {
        if (elapsed >= FirstNarration)
        {
            int beat = elapsed >= SecondNarration ? 1 : 0;
            if (beat != spokenBeat)
            {
                spokenBeat = beat;
                float cue = beat == 0 ? FirstNarration : SecondNarration;
                ThroneRoomVoice.Play(narration, narrationClips[beat], elapsed - cue);
            }
        }
        scoreSource.volume = Mathf.MoveTowards(scoreSource.volume, narration.isPlaying ? 0.46f : 1f,
            Time.unscaledDeltaTime * 4f);
    }

    void StageAftermath()
    {
        Place(hunter, HunterAfterBattle, EliasAfterBattle, ThroneRoomPresentation.EndingPose.Standing);
        Place(elias, EliasAfterBattle, HunterAfterBattle, ThroneRoomPresentation.EndingPose.Collapse, Ease(0.3f, 1.7f, elapsed));
        Dolly(new Vector3(3.35f, 1.56f, -0.4f), new Vector3(2.66f, 1.43f, 0.1f),
            new Vector3(-0.02f, 0.88f, 2.05f), 41f, Ease(0f, 2.2f, elapsed));
        if (dagger != null)
        {
            float fall = Ease(0.43f, 1.08f, elapsed);
            dagger.transform.position = EliasAfterBattle + new Vector3(0.57f + 0.2f * fall, Mathf.Lerp(0.98f, 0.065f, fall), -0.16f);
            dagger.transform.rotation = Quaternion.Euler(98f * fall, 18f + 47f * fall, 26f * (1f - fall));
        }
    }

    void StageInheritance()
    {
        if (elapsed < 5.5f)
        {
            Vector3 walkTo = new Vector3(0f, 0.72f, 10.65f);
            Vector3 position = Vector3.Lerp(new Vector3(-0.18f, 0.72f, 8.88f), walkTo, Ease(2.2f, 5.1f, elapsed));
            Place(hunter, position, walkTo + Vector3.forward, ThroneRoomPresentation.EndingPose.Standing);
            Dolly(new Vector3(-3.6f, 2.45f, 6.2f), new Vector3(-2.83f, 2.33f, 6.55f),
                new Vector3(0f, 1.95f, 10.18f), 49f, Ease(2.2f, 5.5f, elapsed));
        }
        else
        {
            float turn = Ease(5.5f, 6.19f, elapsed);
            float settle = Ease(6.19f, 7.27f, elapsed);
            Vector3 position = Vector3.Lerp(new Vector3(0f, 0.72f, 10.65f), ThroneSeat, settle);
            Vector3 gaze = Quaternion.Euler(0f, -180f * turn, 0f) * Vector3.forward;
            Place(hunter, position, position + gaze, ThroneRoomPresentation.EndingPose.Seated, settle);
            hunter.SetEndingSeatAnchor(ThroneSeat);
            Dolly(new Vector3(2.12f, 2.43f, 6.7f), new Vector3(1.11f, 2.28f, 7.02f),
                new Vector3(0f, 2.11f, 11.06f), 50f, Ease(5.5f, Duration, elapsed));
        }

        key.transform.position = new Vector3(-2.04f, 3.7f, 8.8f);
        rim.transform.position = new Vector3(0.23f, 3.49f, 11.85f);
        rim.color = Blood;
        float sourceAwakens = Ease(6.2f, 8.2f, elapsed);
        rim.intensity = 0.69f + sourceAwakens * (2.5f + 0.37f * Mathf.Sin(elapsed * 4.6f));
        if (throneSeal != null)
        {
            litSeal.SetColor("_EmissionColor", Blood * (0.2f + sourceAwakens * (3f + 0.4f * Mathf.Sin(elapsed * 4.6f))));
            throneSeal.SetPropertyBlock(litSeal);
        }
    }

    void PrepareThroneSeal()
    {
        GameObject seal = GameObject.Find("Faceted Blood Source seal");
        if (seal == null || !seal.TryGetComponent(out throneSeal)) return;
        originalSeal = new MaterialPropertyBlock();
        throneSeal.GetPropertyBlock(originalSeal);
        litSeal = new MaterialPropertyBlock();
        throneSeal.GetPropertyBlock(litSeal);
    }

    void StageCureOrCorruption()
    {
        bool drinks = route == Route.Humanity && elapsed >= 4.48f;
        float gesture = drinks ? Ease(4.48f, 5.24f, elapsed) * (1f - Ease(6.08f, 7.17f, elapsed)) : Ease(2.23f, 3.4f, elapsed);
        Place(hunter, TestCurePosition, TestCurePosition + Vector3.back, drinks
            ? ThroneRoomPresentation.EndingPose.Drink : ThroneRoomPresentation.EndingPose.Inspect, gesture);
        if (elapsed < 7.2f)
        {
            Dolly(new Vector3(1.23f, 1.96f, 7.32f), new Vector3(0.76f, 1.95f, 7.79f),
                TestCurePosition + new Vector3(0f, 1.28f, -0.2f), 37f, Ease(2.2f, 7.2f, elapsed));
        }
        else
        {
            if (route == Route.IncompleteCure)
            {
                Vector3 path = Vector3.Lerp(TestCurePosition, new Vector3(-0.7f, 0.72f, 8.13f), Ease(7.7f, 10.3f, elapsed));
                Place(hunter, path, path + Vector3.back, ThroneRoomPresentation.EndingPose.Inspect, 1f - Ease(7.2f, 7.7f, elapsed));
            }
            Dolly(new Vector3(2.67f, 2.38f, 6.78f), new Vector3(3.34f, 2.58f, 6.23f),
                TestCurePosition + Vector3.up * 1.04f, 45f, Ease(7.2f, Duration, elapsed));
        }

        key.transform.position = new Vector3(-0.8f, 3.26f, 7.59f);
        rim.transform.position = new Vector3(-0.82f, 2.41f, 10.48f);
        rim.color = route == Route.Humanity
            ? Color.Lerp(Blood, new Color(1f, 0.77f, 0.45f), Ease(5.1f, 7.2f, elapsed)) : Blood;
        rim.intensity = route == Route.PermanentFallen ? Mathf.Lerp(1.25f, 2.45f, Ease(3.25f, 6.8f, elapsed)) : 1.28f;
    }

    void RestoreTerrace()
    {
        if (!openedDawn) return;
        if (entry) entry.ShowDawnExit(false);
        foreach (var part in hiddenTerrace)
            if (part) part.enabled = true;
        hiddenTerrace.Clear();
        openedDawn = false;
    }

    void StageDawn()
    {
        if (!openedDawn)
        {
            openedDawn = true;
            if (entry)
            {
                entry.ShowDawnExit(true);
                // Swap the short balcony for the outbound bridge only for this shot.
                // The barrier and all gameplay colliders remain untouched.
                if (entry.Terrace)
                    foreach (var part in entry.Terrace.GetComponentsInChildren<Renderer>())
                    {
                        if (!part.enabled) continue;
                        hiddenTerrace.Add(part);
                        part.enabled = false;
                    }
            }
            dawnSet.SetActive(true);
        }

        float progress = Mathf.InverseLerp(7.2f, Duration, elapsed);
        Vector3 position = new Vector3(.32f, 0f, Mathf.Lerp(-19.56f, -24.69f, progress));
        Place(hunter, position, position + Vector3.back, ThroneRoomPresentation.EndingPose.Standing);
        causeway.SetVector("_Hunter", position);
        key.transform.position = position + new Vector3(-1.1f, 2.3f, 1.2f);
        key.color = new Color(1f, 0.75f, 0.49f);
        key.intensity = 1.92f;
        rim.transform.position = position + new Vector3(-1.52f, 2.32f, -1.68f);
        rim.color = new Color(1f, 0.86f, 0.64f);
        rim.intensity = 6.3f;
        Dolly(new Vector3(-.48f, 1.45f, -16.78f), new Vector3(-.23f, 1.89f, -18.76f),
            new Vector3(-.14f, 1.11f, -25.7f), 50f, progress);
    }

    void LateUpdate()
    {
        if (elapsed < Duration) UpdateProps();
    }

    void UpdateProps()
    {
        Transform hand = hunter.EndingHand;
        if (hand == null || veins == null) return;
        bool examining = elapsed >= 2.65f && (route == Route.PermanentFallen || elapsed < 7.2f);
        if (vial != null)
        {
            bool vialVisible = route == Route.Humanity && elapsed >= 4.0f && elapsed < 7.12f;
            vial.SetActive(vialVisible);
            if (vialVisible)
            {
                vialCap.SetActive(elapsed < 4.75f);
                float sip = Ease(4.85f, 5.28f, elapsed) * (1f - Ease(6.08f, 6.9f, elapsed));
                Vector3 grip = hunter.EndingGrip + hunter.transform.forward * 0.025f;
                Vector3 towardMouth = (hunter.EndingMouth - grip).normalized;
                Vector3 aim = Vector3.Slerp(Vector3.up, towardMouth, sip);
                Vector3 contact = hunter.EndingMouth - aim * 0.108f;
                vial.transform.SetPositionAndRotation(Vector3.Lerp(grip, contact, sip * 0.71f),
                    Quaternion.FromToRotation(Vector3.up, aim));
            }
        }

        if (shards != null)
        {
            bool show = examining && (route == Route.IncompleteCure || elapsed < 4.03f);
            for (int i = 0; i < shards.Length; i++)
            {
                shards[i].SetActive(show);
                if (!show) continue;
                float radius = route == Route.Humanity ? Mathf.Lerp(0.19f, 0.015f, Ease(3.36f, 4.0f, elapsed)) : 0.125f;
                float angle = elapsed * 2.7f + i * (Mathf.PI * 2f / 3f);
                Vector3 offset = hunter.transform.right * Mathf.Cos(angle) + hunter.transform.forward * Mathf.Sin(angle);
                shards[i].transform.position = hand.position + Vector3.up * (0.075f + i * 0.018f) + offset * radius;
                shards[i].transform.rotation = Quaternion.Euler(23f + i * 18f, angle * Mathf.Rad2Deg, 43f - i * 9f);
            }
        }

        float ember = route == Route.Humanity ? 0.79f * (1f - Ease(5.45f, 6.95f, elapsed))
            : route == Route.PermanentFallen ? Ease(2.7f, 6.36f, elapsed) : 0.42f;
        DrawHandVeins(examining ? ember : 0f);
    }

    void DrawHandVeins(float intensity)
    {
        Vector3 wrist = hunter.EndingHand.position;
        Transform forearmBone = hunter.EndingForearm;
        if (forearmBone == null) return;
        Vector3 towardView = (view.transform.position - wrist).normalized;
        Vector3 across = Vector3.Cross(towardView, wrist - forearmBone.position).normalized;
        Vector3 root = Vector3.Lerp(wrist, forearmBone.position, 0.86f) + towardView * 0.042f;
        Vector3 tip = wrist + towardView * 0.045f + hunter.transform.forward * 0.045f;
        for (int i = 0; i < veins.Length; i++)
        {
            LineRenderer vein = veins[i];
            vein.enabled = intensity > 0.02f;
            if (!vein.enabled) continue;
            float side = i - 1;
            vein.SetPosition(0, root + across * side * 0.018f);
            vein.SetPosition(1, Vector3.Lerp(root, tip, 0.44f) + across * side * 0.037f);
            vein.SetPosition(2, Vector3.Lerp(root, tip, 0.70f) + across * (side * 0.021f + 0.009f));
            vein.SetPosition(3, tip + across * side * 0.023f);
            vein.startColor = new Color(1f, 0.09f, 0.17f, intensity * 0.7f);
            vein.endColor = new Color(1f, 0.30f, 0.19f, intensity);
        }
    }

    static void Place(ThroneRoomPresentation actor, Vector3 point, Vector3 gaze, ThroneRoomPresentation.EndingPose pose, float weight = 1f)
    {
        actor.SetEndingPose(pose, weight);
        actor.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(gaze - point, Vector3.up)));
    }

    void Dolly(Vector3 from, Vector3 to, Vector3 focus, float fieldOfView, float progress)
    {
        Vector3 position = Vector3.Lerp(from, to, progress);
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        view.fieldOfView = fieldOfView;
    }

    static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

    Light MakeLight(string label, Vector3 position, Color color, float intensity, float range)
    {
        var light = new GameObject(label).AddComponent<Light>();
        light.transform.SetParent(effects.transform);
        light.transform.position = position;
        light.type = LightType.Point;
        light.renderMode = LightRenderMode.ForcePixel;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        return light;
    }

    void ClearSet()
    {
        if (shotFinished && view != null) view.cullingMask = sceneCullingMask;
        shotFinished = false;
        if (throneSeal != null) throneSeal.SetPropertyBlock(originalSeal);
        throneSeal = null;
        RestoreTerrace();
        if (effects != null) { effects.SetActive(false); Destroy(effects); }
        foreach (Material material in materials) Destroy(material);
        materials.Clear();
        causeway = null;
        openedDawn = false;
        vial = vialCap = dagger = dawnSet = null;
        shards = null;
        veins = null;
    }

    void OnDestroy() => ClearSet();

    void BuildProps(int fragments)
    {
        Mesh blade = Resources.Load<Mesh>("Combat/HunterDagger");
        Material metal = Resources.Load<Material>("Combat/HunterSteel");
        if (blade != null && metal != null)
        {
            dagger = new GameObject("Fallen silver blade");
            dagger.transform.SetParent(effects.transform);
            dagger.AddComponent<MeshFilter>().sharedMesh = blade;
            dagger.AddComponent<MeshRenderer>().sharedMaterial = metal;
        }

        if (route == Route.Inheritance) return;
        if (route == Route.PermanentFallen) BuildThroneFractures();
        Material glass = FinishMaterial(new Color(0.24f, 0.52f, 0.73f), new Color(0.05f, 0.22f, 0.39f), 0.13f);
        Material trim = FinishMaterial(new Color(0.54f, 0.40f, 0.23f), Color.black, 0.65f);
        if (route == Route.Humanity)
        {
            vial = new GameObject("Complete cure");
            vial.transform.SetParent(effects.transform);
            Prop("Vial glass", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.089f, 0.137f, 0.066f), glass, vial.transform);
            Prop("Vial neck", PrimitiveType.Cylinder, Vector3.up * 0.08f, new Vector3(0.034f, 0.031f, 0.034f), glass, vial.transform);
            vialCap = Prop("Vial cap", PrimitiveType.Cylinder, Vector3.up * 0.115f,
                new Vector3(0.044f, 0.008f, 0.044f), trim, vial.transform);
            vial.SetActive(false);
            BuildDawnSet();
        }
        if (route == Route.Humanity || route == Route.IncompleteCure)
        {
            shards = new GameObject[Mathf.Clamp(fragments, 0, 3)];
            for (int i = 0; i < shards.Length; i++)
            {
                shards[i] = GothicRelicModels.CreateCureFragment(effects.transform, Vector3.zero, false, 0.28f);
                shards[i].SetActive(false);
            }
        }

        Material veinMaterial = new Material(Shader.Find("Sprites/Default"));
        materials.Add(veinMaterial);
        veins = new LineRenderer[3];
        for (int i = 0; i < veins.Length; i++)
        {
            var vein = new GameObject("Blood mark").AddComponent<LineRenderer>();
            vein.transform.SetParent(effects.transform);
            vein.positionCount = 4;
            vein.startWidth = 0.009f;
            vein.endWidth = 0.004f;
            vein.sharedMaterial = veinMaterial;
            vein.shadowCastingMode = ShadowCastingMode.Off;
            vein.enabled = false;
            veins[i] = vein;
        }
    }

    void BuildThroneFractures()
    {
        Material fracture = new Material(Shader.Find("Sprites/Default"));
        materials.Add(fracture);
        AddFracture(fracture, 0.056f, new Vector2(-0.53f, 3.47f), new Vector2(-0.26f, 3.21f),
            new Vector2(-0.34f, 2.99f), new Vector2(0.11f, 2.76f), new Vector2(0.05f, 2.43f),
            new Vector2(0.43f, 2.22f), new Vector2(0.53f, 1.64f));
        AddFracture(fracture, 0.031f, new Vector2(-0.34f, 2.99f), new Vector2(-0.56f, 2.86f),
            new Vector2(-0.48f, 2.69f), new Vector2(-0.72f, 2.50f));
        AddFracture(fracture, 0.039f, new Vector2(0.11f, 2.76f), new Vector2(0.43f, 2.87f),
            new Vector2(0.58f, 2.76f), new Vector2(0.79f, 2.80f));
        AddFracture(fracture, 0.025f, new Vector2(0.43f, 2.22f), new Vector2(0.66f, 2.24f),
            new Vector2(0.76f, 2.09f));
    }

    void AddFracture(Material material, float width, params Vector2[] points)
    {
        var line = new GameObject("Fractured throne inset").AddComponent<LineRenderer>();
        line.transform.SetParent(effects.transform);
        line.sharedMaterial = material;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.startWidth = width;
        line.endWidth = width * 0.3f;
        line.startColor = new Color(0.08f, 0.018f, 0.026f);
        line.endColor = new Color(0.17f, 0.025f, 0.031f);
        line.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
            line.SetPosition(i, new Vector3(points[i].x, points[i].y, 11.875f));
    }

    void BuildDawnSet()
    {
        dawnSet = new GameObject("Castle exit at dawn");
        dawnSet.transform.SetParent(effects.transform);
        Material sky = new Material(Resources.Load<Shader>("Combat/EndingDawn"));
        materials.Add(sky);
        Prop("Dawn horizon", PrimitiveType.Quad, new Vector3(0f, 9.5f, -49.4f),
            new Vector3(67.2f, 36.4f, 1f), sky, dawnSet.transform).transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        causeway = new Material(Resources.Load<Shader>("Combat/DawnCauseway"));
        materials.Add(causeway);
        GameObject arena = GameObject.Find("ArenaFloor");
        if (arena != null) causeway.mainTexture = arena.GetComponent<Renderer>().sharedMaterial.mainTexture;
        Prop("Causeway", PrimitiveType.Cube, new Vector3(0, -.15f, -32.94f),
            new Vector3(5.50f, .312f, 30.8f), causeway, dawnSet.transform);
        var pier = TerraceMaterial("Stone railing pier", causeway);
        var cap = TerraceMaterial("Carved pier cap", causeway);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 2.56f;
            Prop("Parapet", PrimitiveType.Cube, new Vector3(x, .17f, -34.45f),
                new Vector3(.32f, .52f, 27.7f), pier, dawnSet.transform);
            Prop("Coping", PrimitiveType.Cube, new Vector3(x, .48f, -34.45f),
                new Vector3(.39f, .105f, 27.7f), cap, dawnSet.transform);
            for (int bay = 0; bay < 10; bay++)
            {
                float z = -20.7f - 2.56f * bay;
                Prop("Pier", PrimitiveType.Cube, new Vector3(x, .425f, z),
                    new Vector3(.51f, .85f, .51f), pier, dawnSet.transform);
                Prop("Pier course", PrimitiveType.Cube, new Vector3(x, .72f, z),
                    new Vector3(.56f, .08f, .56f), cap, dawnSet.transform);
                Prop("Pier cap", PrimitiveType.Cube, new Vector3(x, .905f, z),
                    new Vector3(.62f, .12f, .62f), cap, dawnSet.transform);
            }
        }
        dawnSet.SetActive(false);
    }

    Material TerraceMaterial(string label, Material fallback)
    {
        Transform part = entry && entry.Terrace ? entry.Terrace.Find(label) : null;
        return part && part.TryGetComponent(out Renderer r) && r.sharedMaterial ? r.sharedMaterial : fallback;
    }

    static GameObject Prop(string label, PrimitiveType shape, Vector3 point, Vector3 scale, Material material, Transform parent)
    {
        GameObject prop = GameObject.CreatePrimitive(shape);
        prop.name = label;
        prop.transform.SetParent(parent, false);
        prop.transform.localPosition = point;
        prop.transform.localScale = scale;
        prop.GetComponent<Renderer>().sharedMaterial = material;
        if (prop.TryGetComponent(out Collider collider))
        {
            collider.enabled = false;
            Destroy(collider);
        }
        return prop;
    }

    Material FinishMaterial(Color color, Color emission, float metal)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.color = color;
        material.SetFloat("_Metallic", metal);
        material.SetFloat("_Smoothness", 0.58f);
        if (emission.maxColorComponent > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }
        materials.Add(material);
        return material;
    }

    void PlayScore()
    {
        scoreSource = effects.AddComponent<AudioSource>();
        scoreSource.playOnAwake = false;
        scoreSource.spatialBlend = 0f;
        AudioClip clip = ThroneRoomSound.Load("EndingAmbience");
        if (clip != null) scoreSource.PlayOneShot(clip, 0.35f);
    }
}
}
