using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using VampireCombatTest;

[InitializeOnLoad]
static class CourtyardInvestigationVerification
{
    const string Pending = "Vampire.Demo.CourtyardInvestigation";
    const string ReturnToCourtyard = Pending + ".ReturnToCourtyard";
    static readonly Stack<IEnumerator> Steps = new Stack<IEnumerator>();
    static int passed, failed;
    static double deadline;

    static CourtyardInvestigationVerification() => EditorApplication.playModeStateChanged += PlayModeChanged;

    [MenuItem("Vampire Demo/Verify courtyard investigation")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SessionState.SetBool(ReturnToCourtyard,SceneManager.GetActiveScene().path == CourtyardLibraryConnection.FormalPath);
        EditorSceneManager.OpenScene(Room01PlayEntry.OrbitPrologue);
        SessionState.SetBool(Pending,true);
        EditorApplication.EnterPlaymode();
    }

    static void PlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending,false))
        {
            SessionState.EraseBool(Pending);
            CourtyardSave.Slot = "courtyard-investigation-qa-" + DateTime.UtcNow.Ticks;
            passed = failed = 0;
            deadline = EditorApplication.timeSinceStartup + 380;
            Steps.Push(Verify());
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Tick;
            Steps.Clear();
        }
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ReturnToCourtyard,false))
        {
            SessionState.EraseBool(ReturnToCourtyard);
            EditorApplication.delayCall += () => EditorSceneManager.OpenScene(CourtyardLibraryConnection.FormalPath);
        }
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Courtyard investigation verification timed out.");
            if (Steps.Peek().MoveNext())
            {
                if (Steps.Peek().Current is IEnumerator nested) Steps.Push(nested);
                return;
            }
            Steps.Pop();
            if (Steps.Count != 0) return;
        }
        catch (Exception error)
        {
            failed++;
            Debug.LogException(error);
        }
        EditorApplication.update -= Tick;
        Steps.Clear();
        Debug.Log($"COURTYARD QA FINAL {passed} passed / {failed} failed");
        if (Application.isBatchMode) EditorApplication.Exit(failed==0?0:1);
        else EditorApplication.ExitPlaymode();
    }

    static void Check(bool condition, string label)
    {
        if (condition) passed++; else failed++;
        Debug.Log("COURTYARD QA " + (condition ? "PASS " : "FAIL ") + label);
    }

    static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectOfType<T>();

    static CourtyardInteraction Interaction(CourtyardInteraction.Kind kind) => UnityEngine.Object
        .FindObjectsOfType<CourtyardInteraction>().Single(item => item.kind == kind);

    static IEnumerator Verify()
    {
        yield return null;
        yield return null;
        while (CinematicChapterReveal.IsPlaying || CinematicChapterReveal.BlocksInput) yield return null;
        var link = Find<CourtyardRegionLink>();
        var flow = Find<DemoPrologueFlow>();
        var prologueCombat = flow.GetComponent<FormalCombat>();
        Check(prologueCombat && prologueCombat.Hunter.motion.actor.isHuman &&
            prologueCombat.Hunter.weapon && prologueCombat.Hunter.attacks.Any(attack => attack.id == "special"),
            "formal prologue uses the latest hunter avatar, sword and combo");
        flow.BeginHunt();
        yield return null;
        var prologueZombie = flow.enemy.GetComponent<DemoEnemy>();
        var zombieActor = prologueCombat.Arena.enemies.Single();
        Check(prologueZombie.gameObject.activeInHierarchy && zombieActor.motion.Ready &&
            zombieActor.attacks.Length > 0,
            "forest encounter activates the zombie motion library and attacks");
        var hero = prologueCombat.Hunter;
        // The forest starts outside the threat radius. Put the player on the encounter path first.
        if (!prologueCombat.Arena.InCombat)
        {
            var approach = Vector3.MoveTowards(zombieActor.transform.position, hero.transform.position, 8f);
            if (!NavMesh.SamplePosition(approach, out var near, 9f, NavMesh.AllAreas) ||
                !flow.GetComponent<NavMeshAgent>().Warp(near.position))
                throw new InvalidOperationException("Could not reach the forest encounter for the stamina check.");
            yield return null;
        }
        Check(prologueCombat.Arena.InCombat, "forest stamina test has a live threat within 22 m");
        var forward = flow.transform.forward;
        hero.moveInput = forward;
        Check(hero.Request(CombatCommand.Roll) && hero.State == CombatState.Roll &&
            Mathf.Abs(hero.stamina - 80f) < .01f, "formal roll starts the new clip and spends stamina");
        flow.GetComponent<DemoHealth>().RestoreForRetry();
        Check(hero.State == CombatState.Free && Mathf.Approximately(hero.stamina, 100f),
            "checkpoint retry resets player combat state and stamina");
        prologueZombie.TakeDamage(prologueZombie.maxHealth);
        Check(!prologueZombie.IsAlive && zombieActor.State == CombatState.Dead &&
            flow.Current == DemoPrologueFlow.Stage.MentorClue && !flow.mentorClue.activeInHierarchy,
            "zombie death enables the castle reveal while the old clue object stays hidden");
        flow.FinishMentorStory();
        Check(flow.Current == DemoPrologueFlow.Stage.Complete, "formal prologue reaches its gate after defeating the zombie");
        var save = CourtyardSave.Read();
        save.courtyardIntroSeen = true;
        save.Write();
        var prologueAgent = flow.GetComponent<NavMeshAgent>();
        var gate = link.overlookExit;
        Check(gate && NavMesh.SamplePosition(gate.position, out _, 2f, NavMesh.AllAreas), "prologue castle gate stands on the approach");
        NavMesh.SamplePosition(gate.position, out var entry, 2f, NavMesh.AllAreas);
        prologueAgent.Warp(entry.position);
        Check(link.EnterCourtyard(), "completed prologue uses the real castle gate");
        while (SceneManager.GetActiveScene().name != CourtyardLibraryConnection.FormalScene) yield return null;
        yield return null;
        yield return null;
        var chapter = Find<CourtyardChapter>();
        Check(chapter && chapter.State.prologueComplete && chapter.libraryConnection.IsFormal &&
            Vector3.Distance(chapter.transform.position, chapter.spawn.position) < 4f,
            "prologue arrives at the west gate of the formal courtyard");
        var savedSlot = CourtyardSave.Slot;
        while (CinematicChapterReveal.BlocksInput || CinematicChapterReveal.IsPlaying) yield return null;
        yield return ClearFormalEncounter(chapter);
        if (failed != 0) yield break;
        yield return Investigate(chapter, true);
        if (failed != 0) yield break;
        float opened = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - opened < .6f) yield return null;
        yield return Travel(chapter, new Vector3(8.5f,.6f,-11f), 1.25f, "west bridge approach");
        yield return Travel(chapter, new Vector3(19f,.6f,-11.5f), 1.25f, "middle of the stone bridge");
        var bend = GameObject.Find("East bridge bend to library");
        if (bend)
        {
            var paving = bend.transform.Find("Continuous paving and deck collider").GetComponent<MeshCollider>();
            var vertices = paving.sharedMesh.vertices;
            var gateTransform = Find<CourtyardLibraryFacade>().transform;
            foreach (int section in new[] { 0, 6, 12, 18, 23 })
            {
                Vector3 point = paving.transform.TransformPoint((vertices[section * 12] + vertices[section * 12 + 1]) * .5f);
                Check(paving.Raycast(new Ray(point + Vector3.up, Vector3.down), out var hit, 1.1f) &&
                    Mathf.Abs(hit.point.y - point.y) < .025f, "the new deck has support at section " + section);
                yield return Travel(chapter, point, .57f, "bridge bend section " + section);
            }
            Vector3 railProbe = paving.transform.TransformPoint((vertices[10 * 12] + vertices[10 * 12 + 1]) * .5f) + Vector3.up * .45f;
            Vector3 crossDeck = paving.transform.TransformVector(vertices[10 * 12 + 1] - vertices[10 * 12]).normalized;
            foreach (int side in new[] { -1, 1 })
                Check(Physics.RaycastAll(railProbe, crossDeck * side, 4f).Any(hit =>
                    hit.collider.transform.parent == bend.transform), "bridge bend parapet is solid on side " + side);
            yield return Capture("bent-bridge-to-library",new Vector3(20.7f,4.85f,-12f),
                gateTransform.TransformPoint(new Vector3(0,3f,0)));
        }
        yield return Travel(chapter, CourtyardInteraction.Kind.LibraryDoor);
        var courtyard = SceneManager.GetActiveScene();
        var camera = Camera.main;
        var entrance = chapter.libraryConnection;
        var facade = Find<CourtyardLibraryFacade>();
        Check(facade.lockedBarrier.enabled && chapter.RequiresLibraryDoorInteraction,
            "the physical double door stays closed after deduction");
        if (!chapter.Interact(CourtyardInteraction.Kind.LibraryDoor))
            throw new InvalidOperationException("The nearby E interaction could not open the double door.");
        // The facade now animates both leaves over 1.6 s. Verify the transition and final state.
        float doorDeadline = Time.realtimeSinceStartup + 5f;
        bool moving = false;
        while (Time.realtimeSinceStartup < doorDeadline)
        {
            float left = Quaternion.Angle(facade.leftLeaf.localRotation, Quaternion.identity);
            float right = Quaternion.Angle(facade.rightLeaf.localRotation, Quaternion.identity);
            if (left > 95.9f && right > 95.9f) break;
            if (left > 1f && left < 94f && right > 1f && right < 94f) moving = true;
            yield return null;
        }
        Check(moving, "both leaves pass through intermediate positions before opening");
        Check(!facade.lockedBarrier.enabled && DoorLamps(true) &&
            Quaternion.Angle(facade.leftLeaf.localRotation, Quaternion.identity) > 90f &&
            Quaternion.Angle(facade.rightLeaf.localRotation, Quaternion.identity) > 90f,
            "E opens both door leaves and switches on the lanterns");

        // Carved NavMesh data is applied asynchronously after disabling the door obstacle.
        float navigationReady = Time.realtimeSinceStartup + .35f;
        while (Time.realtimeSinceStartup < navigationReady) yield return null;
        var hallEntry = entrance.continuousHall.TransformPoint(new Vector3(21f, 0f, 1.5f));
        yield return Travel(chapter, hallEntry, .6f, "hall entrance through the east door");
        Check(entrance.ContainsHallPosition(chapter.transform.position) &&
            SceneManager.GetActiveScene() == courtyard && Camera.main == camera, "seamless entry preserves the scene and camera");
        var hall = Find<CourtyardLibraryArrival>();
        var map = hall.Anchor(CourtyardLibraryArrival.Station.Map);
        yield return Travel(chapter, map.position - entrance.continuousHall.forward * 1.8f, .65f, "library layout map");
        Check(hall.Inspect(CourtyardLibraryArrival.Station.Map), "library map is readable");
        hall.ClosePage();
        var disk = CourtyardSave.Read();
        Check(disk.libraryMap && disk.libraryEntranceOpened && disk.destination == CourtyardLibraryConnection.HallCheckpoint &&
            disk.tally && disk.courtyardConclusion, "one save contains the hall checkpoint, map, door and courtyard investigation");

        SceneManager.LoadScene(CourtyardLibraryConnection.FormalScene);
        yield return null;
        yield return null;
        chapter = Find<CourtyardChapter>();
        Check(chapter.libraryConnection.ContainsHallPosition(chapter.transform.position) &&
            chapter.State.libraryMap && !chapter.libraryBarrier.enabled, "reload restores the hall checkpoint and open door");

        yield return Travel(chapter, CourtyardInteraction.Kind.LibraryDoor);
        Check(CourtyardSave.Read().destination != CourtyardLibraryConnection.HallCheckpoint,
            "walking out restores the courtyard checkpoint as the active checkpoint");
        yield return Travel(chapter, CourtyardInteraction.Kind.ReturnDoor);
        if (!chapter.Interact(CourtyardInteraction.Kind.ReturnDoor))
            throw new InvalidOperationException("The west gate could not return to the prologue.");
        while (SceneManager.GetActiveScene().name != CourtyardRegionLink.OrbitPrologueScene) yield return null;
        yield return null;
        yield return null;
        link = Find<CourtyardRegionLink>();
        flow = Find<DemoPrologueFlow>();
        Check(CourtyardSave.Slot == savedSlot && flow.Current == DemoPrologueFlow.Stage.Complete &&
            FieldNotesJournal.Ensure().Has("room01.conclusion") && Vector3.Distance(flow.transform.position, link.overlookExit.position) < 3f,
            "west gate restores the completed prologue and the same save slot");
        if (!link.EnterCourtyard())
            throw new InvalidOperationException("The completed prologue could not re-enter the courtyard.");
        while (SceneManager.GetActiveScene().name != CourtyardLibraryConnection.FormalScene) yield return null;
        yield return null;
        yield return null;
        chapter = Find<CourtyardChapter>();
        Check(chapter.State.libraryMap && chapter.State.tally && chapter.LibraryOpen && !chapter.libraryBarrier.enabled,
            "returning from the prologue preserves courtyard and library progress");
        Check(chapter.RetryAtCheckpoint() && chapter.State.cleared && chapter.State.tally && chapter.LibraryOpen,
            "chapel checkpoint retry retains completed investigation");

        var savedHall = CourtyardSave.Read();
        savedHall.destination = CourtyardLibraryConnection.HallCheckpoint;
        var resumeSlot = CourtyardSave.NewRunSlot();
        CourtyardSave.Slot = resumeSlot;
        string resumeFile = CourtyardSave.PathName;
        savedHall.Write();
        SceneManager.LoadScene(CourtyardRegionLink.OrbitPrologueScene);
        yield return null;
        yield return null;
        link = Find<CourtyardRegionLink>();
        Check(CourtyardSave.Slot != resumeSlot && Find<DemoPrologueFlow>().Current == DemoPrologueFlow.Stage.Investigate,
            "fresh prologue still starts a new game");
        if (!ContinueFixture(link, resumeSlot))
            throw new InvalidOperationException("Could not load the fixture through the prologue pause-menu action.");
        while (SceneManager.GetActiveScene().name != CourtyardLibraryConnection.FormalScene) yield return null;
        yield return null;
        yield return null;
        chapter = Find<CourtyardChapter>();
        Check(CourtyardSave.Slot == resumeSlot && chapter.State.libraryMap &&
            chapter.libraryConnection.ContainsHallPosition(chapter.transform.position),
            "pause-menu resume selects the saved run and restores the hall checkpoint");
        CourtyardSave.Slot = savedSlot;
        File.Delete(resumeFile);
        File.Delete(resumeFile + ".bak");

        var next = new CourtyardSave {prologueComplete = true, courtyardIntroSeen = true, cleared = true};
        next.Write();
        FieldNotesJournal.Ensure().NewGame();
        SceneManager.LoadScene(CourtyardLibraryConnection.FormalScene);
        yield return null;
        yield return null;
        chapter = Find<CourtyardChapter>();
        yield return Investigate(chapter,false);
    }

    static IEnumerator ClearFormalEncounter(CourtyardChapter chapter)
    {
        var combat = chapter.GetComponent<FormalCombat>();
        var hero = combat.Hunter;
        var zombie = combat.Arena.enemies[0];
        var beast = combat.Arena.enemies[1];
        Check(!chapter.State.cleared && combat && !chapter.StoryOnly && beast.beast &&
            !beast.motion.actor.isHuman && beast.attacks.Any(attack => attack.id == "beast-pounce"),
            "fresh courtyard has the real generic Blood Beast plus the zombie encounter");
        var agent = chapter.GetComponent<NavMeshAgent>();
        var approach = chapter.thrall.transform.position;
        if (!NavMesh.SamplePosition(approach, out var contact, 2f, agent.areaMask) || !agent.Warp(contact.position))
            throw new InvalidOperationException("The formal courtyard zombie is outside the NavMesh.");
        yield return null;
        yield return null;
        Check(chapter.CombatActive && zombie.hasControl && !beast.hasControl, "courtyard encounter starts with its zombie");
        var hp = chapter.PlayerHealth.Health;
        hero.Receive(zombie, 14, true, true);
        Check(hero.State == CombatState.Hurt && chapter.PlayerHealth.Health == hp - 14,
            "new hit reaction updates the official HP component");
        chapter.PlayerHealth.RestoreForRetry();
        hero.weapon.equipped = true;
        Check(hero.Request(CombatCommand.Light) && hero.Attack.id == "light0" &&
            Mathf.Approximately(hero.Attack.speed, 1.35f), "formal hunter starts the updated normal attack");
        chapter.PlayerHealth.RestoreForRetry();
        hero.weapon.equipped = true;
        Check(hero.Request(CombatCommand.Special) && hero.Attack.windows.Length == 3 && hero.SteeringCombo,
            "formal hunter runs the three-hit mouse-steered combo");
        chapter.PlayerHealth.RestoreForRetry();
        hero.SetGuardHeld(true);
        Check(hero.Request(CombatCommand.Guard) && hero.GuardPhase == GuardStage.Raise,
            "formal hunter uses the held-guard state machine");
        chapter.PlayerHealth.RestoreForRetry();
        chapter.thrall.TakeDamage(chapter.thrall.maxHealth);
        yield return null;
        yield return null;
        Check(beast.hasControl && beast.body.enabled && !chapter.State.cleared,
            "the zombie death activates Blood Beast without clearing the courtyard");
        var beastAgent = chapter.beast.GetComponent<NavMeshAgent>();
        Check(beastAgent.isOnNavMesh && beast.motion.Ready, "Blood Beast animator and actual scene NavMesh are ready");
        var target = beast.transform.position + beast.transform.forward * 3.5f;
        if (NavMesh.SamplePosition(target, out var pounceTarget, 2f, agent.areaMask))
            agent.Warp(pounceTarget.position);
        beast.target = hero;
        beast.BeginAttack(beast.attacks.Single(attack => attack.id == "beast-pounce"));
        var beastRoot = chapter.beast.transform;
        Vector3 before = beastRoot.position;
        float until = Time.realtimeSinceStartup + 1.8f;
        while (beast.motion.Phase < .65f && Time.realtimeSinceStartup < until) yield return null;
        Check(Vector3.Distance(before, beastRoot.position) > .15f && beastAgent.isOnNavMesh,
            "Blood Beast pounce moves the chapter actor on the NavMesh");
        chapter.PlayerHealth.RestoreForRetry();
        chapter.beast.TakeDamage(chapter.beast.maxHealth);
        Check(beast.State == CombatState.Dead && chapter.State.cleared && !chapter.CombatActive &&
            CourtyardSave.Read().cleared, "Blood Beast death clears the courtyard and persists the story gate");
    }

    static bool ContinueFixture(CourtyardRegionLink link, string resumeSlot)
    {
        // Exercise the action used by the pause menu, then restore the user's preference.
        const string preference = "Demo.LatestCourtyardRun";
        bool hadPreference = !RunStorage.Isolated && PlayerPrefs.HasKey(preference);
        string previous = hadPreference ? PlayerPrefs.GetString(preference) : null;
        string activeSlot = CourtyardSave.Slot;
        string previousQA = RunStorage.Latest;
        try
        {
            CourtyardSave.Slot = resumeSlot;
            CourtyardSave.RememberRun();
            CourtyardSave.Slot = activeSlot;
            var action = typeof(CourtyardRegionLink).GetMethod("ContinueSavedRun",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (bool)action.Invoke(link, null);
        }
        finally
        {
            if (RunStorage.Isolated) RunStorage.Latest = previousQA;
            else
            {
                if (hadPreference) PlayerPrefs.SetString(preference, previous);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
            }
        }
    }

    static IEnumerator Investigate(CourtyardChapter chapter, bool leftFirst)
    {
        var agent = chapter.GetComponent<NavMeshAgent>();
        Check(chapter.State.cleared && !chapter.CombatActive &&
            (!chapter.thrall.gameObject.activeSelf || !chapter.thrall.IsAlive) &&
            (!chapter.beast.gameObject.activeSelf || !chapter.beast.IsAlive) && !chapter.entranceBarrier.enabled,
            "investigation starts after the encounters without a west-gate combat lock");
        Check(chapter.GetComponent<DemoMovement>().UsesChapterCombat && !Find<CourtyardGuard>(),
            "formal exploration keeps the new battle controller without legacy guard");
        var tally = Interaction(CourtyardInteraction.Kind.Tally);
        var tomb = Interaction(CourtyardInteraction.Kind.Inscription);
        var gate = Interaction(CourtyardInteraction.Kind.LibraryDoor);
        Check(tally.transform.position.y > 6.8f && tally.transform.position.x < -26,"tally is inside the upper west arcade at " + tally.transform.position);
        var pile = GameObject.Find("Exposed villager pile");
        Check(pile && pile.GetComponentsInChildren<SkinnedMeshRenderer>().Count(r => r.enabled) >= 3 &&
            pile.transform.childCount >= 3 && !GameObject.Find("Shrouded villager 1"),
            "three uncovered posed villagers overlap at the west end");
        var chapel = GameObject.Find("collapsed-gothic-chapel-ruin");
        Check(chapel && Mathf.Abs(chapel.transform.position.y) < .06f &&
            !GameObject.Find("Chapel plinth body") && !GameObject.Find("Chapel plinth paving") && !GameObject.Find("Chapel stairs ramp"),
            "chapel sits at grade with the plinth and old ramp removed");
        Check(NavMesh.SamplePosition(new Vector3(30,0,-3.20f), out var chapelFloor,.6f,NavMesh.AllAreas) &&
            Mathf.Abs(chapelFloor.position.y) < .3f, "chapel frontage is walkable at grade");
        Check(tomb.transform.position.y >= 8.5f && tomb.transform.position.z >= 34,"warning is on the high tomb walkway at " + tomb.transform.position);
        Check(chapter.libraryBarrier.enabled && !chapter.LibraryOpen && DoorLamps(false),"vestibule is locked and lamps are off without the clues");
        var facade = Find<CourtyardLibraryFacade>();
        if (facade)
            Check(facade.lockedBarrier.enabled && facade.leftLeaf.localRotation == Quaternion.identity &&
                facade.rightLeaf.localRotation == Quaternion.identity, "cathedral double doors start closed with a physical lock");
        Check(!chapter.Interact(CourtyardInteraction.Kind.LibraryDoor),"door cannot be operated remotely");

        if (leftFirst)
        {
            Vector3 entryPoint = chapter.transform.position;
            agent.Warp(tally.transform.position);
            Check(!chapter.Interact(CourtyardInteraction.Kind.Tally) && !chapter.State.tally,"arcade waits for the chapel clue");
            agent.Warp(entryPoint);
        }
        var threshold = chapel.transform.TransformPoint(new Vector3(-.38f,.02f,7.05f));
        yield return Travel(chapter,threshold,1.1f,"chapel exterior threshold");
        Check(!chapter.Interact(CourtyardInteraction.Kind.Evidence) && !chapter.State.evidence,
            "chapel evidence cannot be read from the threshold");
        if (leftFirst) yield return CheckChapelBoulders(chapter,chapel.transform);
        yield return Travel(chapter,CourtyardInteraction.Kind.Evidence);
        var clue = Interaction(CourtyardInteraction.Kind.Evidence).transform;
        var surface = clue.Find("Interior clue surface");
        var raised = chapel.transform.InverseTransformPoint(agent.transform.position);
        Check(raised.z < -2.9f && raised.y > 1f &&
            Physics.Raycast(agent.transform.position + Vector3.up * .4f,Vector3.down,out var support,1f) &&
            support.collider.transform.IsChildOf(chapel.transform) &&
            Mathf.Abs(support.point.y-agent.transform.position.y) < .20f,
            "agent climbs and stands at the visible interior stone height at " + raised.ToString("F2"));
        var behindWall = chapel.transform.TransformPoint(new Vector3(-1.58f,raised.y,-6.1f));
        Check(NavMesh.Raycast(agent.transform.position,behindWall,out _,agent.areaMask),
            "rear chapel wall stops movement through the building");
        Check(surface && Vector3.Distance(GameObject.Find("Silver cuts and chapel runes").transform.position,surface.position) < .02f,
            "silver cuts and dark-red runes are mounted on the interior wall");
        if (leftFirst)
            yield return Capture("chapel-interior",chapel.transform.TransformPoint(new Vector3(-2.75f,2.80f,.3f)),surface.position);
        Inspect(chapter,CourtyardInteraction.Kind.Evidence);
        Check(FieldNotesJournal.Ensure().Has("room01.silver") && FieldNotesJournal.Ensure().Has("room01.runes"),
            "interior inspection records both clues in Field Notes");
        yield return null;
        var first = leftFirst ? CourtyardInteraction.Kind.Tally : CourtyardInteraction.Kind.Inscription;
        var last = leftFirst ? CourtyardInteraction.Kind.Inscription : CourtyardInteraction.Kind.Tally;
        yield return Travel(chapter,first);
        if (leftFirst)
        {
            var props = GameObject.Find("Arcade body staging").transform;
            yield return Capture("arcade-tally", props.position + new Vector3(1.55f,1.57f,-1.2f),
                props.position + new Vector3(-.35f,.25f,.38f));
        }
        Inspect(chapter,first);
        yield return null;
        Check(!chapter.CanConfirmInvestigation && chapter.libraryBarrier.enabled,"one upper clue leaves the investigation incomplete");
        yield return Travel(chapter,last);
        Inspect(chapter,last);
        yield return null;
        yield return null;
        Check(chapter.CanConfirmInvestigation && chapter.libraryBarrier.enabled,"three clues enable journal reasoning while the door stays closed");
        var journal = FieldNotesJournal.Ensure();
        journal.Open();
        Check(FieldNotesJournal.IsOpen,"field notes open at the last clue");
        Check(!journal.ResolveCourtyard(false) && chapter.libraryBarrier.enabled,"west-gate inference keeps door locked");
        Check(journal.ResolveCourtyard(true) && chapter.LibraryOpen && chapter.libraryBarrier.enabled &&
            chapter.RequiresLibraryDoorInteraction, "east-bridge inference unlocks the E interaction while the door stays closed");
        journal.Close();
        yield return null;
        Check(CourtyardSave.Read().tally && CourtyardSave.Read().courtyardConclusion,"tally and resolution are persisted");
    }

    static bool DoorLamps(bool expected)
    {
        var lamps = Find<CourtyardInvestigationScene>().GetComponentsInChildren<Light>()
            .Where(light => light.name == "Library door lantern").ToArray();
        return lamps.Length == 2 && lamps.All(light => light.enabled == expected);
    }

    static IEnumerator Capture(string name,Vector3 position,Vector3 point)
    {
        var camera = Camera.main;
        var follow = camera.GetComponent<DemoCamera>();
        Vector3 oldPosition = camera.transform.position;
        Quaternion oldRotation = camera.transform.rotation;
        follow.enabled = false;
        camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(point-position));
        yield return null;
        string directory = Path.Combine(Application.dataPath, "..", "Evidence", RunStorage.Isolated ? "RC/investigation" : "formal-combat-20261203");
        Directory.CreateDirectory(directory);
        SceneViewEvidence.Save(Path.Combine(directory,name+".png"));
        yield return null;
        yield return null;
        camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
        follow.enabled = true;
    }

    static void Inspect(CourtyardChapter chapter,CourtyardInteraction.Kind kind)
    {
        Check(chapter.Interact(kind),"inspect " + kind);
        Find<CourtyardPresentation>().DismissReading();
    }

    static IEnumerator CheckChapelBoulders(CourtyardChapter chapter,Transform chapel)
    {
        var model = chapel.GetComponent<LODGroup>().GetLODs()[0].renderers.Single().GetComponent<MeshFilter>();
        var stoneFloor = model.GetComponent<MeshCollider>();
        Check(stoneFloor && stoneFloor.sharedMesh == model.sharedMesh,
            "chapel floor and fallen masonry use the visible stone mesh for contacts");

        var boulderPoint = chapel.TransformPoint(new Vector3(2.49f,1.61f,-.25f));
        var boulder = Physics.RaycastAll(boulderPoint + Vector3.up,Vector3.down,1.4f,~0,QueryTriggerInteraction.Ignore)
            .Select(hit => hit.collider as MeshCollider)
            .FirstOrDefault(collider => collider && collider.name == "pf_boulder_01");
        Check(boulder && boulder.sharedMesh == boulder.GetComponent<MeshFilter>().sharedMesh,
            "large boulder on the left has its own fitted contact surface");

        var approach = chapel.TransformPoint(new Vector3(2.04f,.29f,2.15f));
        yield return Travel(chapter,approach,.72f,"front of the left rubble");
        yield return MoveIntoChapelStone(chapter,stoneFloor,boulder,boulderPoint,"front");
        var agent = chapter.GetComponent<NavMeshAgent>();
        var stopped = chapel.InverseTransformPoint(agent.transform.position);
        Check(boulder && NavMesh.Raycast(agent.transform.position,boulderPoint,out _,agent.areaMask) && stopped.x > 1.3f,
            "steep left boulder blocks further movement at " + stopped.ToString("F2"));
        yield return Capture("chapel-left-rock",chapel.TransformPoint(new Vector3(3.3f,3.45f,4.0f)),boulderPoint);

        var rearApproach = chapel.TransformPoint(new Vector3(3.7f,1.23f,-2.0f));
        yield return Travel(chapter,rearApproach,.62f,"rear of the left rubble beside the wall");
        yield return MoveIntoChapelStone(chapter,stoneFloor,boulder,boulderPoint,"back");
    }

    static IEnumerator MoveIntoChapelStone(CourtyardChapter chapter,MeshCollider stoneFloor,
        MeshCollider boulder,Vector3 boulderPoint,string approach)
    {
        var agent = chapter.GetComponent<NavMeshAgent>();
        agent.isStopped = false;
        int samples = 0;
        float deepest = 0;
        for (int step = 0; step < 32; step++)
        {
            var direction = Vector3.ProjectOnPlane(boulderPoint-agent.transform.position,Vector3.up).normalized;
            agent.Move(direction*.10f);
            yield return null;
            var feet = agent.transform.position;
            var probe = new Ray(feet + Vector3.up*1.6f,Vector3.down);
            if (stoneFloor && stoneFloor.Raycast(probe,out var floor,1.95f))
            {
                deepest = Mathf.Max(deepest,floor.point.y-feet.y);
                samples++;
            }
            if (boulder && boulder.Raycast(probe,out var rockTop,1.95f))
                deepest = Mathf.Max(deepest,rockTop.point.y-feet.y);
        }
        agent.isStopped = true;
        Check(samples >= 20 && deepest < .18f,
            $"walking into the left rubble from the {approach}, {samples} contacts, worst overlap {deepest:F3} m");
    }

    static IEnumerator Travel(CourtyardChapter chapter,CourtyardInteraction.Kind kind)
    {
        var item = Interaction(kind);
        return Travel(chapter, item.transform.position, item.range, kind.ToString());
    }

    static IEnumerator Travel(CourtyardChapter chapter,Vector3 destination,float range,string label)
    {
        var agent = chapter.GetComponent<NavMeshAgent>();
        var path = new NavMeshPath();
        bool sampled = NavMesh.SamplePosition(destination,out var point,
            Mathf.Max(range, 2f),agent.areaMask);
        bool reachable = sampled && agent.CalculatePath(point.position,path) && path.status == NavMeshPathStatus.PathComplete;
        Check(reachable,"complete walkable route to " + label + " at " + destination + " from " + agent.transform.position +
            (sampled ? " via " + point.position + " (" + path.status + ")" : " — no navigation sample"));
        if (!reachable)
        {
            Debug.Log("COURTYARD QA PATH " + string.Join(" -> ", path.corners.Select(corner => corner.ToString("F2"))));
            yield break;
        }
        agent.speed = 12;
        agent.stoppingDistance = .07f;
        agent.isStopped = false;
        agent.SetPath(path);
        float end = Time.realtimeSinceStartup + 18;
        while (Vector3.Distance(agent.transform.position,point.position) > .46f &&
            Time.realtimeSinceStartup < end) yield return null;
        agent.isStopped = true;
        agent.ResetPath();
        yield return null;
        Check(Vector3.Distance(agent.transform.position,destination) < range,
            "agent walked to " + label + " at " + agent.transform.position);
    }
}
