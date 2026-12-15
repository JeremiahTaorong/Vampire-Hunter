using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using Unity.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Opt-in QA instrumentation for the 2026-12-10 FPS investigation.
// Usage: <player> -vh-path-probe 0|1 <outputDir>
// It only runs when that flag is present; normal playthroughs never touch it.
internal sealed class ChapterPathPerfProbe : MonoBehaviour
{
    const string Flag = "-vh-path-probe";
    const int BaselineFrames = 180;
    const int VariantFrames = 120;
    const int SettleFrames = 60;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    int chapter;
    string output;
    string sceneName;
    bool fast;
    bool relicOnly;
    bool compareBridge, afterCombat;
    int warningCount;
    readonly List<Metric> metrics = new List<Metric>();
    readonly StringBuilder summary = new StringBuilder();
    readonly StringBuilder frameCsv = new StringBuilder();
    int pointIndex;
    DemoHealth health;
    NavMeshAgent agent;
    DemoMovement player;
    Camera viewCamera;
    DemoCamera orbit;
    DemoPrologueFlow flow;
    CourtyardChapter courtyard;
    bool finished;

    sealed class Metric
    {
        public string name;
        public ProfilerRecorder recorder;
        public bool valid;
        public double divisor = 1;
        public string unit = "";
        public long Sum;
        public long Max;
        public int Count;
        public void Reset() { Sum = Max = 0; Count = 0; }
        public void Sample()
        {
            if (!valid) return;
            long v = recorder.LastValue;
            Sum += v; Count++; if (v > Max) Max = v;
        }
        public double Avg => Count > 0 ? Sum / (double)Count / divisor : -1;
        public double Peak => Count > 0 ? Max / (double)divisor : -1;
    }

    sealed class SamplePoint
    {
        public string name;
        public string zone;
        public Func<Vector3?> position;
        public Func<Vector3?> focus;
        public Action setup;
    }

    static bool attached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install() => AttachIfRequested();

