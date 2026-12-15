#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using VampireCombatTest;

internal sealed class Room06WardenVerification : MonoBehaviour
{
    const string Armed = "Room06WardenVerification.Armed";
    static string Result => RunStorage.Isolated ? "Evidence/RC/warden.txt" : "Evidence/room06-warden/playmode.txt";
    static readonly MethodInfo BeginAttack = typeof(Room06EliteBrain).GetMethod("BeginAttack", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo ParryUntil = typeof(Room06Motion).GetField("parryUntil", BindingFlags.Instance | BindingFlags.NonPublic);
    int passed, failed;
    string testDirectory, runSlot;

    [MenuItem("Vampire Demo/Verify Room 06 Bell Warden")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(DemoChapterRun.ChapelPath);
        Directory.CreateDirectory(Path.GetDirectoryName(Result));
        File.WriteAllText(Result, "Unity " + Application.unityVersion + "\n");
        SessionState.SetBool(Armed, true);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StartVerification()
    {
        if (!SessionState.GetBool(Armed, false)) return;
        SessionState.SetBool(Armed, false);
        var probe = new GameObject("Room 06 verification").AddComponent<Room06WardenVerification>();
        probe.runSlot = CourtyardSave.NewRunSlot();
        CourtyardSave.Slot = probe.runSlot;
        probe.testDirectory = DemoChapterRun.DirectoryFor("Chapel");
        probe.StartCoroutine(probe.Verify());
    }

    bool Check(bool result, string description)
    {
        File.AppendAllText(Result, (result ? "PASS " : "FAIL ") + description + "\n");
        if (result) passed++; else failed++;
        return result;
    }

    void Awake() => Application.logMessageReceived += CaptureError;
    void OnDestroy()
    {
        Application.logMessageReceived -= CaptureError;
        if (!string.IsNullOrEmpty(testDirectory))
        {
            string runDirectory = Path.GetDirectoryName(testDirectory);
            if (Directory.Exists(runDirectory)) Directory.Delete(runDirectory, true);
            string runFile = Path.Combine(RunStorage.Root, runSlot + ".json");
            if (File.Exists(runFile)) File.Delete(runFile);
        }
    }
    void CaptureError(string message, string stack, LogType type)
    {
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Check(false, message + "\n" + stack);
    }

    void Finish()
    {
        File.AppendAllText(Result, "RESULT " + passed + " passed / " + failed + " failed\n");
        if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        else EditorApplication.ExitPlaymode();
    }

    IEnumerator Verify()
    {
        yield return null;
        var chapter = FindObjectOfType<Room06Chapter>();
        if (!Check(chapter && chapter.Hunter && chapter.Combat && chapter.Story, "formal chapel initializes"))
        { Finish(); yield break; }
        float arrivalDeadline = Time.realtimeSinceStartup + 30;
        while (Time.realtimeSinceStartup < arrivalDeadline &&
            (chapter.Overlay || !chapter.Story.State.arrivalSeen || CinematicChapterReveal.IsPlaying))
        {
            if (chapter.Story.IsModal && !CinematicChapterReveal.BlocksInput) chapter.Choose(0);
            yield return null;
        }
        if (!Check(chapter.Story.State.arrivalSeen && !chapter.Overlay, "chapel arrival has released input"))
        { Finish(); yield break; }
        var combat = chapter.Combat;
        var story = chapter.Story;
        var motion = combat.Motion;
        story.State.clearedEncounters = 7;
        story.State.mistUnlocked = true;
        story.State.sealBroken = true;
        story.State.bp = story.MaxBP;
        chapter.World.SetSealOpen(true);
        yield return new WaitForSecondsRealtime(.4f);
        File.AppendAllText(Result, $"FIXTURE active={story.State.activeEncounter} combat={story.State.combatInProgress} modal={story.IsModal} overlay={chapter.Overlay} blocked={combat.InputBlocked} busy={combat.Busy} state={combat.Fighter.State} keeper={combat.keeperPrefab} canStart={story.CanStartEncounter(4)}\n");
        foreach (var point in new[] { new Vector3(-1.4f, 0, 12), new Vector3(1.4f, 0, 14.5f), new Vector3(0, 0, 28.5f), new Vector3(0, 0, 24) })
            File.AppendAllText(Result, $"NAV {point} {NavMesh.SamplePosition(point, out var hit, 1.8f, NavMesh.AllAreas)} {hit.position}\n");
        Check(combat.Fighter.enabled && combat.Fighter.motion.enabled, "formal CombatFighter and CombatMotion own the hunter");
        if (!Check(combat.BeginEncounter(4), "north encounter accepts real NavMesh spawn points"))
        { Finish(); yield break; }
        Check(combat.Wave == 1 && combat.EnemiesRemaining == 2 && !story.IsEncounterCleared(4), "starts with two sentries and exit remains gated");
        yield return null; // Let the sentries initialize their native CombatFighter health.
        story.Interact("throne");
        Check(!story.IsModal, "throne passage refuses entry before victory");
        foreach (var foe in combat.Enemies.ToArray()) foe.CommitExternalHealth(0, combat.Fighter);
        Check(!story.IsEncounterCleared(4), "scripted sentry defeat does not finish encounter");
        motion.Teleport(new Vector3(0, 0, 20));
        float deadline = Time.realtimeSinceStartup + 12f;
        while ((!combat.Elite || !combat.EncounterGateClosed) && Time.realtimeSinceStartup < deadline) yield return null;
        var boss = combat.Elite;
        if (!Check(boss && combat.EncounterGateClosed && combat.Wave == 2, "wave 2 spawns Bell Warden and closes the encounter gate"))
        { Finish(); yield break; }
        yield return null;
        var look = boss.GetComponent<Room06WardenPresentation>();
        Check(look && look.enabled && look.Animator && look.Animator.isHuman && look.Animator.runtimeAnimatorController &&
            look.Weapon && look.WeaponHead && !boss.GetComponent<Room06Duel.ThroneRoomPresentation>(), "independent Humanoid controller and hammer are bound");
        Check(boss.GetComponentsInChildren<SkinnedMeshRenderer>().Any(renderer => renderer.sharedMesh &&
            renderer.sharedMaterials.All(material => material && material.shader && material.shader.isSupported)),
            "armored model resolves renderable meshes and supported materials");
        Check(Resources.Load<AudioClip>("Warden/BellImpact"), "verified bell audio imports as AudioClip");
        Check(boss.CurrentHealth == 246 && boss.Fighter.health == 246, "single 246 HP pool");
        Check(boss.Fighter.Receive(combat.Fighter, 20f, false, false) && boss.CurrentHealth == 232, "native fighter hit applies 70% armored damage");

        Vector3 initial = boss.transform.position;
        yield return new WaitForSeconds(.6f);
        Check(Vector3.Distance(initial, boss.transform.position) > .1f, "Warden autonomously advances on NavMesh");
        MotionTo(new Vector3(0, 0, boss.transform.position.z - 1.75f));
        boss.BeginCombat();
        Check(Attack(Room06EliteBrain.AttackKind.DoubleSweep), "horizontal sweep enters wind-up");
        Vector3 direction = boss.AttackDirection;
        var progress = boss.AttackProgress;
        typeof(Room06Chapter).GetProperty("Paused").SetValue(chapter, true);
        yield return new WaitForSecondsRealtime(.18f);
        Check(Mathf.Approximately(boss.AttackProgress, progress), "attack clock freezes while input is blocked");
        chapter.Resume();
        while (boss.State == Room06EliteBrain.ActionState.Windup) yield return null;
        Check(Vector3.Angle(direction, boss.AttackDirection) < .01f, "sweep direction stays locked");
        int hp = motion.health;
        ParryUntil.SetValue(motion, Time.time + .28f);
        yield return new WaitForSeconds(.28f);
        Check(boss.Deflections == 1 && boss.State == Room06EliteBrain.ActionState.Recovery && motion.health == hp &&
            Mathf.Approximately(boss.PostureProgress, .45f), "formal RMB timing window deflects sweep, interrupts return strike and adds 45 posture");
        int before = boss.CurrentHealth;
        boss.Fighter.Receive(combat.Fighter, 44f, false, false);
        Check(boss.IsStaggered && boss.CurrentHealth == before - 44, "recovery takes full damage and breaks posture without healing");
        yield return new WaitForSeconds(2.5f);
        Check(!boss.IsStaggered && boss.PostureProgress == 0, "broken posture expires after kneel");

        MotionTo(boss.transform.position + Vector3.back * 1.3f);
        boss.BeginCombat();
        Check(Attack(Room06EliteBrain.AttackKind.BellSlam), "bell slam starts");
        hp = motion.health;
        yield return new WaitForSeconds(2.5f);
        Check(motion.health == hp - 22 && boss.ImpactCount >= 2, "slam damages only once across the core and wave");
        MotionTo(boss.transform.position + Vector3.back * 4.55f);
        boss.BeginCombat();
        Check(Attack(Room06EliteBrain.AttackKind.BellSlam), "second slam starts for mist fixture");
        while (boss.State == Room06EliteBrain.ActionState.Windup) yield return null;
        yield return new WaitForSeconds(.065f);
        hp = motion.health;
        bool mist = motion.TryBloodMist(Vector3.forward);
        Check(mist && motion.IsInvulnerable, "native C mist grants its short immunity on the formal hunter");
        yield return new WaitForSeconds(.36f);
        Check(!motion.IsInvulnerable, "mist immunity expires");
        Check(motion.health == hp, "mist avoids slam contact");
        MotionTo(boss.transform.position + Vector3.back * 1.4f);
        boss.BeginCombat();
        Check(Attack(Room06EliteBrain.AttackKind.BellSlam), "slam starts for X leap fixture");
        while (boss.State == Room06EliteBrain.ActionState.Windup) yield return null;
        combat.Fighter.weapon.equipped = true;
        hp = motion.health;
        float groundedY = motion.transform.position.y;
        Check(motion.StartLeap(), "formal X leap starts with the authored jump-chop clip");
        yield return new WaitForSeconds(.21f);
        Check(motion.IsAirborne && motion.transform.position.y >= groundedY + .25f && motion.health == hp,
            $"leap raises the controller and avoids the slam (height {motion.transform.position.y - groundedY:F2}, HP {motion.health}/{hp}, airborne {motion.IsAirborne})");
        before = boss.CurrentHealth;
        yield return new WaitForSeconds(.47f);
        Check(!motion.IsAirborne && Mathf.Abs(motion.transform.position.y - groundedY) < .12f &&
            boss.CurrentHealth < before && motion.health == hp, "leap returns to the floor and strikes on landing");

        MotionTo(boss.transform.position + Vector3.back * 4.0f);
        boss.BeginCombat();
        Check(Attack(Room06EliteBrain.AttackKind.BellRush), "rush starts");
        initial = boss.transform.position;
        direction = boss.AttackDirection;
        MotionTo(motion.transform.position + Vector3.right * 2f);
        yield return new WaitForSeconds(1.65f);
        float advance = Vector3.Dot(boss.transform.position - initial, direction);
        Check(advance > .25f && advance <= Room06EliteBrain.RushMaximumDistance + .05f &&
            Vector3.Angle(boss.AttackDirection, direction) < .01f, "rush advances along locked direction within 4.5 m");
        Check(boss.Fighter.Receive(combat.Fighter, 999f, false, false) && !boss.IsAlive, "native hit dispatches boss defeat");
        Check(story.IsEncounterCleared(4) && !story.State.combatInProgress && !combat.EncounterGateClosed &&
            story.State.essencePresent && story.State.essenceEncounter == 4, "defeat settles encounter, opens gate and spawns essence");
        var loaded = new Room06StorySave(testDirectory).Load();
        Check((loaded.clearedEncounters & 8) != 0 && loaded.sealBroken, "settlement persists in the isolated chapter save");
        story.Interact("throne");
        Check(story.IsModal && story.Choices.Length == 2 && DemoChapterRun.CanTravel(8),
            "victory unlocks the throne dialogue and its destination is in the build");
        Finish();

        bool Attack(Room06EliteBrain.AttackKind kind) => (bool)BeginAttack.Invoke(boss, new object[] { kind });
        void MotionTo(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out var hit, 1.5f, NavMesh.AllAreas)) point = hit.position;
            motion.Teleport(point);
            motion.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(boss.transform.position - point, Vector3.up));
        }
    }
}
#endif
