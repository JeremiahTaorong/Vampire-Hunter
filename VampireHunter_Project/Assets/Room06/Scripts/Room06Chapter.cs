using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-35)]
public sealed class Room06Chapter : MonoBehaviour
{
    public GameObject hunterPrefab, thrallVisual, beastPrefab, keeperPrefab;
    public AnimationClip leapAttack;
    public AudioClip[] footsteps;
    [Tooltip("Optional build scene names supplied by adjoining chapters.")]
    public string previousScene = "Room05_BloodRitualHall", bellScene = "Room07_BellTower", throneScene = "Room08_ThroneRoom";

    // A neighbouring room may restore its shared hunter state at entry and capture it at departure.
    // The chapel JSON remains responsible for its used relics, opened seal and defeated guardian.
    public static event Action<string, Room06StoryState> Leaving;
    static string entryDoor;
    static Action<Room06Story> restorePlayer;

    public static AsyncOperation EnterFrom(string door, Action<Room06Story> restore = null)
    {
        if (door != "return" && door != "bell" && door != "throne")
            throw new ArgumentException("Expected return, bell or throne.", nameof(door));
        const string sceneName = "Room06_RuinedChapel";
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
            throw new InvalidOperationException("Add Room06_RuinedChapel to the build scene list.");
        entryDoor = door;
        restorePlayer = restore;
        return SceneManager.LoadSceneAsync(sceneName);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTravel() { entryDoor = null; restorePlayer = null; Leaving = null; }

    public static readonly string[] Sites = { "checkpoint", "font", "altar", "record", "training", "bell", "throne", "return", "archive", "vestry", "cacheWest", "cacheSouth", "cureFragment", "purificationRelic" };
    public static readonly string[] SiteNames = { "Hunter's vigil", "Purification font", "Altar of vows", "Elias's last record", "Hunter's training rack", "Bell tower stair", "Throne room doors", "Blood ritual hall", "Archive register", "The vestry inventory", "Forgotten medicine chest", "Hunter's supply satchel", "Hunter's cure fragment", "Consecrated ash reliquary" };

    public Room06Story Story { get; private set; }
    public Room06Combat Combat { get; private set; }
    public Room06World World { get; private set; }
    public Transform Hunter { get; private set; }
    public Camera View { get; private set; }
    public Room06CinematicDirector Cinematics { get; private set; }
    public bool Paused { get; private set; }
    public bool MapOpen { get; private set; }
    public bool ControlsOpen { get; private set; }
    public string Boundary { get; private set; }
    public string Toast { get; private set; }
    public float ToastUntil { get; private set; }
    public int Nearby { get; private set; } = -1;
    public bool Overlay => Story && (Story.IsModal || Paused || MapOpen || Boundary != null || FieldNotesJournal.BlocksInput || SkillLoadoutOverlay.IsOpen ||
        CinematicChapterReveal.BlocksInput || (Cinematics && Cinematics.BlocksInput));
    Room06HUD hud;
    Room06Sound soundscape;
    int approaching = -1, inputLockFrame;
    float approachStart;
    bool lastSeal, travelling;
    int visualState = -1;
    Room06Camera cameraRig;

    void Start()
    {
        World = GetComponent<Room06World>();
        Story = GetComponent<Room06Story>();
        Combat = GetComponent<Room06Combat>();
        View = Camera.main;
        var position = ChapterPassage.FromRitual ? Room06World.Spawn : Story.CheckpointPosition;
        bool fromThrone = DemoChapterRun.EnteringChapelFromFinale && Story.State.sealBroken;
        if (fromThrone) position = Room06World.MainExit + Vector3.back * 2.45f;
        if (entryDoor != null)
        {
            var door = entryDoor;
            var restore = restorePlayer;
            entryDoor = null;
            restorePlayer = null;
            if (restore != null)
            {
                restore(Story);
                var state = Story.State;
                state.hp = Mathf.Clamp(state.hp, 1, Story.MaxHP);
                state.bp = Mathf.Clamp(state.bp, 0, Story.MaxBP);
                state.committedC = state.permanentFallen ? Room06Story.CorruptionMax : Mathf.Clamp(state.committedC, 0, Room06Story.CorruptionMax);
                Story.AddCorruption(0);
            }
            fromThrone = door == "throne" && Story.State.sealBroken;
            position = door == "bell" ? Room06World.BellExit + Vector3.right * 1.3f :
                fromThrone ? Room06World.MainExit + Vector3.back * 2.45f : Room06World.Spawn;
        }
        if (NavMesh.SamplePosition(position, out var surface, 2f, NavMesh.AllAreas)) position = surface.position;
        var formalHunter = Resources.Load<GameObject>("FormalCombat/Hunter");
        var facing = fromThrone ? Quaternion.Euler(0,180,0) : Quaternion.identity;
        Hunter = Instantiate(formalHunter ? formalHunter : hunterPrefab, position, facing).transform;
        Hunter.name = "Hunter";
        DemoChapterRun.EnteringChapelFromFinale = false;
        // The upstream prefab also contains the prototype camera. This scene owns its view and listener.
        foreach (var embedded in Hunter.GetComponentsInChildren<Camera>(true))
        {
            embedded.enabled = false;
            if (embedded.CompareTag("MainCamera")) embedded.tag = "Untagged";
        }
        foreach (var embedded in Hunter.GetComponentsInChildren<AudioListener>(true)) embedded.enabled = false;
        foreach (var embedded in Hunter.GetComponentsInChildren<DemoCamera>(true)) embedded.enabled = false;
        Combat.keeperPrefab = keeperPrefab;
        Combat.Bind(Hunter, Story, World, thrallVisual, beastPrefab);
        Combat.Motion.BindLeap(leapAttack);
        cameraRig = View.GetComponent<Room06Camera>();
        if (cameraRig && Combat.Motion.DemoView)
            cameraRig.BindSharedOrbit(Combat.Motion.DemoView, this);
        if (Combat.Motion.DemoView)
        {
            var threshold = new GameObject("Throne doorway camera boundary").transform;
            threshold.SetParent(World.transform,false);
            threshold.SetPositionAndRotation(Room06World.MainExit,Quaternion.identity);
            Combat.Motion.DemoView.SetPassagePlane(threshold,3.6f);
            if(fromThrone)Combat.Motion.DemoView.RestoreConnectionView(180,Combat.Motion.DemoView.startPitch,false);
        }
        Cinematics = gameObject.AddComponent<Room06CinematicDirector>();
        Cinematics.Bind(this);
        Combat.InteractClick = ClickWorld;
        hud = gameObject.AddComponent<Room06HUD>();
        hud.Chapter = this;
        Combat.PointerBlocked = () => Overlay || hud.BlocksPointer();
        soundscape = gameObject.AddComponent<Room06Sound>();
        soundscape.Bind(Hunter, footsteps);
        Combat.Feedback += ActionFeedback;
        Story.Message += ShowToast;
        Story.TravelRequested += Travel;
        Story.Restarted += Reload;
        RefreshWorld();
        if (!Story.State.arrivalSeen)
        {
            Toast = Room06Localization.Pick("Moonlight falls through the broken rose window · E inspect relics · M map · J journal",
                "微光穿透破碎玫瑰窗……按 E 调查遗迹，按 M 查看地图，按 J 打开调查日志。");
            ToastUntil = float.PositiveInfinity;
            CinematicChapterReveal.Begin(Hunter.gameObject,
                CourtyardText.Get("THE RUINED CHAPEL", "残破礼拜堂"),
                CourtyardText.Get("CHAPTER V", "第五章"),
                () => { if (this && Story) { Story.OpenArrival(); BlockGameplay(); } });
        }
        else
        {
            Story.OpenArrival();
        }
        BlockGameplay();
    }

    void Update()
    {
        if (!Hunter || travelling) return;
        RefreshWorld();
        if (CinematicChapterReveal.BlocksInput)
        {
            BlockGameplay();
            return;
        }
        if (SkillLoadoutOverlay.BlocksInput) { BlockGameplay(); return; }
        if (Paused && Input.GetKeyDown(KeyCode.Q)) { Quit(); return; }
        if (Input.GetKeyDown(KeyCode.H)) ControlsOpen = !ControlsOpen;
        if (Overlay)
        {
            if (Cinematics && (Cinematics.Active || Cinematics.IsReturning) && Input.GetKeyDown(KeyCode.Space))
            {
                Cinematics.SkipMotion(); SuppressClick(); return;
            }
            if (MapOpen && Input.GetKeyDown(KeyCode.M))
            {
                Resume(); BlockGameplay(); return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
            }
            else if (Story.IsModal)
            {
                for (int i = 0; i < Mathf.Min(9, Story.Choices.Length); ++i)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) { Choose(i); break; }
                if (Story.IsModal && Story.Choices.Length == 1 &&
                    (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E))) Choose(0);
            }
            BlockGameplay();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) { Pause(); return; }
        if (Input.GetKeyDown(KeyCode.M)) { OpenMap(); BlockGameplay(); return; }
        CheckEncounters();
        if (!Combat.Busy && Input.GetKeyDown(KeyCode.L)) { Story.OpenLoadout(); BlockGameplay(); return; }
        if (float.IsPositiveInfinity(ToastUntil)) ToastUntil = Time.unscaledTime + 8;
        FindNearby();
        if (Input.GetMouseButtonDown(0) || Mathf.Abs(Input.GetAxisRaw("Horizontal")) + Mathf.Abs(Input.GetAxisRaw("Vertical")) > .05f)
            approaching = -1;
        if (!Combat.Busy && !Story.State.combatInProgress)
        {
            if (Nearby >= 0 && Input.GetKeyDown(KeyCode.E)) Visit(Nearby);
            else if (approaching >= 0)
            {
                if (InReach(approaching)) Visit(approaching);
                else if (Time.time - approachStart > .6f && !Combat.Motion.HasPath) approaching = -1;
            }
        }
        BlockGameplay();
    }

    // Cross a physical space to begin each encounter; no training-menu combat opt-in.
    public void CheckEncounters()
    {
        if (!Hunter || Overlay || Combat.Busy || Story.State.combatInProgress || Story.State.hp <= 0) return;
        var p = Hunter.position;
        int id = 0;
        if (!Story.IsEncounterCleared(1) && p.z > -35) id = 1;
        else if (Story.State.sealBroken && !Story.IsEncounterCleared(4) && p.z > Room06World.Barrier.z + .6f) id = 4;
        else if (p.x < -12 && p.z > -12 && p.z < 8 && !Story.IsEncounterCleared(2)) id = 2;
        else if (p.x > 12 && p.z > -12 && p.z < 8 && !Story.IsEncounterCleared(3)) id = 3;
        if (id != 0 && Story.CanStartEncounter(id) && Combat.BeginEncounter(id))
        {
            approaching = -1;
            Nearby = -1;
            soundscape.Chime(true);
        }
    }

    void RefreshWorld()
    {
        var s = Story.State;
        int bits = (s.checkpointActive ? 1 : 0) | (s.fontUsed ? 2 : 0) | (s.altar != 0 ? 4 : 0) |
                   (s.recordRead ? 8 : 0) | (s.mistUnlocked ? 16 : 0) | (s.sealBroken ? 32 : 0) |
                   (s.archiveRead ? 64 : 0) | (s.vestryRead ? 128 : 0) |
                   (s.cacheWestTaken ? 256 : 0) | (s.cacheSouthTaken ? 512 : 0) |
                   (UnifiedGameState.LoadCurrent().fragmentChapel ? 1024 : 0) |
                   (UnifiedGameState.LoadCurrent().HasClaimed("room06.purification_relic") ? 2048 : 0);
        if (bits == visualState) return;
        World.SetUsed("checkpoint", s.checkpointActive);
        World.SetUsed("font", s.fontUsed);
        World.SetUsed("altar", s.altar != 0);
        World.SetUsed("record", s.recordRead);
        World.SetUsed("training", s.mistUnlocked);
        World.SetUsed("archive", s.archiveRead);
        World.SetUsed("vestry", s.vestryRead);
        World.SetUsed("cacheWest", s.cacheWestTaken);
        World.SetUsed("cacheSouth", s.cacheSouthTaken);
        World.SetUsed("cureFragment", UnifiedGameState.LoadCurrent().fragmentChapel);
        World.SetUsed("purificationRelic", UnifiedGameState.LoadCurrent().HasClaimed("room06.purification_relic"));
        if (!AvailableSite(Nearby)) Nearby = -1;
        if (!AvailableSite(approaching)) approaching = -1;
        World.SetSealOpen(s.sealBroken);
        if (visualState >= 0 && !lastSeal && s.sealBroken) soundscape.Chime(true);
        lastSeal = s.sealBroken;
        visualState = bits;
    }

    public Vector3 SitePoint(int i) => World.Target(Sites[i]).position;
    bool SameSide(Vector3 p) => Story.State.sealBroken || (Hunter.position.z < Room06World.Barrier.z) == (p.z < Room06World.Barrier.z);
    static float Distance(Vector3 a, Vector3 b) { a.y = b.y; return Vector3.Distance(a, b); }
    internal bool AvailableSite(int i)
    {
        if (i < 0 || i >= Sites.Length) return false;
        if (Sites[i] == "cureFragment") return !UnifiedGameState.LoadCurrent().fragmentChapel;
        if (Sites[i] == "purificationRelic") return !UnifiedGameState.LoadCurrent().HasClaimed(UnifiedGameState.ChapelAsh);
        return true;
    }

    bool InReach(int i)
    {
        if (!AvailableSite(i)) return false;
        var point = SitePoint(i);
        if (!SameSide(point) || Distance(Hunter.position, point) > 2.3f) return false;
        var origin = Hunter.position + Vector3.up * .9f;
        var end = point + Vector3.up * .9f;
        var direction = end - origin;
        foreach (var hit in Physics.RaycastAll(origin, direction.normalized, direction.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(Hunter)) continue;
            if (hit.transform == World.Target(Sites[i]) || hit.transform.IsChildOf(World.Target(Sites[i]))) continue;
            var bounds = hit.collider.bounds;
            if (bounds.size.x < 3 && bounds.size.z < 3 && Distance(bounds.center, point) < 1.3f) continue;
            return false;
        }
        return true;
    }
    void FindNearby()
    {
        Nearby = -1;
        if (Story.State.combatInProgress || Combat.Busy || Combat.CanAbsorb()) return;
        float best = 2.3f;
        for (int i = 0; i < Sites.Length; i++)
        {
            var p = SitePoint(i);
            float d = Distance(Hunter.position, p);
            if (d <= best && InReach(i)) { best = d; Nearby = i; }
        }
    }

    bool ClickWorld(RaycastHit hit)
    {
        approaching = -1;
        if (Overlay || Combat.Busy || Story.State.combatInProgress) return false;
        int best = -1;
        float nearest = 1.25f;
        for (int i = 0; i < Sites.Length; i++)
        {
            if (!AvailableSite(i)) continue;
            var root = World.Target(Sites[i]);
            if (hit.transform == root || hit.transform.IsChildOf(root)) { best = i; break; }
            float d = Distance(hit.point, root.position);
            if (d < nearest) { nearest = d; best = i; }
        }
        if (best < 0) return false;
        if (InReach(best)) { Visit(best); return true; }
        var center = SitePoint(best);
        if (!SameSide(center)) { ShowToast("The blood seal bars the way."); return true; }
        Vector3 facing = Hunter.position - center; facing.y = 0;
        if (facing.sqrMagnitude < .01f) facing = Vector3.back;
        for (int step = 0; step < 8; step++)
        {
            var spot = center + Quaternion.Euler(0, step * 45f, 0) * facing.normalized * 1.4f;
            if (Combat.Approach(spot)) { approaching = best; approachStart = Time.time; return true; }
        }
        ShowToast("There is no clear path to that place.");
        return true;
    }

    internal void Visit(int i)
    {
        approaching = -1;
        if (!AvailableSite(i) || !InReach(i)) return;
        Combat.Motion.Stop(true);
        Story.Interact(Sites[i]);
        RefreshWorld();
        soundscape.Chime(false);
        BlockGameplay();
    }

    void ActionFeedback(string kind, Vector3 position)
    {
        // Native presentation schedules swing/contact sounds and camera impulses
        // at the actual blade contact. Chapter feedback only adds its HUD flash.
        if (kind == "hurt") hud.DamageFlash();
        if (kind == "holy" || kind == "death") soundscape.PlayCombat(kind, position);
    }

    public void Quit()
    {
        if (Cinematics) Cinematics.Cancel(true);
        Story.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void BlockGameplay()
    {
        bool overlay = Overlay;
        Combat.InputBlocked = overlay || Time.frameCount <= inputLockFrame;
        Time.timeScale = overlay && !CinematicChapterReveal.IsPlaying ? 0 : (Combat.Elite && Combat.Elite.ParryFocusActive ? .22f : 1f);
        if (overlay) approaching = -1;
    }
    public void Choose(int index) { Story.Choose(index); SuppressClick(); }
    public void HandleEscape()
    {
        if (Paused || MapOpen || Boundary != null) Resume();
        else if (Story && Story.IsModal) Story.Close();
        else Resume();
        if (Cinematics) Cinematics.Cancel();
        SuppressClick();
    }
    public void ShowToast(string message) { Toast = message; ToastUntil = Time.unscaledTime + 4.5f; }
    public void Pause() { if (Cinematics) Cinematics.Cancel(true); Paused = true; BlockGameplay(); }
    public void Resume() { Paused = false; MapOpen = false; Boundary = null; SuppressClick(); }
    public void OpenMap() { if (Cinematics) Cinematics.Cancel(true); Paused = false; MapOpen = true; SuppressClick(); }
    public void RestartPrompt() { if (Cinematics) Cinematics.Cancel(true); Paused = false; Boundary = null; Story.OpenRestart(); SuppressClick(); }
    public void OpenJournal() { if (Cinematics) Cinematics.Cancel(true); Resume(); FieldNotesJournal.Ensure().Open(); BlockGameplay(); }
    public void OpenLoadout() { if (Cinematics) Cinematics.Cancel(true); Paused = false; Story.OpenLoadout(); SuppressClick(); }
    void SuppressClick() { inputLockFrame = Time.frameCount + 1; BlockGameplay(); }
    void StartTrial() { Combat.BeginTrial(); }
    void Travel(string id)
    {
        if (Cinematics) Cinematics.Cancel(true);
        if (CourtyardSave.HasSelectedRun && (id == "return" || id == "throne"))
        {
            if (travelling || !Story.SaveProgress()) return;
            var state = Story.State;
            var unified = UnifiedGameState.LoadCurrent();
            var carry = new DemoChapterHandoff
            {
                hp = state.hp, bp = state.bp, committedC = state.committedC,
                potions = state.potions, purificationRelics = unified.purificationRelics,
                altarVow = state.altar, infected = true, permanentFallen = state.permanentFallen,
                burstEquipped = state.bloodA, mistUnlocked = state.mistUnlocked,
                slotAIsBlood = unified.slotAIsBlood, slotBIsBlood = unified.slotBIsBlood
            };
            int chapter = id == "return" ? 5 : 8;
            if (!DemoChapterRun.Travel(chapter, carry)) return;
            Leaving?.Invoke(id, state);
            travelling = true;
            Combat.InputBlocked = true;
            return;
        }
        var target = id == "bell" ? bellScene : id == "throne" ? throneScene : previousScene;
        if (!string.IsNullOrEmpty(target) && Application.CanStreamedLevelBeLoaded(target))
        {
            travelling = true;
            Leaving?.Invoke(id, Story.State);
            Combat.InputBlocked = true;
            Time.timeScale = 1;
            SceneManager.LoadSceneAsync(target);
        }
        else { Boundary = id; soundscape.Chime(true); BlockGameplay(); }
    }
    void Reload() { if (Cinematics) Cinematics.Cancel(true); Time.timeScale = 1; SceneManager.LoadScene(gameObject.scene.name); }
    void OnDestroy()
    {
        if (Cinematics) Cinematics.Cancel(true);
        Time.timeScale = 1;
        if (!Story) return;
        if (Combat) Combat.Feedback -= ActionFeedback;
        Story.Message -= ShowToast;
        Story.TravelRequested -= Travel;
        Story.Restarted -= Reload;
    }
}