    internal static void AttachIfRequested()
    {
        if (attached) return;
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, Flag);
        if (at < 0 || at + 2 >= args.Length) return;
        if (!int.TryParse(args[at + 1], out int c) || (c != 0 && c != 1)) return;
        attached = true;
        Debug.Log("PATH PROBE install chapter=" + c + " output=" + args[at + 2]);
        var go = new GameObject("Chapter path performance probe");
        DontDestroyOnLoad(go);
        var probe = go.AddComponent<ChapterPathPerfProbe>();
        probe.chapter = c;
        probe.output = args[at + 2];
        probe.fast = Array.IndexOf(args, "-vh-path-probe-fast") >= 0;
        probe.relicOnly = Array.IndexOf(args, "-vh-path-probe-relic") >= 0;
        probe.compareBridge = RunStorage.Isolated && Array.IndexOf(args, "-vh-compare-bridge") >= 0;
        probe.afterCombat = RunStorage.Isolated && Array.IndexOf(args, "-vh-after-combat") >= 0;
        probe.StartCoroutine(probe.Run());
    }

    IEnumerator Run()
    {
        sceneName = chapter == 0 ? CourtyardRegionLink.OrbitPrologueScene : CourtyardLibraryConnection.FormalScene;
        Application.runInBackground = true;
        Application.logMessageReceived += (condition, stack, type) =>
        {
            if (condition != null && condition.Contains("Particle Velocity curves")) warningCount++;
        };
        Directory.CreateDirectory(output);
        Debug.Log("PATH PROBE start chapter=" + chapter + " scene=" + sceneName + " output=" + output + " fast=" + fast + " relicOnly=" + relicOnly);
        StartCoroutine(Watchdog(2400f));
        if (!SceneViewEvidence.BatchPlayer) SetupMetrics();

        float deadline = Time.realtimeSinceStartup + 30f;
        while (!DemoChapterLauncher.IsOpen && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForEndOfFrame();
        bool launched = LaunchChapter();
        if (!launched) { Finish(false, "Could not start chapter " + chapter); yield break; }

        deadline = Time.realtimeSinceStartup + 120f;
        while (SceneManager.GetActiveScene().name != sceneName && Time.realtimeSinceStartup < deadline)
            yield return null;
        if (SceneManager.GetActiveScene().name != sceneName)
        {
            Finish(false, "Scene did not load: " + sceneName);
            yield break;
        }

        yield return WaitUntilReady();
        player = FindObjectOfType<DemoMovement>();
        if (!player) { Finish(false, "No DemoMovement player in " + sceneName); yield break; }
        agent = player.GetComponent<NavMeshAgent>();
        health = player.GetComponent<DemoHealth>();
        viewCamera = player.viewCamera ? player.viewCamera : Camera.main;
        orbit = viewCamera ? viewCamera.GetComponent<DemoCamera>() : null;
        flow = FindObjectOfType<DemoPrologueFlow>();
        courtyard = FindObjectOfType<CourtyardChapter>();
        Debug.Log("PATH PROBE ready t=" + Time.realtimeSinceStartup.ToString("F1", Inv) +
                  " camera=" + (viewCamera ? viewCamera.name : "null") + " orbit=" + (orbit ? "yes" : "no"));

        var points = chapter == 0 ? ProloguePoints() : CourtyardPoints();
        if (relicOnly)
            points = points.Where(p => p.name.StartsWith("C0_") || p.name.StartsWith("C1_") ||
                                       p.name.StartsWith("C1b_") || p.name.StartsWith("C2_")).ToList();
        summary.AppendLine("chapter=" + chapter + " scene=" + sceneName + " relicOnly=" + relicOnly);
        summary.AppendLine("unity=" + Application.unityVersion + " quality=" + QualitySettings.GetQualityLevel() +
                           " screen=" + Screen.width + "x" + Screen.height + " mode=" + Screen.fullScreenMode);
        summary.AppendLine("metric,valid,unit");
        foreach (var m in metrics) summary.AppendLine(m.name + "," + m.valid + "," + m.unit);
        summary.AppendLine();

        frameCsv.AppendLine("point,zone,phase,frame,dtMs,playerLoopMs,cameraRenderMs,gfxWaitMs,renderThreadMs,batches,setpass,triangles,vertices,shadowCasters,gcAllocBytes,activeLights,shadowLights,nearLights,visibleRenderers,visibleTris,particles,screen");

        for (int i = 0; i < points.Count; i++)
        {
            pointIndex = i;
            yield return RunPoint(points[i]);
        }

        if (SceneViewEvidence.BatchPlayer)
        {
            Finish(points.Count > 0, "OFFSCREEN chapter " + chapter + " camera points=" + points.Count);
            yield break;
        }
        File.WriteAllText(Path.Combine(output, "summary-chapter" + chapter + ".txt"), summary.ToString());
        File.WriteAllText(Path.Combine(output, "frames-chapter" + chapter + ".csv"), frameCsv.ToString());
        Finish(true, "Path probe finished chapter " + chapter + " points=" + points.Count);
    }

    bool LaunchChapter()
    {
        var launcher = FindObjectOfType<DemoChapterLauncher>();
        if (launcher)
        {
            var choose = typeof(DemoChapterLauncher).GetMethod("Choose",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (choose != null && (bool)choose.Invoke(launcher, new object[] { chapter })) return true;
        }
        return chapter == 0 ? DemoChapterRun.StartPrologue() : DemoChapterRun.StartTest(1);
    }

    IEnumerator WaitUntilReady()
    {
        float start = Time.realtimeSinceStartup;
        if (chapter == 0)
        {
            bool revealStarted = false;
            while (Time.realtimeSinceStartup - start < 45f)
            {
                if (CinematicChapterReveal.Active) revealStarted = true;
                if (revealStarted && !CinematicChapterReveal.IsPlaying) break;
                if (!revealStarted && Time.realtimeSinceStartup - start > 12f) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.2f);
        }
        else
        {
            bool sawChapter = false;
            while (Time.realtimeSinceStartup - start < 70f)
            {
                if (!sawChapter && FindObjectOfType<CourtyardChapter>()) sawChapter = true;
                if (sawChapter && !CinematicChapterReveal.IsPlaying && !CourtyardPresentation.BlocksInput &&
                    FindObjectOfType<DemoMovement>() && Time.realtimeSinceStartup - start > 3f) break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.2f);
        }
        Time.timeScale = 1f;
        AudioListener.pause = false;
        yield return null;
    }

    List<SamplePoint> ProloguePoints()
    {
        var list = new List<SamplePoint>();
        if (!flow) { Debug.LogError("PATH PROBE missing DemoPrologueFlow"); return list; }
        var link = flow.GetComponent<CourtyardRegionLink>();
        Vector3 spawn = player.transform.position;
        Vector3 enemy = flow.enemy ? flow.enemy.transform.position : spawn + player.transform.forward * 20f;
        Vector3 mentor = flow.mentorClue ? flow.mentorClue.transform.position : enemy;
        Vector3 gate = link && link.overlookExit ? link.overlookExit.position : mentor;
        var arrivalField = typeof(DemoPrologueFlow).GetField("castleRevealArrival",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var arrivalT = arrivalField != null ? arrivalField.GetValue(flow) as Transform : null;
        Vector3 arrival = arrivalT ? arrivalT.position : gate;
        Vector3 pathMid = PathPoint(spawn, enemy, .45f);

        list.Add(new SamplePoint
        {
            name = "P0_森林出生点", zone = "出生点",
            focus = () => enemy
        });
        list.Add(new SamplePoint
        {
            name = "P1_林间小径中段", zone = "林间路径",
            position = () => pathMid, focus = () => enemy
        });
        list.Add(new SamplePoint
        {
            name = "P2_追踪猎杀点", zone = "剧情触发/战斗",
            position = () => Approach(enemy, spawn, 6f), focus = () => enemy,
            setup = () => { if (flow.Current == DemoPrologueFlow.Stage.Investigate) flow.BeginHunt(); }
        });
        list.Add(new SamplePoint
        {
            name = "P3_导师线索刻记", zone = "剧情触发点",
            position = () => Approach(mentor, player.transform.position, 3.5f), focus = () => mentor,
            setup = () =>
            {
                if (flow.Current == DemoPrologueFlow.Stage.Hunt) flow.EnemyDefeated();
                if (flow.mentorClue) flow.mentorClue.SetActive(true);
            }
        });
        list.Add(new SamplePoint
        {
            name = "P4_城堡远眺入口", zone = "城堡远眺",
            position = () => Approach(arrival, player.transform.position, 2.5f), focus = () => gate,
            setup = () => { if (flow.Current == DemoPrologueFlow.Stage.MentorClue) flow.FinishMentorStory(); }
        });
        list.Add(new SamplePoint
        {
            name = "P5_城堡大门", zone = "关卡终点/转场",
            position = () => Approach(gate, player.transform.position, 2.2f), focus = () => gate + Vector3.up * 2f
        });
        return list;
    }

    List<SamplePoint> CourtyardPoints()
    {
        var list = new List<SamplePoint>();
        if (!courtyard) { Debug.LogError("PATH PROBE missing CourtyardChapter"); return list; }
        Vector3 spawn = courtyard.spawn ? courtyard.spawn.position : player.transform.position;
        Vector3 thrall = courtyard.thrall ? courtyard.thrall.transform.position : spawn + player.transform.forward * 15f;
        var byKind = new Dictionary<CourtyardInteraction.Kind, CourtyardInteraction>();
        foreach (var item in FindObjectsOfType<CourtyardInteraction>(true))
            if (item && !byKind.ContainsKey(item.kind)) byKind[item.kind] = item;
        Vector3 evidence = Pos(byKind, CourtyardInteraction.Kind.Evidence, thrall);
        Vector3 tally = Pos(byKind, CourtyardInteraction.Kind.Tally, evidence + Vector3.right * 10f);
        Vector3 inscription = Pos(byKind, CourtyardInteraction.Kind.Inscription, tally);
        Vector3 door = Pos(byKind, CourtyardInteraction.Kind.LibraryDoor, inscription);
        var bridgeGo = GameObject.Find("Bridge bend wayfinding anchor");
        Vector3 bridge = bridgeGo ? bridgeGo.transform.position : Vector3.Lerp(inscription, door, .5f);
        Vector3 plazaMid = PathPoint(spawn, thrall, .5f);
        var fountainGo = GameObject.Find("Fountain pedestal");
        Vector3 fountain = fountainGo ? fountainGo.transform.position : new Vector3(0f, 0f, -2.4f);
        Vector3 fountainSpot = Approach(fountain, spawn, 4f);
        Vector3 tallySpot = Approach(tally, evidence, 2.4f);
        Vector3 tombSpot = Approach(inscription, tally, 2.4f);
        Vector3 doorSpot = Approach(door, bridge, 2.6f);
        Vector3 hall = spawn;
        if (courtyard.libraryConnection && courtyard.libraryConnection.continuousHall)
            hall = courtyard.libraryConnection.continuousHall.TransformPoint(new Vector3(21f, 0f, 1.5f));

        list.Add(new SamplePoint
        {
            name = "C0_庭院入口出生点", zone = "出生点",
            focus = () => thrall
        });
        list.Add(new SamplePoint
        {
            name = "C1_前庭广场", zone = "开阔视野",
            position = () => plazaMid, focus = () => thrall
        });
        list.Add(new SamplePoint
        {
            name = "C1b_中央喷泉广场", zone = "开阔视野/路径中段",
            position = () => fountainSpot, focus = () => evidence
        });
        list.Add(new SamplePoint
        {
            name = "C2_血仆战斗点", zone = "战斗/剧情触发",
            position = () => Approach(thrall, spawn, 4.5f), focus = () => thrall
        });
        list.Add(new SamplePoint
        {
            name = "C3_礼拜堂证据点", zone = "剧情触发/证据",
            position = () => Approach(evidence, player.transform.position, 2.4f), focus = () => evidence
        });
        list.Add(new SamplePoint
        {
            name = "C4_西侧回廊遗体", zone = "剧情触发/高台",
            position = () => tallySpot, focus = () => tally
        });
        list.Add(new SamplePoint
        {
            name = "C4b_西回廊俯瞰", zone = "开阔视野/高台",
            position = () => tallySpot, focus = () => fountain
        });
        list.Add(new SamplePoint
        {
            name = "C5_陵墓顶层石碑", zone = "剧情触发/最高台",
            position = () => tombSpot, focus = () => inscription
        });
        list.Add(new SamplePoint
        {
            name = "C5b_陵墓高台俯瞰", zone = "开阔视野/最高台",
            position = () => tombSpot, focus = () => spawn
        });
        list.Add(new SamplePoint
        {
            name = "C6_东桥桥头", zone = "转场/桥",
            position = () => bridge, focus = () => door
        });
        list.Add(new SamplePoint
        {
            name = "C6b_东桥回望庭院", zone = "开阔视野/桥",
            position = () => bridge, focus = () => fountain
        });
        list.Add(new SamplePoint
        {
            name = "C7_图书馆大门", zone = "关卡终点/过渡",
            position = () => doorSpot, focus = () => door
        });
        list.Add(new SamplePoint
        {
            name = "C8_藏书大厅入口", zone = "室内交接点",
            position = () => hall, focus = () => hall + (courtyard.libraryConnection.continuousHall ?
                courtyard.libraryConnection.continuousHall.forward * 10f : Vector3.forward * 10f)
        });
        return list;
    }

    static Vector3 Pos(Dictionary<CourtyardInteraction.Kind, CourtyardInteraction> map,
        CourtyardInteraction.Kind kind, Vector3 fallback) =>
        map.TryGetValue(kind, out var item) && item ? item.transform.position : fallback;

    IEnumerator RunPoint(SamplePoint point)
    {
        point.setup?.Invoke();
        Vector3? pos = point.position?.Invoke();
        if (pos.HasValue) Teleport(pos.Value);
        Vector3? focus = point.focus?.Invoke();
        Aim(focus);
        yield return WaitFrames(SettleFrames);
        if (health) health.RestoreHealth(100);

        var counts = CountScene();
        Vector3 where = player.transform.position;
        Debug.Log("PATH PROBE point " + point.name + " at " + where.ToString("F1") + " visibleRenderers=" + counts.visibleRenderers);

        if (SceneViewEvidence.BatchPlayer)
        {
            // Batch mode has no swap chain. Do not report its game loop as FPS.
            yield return Capture(point);
            if (afterCombat && point.name.StartsWith("C2_"))
                yield return WithCombatOff(() => WaitFrames(10));
            if (point.name.StartsWith("C1b_"))
            {
                yield return new WaitForSecondsRealtime(.37f);
                SceneViewEvidence.Save(Path.Combine(output, "moving-water.png"));
            }
            yield break;
        }
        if (compareBridge && point.name.StartsWith("C6b_"))
        {
            Debug.Log("BRIDGE COMPARISON combat=" + courtyard.CombatActive);
            yield return SamplePhase(point, "before", BaselineFrames, counts);
            yield return WithFog(false, () => SamplePhase(point, "fog-off", VariantFrames, counts));
            yield return WithShadows(false, () => SamplePhase(point, "shadows-off", VariantFrames, counts));
            yield return WithScripts(false, () => SamplePhase(point, "scripts-off", VariantFrames, counts));
            yield return WithCombatOff(() => SamplePhase(point, "combat-off", BaselineFrames, counts));
            Debug.Log("BRIDGE COMPARISON after combat=" + courtyard.CombatActive + " cleared=" + courtyard.State.cleared);
        }
        yield return SamplePhase(point, "baseline", BaselineFrames, counts);
        if (afterCombat && point.name.StartsWith("C2_"))
        {
            yield return Capture(point);
            yield return WithCombatOff(() => SamplePhase(point, "cleared", BaselineFrames, counts));
            Debug.Log("ROUTE AFTER COMBAT cleared=" + courtyard.State.cleared);
            yield break;
        }
        if (relicOnly)
        {
            yield return WithRelicMotesOff(() => SamplePhase(point, "relic-off", BaselineFrames, counts));
            yield return Capture(point);
            yield break;
        }
        if (!fast)
        {
            yield return WithCombatOff(() => SamplePhase(point, "combat-off", VariantFrames, counts));
            yield return WithFog(false, () => SamplePhase(point, "fog-off", VariantFrames, counts));
            yield return WithShadows(false, () => SamplePhase(point, "shadows-off", VariantFrames, counts));
            yield return WithScripts(false, () => SamplePhase(point, "scripts-off", VariantFrames, counts));
            yield return WithHalfResolution(() => SamplePhase(point, "half-res", VariantFrames, counts));
        }
        yield return Capture(point);
        if (RunStorage.Isolated && point.name.StartsWith("C1b_"))
        {
            yield return new WaitForSecondsRealtime(.37f);
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "moving-water.png"));
            yield return new WaitForEndOfFrame();
        }
    }

    IEnumerator Capture(SamplePoint point)
    {
        SceneViewEvidence.Save(Path.Combine(output, pointIndex.ToString("D2", Inv) + "-" + Safe(point.name) + ".png"));
        yield return new WaitForEndOfFrame();
        yield return null;
    }

    IEnumerator WithRelicMotesOff(Func<IEnumerator> body)
    {
        var motes = FindObjectsOfType<ParticleSystem>(true)
            .Where(p => p && p.name == "Relic Motes").ToArray();
        foreach (var p in motes) p.gameObject.SetActive(false);
        Debug.Log("PATH PROBE relic motes disabled=" + motes.Length);
        yield return WaitFrames(30);
        yield return body();
        foreach (var p in motes) if (p) p.gameObject.SetActive(true);
        yield return WaitFrames(12);
    }

    IEnumerator SamplePhase(SamplePoint point, string phase, int frames, Counts counts)
    {
        foreach (var m in metrics) m.Reset();
        int warnStart = warningCount;
        var dt = new float[frames];
        int startFrame = Time.frameCount;
        for (int i = 0; i < frames; i++)
        {
            yield return null;
            if (health) health.RestoreHealth(100);
            dt[i] = Time.unscaledDeltaTime * 1000f;
            foreach (var m in metrics) m.Sample();
            frameCsv.Append(point.name + "," + point.zone + "," + phase + "," + i + "," +
                            dt[i].ToString("F2", Inv) + "," + MetricFrame("playerLoop") + "," + MetricFrame("cameraRender") + "," +
                            MetricFrame("gfxWait") + "," + MetricFrame("renderThread") + "," + MetricFrame("batches") + "," +
                            MetricFrame("setpass") + "," + MetricFrame("triangles") + "," + MetricFrame("vertices") + "," +
                            MetricFrame("shadowCasters") + "," + MetricFrame("gcAlloc") + "," + counts.activeLights + "," +
                            counts.shadowLights + "," + counts.nearLights + "," + counts.visibleRenderers + "," +
                            counts.visibleTris + "," + counts.activeParticles + "," + Screen.width + "x" + Screen.height);
            frameCsv.AppendLine();
        }
        Array.Sort(dt);
        double total = 0;
        foreach (float d in dt) total += d;
        double avgMs = total / frames;
        float median = dt[frames / 2];
        float p95 = dt[Mathf.Min(frames - 1, Mathf.RoundToInt(frames * .95f))];
        float max = dt[frames - 1];
        double fps = total > 0 ? frames * 1000.0 / total : 0;
        double minFps = max > 0 ? 1000.0 / max : 0;
        summary.AppendLine(point.name + "," + phase + "," + fps.ToString("F2", Inv) + "," + minFps.ToString("F2", Inv) + "," +
                           avgMs.ToString("F2", Inv) + "," + median.ToString("F2", Inv) + "," + p95.ToString("F2", Inv) + "," +
                           max.ToString("F2", Inv) + "," + Avg("playerLoop") + "," + Avg("cameraRender") + "," +
                           Avg("gfxWait") + "," + Avg("renderThread") + "," + Avg("batches") + "," + Avg("setpass") + "," +
                           Avg("triangles") + "," + Avg("vertices") + "," + Avg("shadowCasters") + "," + Avg("gcAlloc") + "," +
                           counts.activeLights + "," + counts.shadowLights + "," + counts.nearLights + "," +
                           counts.visibleRenderers + "," + counts.visibleTris + "," + counts.activeParticles + "," +
                           Screen.width + "x" + Screen.height + ",frames=" + frames + ",startFrame=" + startFrame +
                           ",warnings=" + (warningCount - warnStart));
        Debug.Log("PATH PROBE " + point.name + " " + phase + " fps=" + fps.ToString("F1", Inv) +
                  " median=" + median.ToString("F1", Inv) + "ms p95=" + p95.ToString("F1", Inv) + "ms");
    }

    string MetricFrame(string name)
    {
        var m = metrics.FirstOrDefault(x => x.name == name && x.valid) ??
                metrics.FirstOrDefault(x => x.name == name);
        return m != null && m.valid ? m.recorder.LastValue.ToString(Inv) : "-1";
    }

    string Avg(string name)
    {
        var m = metrics.FirstOrDefault(x => x.name == name && x.valid) ??
                metrics.FirstOrDefault(x => x.name == name);
        return m != null && m.valid ? m.Avg.ToString("F2", Inv) : "-1";
    }

    void Teleport(Vector3 target)
    {
        if (health) health.RestoreHealth(100);
        if (agent && agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(target, out var hit, 8f, agent.areaMask) && agent.Warp(hit.position)) return;
        }
        player.transform.position = target;
        if (agent)
        {
            agent.enabled = false;
            agent.enabled = true;
            if (NavMesh.SamplePosition(target, out var hit, 8f, agent.areaMask)) agent.Warp(hit.position);
        }
    }

    void Aim(Vector3? focus)
    {
        if (!focus.HasValue) return;
        Vector3 direction = focus.Value - player.transform.position;
        direction.y = 0;
        if (direction.sqrMagnitude < .01f) return;
        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        player.transform.rotation = Quaternion.Euler(0, yaw, 0);
        if (orbit) orbit.RestoreConnectionView(yaw, 8f, false);
    }

    IEnumerator WaitFrames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    Vector3 PathPoint(Vector3 from, Vector3 to, float fraction)
    {
        var path = new NavMeshPath();
        if (NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.corners.Length >= 2)
        {
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            float want = length * Mathf.Clamp01(fraction), walked = 0;
            for (int i = 1; i < path.corners.Length; i++)
            {
                float seg = Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (walked + seg >= want)
                {
                    Vector3 p = Vector3.Lerp(path.corners[i - 1], path.corners[i], seg > .001f ? (want - walked) / seg : 0);
                    if (NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) return hit.position;
                    return p;
                }
                walked += seg;
            }
            return path.corners[path.corners.Length - 1];
        }
        Vector3 fallback = Vector3.Lerp(from, to, fraction);
        return NavMesh.SamplePosition(fallback, out var sample, 5f, NavMesh.AllAreas) ? sample.position : fallback;
    }

    Vector3 Approach(Vector3 target, Vector3 from, float distance)
    {
        Vector3 direction = target - from;
        direction.y = 0;
        if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
        Vector3 p = target - direction.normalized * distance;
        return NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas) ? hit.position : target;
    }

    struct Counts
    {
        public int activeLights, shadowLights, nearLights, visibleRenderers, activeParticles;
        public long visibleTris;
    }

    Counts CountScene()
    {
        var counts = new Counts();
        Vector3 eye = viewCamera ? viewCamera.transform.position : player.transform.position;
        Vector3 forward = viewCamera ? viewCamera.transform.forward : player.transform.forward;
        var lights = FindObjectsOfType<Light>(true);
        foreach (var l in lights)
        {
            if (!l || !l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= 0) continue;
            counts.activeLights++;
            if (l.shadows != LightShadows.None) counts.shadowLights++;
            Vector3 d = l.transform.position - eye;
            if (d.sqrMagnitude < 35f * 35f && Vector3.Dot(forward, d.normalized) > -.15f) counts.nearLights++;
        }
        var particles = FindObjectsOfType<ParticleSystem>(true);
        foreach (var p in particles)
            if (p && p.isPlaying) counts.activeParticles++;
        var renderers = FindObjectsOfType<Renderer>(true);
        var planes = viewCamera ? GeometryUtility.CalculateFrustumPlanes(viewCamera) : null;
        foreach (var r in renderers)
        {
            if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            bool near = planes != null && GeometryUtility.TestPlanesAABB(planes, r.bounds);
            if (!r.isVisible && !near) continue;
            counts.visibleRenderers++;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : mf ? mf.sharedMesh : null;
            if (!mesh) continue;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                try { counts.visibleTris += mesh.GetIndexCount(i) / 3u; } catch { break; }
            }
        }
        return counts;
    }

    void SetupMetrics()
    {
        AddMetric("playerLoop", ProfilerCategory.Internal, "PlayerLoop", 1e6, "ms");
        AddMetric("cameraRender", ProfilerCategory.Internal, "Camera.Render", 1e6, "ms");
        AddMetric("gfxWait", ProfilerCategory.Internal, "Gfx.WaitForPresentOnGfxThread", 1e6, "ms");
        AddMetric("renderThread", ProfilerCategory.Internal, "Render Thread", 1e6, "ms");
        AddMetric("batches", ProfilerCategory.Render, "Batches", 1, "count");
        AddMetric("setpass", ProfilerCategory.Render, "SetPass Calls", 1, "count");
        AddMetric("triangles", ProfilerCategory.Render, "Triangles", 1, "count");
        AddMetric("vertices", ProfilerCategory.Render, "Vertices", 1, "count");
        AddMetric("shadowCasters", ProfilerCategory.Render, "Shadow Casters", 1, "count");
        if (!AddMetric("gcAlloc", ProfilerCategory.Memory, "GC Alloc", 1, "bytes"))
            AddMetric("gcAlloc", ProfilerCategory.Internal, "GC.Alloc", 1, "bytes");
        foreach (var m in metrics) Debug.Log("PATH PROBE metric " + m.name + " valid=" + m.valid);
    }

    bool AddMetric(string name, ProfilerCategory category, string stat, double divisor, string unit)
    {
        try
        {
            var recorder = ProfilerRecorder.StartNew(category, stat, 8);
            bool valid = recorder.Valid;
            if (!valid) recorder.Dispose();
            metrics.Add(new Metric { name = name, recorder = recorder, valid = valid, divisor = divisor, unit = unit });
            return valid;
        }
        catch (Exception e)
        {
            Debug.Log("PATH PROBE metric " + name + " unavailable: " + e.Message);
            metrics.Add(new Metric { name = name, valid = false });
            return false;
        }
    }

    IEnumerator WithCombatOff(Func<IEnumerator> body)
    {
        foreach (var enemy in FindObjectsOfType<DemoEnemy>(true))
            if (enemy && enemy.IsAlive) enemy.ApplyChapterDamage(9999);
        yield return new WaitForSecondsRealtime(.6f);
        yield return WaitFrames(30);
        yield return body();
    }

    IEnumerator WithFog(bool active, Func<IEnumerator> body)
    {
        var changed = new List<(object feature, bool original)>();
        foreach (var f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
        {
            if (!f || !f.GetType().Name.Contains("Fog")) continue;
            var field = FindField(f.GetType(), "m_Active");
            if (field == null) continue;
            bool original = (bool)field.GetValue(f);
            field.SetValue(f, active);
            changed.Add((f, original));
        }
        Debug.Log("PATH PROBE fog features changed=" + changed.Count + " active=" + active);
        yield return WaitFrames(20);
        yield return body();
        foreach (var (feature, original) in changed)
            FindField(feature.GetType(), "m_Active")?.SetValue(feature, original);
        yield return WaitFrames(12);
    }

    IEnumerator WithShadows(bool on, Func<IEnumerator> body)
    {
        var lights = FindObjectsOfType<Light>(true).Where(l => l).Select(l => (l, l.shadows)).ToList();
        foreach (var (l, _) in lights) l.shadows = on ? l.shadows : LightShadows.None;
        yield return WaitFrames(20);
        yield return body();
        foreach (var (l, shadows) in lights) if (l) l.shadows = shadows;
        yield return WaitFrames(12);
    }

    IEnumerator WithScripts(bool on, Func<IEnumerator> body)
    {
        var behaviours = new List<Behaviour>();
        behaviours.AddRange(FindObjectsOfType<SettlementVegetationFade>(true));
        behaviours.AddRange(FindObjectsOfType<ForestCameraFade>(true));
        behaviours.AddRange(FindObjectsOfType<OrbitUnderstoryVisibility>(true));
        behaviours.AddRange(FindObjectsOfType<CourtyardCloisterVisibility>(true));
        behaviours.AddRange(FindObjectsOfType<SettlementFogManager>(true));
        behaviours.AddRange(FindObjectsOfType<LanternFlicker>(true));
        behaviours.AddRange(FindObjectsOfType<VillageLampSwitch>(true));
        var states = behaviours.Where(b => b).Select(b => (b, b.enabled)).ToList();
        foreach (var (b, _) in states) b.enabled = on;
        yield return WaitFrames(20);
        yield return body();
        foreach (var (b, enabled) in states) if (b) b.enabled = enabled;
        yield return WaitFrames(12);
    }

    IEnumerator WithHalfResolution(Func<IEnumerator> body)
    {
        int w = Screen.width, h = Screen.height;
        var mode = Screen.fullScreenMode;
        Screen.SetResolution(Mathf.Max(640, w / 2), Mathf.Max(360, h / 2), FullScreenMode.Windowed);
        yield return new WaitForSecondsRealtime(.8f);
        yield return WaitFrames(30);
        yield return body();
        Screen.SetResolution(w, h, mode);
        yield return new WaitForSecondsRealtime(.8f);
        yield return WaitFrames(30);
    }

    static FieldInfo FindField(Type type, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f != null) return f;
        }
        return null;
    }

    static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }

    IEnumerator Watchdog(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        Finish(false, "Path probe timed out after " + seconds + "s");
    }

    void Finish(bool passed, string detail)
    {
        if (finished) return;
        finished = true;
        string text = (passed ? "PASS " : "FAIL ") + detail;
        try { File.WriteAllText(Path.Combine(output, "path-probe-result.txt"), text + Environment.NewLine); } catch { }
        Debug.Log("PATH PROBE " + text);
        foreach (var m in metrics) if (m.recorder.Valid) m.recorder.Dispose();
        Application.Quit(passed ? 0 : 1);
    }
}
