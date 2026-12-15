using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class FormalMazePlayProbe
{
    const string Marker = "Vampire.FormalMaze.Probe";
    const string FoyerMarker = "Vampire.FormalMaze.FoyerProbe";
    const string OccupancyMarker = "Vampire.FormalMaze.OccupancyMap";
    const string East = "Vampire.Demo.EastBridgeTest";
    static double deadline;
    static int failures;
    static int passes;
    public static void Start()
    {
        EditorSceneManager.OpenScene("Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity");
        SessionState.SetBool(Marker, true);
        SessionState.SetBool(Marker + "Exists", EditorPrefs.HasKey(East));
        SessionState.SetBool(Marker + "Prev", EditorPrefs.GetBool(East));
        EditorPrefs.SetBool(East, true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Arm()
    {
        if (!SessionState.GetBool(Marker, false) && !SessionState.GetBool(FoyerMarker, false) &&
            !SessionState.GetBool(OccupancyMarker, false)) return;
        deadline = EditorApplication.timeSinceStartup + 240;
        EditorApplication.update += Tick;
    }
    static bool started;
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup > deadline) Finish(2);
        if (started || !EditorApplication.isPlaying) return;
        var chapter = Object.FindObjectOfType<CourtyardChapter>();
        if (!chapter || chapter.State == null) return;
        started = true;
        if (SessionState.GetBool(OccupancyMarker, false))
            chapter.StartCoroutine(RunOccupancyMap(chapter));
        else if (SessionState.GetBool(FoyerMarker, false))
            chapter.StartCoroutine(RunFoyerProbe(chapter));
        else
            chapter.StartCoroutine(Run(chapter));
    }
    static void Finish(int code)
    {
        SessionState.EraseBool(Marker);
        SessionState.EraseBool(FoyerMarker);
        SessionState.EraseBool(OccupancyMarker);
        if (SessionState.GetBool(Marker + "Exists", false))
            EditorPrefs.SetBool(East, SessionState.GetBool(Marker + "Prev", false));
        else EditorPrefs.DeleteKey(East);
        Debug.Log($"MAZE RESULT passes={passes} failures={failures} exit={code}");
        EditorApplication.Exit(code);
    }
    static void Check(bool pass, string description)
    {
        if (pass) passes++;
        else failures++;
        Debug.Log("MAZE " + (pass ? "PASS " : "FAIL ") + description);
    }
    static IEnumerator Run(CourtyardChapter chapter)
    {
        yield return new WaitForSeconds(1);
        var root = chapter.libraryConnection.continuousHall;
        var agent = chapter.GetComponent<NavMeshAgent>();
        var arrival = chapter.GetComponent<CourtyardLibraryArrival>();
        var clicker = chapter.GetComponent<LibraryShelfClicker>();
        var puzzle = LibraryHallPuzzle.Instance;
        Check(!root.GetComponentsInChildren<Transform>().Any(t =>
            t.name.StartsWith("Clustered nave pier", StringComparison.Ordinal) ||
            t.name.StartsWith("Reading ladder", StringComparison.Ordinal) ||
            t.name == "Moonlight_Shafts"), "legacy piers, ladders and moon planes removed from playable hall");
        var solids = root.Find("Formal shelf maze");
        var torches = solids.GetComponentsInChildren<BoxCollider>().Count(c => c.name == "Standing torch body");
        Check(torches == 16, "all sixteen standing torches have solid bodies");
        Check(solids.GetComponentsInChildren<BoxCollider>().Any(c => c.name == "Layout desk body") &&
            solids.GetComponentsInChildren<BoxCollider>().Any(c => c.name == "Archive mechanism body"),
            "layout desk and drive use solid bodies");
        var floorProbe = new[] { new Vector3(21,0,3.1f), new Vector3(13,0,9.3f),
            new Vector3(28.25f,0,17), new Vector3(16.35f,0,25.2f) };
        foreach (var local in floorProbe)
        {
            var origin = root.TransformPoint(local + Vector3.up * .45f);
            Check(Physics.Raycast(origin, Vector3.down, out var ground, .6f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && Mathf.Abs(root.InverseTransformPoint(ground.point).y) < .08f,
                "solid floor at " + local);
        }
        bool recordRoute = true;
        Check(chapter.Interact(CourtyardInteraction.Kind.LibraryDoor), "east bridge door");
        yield return new WaitForSeconds(.8f);
        yield return Walk(new Vector3(21,0,3.5f),"bridge to foyer");
        yield return Read(CourtyardLibraryArrival.Station.Map);
        yield return Read(CourtyardLibraryArrival.Station.Diary);

        var shelves = new[]{puzzle.r1,puzzle.r2,puzzle.r3};
        var fronts = new[]{new Vector3(10.6f,0,5.55f),new Vector3(30.3f,0,13.1f),new Vector3(14.1f,0,20.9f)};
        var behind = new[]{new Vector3(13,0,9.3f),new Vector3(28.25f,0,17.0f),new Vector3(16.35f,0,25.2f)};
        recordRoute = false;
        yield return Walk(fronts[0], "approach first pivot before reset");
        arrival.TryInspectNearby();
        Check(!shelves[0].isOpen, "E investigates without turning R1");
        arrival.ClosePage();
        Check(clicker.NearbyShelf() == shelves[0] && arrival.TryRotateNearby(), "turn R1 for reset check");
        yield return new WaitForSeconds(shelves[0].duration + .65f);
        yield return Read(CourtyardLibraryArrival.Station.Reset);
        yield return new WaitForSeconds(shelves[0].duration + .65f);
        Check(!shelves[0].isOpen && !Path(fronts[1], out _), "foyer reset restores R1 block");
        var regions = new[] { new Vector3(21,0,3.5f), behind[0], behind[1], behind[2] };
        for (int state = 0; state < 8; state++)
        {
            yield return SetShelves(state);
            for (int from = 0; from < regions.Length; from++)
            {
                for (int to = from + 1; to < regions.Length; to++)
                {
                    int requiredGates = ((1 << (to - from)) - 1) << from;
                    bool expected = (state & requiredGates) == requiredGates;
                    bool forward = Connects(regions[from], regions[to]);
                    bool back = Connects(regions[to], regions[from]);
                    Check(forward == expected && back == expected, $"state {Convert.ToString(state, 2).PadLeft(3, '0')} zones {from}-{to} bidirectional expected={expected} actual={forward}/{back}");
                }
            }
        }
        yield return SetShelves(0);
        recordRoute = true;
        yield return Walk(new Vector3(21,0,3.5f), "resume route from foyer");

        for (int i = 0; i < shelves.Length; i++)
        {
            yield return Walk(fronts[i], "approach " + shelves[i].shelfId);
            var next = i + 1 < shelves.Length ? fronts[i + 1] : new Vector3(33.8f,0,26.4f);
            Check(!Path(next, out _), "closed " + shelves[i].shelfId + " blocks the next section");
            if (i < shelves.Length - 1) Check(!clicker.CanTurn(shelves[i + 1]), "next pivot unavailable from " + shelves[i].shelfId);
            Check(clicker.NearbyShelf() == shelves[i], "interaction selects " + shelves[i].shelfId);
            Check(arrival.TryRotateNearby(), "Q rotates " + shelves[i].shelfId);
            yield return new WaitForSeconds(shelves[i].duration + .65f);
            yield return Walk(behind[i], "cross " + shelves[i].shelfId);
        }
        Check(Path(new Vector3(21,0,3.5f), out _), "return path to foyer with all three open");
        Check(!arrival.Inspect(CourtyardLibraryArrival.Station.Drive) && !chapter.State.libraryUnlocked,
            "opening all three shelves gives access but does not solve the matrix");
        arrival.ClosePage();
        yield return Walk(behind[1], "backtrack to the far side of R2");
        yield return TurnFromFarSide(1);
        yield return Walk(behind[2], "return to the far side of R3");
        yield return TurnFromFarSide(2);
        Check(puzzle.ShelvesInPosition && !puzzle.solved, "matrix is set before operating the drive");
        yield return Read(CourtyardLibraryArrival.Station.Drive);
        yield return new WaitForSeconds(2.1f);
        Check(puzzle.solved && Path(new Vector3(21,0,3.5f), out _),
            "operating the drive leaves the route back to the foyer open");
        Check(!arrival.TryRotateNearby(), "solved archive cannot be locked again");
        yield return Walk(new Vector3(20.65f,0f,28.88f), "cross crypt threshold");
        Check(arrival.TryInspectNearby(), "E at the north gate selects the crypt");
        Check(chapter.State.libraryComplete, "crypt passage completes investigation");

        // Verify diagonal wall sliding via FormalCombat.Hunter.moveInput
        var combat = chapter.GetComponent<VampireCombatTest.FormalCombat>();
        if (combat && combat.Hunter != null)
        {
            var slideStart = root.TransformPoint(new Vector3(17.5f, 0f, 6.3f));
            agent.Warp(slideStart);
            yield return null;
            combat.enabled = false;
            var diag = root.TransformDirection(new Vector3(1f, 0f, 1f)).normalized;
            combat.Hunter.moveInput = diag;
            yield return new WaitForSeconds(.75f);
            combat.Hunter.moveInput = Vector3.zero;
            combat.enabled = true;
            var moved = root.InverseTransformPoint(chapter.transform.position) - new Vector3(17.5f, 0f, 6.3f);
            Check(moved.x > .7f, "diagonal moveInput slides along obstacle dx=" + moved.x.ToString("F2", CultureInfo.InvariantCulture));
        }

        Finish(failures == 0 ? 0 : 1);

        IEnumerator TurnFromFarSide(int index)
        {
            var pivot = shelves[index];
            var center = root.InverseTransformPoint(pivot.transform.position);
            if (clicker.NearbyShelf() != pivot)
                yield return Walk(new Vector3(center.x, 0, center.z + 2.4f), "approach far side of " + pivot.shelfId);
            Check(clicker.NearbyShelf() == pivot && arrival.TryRotateNearby(),
                "Q returns " + pivot.shelfId + " from the far side at " + root.InverseTransformPoint(agent.transform.position) + " pivot " + center);
            yield return new WaitForSeconds(pivot.duration + .65f);
        }

        IEnumerator SetShelves(int state)
        {
            for (int i = 0; i < shelves.Length; i++)
                if (shelves[i].isOpen != ((state & 1 << i) != 0)) shelves[i].Toggle();
            yield return new WaitForSeconds(2f);
        }
        bool Connects(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(root.TransformPoint(from), out var start, .8f, agent.areaMask) &&
                NavMesh.SamplePosition(root.TransformPoint(to), out var end, .8f, agent.areaMask) &&
                NavMesh.CalculatePath(start.position, end.position, agent.areaMask, path) &&
                path.status == NavMeshPathStatus.PathComplete;
        }
        bool Path(Vector3 local, out NavMeshPath path)
        {
            path = new NavMeshPath();
            return NavMesh.SamplePosition(root.TransformPoint(local), out var hit, .8f, agent.areaMask) &&
                agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete;
        }
        IEnumerator Walk(Vector3 local, string description)
        {
            if (!Path(local,out var path))
            {
                Check(false, description + " unreachable at " + root.InverseTransformPoint(agent.transform.position));
                yield break;
            }
            if (recordRoute)
            {
                var corners = path.corners.Select(root.InverseTransformPoint);
                Debug.Log("MAZE ROUTE " + description + "|" + string.Join(";", corners.Select(point =>
                    point.x.ToString("F2", CultureInfo.InvariantCulture) + "," +
                    point.z.ToString("F2", CultureInfo.InvariantCulture))));
            }
            var end = path.corners[path.corners.Length - 1];
            agent.speed = 13;
            agent.isStopped = false;
            agent.stoppingDistance = .08f;
            agent.SetPath(path);
            float limit = Time.realtimeSinceStartup + 10f;
            while (Vector3.Distance(agent.transform.position,end) > .38f && Time.realtimeSinceStartup < limit)
                yield return null;
            Check(Vector3.Distance(agent.transform.position,end) <= .38f,
                description + " at " + root.InverseTransformPoint(agent.transform.position));
            agent.ResetPath();
        }
        IEnumerator Read(CourtyardLibraryArrival.Station station)
        {
            var anchor = arrival.Anchor(station);
            var center = root.InverseTransformPoint(anchor.position);
            for (int i = 0; i < 9; i++)
            {
                var angle = i * Mathf.PI / 4;
                var local = center + (i == 8 ? Vector3.zero : new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * 1.9f);
                if (!Path(local,out _)) continue;
                yield return Walk(local, station + " approach");
                var delta = anchor.position - agent.transform.position;
                delta.y = 0;
                Check(delta.magnitude < 3.4f && arrival.Inspect(station), "inspect " + station);
                arrival.ClosePage();
                yield break;
            }
            Check(false, station + " has no reachable approach");
        }
    }

    public static void ProbeFoyer()
    {
        EditorSceneManager.OpenScene("Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity");
        SessionState.SetBool(FoyerMarker, true);
        SessionState.SetBool(Marker + "Exists", EditorPrefs.HasKey(East));
        SessionState.SetBool(Marker + "Prev", EditorPrefs.GetBool(East));
        EditorPrefs.SetBool(East, true);
        EditorApplication.EnterPlaymode();
    }

    static IEnumerator RunFoyerProbe(CourtyardChapter chapter)
    {
        var connection = Object.FindObjectsOfType<CourtyardLibraryConnection>().Single(item => item.continuousHall);
        var root = connection.continuousHall;
        var puzzle = Object.FindObjectsOfType<LibraryHallPuzzle>().Single();
        var agent = chapter.GetComponent<NavMeshAgent>();
        chapter.Interact(CourtyardInteraction.Kind.LibraryDoor);
        yield return new WaitForSeconds(.6f);
        if (!puzzle.r1.isOpen) puzzle.r1.Toggle();
        yield return new WaitForSeconds(puzzle.r1.duration + .8f);

        for (float x = 7f; x <= 22f; x += .5f)
        {
            for (float z = 2f; z <= 9f; z += .5f)
            {
                var local = new Vector3(x, 0f, z);
                var w = root.TransformPoint(local);
                bool onNav = NavMesh.SamplePosition(w, out var hit, .2f, NavMesh.AllAreas);
                var cols = Physics.OverlapCapsule(w + Vector3.up * .35f, w + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(chapter.transform) && c.name != "Hall floor support" && c.name != "Seamless library walking surface").ToArray();
                if (!onNav || cols.Length > 0)
                {
                    string colNames = string.Join(",", cols.Select(c => c.name + "(" + (c.transform.parent ? c.transform.parent.name : "") + ")"));
                    Debug.Log($"FOYER_PROBE ({x:F1},{z:F1}) onNav={onNav} cols=[{colNames}]");
                }
            }
        }
        Finish(0);
    }

    public static void ScanOccupancyMap()
    {
        EditorSceneManager.OpenScene("Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity");
        SessionState.SetBool(OccupancyMarker, true);
        SessionState.SetBool(Marker + "Exists", EditorPrefs.HasKey(East));
        SessionState.SetBool(Marker + "Prev", EditorPrefs.GetBool(East));
        EditorPrefs.SetBool(East, true);
        EditorApplication.EnterPlaymode();
    }

    static IEnumerator RunOccupancyMap(CourtyardChapter chapter)
    {
        var connection = Object.FindObjectsOfType<CourtyardLibraryConnection>().Single(item => item.continuousHall);
        var root = connection.continuousHall;
        var puzzle = Object.FindObjectsOfType<LibraryHallPuzzle>().Single();
        chapter.Interact(CourtyardInteraction.Kind.LibraryDoor);
        yield return new WaitForSeconds(.6f);
        foreach (var s in new[] { puzzle.r1, puzzle.r2, puzzle.r3 })
            if (!s.isOpen) s.Toggle();
        yield return new WaitForSeconds(2.2f);

        const float step = 0.25f;
        int w = Mathf.RoundToInt(42f / step) + 1;
        int h = Mathf.RoundToInt(30f / step) + 1;
        const int scale = 6;
        var tex = new Texture2D(w * scale, h * scale, TextureFormat.RGB24, false);
        var clearCol = new Color32(62, 168, 78, 255);      // Green: walkable & no collider
        var wallCol = new Color32(36, 38, 46, 255);        // Charcoal: solid wall/prop
        var navHoleCol = new Color32(255, 193, 7, 255);    // Amber: NavMesh hole without collider
        var physOnlyCol = new Color32(229, 57, 53, 255);   // Red: physics collider on walkable NavMesh
        var gridCol = new Color32(255, 255, 255, 40);

        int clearCount = 0, wallCount = 0, holeCount = 0, physOnlyCount = 0;
        var redHits = new Dictionary<string, int>();
        for (int iz = 0; iz < h; iz++)
        {
            float z = iz * step;
            for (int ix = 0; ix < w; ix++)
            {
                float x = ix * step;
                var world = root.TransformPoint(new Vector3(x, 0f, z));
                bool onNav = NavMesh.SamplePosition(world, out _, .18f, NavMesh.AllAreas);
                var cols = Physics.OverlapCapsule(world + Vector3.up * .35f, world + Vector3.up * 1.5f, .22f,
                        ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(chapter.transform) &&
                                c.name != "Hall floor support" &&
                                c.name != "Seamless library walking surface").ToArray();
                bool hasCol = cols.Length > 0;
                Color32 c;
                if (onNav && !hasCol) { c = clearCol; clearCount++; }
                else if (!onNav && hasCol) { c = wallCol; wallCount++; }
                else if (!onNav && !hasCol) { c = navHoleCol; holeCount++; }
                else
                {
                    c = physOnlyCol;
                    physOnlyCount++;
                    foreach (var col in cols)
                    {
                        string key = col.name + (col.transform.parent ? " (" + col.transform.parent.name + ")" : "");
                        redHits[key] = redHits.TryGetValue(key, out int cnt) ? cnt + 1 : 1;
                    }
                }
                bool isGrid = (ix % 4 == 0) || (iz % 4 == 0);
                for (int dy = 0; dy < scale; dy++)
                    for (int dx = 0; dx < scale; dx++)
                    {
                        var px = (isGrid && (dx == 0 || dy == 0))
                            ? new Color32((byte)((c.r + 90) / 2), (byte)((c.g + 90) / 2), (byte)((c.b + 90) / 2), 255)
                            : c;
                        tex.SetPixel(ix * scale + dx, iz * scale + dy, px);
                    }
            }
        }
        tex.Apply();
        string outPath = Path.GetFullPath("Evidence/library-tomb-platform-20261207/library-occupancy-map.png");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Debug.Log($"OCCUPANCY_SUMMARY clear={clearCount} wall={wallCount} navHole={holeCount} physOnly={physOnlyCount} path={outPath}");
        foreach (var kv in redHits.OrderByDescending(k => k.Value))
            Debug.Log($"OCCUPANCY_PHYS_ONLY {kv.Key}: {kv.Value} cells");
        Finish(0);
    }
}
