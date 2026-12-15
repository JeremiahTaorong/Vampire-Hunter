using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class OrbitSceneBuilder
{
    const string Prologue = "Assets/Demo/Scenes/PrologueSettlement_TerracedInteriors.unity";
    const string Courtyard = "Assets/Chapters/Courtyard/Scenes/Courtyard_Presentation_PrologueLighting.unity";
    const string Vista = "Assets/Demo/Environment/CastleVista/";
    static readonly string PrologueCopy = "Assets/Demo/Scenes/" + CourtyardRegionLink.OrbitPrologueScene + ".unity";
    static readonly string CourtyardCopy = "Assets/Chapters/Courtyard/Scenes/" + CourtyardRegionLink.OrbitCourtyardScene + ".unity";
    static readonly Vector2 CastlePosition = new Vector2(224, -36);
    const float CastleScale = .44f;
    const float CastleFoundation = 25f;
    const float CastleTerraceRadius = 46f;
    static readonly Quaternion CastleRotation = Quaternion.Euler(0f, 82f, 0f);
    static readonly Vector3 CastleOrigin = new Vector3(CastlePosition.x, CastleFoundation, CastlePosition.y) -
        CastleRotation * (new Vector3(14f, -1f, 63f) * CastleScale);
    static readonly Vector3 GateFoot = Vector3.Scale(
        CastleOrigin + CastleRotation * (new Vector3(15.6f, 0f, 15.25f) * CastleScale), new Vector3(1f, 0f, 1f)) +
        Vector3.up * (CastleFoundation - .40f);
    static readonly AnimationCurve RoadBend = new AnimationCurve(
        new Keyframe(76f, -21.92f, -.37f, -.37f),
        new Keyframe(99f, -28.7f, -.12f, -.12f),
        new Keyframe(122f, -26.4f, .02f, .02f),
        new Keyframe(144f, -29.7f, -.37f, -.37f),
        new Keyframe(168f, -42.7f, -.36f, -.36f),
        new Keyframe(182f, -46.1f, .05f, .05f),
        new Keyframe(GateFoot.x, GateFoot.z, .1405f, .1405f));
    static readonly Color Grass = new Color(.029f, .049f, .042f);
    static readonly Color Rock = new Color(.063f, .065f, .073f);
    static readonly Color Path = new Color(.084f, .073f, .055f);

    public static void Run()
    {
        BuildPrologue();
        BuildCourtyard();
        var build = EditorBuildSettings.scenes.ToList();
        foreach (string path in new[] { PrologueCopy, CourtyardCopy })
            if (!build.Any(scene => scene.path == path)) build.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = build.ToArray();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(PrologueCopy);
        Debug.Log("ORBIT_BUILD complete");
    }

    static DemoMovement SetupCamera(bool isPrologue)
    {
        var player = Object.FindObjectOfType<DemoMovement>();
        if (!isPrologue && NavMesh.SamplePosition(player.transform.position + Vector3.right * 2.85f,
            out var entrance, 1.25f, NavMesh.AllAreas))
            player.transform.position = entrance.position;
        Camera camera = isPrologue ? Camera.main : GameObject.Find("CameraRig").GetComponent<Camera>();
        player.viewCamera = camera;
        if (!isPrologue)
        {
            player.GetComponent<SharedPlayerChapterBinding>().chapterCamera = camera;
            foreach (var embedded in player.GetComponentsInChildren<Camera>(true))
            {
                embedded.enabled = false;
                embedded.tag = "Untagged";
            }
        }
        var follow = camera.GetComponent<DemoCamera>();
        follow.target = player.transform;
        follow.orbit = true;
        follow.startYaw = isPrologue ? 96f : 90f;
        follow.startPitch = isPrologue ? -5.8f : 10f;
        follow.startDistance = isPrologue ? 5.1f : 5.5f;
        follow.maxDistance = isPrologue ? 9.5f : 7.5f;
        camera.fieldOfView = isPrologue ? 62f : 60f;
        camera.orthographic = false;
        camera.nearClipPlane = .075f;
        camera.farClipPlane = isPrologue ? 680f : 200f;
        camera.clearFlags = CameraClearFlags.Skybox;
        follow.ResetOrbit();
        follow.GetOrbitPose(out var position, out var rotation);
        camera.transform.SetPositionAndRotation(position, rotation);
        return player;
    }

    public static void BuildPrologue()
    {
        var scene = EditorSceneManager.OpenScene(Prologue);
        var player = SetupCamera(true);
        var terrain = Terrain.activeTerrain;
        var flow = player.GetComponent<DemoPrologueFlow>();
        var vista = new GameObject("Castle valley and eastern overlook").transform;
        var landscape = MaterialAt("Valley surface", "Vampire Hunter/Vista Landscape");
        var groundTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Demo/Environment/TerracedVillage/Texture_Forest_Ground.png");
        landscape.SetTexture("_GroundTexture", groundTexture);
        EditorUtility.SetDirty(landscape);
        var trailMaterial = MaterialAt("Ridge trail", "Vampire Hunter/Vista Trail");
        trailMaterial.SetTexture("_BaseMap", groundTexture);
        trailMaterial.SetFloat("_RoadTile", 7f);
        trailMaterial.SetColor("_BaseColor", Color.white);
        trailMaterial.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(trailMaterial);
        var sky = MaterialAt("Pine valley dusk", "Vampire Hunter/Vista Sky");
        sky.SetVector("_MoonDirection", new Vector4(1f, .092f, -.082f, 0f));
        sky.SetTexture("_NightClouds", AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Chapters/ThroneRoom/Demo/Environment/ThroneRoom/GothicNightSkyline.png"));
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        TunePrologueFog();

        var landscapeObject = MakeLandscape(vista, terrain, landscape);
        MakeForest(vista, terrain, landscape);
        DressNearSlope(vista, terrain);
        var groundSampler = landscapeObject.AddComponent<MeshCollider>();
        groundSampler.sharedMesh = landscapeObject.GetComponent<MeshFilter>().sharedMesh;
        PlantRidgeWoodland(vista, terrain, groundSampler, player);
        Object.DestroyImmediate(groundSampler);
        var exit = MakeCastleRoad(vista, terrain, landscape, trailMaterial);
        MakeCastle(vista);
        MakeVigil(vista);
        foreach (var placeholder in flow.checkpoint.GetComponentsInChildren<Renderer>()) placeholder.enabled = false;
        player.gameObject.AddComponent<CourtyardRegionLink>().overlookExit = exit;

        const float arrivalX = 122f;
        var arrival = new GameObject("Castle reveal road arrival").transform;
        arrival.SetParent(vista, false);
        arrival.SetPositionAndRotation(new Vector3(arrivalX, RoadHeight(arrivalX, terrain), Ridge(arrivalX).y),
            Quaternion.LookRotation(new Vector3(1f, 0f, Ridge(arrivalX + .5f).y - Ridge(arrivalX - .5f).y)));
        var flowSettings = new SerializedObject(flow);
        flowSettings.FindProperty("castleRevealArrival").objectReferenceValue = arrival;
        flowSettings.ApplyModifiedPropertiesWithoutUndo();

        var surface = Object.FindObjectOfType<NavMeshSurface>();
        surface.RemoveData();
        surface.BuildNavMesh();
        surface.navMeshData.name = "Overlook NavMesh";
        surface.navMeshData = SaveAsset(surface.navMeshData, "Overlook NavMesh");
        surface.AddData();
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(exit.position, out var exitPoint, 2f, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(flow.mentorClue.transform.position, out var cluePoint, 2.3f, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(cluePoint.position, exitPoint.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            throw new InvalidOperationException("The castle gate must connect to the hunter's mark.");
        exit.position = exitPoint.position;
        if (!EditorSceneManager.SaveScene(scene, PrologueCopy))
            throw new InvalidOperationException("Could not save the prologue vista.");
        AssetDatabase.SaveAssets();
    }

    static void BuildCourtyard()
    {
        var scene = EditorSceneManager.OpenScene(Courtyard);
        SetupCamera(false);
        var sky = MaterialAt("Pine valley dusk", "Vampire Hunter/Vista Sky");
        RenderSettings.skybox = sky;
        EditorSceneManager.SaveScene(scene, CourtyardCopy);
    }

    static void TunePrologueFog()
    {
        var volume = Object.FindObjectsOfType<Volume>().First(v =>
            v.sharedProfile && v.sharedProfile.TryGet<VolumetricFogVolumeComponent>(out _));
        const string path = Vista + "Valley fog.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(volume.sharedProfile), path))
                throw new InvalidOperationException("Could not copy the prologue fog volume.");
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        }
        volume.sharedProfile = profile;
        if (!profile.TryGet(out VolumetricFogVolumeComponent fog)) return;
        fog.density.Override(.44f);
        fog.attenuationDistance.Override(38f);
        fog.distance.Override(62f);
        fog.baseHeight.Override(5f);
        fog.maximumHeight.Override(17f);
        fog.scattering.Override(.31f);
        EditorUtility.SetDirty(fog);
    }

    static Vector2 Ridge(float x)
    {
        if (x <= 76f) return new Vector2(x, -16f - .37f * (x - 60f));
        float z = x <= GateFoot.x ? RoadBend.Evaluate(x) : GateFoot.z + (x - GateFoot.x) * .1405f;
        return new Vector2(x, z);
    }

    static float RoadHalfWidth(float x) => 2.05f + Mathf.SmoothStep(0f, .90f, (x - 175f) / 20f) -
        Mathf.SmoothStep(0f, 1.75f, (x - (GateFoot.x - 4.8f)) / 4.8f);

    static float RoadHeight(float x, Terrain terrain)
    {
        if (x <= 77f) return RidgeHeight(x, terrain);
        float elevation = RidgeHeight(77f, terrain);
        float progress = Mathf.SmoothStep(0f, 1f, (x - 82f) / (GateFoot.x - 82f));
        return Mathf.Lerp(elevation, GateFoot.y, progress);
    }
    static float RidgeHeight(float x, Terrain terrain)
    {
        float baseHeight = terrain.SampleHeight(new Vector3(59.95f, 0, -16f)) + terrain.transform.position.y;
        return baseHeight + Mathf.Clamp(x - 60f, 0f, 17f) * .18f;
    }

    static float CorridorDip(Vector2 p)
    {
        if (p.x < 58f || p.x > GateFoot.x + 6f) return 0f;
        float corridor = 1f - Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(14f, 17.5f, Mathf.Abs(p.y - Ridge(p.x).y)));
        // The coarse hillside spans several road verge samples here. Lower only the protruding ridge flank.
        float flankClearance = .42f * Bump(p, 135.3f, -43.3f, 5.5f, 3.25f);
        return corridor * .45f + flankClearance;
    }

    static float Bump(Vector2 p, float x, float z, float width, float depth)
    {
        float dx = (p.x - x) / width;
        float dz = (p.y - z) / depth;
        return Mathf.Exp(-dx * dx - dz * dz);
    }

    static float Hills(Vector2 p)
    {
        float coarse = Mathf.PerlinNoise(p.x * .012f + 12f, p.y * .012f + 30f);
        float grit = Mathf.PerlinNoise(p.x * .036f + 1f, p.y * .038f + 19f);
        float h = -8f + coarse * 9f + grit * 4f;
        h += Bump(p, 111, 31, 29, 34) * 20 + Bump(p, 98, -66, 21, 31) * 18;
        h += Bump(p, 171, -104, 47, 25) * 31 + Bump(p, 207, 69, 43, 26) * 39;
        h += Bump(p, 330, 29, 73, 60) * 51 + Bump(p, 341, -129, 68, 53) * 52;
        h += Bump(p, 80, 103, 69, 34) * 34 + Bump(p, -35, 110, 30, 40) * 35;
        h += Bump(p, -137, 44, 56, 70) * 40 + Bump(p, -110, -131, 50, 57) * 44;
        h += Bump(p, -7, -102, 46, 29) * 27 + Bump(p, 78, -179, 63, 53) * 51;
        h += Bump(p, -130, -37, 20, 24) * 17;
        Vector2 slope = p - CastlePosition;
        float mesa = Mathf.Pow(Mathf.Pow(slope.x, 4f) + Mathf.Pow(slope.y * .92f, 4f), .25f);
        float ledge = CastleFoundation - .45f - Mathf.Max(0f, mesa - CastleTerraceRadius) * .60f;
        float variation = grit * Mathf.Clamp01((mesa - CastleTerraceRadius - 4f) / 15f) * 5f;
        float peak = Mathf.Max(h, ledge + variation);
        return Mathf.Lerp(ledge, peak, Mathf.SmoothStep(0, 1, (mesa - CastleTerraceRadius) / 19f));
    }

    static float Ground(Vector2 p, Terrain terrain)
    {
        Vector2 edge = new Vector2(Mathf.Clamp(p.x, -60, 60), Mathf.Clamp(p.y, -32, 32));
        float distance = Vector2.Distance(p, edge);
        float border = terrain.SampleHeight(new Vector3(edge.x, 0, edge.y)) + terrain.transform.position.y;
        float ground = Mathf.Lerp(border, Hills(p), Mathf.SmoothStep(0, 1, distance / 26f));
        if (p.x > 60f && p.x < GateFoot.x + 8f)
        {
            float width = Mathf.Abs(p.y - Ridge(p.x).y);
            float crest = (1f - Mathf.SmoothStep(0f, 1f, (width - RoadHalfWidth(p.x) - .45f) / 10.5f)) *
                Mathf.SmoothStep(0f, 1f, (p.x - 60f) / 2.5f) *
                (1f - Mathf.SmoothStep(0f, 1f, (p.x - GateFoot.x - 2f) / 6f));
            float camber = Mathf.Min(width, 3.75f);
            ground = Mathf.Lerp(ground, RoadHeight(p.x, terrain) - camber * camber * .012f, crest);
        }
        return ground;
    }

    static IEnumerable<Vector2> Perimeter()
    {
        for (int i = 0; i < 120; i++) yield return new Vector2(-60 + i, -32);
        for (int i = 0; i < 256; i++) yield return new Vector2(60, -32 + i * .25f);
        for (int i = 0; i < 120; i++) yield return new Vector2(60 - i, 32);
        for (int i = 0; i < 64; i++) yield return new Vector2(-60, 32 - i);
    }

    static GameObject MakeLandscape(Transform parent, Terrain terrain, Material material)
    {
        var data = new MeshData();
        var edge = Perimeter().ToArray();
        float[] rings = Enumerable.Range(0, 82).Select(i => i * 2f)
            .Concat(new[] { 174f, 188f, 208f, 232f, 259f, 290f, 325f, 365f, 410f, 470f, 540f, 620f }).ToArray();
        for (int ring = 0; ring < rings.Length; ring++)
        {
            float expand = rings[ring];
            for (int i = 0; i < edge.Length; i++)
            {
                var border = edge[i];
                var p = new Vector2(border.x * (1f + expand / 60f), border.y * (1f + expand / 32f));
                float y = Ground(p, terrain);
                float slope = Mathf.Abs(Ground(p + Vector2.right * 2f, terrain) - y) +
                    Mathf.Abs(Ground(p + Vector2.up * 2f, terrain) - y);
                float noise = Mathf.PerlinNoise(3 + p.x * .12f, 26 + p.y * .15f);
                var color = Color.Lerp(Grass, Rock, Mathf.Clamp01((slope - .45f) * .62f + (y - 13) * .028f + noise * .31f));
                y -= CorridorDip(p);
                if (p.x >= 60f && p.x <= GateFoot.x + .5f)
                {
                    float width = RoadHalfWidth(p.x);
                    float shoulder = Mathf.Abs(p.y - Ridge(p.x).y) + (noise - .35f) * .47f;
                    float worn = (1f - Mathf.SmoothStep(0f, 1f, (shoulder - width * .56f) / (width * .52f))) *
                        Mathf.SmoothStep(0f, 1f, (p.x - 59.8f) / 2.2f);
                    var dirt = Color.Lerp(new Color(.11f, .078f, .05f), new Color(.148f, .105f, .063f),
                        Mathf.SmoothStep(0f, 1f, (p.x - 76f) / 30f));
                    color = Color.Lerp(color, dirt, worn);
                }
                data.Add(new Vector3(p.x, y, p.y), color * (.80f + noise * .35f));
                if (ring == 0) continue;
                int a = (ring - 1) * edge.Length + i;
                int b = (ring - 1) * edge.Length + (i + 1) % edge.Length;
                data.Quad(a, b, b + edge.Length, a + edge.Length);
            }
        }
        return PutMesh(parent, "Continuous terrain and layered ridges", data, material);
    }

    static void MakeForest(Transform parent, Terrain terrain, Material material)
    {
        var random = new System.Random(4863);
        foreach (int quadrant in Enumerable.Range(0, 4))
        {
            var data = new MeshData();
            for (int i = 0; i < 820; i++)
            {
                float x = Range(random, 56, 273) * (quadrant % 2 == 0 ? 1 : -1);
                float z = Range(random, 0, 204) * (quadrant < 2 ? 1 : -1);
                if (i % 3 == 0) x *= .55f;
                if (x >= -60 && x <= 60 && Mathf.Abs(z) <= 32) continue;
                if (x > 47 && x < 108 && z > -54 && z < 5) continue;
                var p = new Vector2(x, z);
                if (Vector2.Distance(p, CastlePosition) < 58f ||
                    (x > 55f && x < GateFoot.x + 2f && Mathf.Abs(z - Ridge(x).y) < 19f)) continue;
                float density = Mathf.PerlinNoise(x * .029f + 2f, z * .029f + 8f);
                if (density < .38f) continue;
                float scale = Range(random, 2.1f, 8.3f);
                if (Mathf.Abs(z + 18f) < 14f && x > 73 && x < 153) scale *= .75f;
                Pine(data, new Vector3(x, Ground(p, terrain) - .24f, z), scale, random);
            }
            PutMesh(parent, "Pine forest " + (quadrant + 1), data, material);
        }
    }

    static void DressNearSlope(Transform parent, Terrain terrain)
    {
        const string conifers = "Assets/Forst/Conifers [BOTD]/Render Pipeline Support/URP/Prefabs/";
        var small = AssetDatabase.LoadAssetAtPath<GameObject>(conifers + "PF Conifer Small BOTD URP.prefab");
        var medium = AssetDatabase.LoadAssetAtPath<GameObject>(conifers + "PF Conifer Medium BOTD URP.prefab");
        var treeLine = new GameObject("Pines on the ridge slopes").transform;
        treeLine.SetParent(parent, false);
        var random = new System.Random(5874);
        for (int i = 0; i < 72; i++)
        {
            float x = Range(random, 60f, 108f);
            float offset = (i % 2 == 0 ? 1f : -1f) * Range(random, 7.5f, 26f);
            if (Mathf.Abs(offset) < 17f) continue;
            float z = Ridge(x).y + offset;
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(i % 3 == 0 ? medium : small);
            tree.transform.SetParent(treeLine, false);
            tree.transform.SetPositionAndRotation(new Vector3(x, Ground(new Vector2(x, z), terrain) - .27f, z),
                Quaternion.Euler(0, Range(random, 0, 360), 0));
            float size = Range(random, .48f, 1.05f);
            if (Mathf.Abs(offset) < 11f) size = Mathf.Min(size, .62f);
            tree.transform.localScale = Vector3.one * size;
            foreach (var collider in tree.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var renderer in tree.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static void PlantRidgeWoodland(Transform parent, Terrain terrain, MeshCollider groundSampler, DemoMovement player)
    {
        // Measure and reuse the densest of the three 16 m by 34 m strips surveyed in the village.
        const float referenceStart = -51f;
        const float referenceCenterZ = -5.6f;
        const float uphillStart = 60f;
        const float length = 16f;
        const float halfWidth = 17f;
        var forest = GameObject.Find("Forest").transform;
        var woodland = new GameObject("Village forest replanted along the uphill trail").transform;
        woodland.SetParent(parent, false);
        var fade = player.viewCamera.GetComponent<SettlementVegetationFade>();
        var nativeFade = new HashSet<Transform>(fade.plants);
        var extendedFade = new List<Transform>(fade.plants);
        var foreground = new List<Transform>();
        var species = new Dictionary<string, int>();
        Physics.SyncTransforms();

        var reference = new List<(Transform source, Bounds bounds, string name)>();
        foreach (Transform source in forest)
        {
            float station = source.position.x - referenceStart;
            float shoulder = source.position.z - referenceCenterZ;
            if (station < 0f || station >= length || Mathf.Abs(shoulder) >= halfWidth) continue;
            if (!TryPlantBounds(source, out Bounds bounds)) continue;
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(source.gameObject);
            string name = string.IsNullOrEmpty(prefabPath) ? source.name : System.IO.Path.GetFileNameWithoutExtension(prefabPath);
            reference.Add((source, bounds, name));
        }

        var types = reference.GroupBy(entry => entry.name).ToArray();
        var random = new System.Random(92441);
        float endX = GateFoot.x - 1.7f;
        for (int strip = 0; uphillStart + strip * length < endX; strip++)
        {
            float startX = uphillStart + strip * length;
            float span = Mathf.Min(length, endX - startX);
            float density = 1f;
            var belt = new GameObject($"Forest belt {strip + 1}").transform;
            belt.SetParent(woodland, false);
            int count = 0;
            foreach (var group in types)
            {
                var candidates = strip == 0 ? group.ToArray() : group.OrderBy(_ => random.Next()).ToArray();
                int limit = Mathf.RoundToInt(candidates.Length * density * span / length);
                for (int i = 0; i < limit; i++)
                {
                    var entry = candidates[i];
                    float station = entry.source.position.x - referenceStart;
                    float shoulder = entry.source.position.z - referenceCenterZ;
                    if (strip % 2 == 1) shoulder = -shoulder;
                    float x = startX + station * span / length;
                    Plant(entry.source, entry.bounds, entry.name, strip, x, shoulder, belt);
                    count++;
                }
            }
            Debug.Log($"ROAD_FOREST {startX:F1}–{startX + span:F1} m count={count} density={count * 100f / (span * halfWidth * 2f):F1}/100m2");
        }

        void Plant(Transform source, Bounds sourceBounds, string label, int strip, float x, float shoulder, Transform belt)
        {
            bool tree = sourceBounds.size.y >= 5f;
            if (tree && x >= 68f && x <= 93f)
            {
                float crownWidth = Mathf.Max(sourceBounds.size.x, sourceBounds.size.z);
                float opening = Mathf.Clamp01(1f - Mathf.Abs(x - 76f) / 9f);
                float clearance = Mathf.Lerp(3.15f, crownWidth * .52f + 1.2f, opening);
                shoulder = Mathf.Sign(shoulder) * Mathf.Max(Mathf.Abs(shoulder), clearance);
            }
            if (!tree && x > 72f && x < 75.7f && shoulder > 0f && shoulder < 3.3f)
                shoulder = 3.3f + shoulder * .2f;
            if (tree && x > GateFoot.x - 14f)
                shoulder = Mathf.Sign(shoulder) * Mathf.Max(Mathf.Abs(shoulder),
                    Mathf.Lerp(RoadHalfWidth(x) + 1.6f, 4.4f, (x - (GateFoot.x - 14f)) / 14f));
            else if (strip > 0 && tree)
                shoulder = Mathf.Sign(shoulder) * Mathf.Max(Mathf.Abs(shoulder), RoadHalfWidth(x) + 2.15f);

            if (tree && x >= 76f && x < 100f)
            {
                // Preserve the frame from the ridge lamp through the first crowns.
                float viewZ = Mathf.Lerp(-20.8f, CastlePosition.y, (x - 69f) / (CastlePosition.x - 69f));
                float viewOffset = viewZ - Ridge(x).y;
                float crown = Mathf.Max(sourceBounds.size.x, sourceBounds.size.z);
                float clearance = Mathf.Min(13.5f, crown * .45f + (x - 69f) * .10f);
                float delta = shoulder - viewOffset;
                if (Mathf.Abs(delta) < clearance)
                    shoulder = Mathf.Clamp(viewOffset + Mathf.Sign(delta) * clearance, -16.8f, 16.8f);
            }

            Vector2 spot = Ridge(x) + Vector2.up * shoulder;
            var ray = new Ray(new Vector3(spot.x, 80f, spot.y), Vector3.down);
            if (!groundSampler.Raycast(ray, out var hit, 120f))
                throw new InvalidOperationException("Missing ground under transplanted woodland at " + spot);

            var plant = Object.Instantiate(source.gameObject, belt, true).transform;
            plant.name = label;
            float sourceGround = terrain.SampleHeight(source.position) + terrain.transform.position.y;
            float sink = Mathf.Clamp(sourceBounds.min.y - sourceGround, -.28f, .02f);
            float lift = CorridorDip(spot);
            plant.position = new Vector3(spot.x, hit.point.y + lift + sink + source.position.y - sourceBounds.min.y, spot.y);
            foreach (var collider in plant.GetComponentsInChildren<Collider>()) collider.enabled = false;

            if (strip == 0 && nativeFade.Contains(source)) extendedFade.Add(plant);
            else if (Mathf.Abs(shoulder) < 8.5f && sourceBounds.size.y >= .5f) foreground.Add(plant);

            if (tree && Mathf.Abs(shoulder) < 6.5f)
            {
                var trunk = new GameObject("Trunk camera collision");
                trunk.transform.SetParent(parent, false);
                trunk.transform.position = hit.point + Vector3.up * (1.6f + lift);
                var capsule = trunk.AddComponent<CapsuleCollider>();
                capsule.height = 3.8f;
                capsule.radius = .24f;
                trunk.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            }

            species.TryGetValue(label, out int count);
            species[label] = count + 1;
        }

        if (species.Count == 0) throw new InvalidOperationException("No original forest assets were sampled.");
        fade.plants = extendedFade.ToArray();
        var visibility = player.viewCamera.gameObject.AddComponent<OrbitUnderstoryVisibility>();
        visibility.hunter = player.transform;
        visibility.plants = foreground.ToArray();
        foreach (var entry in species.OrderBy(x => x.Key))
            Debug.Log($"RIDGE_FLORA {entry.Key}: {entry.Value} in {length * halfWidth * 2} square metres");
    }

    static bool TryPlantBounds(Transform plant, out Bounds bounds)
    {
        var renderers = plant.GetComponentsInChildren<Renderer>();
        bounds = default;
        if (renderers.Length == 0) return false;
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return true;
    }

    static void Pine(MeshData data, Vector3 root, float h, System.Random random)
    {
        const int sides = 7;
        float rotate = Range(random, 0, 6.28f);
        float radius = h * Range(random, .16f, .27f);
        Color needles = Color.Lerp(new Color(.018f, .035f, .029f), new Color(.045f, .071f, .053f), Range(random, 0, 1));
        for (int tier = 0; tier < 4; tier++)
        {
            float baseY = (.14f + tier * .173f) * h;
            float r = radius * (1f - tier * .19f);
            int peak = data.Add(root + Vector3.up * (baseY + h * (tier == 3 ? .37f : .40f)), needles * 1.15f);
            int first = data.vertices.Count;
            for (int j = 0; j < sides; j++)
            {
                float angle = rotate + j * Mathf.PI * 2f / sides;
                float jitter = Range(random, .83f, 1.17f);
                data.Add(root + new Vector3(Mathf.Cos(angle) * r * jitter, baseY + Range(random, -.055f, .017f) * h,
                    Mathf.Sin(angle) * r * jitter), needles * Range(random, .65f, .91f));
            }
            int floor = data.Add(root + Vector3.up * (baseY + h * .035f), needles * .6f);
            for (int j = 0; j < sides; j++)
            {
                int a = first + j, b = first + (j + 1) % sides;
                data.Tri(peak, b, a);
                data.Tri(floor, a, b);
            }
        }
        int trunk = data.vertices.Count;
        for (int ring = 0; ring < 2; ring++)
        for (int j = 0; j < 5; j++)
        {
            float angle = rotate + j * Mathf.PI * 2f / 5f;
            data.Add(root + new Vector3(Mathf.Cos(angle) * h * .027f, ring * h * .43f, Mathf.Sin(angle) * h * .027f),
                new Color(.036f, .028f, .023f));
        }
        for (int i = 0; i < 5; i++) data.Quad(trunk + i, trunk + i + 5, trunk + (i + 1) % 5 + 5, trunk + (i + 1) % 5);
    }

    static Transform MakeCastleRoad(Transform parent, Terrain terrain, Material material, Material trailMaterial)
    {
        var data = new MeshData();
        const float startX = 60f;
        float endX = GateFoot.x - .28f;
        int steps = Mathf.CeilToInt((endX - startX) / .46f);
        for (int i = 0; i <= steps; i++)
        {
            float x = Mathf.Lerp(startX, endX, i / (float)steps);
            var center = Ridge(x);
            float halfWidth = RoadHalfWidth(x);
            for (int j = 0; j < 7; j++)
            {
                float lateral = (j - 3) * halfWidth / 3f;
                Vector2 p = center + Vector2.up * lateral;
                float y = x < 62.5f ? Ground(p, terrain) + .06f : RoadHeight(x, terrain) + .07f - lateral * lateral * .012f;
                float gravel = Mathf.PerlinNoise(x * 2f + 1, p.y * 1.8f);
                float edge = Mathf.Abs(j - 3) / 3f;
                var color = Color.Lerp(Path * (.80f + .47f * gravel), Grass, Mathf.Pow(edge, 2.5f) * .64f);
                data.Add(new Vector3(x, y, p.y), color, new Vector2(1f - Mathf.Pow(edge, 2.2f), 0f));
                if (i != 0 && j != 0)
                {
                    int index = i * 7 + j;
                    data.Quad(index - 8, index - 7, index, index - 1);
                }
            }
        }
        var trail = PutMesh(parent, "Walkable ridge trail", data, trailMaterial);
        trail.AddComponent<MeshCollider>().sharedMesh = trail.GetComponent<MeshFilter>().sharedMesh;
        trail.GetComponent<MeshRenderer>().enabled = false;
        MakeRidgeVerge(parent, terrain, trailMaterial);

        var rocks = new MeshData();
        var random = new System.Random(561);
        for (int i = 0; i < 55; i++)
        {
            float angle = Range(random, 0, 6.28f);
            var p = CastlePosition + new Vector2(Mathf.Cos(angle) * 53f, Mathf.Sin(angle) * 49f);
            if (p.x < GateFoot.x + 4f && Mathf.Abs(p.y - Ridge(p.x).y) < 10f) continue;
            Boulder(rocks, new Vector3(p.x, Ground(p, terrain) - 1.15f, p.y),
                Range(random, 2.1f, p.x < CastlePosition.x ? 4.3f : 6.3f), random);
        }
        PutMesh(parent, "Broken slate and castle escarpment", rocks, material);

        float entranceX = GateFoot.x - 1.65f;
        var exit = new GameObject("Courtyard entrance at the castle gate").transform;
        exit.SetParent(parent, false);
        exit.position = new Vector3(entranceX, RoadHeight(entranceX, terrain), Ridge(entranceX).y);
        foreach (float x in new[] { 74.15f, 103f, 144f, 177f })
        {
            Vector2 spot = Ridge(x);
            spot.y += RoadHalfWidth(x) + .12f;
            Vector3 verge = new Vector3(spot.x, Ground(spot, terrain), spot.y);
            var signal = new GameObject("Castle road lantern").transform;
            signal.SetParent(parent, false);
            signal.position = verge;
            MossRock(signal, verge - Vector3.up * .21f, .71f, 126f);
            MossRock(signal, verge + Vector3.up * .11f, .55f, 29f);
            MossRock(signal, verge + Vector3.up * .31f, .44f, 58f);
            MakeRidgeLamp(signal, verge + Vector3.up * .50f);
        }
        return exit;
    }

    internal static void RebuildRoadRenderMeshes()
    {
        var terrain = Object.FindObjectOfType<Terrain>();
        var landscape = GameObject.Find("Continuous terrain and layered ridges").GetComponent<MeshRenderer>();
        var verge = GameObject.Find("Ridge verge ground").GetComponent<MeshRenderer>();
        var stage = new GameObject("Ridge render mesh bake");
        try
        {
            MakeLandscape(stage.transform, terrain, landscape.sharedMaterial);
            MakeRidgeVerge(stage.transform, terrain, verge.sharedMaterial);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(stage); }
    }

    static void MakeRidgeVerge(Transform parent, Terrain terrain, Material material)
    {
        const float startX = 60f;
        const float halfWidth = 17f;
        const int columns = 35;
        float endX = GateFoot.x - .28f;
        var data = new MeshData();
        int steps = Mathf.CeilToInt((endX - startX) / 1f);
        for (int i = 0; i <= steps; i++)
        {
            float x = Mathf.Lerp(startX, endX, i / (float)steps);
            var center = Ridge(x);
            for (int j = 0; j < columns; j++)
            {
                float lateral = -halfWidth + 2f * halfWidth * j / (columns - 1);
                Vector2 p = center + Vector2.up * lateral;
                float y = Ground(p, terrain) + .035f * Mathf.SmoothStep(0f, 1f, x - startX);
                float slope = Mathf.Abs(Ground(p + Vector2.right * 2f, terrain) - y) +
                    Mathf.Abs(Ground(p + Vector2.up * 2f, terrain) - y);
                float noise = Mathf.PerlinNoise(3 + p.x * .12f, 26 + p.y * .15f);
                var color = Color.Lerp(Grass, Rock,
                    Mathf.Clamp01((slope - .45f) * .62f + (y - 13f) * .028f + noise * .31f));
                color *= .80f + noise * .35f;
                float edge = Mathf.Abs(lateral);
                float wobble = (Mathf.PerlinNoise(x * .11f + 4f, lateral * .09f + 9f) - .5f) * 1.2f;
                float mask = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(14f + wobble, 17f, edge));
                if (j == 0 || j == columns - 1) mask = 0f;
                data.Add(new Vector3(p.x, y, p.y), color, new Vector2(mask, 0f));
                if (i != 0 && j != 0)
                {
                    int index = i * columns + j;
                    data.Quad(index - columns - 1, index - columns, index, index - 1);
                }
            }
        }
        PutMesh(parent, "Ridge verge ground", data, material);
    }

    static void MakeRidgeLamp(Transform parent, Vector3 foot)
    {
        var metal = MaterialAt("Ridge lamp frame", "Universal Render Pipeline/Lit");
        metal.color = new Color(.065f, .054f, .043f);
        metal.SetFloat("_Metallic", .6f);
        EditorUtility.SetDirty(metal);
        var lens = MaterialAt("Ridge lamp glass", "Universal Render Pipeline/Unlit");
        lens.SetColor("_BaseColor", new Color(1.8f, .68f, .19f));
        EditorUtility.SetDirty(lens);
        LampBox("Amber glass", new Vector3(0, .15f, 0), new Vector3(.13f, .24f, .13f), lens);
        LampBox("Iron cap", new Vector3(0, .29f, 0), new Vector3(.22f, .05f, .22f), metal);
        LampBox("Iron base", Vector3.zero, new Vector3(.21f, .07f, .21f), metal);
        foreach (float x in new[] { -.083f, .083f })
        foreach (float z in new[] { -.083f, .083f })
            LampBox("Iron corner", new Vector3(x, .144f, z), new Vector3(.025f, .30f, .025f), metal);
        Lamp(parent, "Ridge signal light", foot + Vector3.up * .20f, foot, 2.3f, 6.5f, 90f,
            new Color(1f, .60f, .27f), LightType.Point);

        void LampBox(string name, Vector3 offset, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = foot + offset;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(box.GetComponent<Collider>());
        }
    }

    static void MossRock(Transform parent, Vector3 position, float diameter, float yaw)
    {
        const string rocks = "Assets/Chapters/Courtyard/ThirdParty/RockPacks20261111/";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(rocks + "rock_moss_set_02_2k/rock_moss_set_02_2k.fbx");
        var options = model.GetComponentsInChildren<MeshFilter>();
        var source = options[Mathf.Abs(Mathf.FloorToInt(yaw)) % options.Length].sharedMesh;
        var material = AssetDatabase.LoadAssetAtPath<Material>(rocks + "materials/rock_moss_set_02_2k.mat");
        var pivot = new GameObject("Mossy slate").transform;
        pivot.SetParent(parent, true);
        pivot.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var piece = new GameObject("Rock surface", typeof(MeshFilter), typeof(MeshRenderer));
        piece.transform.SetParent(pivot, false);
        var bounds = source.bounds;
        float scale = diameter / Mathf.Max(bounds.size.x, bounds.size.z);
        piece.transform.localScale = Vector3.one * scale;
        piece.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
        piece.GetComponent<MeshFilter>().sharedMesh = source;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (diameter < .95f) return;
        var collider = piece.AddComponent<MeshCollider>();
        collider.sharedMesh = source;
        piece.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
    }

    static void Boulder(MeshData mesh, Vector3 position, float scale, System.Random random)
    {
        const int edges = 7;
        int start = mesh.vertices.Count;
        float yaw = Range(random, 0, 6.28f);
        for (int ring = 0; ring < 2; ring++)
        for (int j = 0; j < edges; j++)
        {
            float angle = yaw + (j + .29f * ring) * Mathf.PI * 2f / edges;
            float size = (ring == 0 ? 1f : .69f) * Range(random, .72f, 1.24f);
            mesh.Add(position + new Vector3(Mathf.Cos(angle) * size, ring * Range(random, .68f, 1.28f), Mathf.Sin(angle) * size) * scale,
                Rock * Range(random, .69f, 1.15f));
        }
        int peak = mesh.Add(position + new Vector3(.19f, 1.35f, -.13f) * scale, Rock * 1.16f);
        for (int j = 0; j < edges; j++)
        {
            int a = start + j, b = start + (j + 1) % edges;
            mesh.Quad(a, a + edges, b + edges, b);
            mesh.Tri(peak, b + edges, a + edges);
        }
    }

    static void MakeCastle(Transform parent)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Vista + "Source/zamok.fbx");
        var castle = (GameObject)PrefabUtility.InstantiatePrefab(model);
        castle.name = "Fantastic Castle";
        castle.transform.SetParent(parent, false);
        castle.transform.SetPositionAndRotation(CastleOrigin, CastleRotation);
        castle.transform.localScale = Vector3.one * CastleScale;
        var order = new[] { "", ".001", ".002", ".003", ".004" };
        foreach (var renderer in castle.GetComponentsInChildren<MeshRenderer>())
        {
            string suffix = renderer.sharedMaterial.name.Replace("Материал", "");
            if (suffix == ".004")
            {
                renderer.enabled = false;
                continue;
            }
            int index = Array.IndexOf(order, suffix);
            var material = MaterialAt("Castle masonry " + (index + 1), "Universal Render Pipeline/Lit");
            string rgb = index <= 0 ? "RGB" : "RGB_" + (index == 2 ? 4 : index == 3 ? 2 : index);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Vista + "Textures/" + rgb + ".png");
            if (albedo) material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", new Color(.68f, .71f, .79f));
            material.SetFloat("_Smoothness", .18f);
            material.SetFloat("_Metallic", 0f);
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", albedo);
            material.SetColor("_EmissionColor", new Color(.22f, .29f, .42f));
            EditorUtility.SetDirty(material);
            renderer.sharedMaterial = material;
        }

        Transform gate = MakeCastleGate(parent, GateFoot, CastleRotation);
        var lamps = new GameObject("Gilded facade and cool tower lights").transform;
        lamps.SetParent(parent, false);
        Vector3 profile = new Vector3(CastlePosition.x, CastleFoundation + 31f, CastlePosition.y);
        Lamp(lamps, "Amber western wall", profile + new Vector3(-56f, -20f, -11f), profile + new Vector3(-10f, -6f, -11f),
            430f, 117f, 76f, new Color(1f, .57f, .26f));
        Lamp(lamps, "Moonlit towers", profile + new Vector3(-40f, 44f, 48f), profile + Vector3.up * 12f,
            380f, 139f, 92f, new Color(.49f, .67f, 1f));
        Lamp(lamps, "Gate lantern spill", gate.position + castle.transform.rotation * new Vector3(0f, 3.3f, -6f),
            gate.position + Vector3.up * 1.45f, 67f, 18f, 57f, new Color(1f, .69f, .35f));
    }

    static Transform MakeCastleGate(Transform parent, Vector3 foot, Quaternion rotation)
    {
        var gate = new GameObject("Main gate — 2.2 m clear height").transform;
        gate.SetParent(parent, false);
        gate.SetPositionAndRotation(foot, rotation);
        var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Chapters/Courtyard/Materials/Wood.mat");
        var stone = MaterialAt("Castle gate carved stone", "Universal Render Pipeline/Lit");
        stone.color = new Color(.31f, .285f, .25f);
        stone.SetFloat("_Smoothness", .13f);
        EditorUtility.SetDirty(stone);
        var iron = MaterialAt("Ridge lamp frame", "Universal Render Pipeline/Lit");
        var light = MaterialAt("Ridge lamp glass", "Universal Render Pipeline/Unlit");
        const float spring = 1.42f;
        const float radius = .78f;
        const int boards = 12;
        for (int i = 0; i < boards; i++)
        {
            float width = 2f * radius / boards;
            float x = -radius + width * (i + .5f);
            float y = spring + Mathf.Sqrt(radius * radius - x * x);
            Piece("Oak gate stave", new Vector3(x, y * .5f, 0f), new Vector3(width - .004f, y, .14f), wood);
        }
        foreach (float x in new[] { -1.02f, 1.02f })
            Piece("Stone jamb", new Vector3(x, .72f, .04f), new Vector3(.45f, 1.44f, .49f), stone);
        var arch = new MeshData();
        const int archStones = 13;
        for (int i = 0; i < archStones; i++)
        {
            float from = Mathf.PI * i / archStones + .006f;
            float to = Mathf.PI * (i + 1) / archStones - .006f;
            int first = arch.vertices.Count;
            foreach (float z in new[] { -.227f, .262f })
            {
                AddCorner(from, radius, z);
                AddCorner(to, radius, z);
                AddCorner(to, 1.245f, z);
                AddCorner(from, 1.245f, z);
            }
            arch.Quad(first, first + 1, first + 2, first + 3);
            arch.Quad(first + 4, first + 7, first + 6, first + 5);
            for (int corner = 0; corner < 4; corner++)
            {
                int a = first + corner;
                int b = first + (corner + 1) % 4;
                arch.Quad(a, a + 4, b + 4, b);
            }
        }
        PutMesh(gate, "Cut stone arch", arch, stone);

        void AddCorner(float angle, float distance, float z)
        {
            arch.Add(new Vector3(Mathf.Cos(angle) * distance, spring + Mathf.Sin(angle) * distance, z), Color.white);
        }
        foreach (float y in new[] { .47f, 1.13f })
            Piece("Iron crossbar", new Vector3(0f, y, -.088f), new Vector3(1.55f, .073f, .055f), iron);
        foreach (float x in new[] { -1.45f, 1.45f })
        {
            Piece("Gate lantern", new Vector3(x, 1.85f, -.34f), new Vector3(.13f, .25f, .13f), light);
            Piece("Lantern iron cap", new Vector3(x, 2.005f, -.34f), new Vector3(.23f, .06f, .23f), iron);
        }
        HeritageLandmarks.FinishGate(gate);
        return gate;

        Transform Piece(string name, Vector3 position, Vector3 scale, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(gate, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(piece.GetComponent<Collider>());
            return piece.transform;
        }
    }

    static void Lamp(Transform parent, string name, Vector3 position, Vector3 target, float intensity, float range,
        float angle, Color color, LightType type = LightType.Spot)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.position = position;
        if (type == LightType.Spot) light.transform.LookAt(target);
        light.type = type;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.color = color;
        light.shadows = LightShadows.None;
    }

    static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    static Material MaterialAt(string name, string shader)
    {
        var path = Vista + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var material = new Material(Shader.Find(shader)) { name = name };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static T SaveAsset<T>(T value, string name) where T : Object
    {
        var path = Vista + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(value, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(value);
            return existing;
        }
        AssetDatabase.CreateAsset(value, path);
        return value;
    }

    static GameObject PutMesh(Transform parent, string name, MeshData data, Material material)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(data.vertices);
        mesh.SetTriangles(data.indices, 0);
        mesh.SetColors(data.colors);
        if (data.uv2.Count == data.vertices.Count) mesh.SetUVs(1, data.uv2);
        mesh.RecalculateNormals();
        var entry = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        entry.transform.SetParent(parent, false);
        entry.GetComponent<MeshFilter>().sharedMesh = SaveAsset(mesh, name);
        var renderer = entry.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return entry;
    }

    sealed class MeshData
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<int> indices = new List<int>();
        public readonly List<Vector2> uv2 = new List<Vector2>();
        public int Add(Vector3 vertex, Color color)
        {
            int index = vertices.Count;
            vertices.Add(vertex);
            colors.Add(color);
            return index;
        }
        public int Add(Vector3 vertex, Color color, Vector2 roadMask)
        {
            int index = Add(vertex, color);
            uv2.Add(roadMask);
            return index;
        }
        public void Tri(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        public void Quad(int a, int b, int c, int d) { Tri(a,b,c); Tri(a,c,d); }
    }
}
