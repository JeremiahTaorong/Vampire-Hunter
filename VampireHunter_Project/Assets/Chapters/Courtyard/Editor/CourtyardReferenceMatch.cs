using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class CourtyardReferenceMatch
{
    const string ScenePath = "Assets/Chapters/Courtyard/Scenes/Courtyard_Presentation_PrologueLighting.unity";
    const string Root = "Assets/Chapters/Courtyard/";
    const string IvyPrefab = Root + "ThirdParty/Ivy20261111/low-poly-ivy.prefab";

    public static void Run()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Evidence/courtyard-reference-match-20261125"));
            Directory.CreateDirectory(dir);

            var rng = new System.Random(20261125);
            float R() => (float)rng.NextDouble();

            var root = GameObject.Find("Reference match art pass");
            if (root) throw new InvalidOperationException(
                "The approved art pass is the official courtyard. Edit the saved scene instead of rebuilding the old reference pass.");
            var art = new GameObject("Reference match art pass").transform;

            // ---------- palette ----------
            var lanternFlame = Emissive("Reference lantern flame", new Color(1f, .58f, .22f), 5f);
            var lanternGlass = Emissive("Reference lantern glass", new Color(1f, .72f, .38f), 1.6f);
            var windowGlow = Emissive("Reference chapel window", new Color(1f, .62f, .26f), 3.2f);
            var angelStone = Lit("Reference angel stone", new Color(.62f, .60f, .56f), .12f);
            var redIvy = Lit("Reference crimson roof ivy", new Color(.34f, .055f, .07f), .12f);
            redIvy.EnableKeyword("_EMISSION");
            redIvy.SetColor("_EmissionColor", new Color(.14f, .015f, .02f));
            var flowerPink = Lit("Reference flower pink", new Color(.78f, .30f, .52f), .05f);
            var flowerPurple = Lit("Reference flower purple", new Color(.50f, .24f, .70f), .05f);
            var flowerMagenta = Lit("Reference flower magenta", new Color(.70f, .16f, .46f), .05f);
            var flowerPale = Lit("Reference flower pale", new Color(.80f, .68f, .78f), .05f);
            var leafGreen = Lit("Reference flower leaf", new Color(.18f, .30f, .12f), .05f);
            var waterFall = Lit("Reference waterfall", new Color(.72f, .82f, .9f), .6f);
            waterFall.SetFloat("_Surface", 1);
            waterFall.SetFloat("_Blend", 0);
            waterFall.renderQueue = 3000;
            waterFall.SetOverrideTag("RenderType", "Transparent");
            waterFall.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            waterFall.SetFloat("_Alpha", .55f);

            // ---------- 1. path lanterns ----------
            var lanternRoot = new GameObject("Reference lanterns").transform;
            lanternRoot.SetParent(art, false);
            Vector2[] lanternSpots =
            {
                new(-27, -3), new(-24, 2), new(-21, 7), new(-18, 11), new(-14, 4), new(-10, -2),
                new(-6, -6), new(-2, -8), new(2, -7), new(6, -6), new(10, -8), new(14, -12),
                new(17, -15), new(21, -14), new(24, -10), new(27, -6), new(30, -2), new(32, 2),
                new(28, 6), new(24, 10), new(20, 12), new(16, 10), new(12, 8), new(8, 10),
                new(4, 12), new(0, 10), new(-4, 12), new(-8, 10),
            };
            int lanterns = 0;
            foreach (var s in lanternSpots)
            {
                if (!GroundPoint(s.x, s.y, out var p)) continue;
                BuildLantern(lanternRoot, p, lanternGlass, lanternFlame, 9f, 12f, rng);
                lanterns++;
            }
            // stronger pools at key landmarks
            AddLight(lanternRoot, new Vector3(-18, 1.6f, 9), new Color(1f, .5f, .18f), 16f, 20f, "Camp fire light");
            AddLight(lanternRoot, new Vector3(31, 3.2f, -4.2f), new Color(1f, .6f, .26f), 13f, 17f, "Chapel door light");
            AddLight(lanternRoot, new Vector3(18, 1.8f, -18f), new Color(1f, .62f, .28f), 10f, 15f, "Bridge light");
            AddLight(lanternRoot, new Vector3(0, 2.4f, 0), new Color(.9f, .9f, 1f), 4f, 11f, "Fountain cool light");
            AddLight(lanternRoot, new Vector3(-22, 8.6f, 21), new Color(1f, .6f, .3f), 9f, 14f, "Cloister arcade light");
            AddLight(lanternRoot, new Vector3(-17, 8.6f, 25), new Color(1f, .6f, .3f), 9f, 14f, "Cloister arcade light b");
            AddLight(lanternRoot, new Vector3(5, 8.6f, 31), new Color(1f, .62f, .3f), 7f, 13f, "Tomb terrace light");
            AddLight(lanternRoot, new Vector3(12, 6f, 12), new Color(1f, .62f, .34f), 6f, 26f, "Courtyard fill warm");
            AddLight(lanternRoot, new Vector3(-8, 6f, 4), new Color(1f, .64f, .36f), 6f, 26f, "Courtyard fill warm b");
            AddLight(lanternRoot, new Vector3(-20, 6f, -6), new Color(1f, .66f, .4f), 5f, 22f, "Courtyard fill warm c");

            // ---------- 2. flower field ----------
            var flowerRoot = new GameObject("Reference flower beds").transform;
            flowerRoot.SetParent(art, false);
            var flowerDefs = PrepareFlowerPrefabs();
            var ground = GameObject.Find("Playable rock shelf and southern gorge");
            var groundCollider = ground ? ground.GetComponent<MeshCollider>() : null;
            var groundFilter = ground ? ground.GetComponent<MeshFilter>() : null;
            var groundColors = groundFilter && groundFilter.sharedMesh ? groundFilter.sharedMesh.colors : null;
            var groundTris = groundCollider && groundCollider.sharedMesh ? groundCollider.sharedMesh.triangles : null;
            int flowers = 0;
            if (flowerDefs.Count > 0 && groundCollider && groundColors != null && groundColors.Length > 0 && groundTris != null)
            {
                float totalWeight = flowerDefs.Sum(d => d.weight);
                FlowerDef PickDef()
                {
                    float roll = R() * totalWeight;
                    float acc = 0;
                    foreach (var d in flowerDefs) { acc += d.weight; if (roll <= acc) return d; }
                    return flowerDefs[flowerDefs.Count - 1];
                }

                // Clustered beds: a dense core with a few outliers, like the reference planting.
                int clusters = 130;
                for (int c = 0; c < clusters && flowers < 900; c++)
                {
                    if (!TryRandomFlowerGround(rng, groundCollider, groundColors, groundTris, out var center)) continue;
                    int count = 5 + rng.Next(9);
                    for (int i = 0; i < count && flowers < 900; i++)
                    {
                        float ang = R() * Mathf.PI * 2f;
                        float rad = .45f + R() * 1.75f;
                        var p = center + new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad);
                        if (!ValidFlowerGround(p, groundCollider, groundColors, groundTris, out var point, false)) continue;
                        if (PlaceFlower(PickDef(), point, flowerRoot, rng)) flowers++;
                    }
                }
                // A little loose scatter between the beds.
                for (int i = 0; i < 90 && flowers < 990; i++)
                {
                    if (!TryRandomFlowerGround(rng, groundCollider, groundColors, groundTris, out var point)) continue;
                    if (PlaceFlower(PickDef(), point, flowerRoot, rng)) flowers++;
                }
            }

            // ---------- 3. red ivy on the cloister roof ----------
            var ivyRoot = new GameObject("Reference crimson roof ivy").transform;
            ivyRoot.SetParent(art, false);
            var ivyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IvyPrefab);
            int ivy = 0;
            if (ivyPrefab)
            {
                var roofRenderers = Object.FindObjectsOfType<MeshRenderer>()
                    .Where(r => r.name.StartsWith("Slate span")).ToArray();
                foreach (var rr in roofRenderers)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        var b = rr.bounds;
                        var p = new Vector3(
                            Mathf.Lerp(b.min.x, b.max.x, R()),
                            b.max.y + .02f,
                            Mathf.Lerp(b.min.z, b.max.z, R()));
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(ivyPrefab, ivyRoot);
                        inst.name = "Crimson roof ivy";
                        inst.transform.position = p;
                        inst.transform.rotation = Quaternion.Euler(0, R() * 360f, 0);
                        inst.transform.localScale *= .32f + R() * .28f;
                        foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = redIvy;
                        ivy++;
                    }
                }
            }

            // ---------- 4. chapel glowing window ----------
            var chapelWindow = BuildChapelWindow(windowGlow);
            chapelWindow.SetActive(false);
            chapelWindow.transform.SetParent(art, false);
            chapelWindow.transform.localScale = Vector3.one * 1.6f;
            AddLight(art, new Vector3(33.5f, 3.4f, -5.4f), new Color(1f, .6f, .28f), 4f, 10f, "Chapel window light");

            // ---------- 5. waterfall ----------
            var fall = BuildWaterfall(waterFall);
            fall.transform.SetParent(art, false);

            // ---------- 6. angel statue on the fountain ----------
            var angel = BuildAngel(angelStone);
            angel.transform.SetParent(art, false);

            // ---------- 7. camp tents x1.25 + warm camp light ----------
            // camp tent scale reset to authored size (previous pass had left it enlarged)
            var tent = GameObject.Find("Tent_02_sides");
            if (tent) tent.transform.parent.localScale = Vector3.one;
            AddLight(art, new Vector3(-21, 2.2f, 7), new Color(1f, .62f, .3f), 7f, 13f, "Camp tent light");
            AddLight(art, new Vector3(-16, 2.2f, 11), new Color(1f, .62f, .3f), 6f, 12f, "Camp tent light b");

            // ---------- 7b. tomb terrace candles ----------
            for (int i = 0; i < 5; i++)
                AddLight(art, new Vector3(-2 + i * 3, 8.2f, 33 + (i % 2) * 3), new Color(1f, .62f, .28f), 3.4f, 8f, "Tomb candle light");

            // ---------- 7c. bridge lanterns ----------
            foreach (var p in new[]
            {
                new Vector3(14, 1.6f, -15), new Vector3(18, 1.6f, -18),
                new Vector3(22, 1.6f, -21), new Vector3(26, 1.6f, -23),
            })
            {
                var l = new GameObject("Bridge lantern light").AddComponent<Light>();
                l.transform.SetParent(art, false);
                l.transform.position = p;
                l.type = LightType.Point;
                l.color = new Color(1f, .62f, .28f);
                l.intensity = 5f;
                l.range = 9f;
                l.shadows = LightShadows.None;
            }

            // ---------- 7d. lighter slate roof ----------
            var slate = Lit("Reference slate roof", new Color(.30f, .32f, .37f), .18f);
            foreach (var rr in Object.FindObjectsOfType<MeshRenderer>().Where(r => r.name.StartsWith("Slate span")))
                rr.sharedMaterial = slate;

            // ---------- 8. global light/fog tune ----------
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0045f;
            RenderSettings.fogColor = new Color(.085f, .11f, .17f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.56f, .62f, .80f);
            RenderSettings.ambientEquatorColor = new Color(.33f, .34f, .43f);
            RenderSettings.ambientGroundColor = new Color(.10f, .10f, .12f);
            var moon = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (moon)
            {
                moon.color = new Color(.6f, .7f, .98f);
                moon.intensity = 1.1f;
            }

            // Scene-local post processing: exposure + bloom for the lantern glow.
            var volGo = GameObject.Find("Reference match volume");
            if (volGo) Object.DestroyImmediate(volGo);
            string profilePath = Root + "Scenes/Courtyard_ReferenceVolume.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var colorAdj = profile.Add<ColorAdjustments>();
            colorAdj.postExposure.Override(1.3f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(8f);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(.85f);
            bloom.threshold.Override(.95f);
            bloom.scatter.Override(.75f);
            var vig = profile.Add<Vignette>();
            vig.intensity.Override(.22f);
            var volume = new GameObject("Reference match volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20;
            volume.sharedProfile = profile;

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Scene save failed.");

            Render(dir, "match-render");
            CaptureFlowerCloseups(dir);
            Debug.Log("REFERENCE MATCH lanterns=" + lanterns + " flowers=" + flowers + " ivy=" + ivy + " dir=" + dir);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    public static void CheckFlowers()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            var groups = Object.FindObjectsOfType<Renderer>()
                .Where(r => r.name.Contains("Geranium") || r.name.Contains("Pink flower") || r.name.Contains("Lake grass"))
                .GroupBy(r => r.name)
                .ToArray();
            var sb = new StringBuilder();
            foreach (var g in groups)
            {
                var sizes = g.Select(r => r.bounds.size).ToArray();
                sb.AppendLine(string.Format("{0,-20} n={1,-4} avgSize=({2:F2},{3:F2},{4:F2}) samplePos={5}",
                    g.Key, g.Count(),
                    sizes.Average(s => s.x), sizes.Average(s => s.y), sizes.Average(s => s.z),
                    g.First().transform.position));
            }
            var extra = new StringBuilder();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m && m.name.StartsWith("Flower"))
                    {
                        extra.AppendLine("RENDERER " + r.name + " mat=" + m.name + " root=" + r.transform.root.name);
                        break;
                    }
                }
            }
            var seen = new HashSet<string>();
            var dedup = new StringBuilder();
            foreach (var line in extra.ToString().Split('\n'))
                if (line.Length > 0 && seen.Add(line)) dedup.AppendLine(line);
            Debug.Log("FLOWER CHECK\n" + sb + "\n" + dedup);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Evidence/courtyard-reference-match-20261125"));
            var cam = GameObject.Find("CameraRig").GetComponent<Camera>();
            var follow = cam.GetComponent<DemoCamera>();
            if (follow) follow.enabled = false;
            var first = groups.SelectMany(g => g).FirstOrDefault();
            if (first)
            {
                var t = first.bounds.center;
                cam.orthographic = false;
                cam.fieldOfView = 45;
                cam.transform.position = t + new Vector3(2.2f, 1.4f, -2.2f);
                cam.transform.LookAt(t);
                Physics.SyncTransforms();
                var rt = new RenderTexture(900, 700, 24);
                var tex = new Texture2D(900, 700, TextureFormat.RGB24, false);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 900, 700), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, "flower-closeup.png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    public static void CheckFbxMats()
    {
        try
        {
            const string BaseDir = "Assets/Chapters/Courtyard/ThirdParty/Flowers20261125";
            var sb = new StringBuilder();
            foreach (var f in new[] { "flowpink_001", "flowpink_002", "flowpink_026", "lakegrass_001", "lakegrass_006", "Cylinder_005", "Geranium" })
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDir + "/fbx/" + f + ".fbx");
                if (!fbx) { sb.AppendLine(f + " MISSING"); continue; }
                foreach (var r in fbx.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    sb.AppendLine(string.Format("{0} renderer={1} size=({2:F2},{3:F2},{4:F2}) mats={5}",
                        f, r.name, b.size.x, b.size.y, b.size.z,
                        string.Join("|", r.sharedMaterials.Select(m => m ? m.name : "null"))));
                }
            }
            Debug.Log("FBX MATS\n" + sb);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    public static void CheckFlowerShapes()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            const string BaseDir = "Assets/Chapters/Courtyard/ThirdParty/Flowers20261125/prefabs";
            string[] names = { "Pink_flower_A", "Pink_flower_B", "Pink_flower_patch", "Lake_grass_A", "Lake_grass_C", "Geranium" };
            var root = new GameObject("Shape check").transform;
            for (int i = 0; i < names.Length; i++)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDir + "/" + names[i] + ".prefab");
                if (!p) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(p, root);
                var parts = go.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0) continue;
                var b = BoundsOf(parts);
                float s = 1.2f / b.size.y;
                go.transform.localScale *= s;
                b = BoundsOf(parts);
                go.transform.position = new Vector3(60f + i * 2.4f, 10f - b.min.y, 0f);
            }
            Physics.SyncTransforms();

            var cam = GameObject.Find("CameraRig").GetComponent<Camera>();
            var follow = cam.GetComponent<DemoCamera>();
            if (follow) follow.enabled = false;
            cam.orthographic = false;
            cam.fieldOfView = 40;
            cam.transform.position = new Vector3(52f, 11.9f, -9f);
            cam.transform.LookAt(new Vector3(60f, 10.8f, 0f));

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Evidence/courtyard-reference-match-20261125"));
            var rt = new RenderTexture(1200, 700, 24);
            var tex = new Texture2D(1200, 700, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1200, 700), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, "flower-shapes.png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(root.gameObject);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    class FlowerDef
    {
        public GameObject prefab;
        public float minH, maxH, weight, stemHeight;
    }

    static List<FlowerDef> PrepareFlowerPrefabs()
    {
        const string BaseDir = "Assets/Chapters/Courtyard/ThirdParty/Flowers20261125";
        if (!AssetDatabase.IsValidFolder(BaseDir + "/prefabs")) AssetDatabase.CreateFolder(BaseDir, "prefabs");
        if (!AssetDatabase.IsValidFolder(BaseDir + "/materials")) AssetDatabase.CreateFolder(BaseDir, "materials");

        var pink = MatAsset(BaseDir + "/materials", "Flower pink", new Color(.95f, .45f, .75f));
        var pale = MatAsset(BaseDir + "/materials", "Flower pale", new Color(.92f, .78f, .86f));
        var blue = MatAsset(BaseDir + "/materials", "Flower blue", new Color(.40f, .48f, .85f));
        var leaf = MatAsset(BaseDir + "/materials", "Flower leaf", new Color(.207f, .367f, .033f));
        var grass = MatAsset(BaseDir + "/materials", "Flower grass", new Color(.188f, .448f, .048f));
        var darkGrass = MatAsset(BaseDir + "/materials", "Flower grass dark", new Color(.084f, .168f, .005f));
        var geranium = GeraniumMaterial(BaseDir);

        var defs = new (string fbx, string name, float minH, float maxH, float weight, float rotX, float stem)[]
        {
            ("fbx/flowpink_001.fbx", "Pink flower A", .22f, .38f, 3f, 180f, .32f),
            ("fbx/flowpink_002.fbx", "Pink flower B", .22f, .38f, 3f, 180f, .32f),
            ("fbx/flowpink_026.fbx", "Pink flower patch", .32f, .52f, 1f, 180f, 0f),
            ("fbx/lakegrass_001.fbx", "Lake grass A", .26f, .45f, 2f, 180f, 0f),
            ("fbx/lakegrass_006.fbx", "Lake grass B", .26f, .45f, 2f, 180f, 0f),
            ("fbx/Cylinder_005.fbx", "Lake grass C", .26f, .45f, 1f, 180f, 0f),
            ("fbx/Geranium.fbx", "Geranium", .65f, 1.05f, 4f, 0f, 0f),
        };

        var list = new List<FlowerDef>();
        foreach (var d in defs)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseDir + "/" + d.fbx);
            if (!fbx) { Debug.LogWarning("Missing flower fbx " + d.fbx); continue; }
            string uprightPath = BaseDir + "/prefabs/Upright/" + d.name.Replace(' ', '_') + ".prefab";
            var upright = AssetDatabase.LoadAssetAtPath<GameObject>(uprightPath);
            if (upright)
            {
                string stemPath = uprightPath.Substring(0, uprightPath.Length - ".prefab".Length);
                var left = AssetDatabase.LoadAssetAtPath<GameObject>(stemPath + "_Left.prefab");
                var right = AssetDatabase.LoadAssetAtPath<GameObject>(stemPath + "_Right.prefab");
                void AddPose(GameObject pose, float fraction) => list.Add(new FlowerDef {
                    prefab = pose, minH = d.minH + d.stem, maxH = d.maxH + d.stem,
                    weight = d.weight * fraction, stemHeight = 0f });
                if (left && right)
                {
                    AddPose(upright, .50f);
                    AddPose(left, .25f);
                    AddPose(right, .25f);
                }
                else AddPose(upright, 1f);
                continue;
            }
            string prefabPath = BaseDir + "/prefabs/" + d.name.Replace(' ', '_') + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab) { AssetDatabase.DeleteAsset(prefabPath); prefab = null; }
            if (!prefab)
            {
                var inst = Object.Instantiate(fbx);
                inst.name = d.name;
                inst.transform.rotation = Quaternion.Euler(d.rotX, 0, 0);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string n = mats[i] ? mats[i].name : "";
                        mats[i] = n.Contains("Geranium") ? geranium
                            : n.Contains("Material.001") ? pink
                            : n.Contains("Material.002") ? pale
                            : n.Contains("Material.005") ? blue
                            : n.Contains("Material.004") ? leaf
                            : n.Contains("lgrassmidd") ? darkGrass
                            : n.Contains("lakegrass") ? grass
                            : n.Contains("Material") ? pink
                            : grass;
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                Object.DestroyImmediate(inst);
            }
            list.Add(new FlowerDef { prefab = prefab, minH = d.minH, maxH = d.maxH, weight = d.weight, stemHeight = d.stem });
        }
        AssetDatabase.SaveAssets();
        return list;
    }

    static Material MatAsset(string folder, string name, Color color)
    {
        string path = folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing)
        {
            existing.SetColor("_BaseColor", color);
            existing.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", .08f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material GeraniumMaterial(string baseDir)
    {
        string path = baseDir + "/materials/Geranium URP.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        string normalPath = baseDir + "/textures/Geranium_Normal.png";
        var ti = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Geranium URP" };
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseDir + "/textures/Geranium_BaseColor.png"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", .15f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static bool PlaceFlower(FlowerDef def, Vector3 foot, Transform parent, System.Random rng)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, parent);
        if (!go) return false;
        go.name = def.prefab.name;
        go.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0) * go.transform.rotation;
        var parts = go.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) { Object.DestroyImmediate(go); return false; }
        var b = BoundsOf(parts);
        float h = Mathf.Lerp(def.minH, def.maxH, (float)rng.NextDouble());
        float s = h / b.size.y;
        go.transform.localScale *= s;
        b = BoundsOf(parts);
        go.transform.position += foot + Vector3.up * def.stemHeight - new Vector3(b.center.x, b.min.y, b.center.z);
        if (def.stemHeight > 0)
        {
            var stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stalk.name = "Flower stem";
            Object.DestroyImmediate(stalk.GetComponent<Collider>());
            stalk.transform.SetParent(parent, false);
            stalk.transform.position = foot + Vector3.up * (def.stemHeight * .5f);
            stalk.transform.localScale = new Vector3(.022f, def.stemHeight * .5f, .022f);
            stalk.GetComponent<Renderer>().sharedMaterial = Lit("Flower stem", new Color(.20f, .42f, .12f), .08f);
        }
        foreach (var r in parts) r.shadowCastingMode = ShadowCastingMode.Off;
        return true;
    }

    static Bounds BoundsOf(Renderer[] parts)
    {
        var b = parts[0].bounds;
        foreach (var p in parts) b.Encapsulate(p.bounds);
        return b;
    }

    static bool ValidFlowerGround(Vector3 p, MeshCollider collider, Color[] colors, int[] tris, out Vector3 point, bool requireNoise)
    {
        point = Vector3.zero;
        if (new Vector2(p.x, p.z).sqrMagnitude < 4.6f * 4.6f) return false;
        if (p.z < -7f && p.x > 2.8f && p.x < 36f) return false;
        if (!collider.Raycast(new Ray(new Vector3(p.x, 4, p.z), Vector3.down), out var hit, 4.3f)) return false;
        if (hit.normal.y < .8f || hit.point.y > 1.2f) return false;
        int tri = hit.triangleIndex * 3;
        if (tri + 2 >= tris.Length) return false;
        var b = hit.barycentricCoordinate;
        float road = colors[tris[tri]].g * b.x + colors[tris[tri + 1]].g * b.y + colors[tris[tri + 2]].g * b.z;
        if (road > .12f) return false;
        if (requireNoise && Mathf.PerlinNoise(p.x * .23f + 7, p.z * .23f + 13) < .40f) return false;
        point = hit.point;
        return true;
    }

    static bool TryRandomFlowerGround(System.Random rng, MeshCollider collider, Color[] colors, int[] tris, out Vector3 point)
    {
        for (int a = 0; a < 80; a++)
        {
            var p = new Vector3(-34f + (float)rng.NextDouble() * 72f, 0, -27f + (float)rng.NextDouble() * 47f);
            if (ValidFlowerGround(p, collider, colors, tris, out point, true)) return true;
        }
        point = default;
        return false;
    }

    static bool GroundPoint(float x, float z, out Vector3 p)
    {
        p = Vector3.zero;
        if (!Physics.Raycast(new Vector3(x, 25, z), Vector3.down, out var hit, 30f)) return false;
        if (hit.point.y > 6f || hit.point.y < -2f) return false;
        p = hit.point;
        return true;
    }

    static Material Lit(string name, Color color, float smoothness)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    static Material Emissive(string name, Color color, float strength)
    {
        var m = Lit(name, color, .1f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * strength);
        return m;
    }

    static void AddLight(Transform parent, Vector3 pos, Color color, float intensity, float range, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static void BuildLantern(Transform parent, Vector3 foot, Material glass, Material flame, float lightIntensity, float range, System.Random rng)
    {
        var root = new GameObject("Reference path lantern");
        root.transform.SetParent(parent, false);
        root.transform.position = foot;

        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "Lantern post";
        Object.DestroyImmediate(post.GetComponent<Collider>());
        post.transform.SetParent(root.transform, false);
        post.transform.localPosition = new Vector3(0, .55f, 0);
        post.transform.localScale = new Vector3(.09f, .55f, .09f);
        post.GetComponent<Renderer>().sharedMaterial = Lit("Reference lantern iron", new Color(.05f, .05f, .06f), .3f);

        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Lantern housing";
        Object.DestroyImmediate(cap.GetComponent<Collider>());
        cap.transform.SetParent(root.transform, false);
        cap.transform.localPosition = new Vector3(0, 1.22f, 0);
        cap.transform.localScale = new Vector3(.26f, .3f, .26f);
        cap.GetComponent<Renderer>().sharedMaterial = glass;

        var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        glow.name = "Lantern flame";
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0, 1.22f, 0);
        glow.transform.localScale = Vector3.one * .18f;
        glow.GetComponent<Renderer>().sharedMaterial = flame;
        glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var l = new GameObject("Lantern light").AddComponent<Light>();
        l.transform.SetParent(root.transform, false);
        l.transform.localPosition = new Vector3(0, 1.3f, 0);
        l.type = LightType.Point;
        l.color = new Color(1f, .6f, .26f);
        l.intensity = lightIntensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static Mesh BuildFlowerClump()
    {
        // Small low-poly sphere merged at several heights to read as a flower clump.
        var sphere = BuildSphereMesh(5, 3, .018f);
        var verts = new List<Vector3>();
        var tris = new List<int>();
        var offsets = new[]
        {
            new Vector3(0, .07f, 0), new Vector3(.022f, .12f, .01f), new Vector3(-.02f, .16f, -.008f),
            new Vector3(.008f, .20f, .014f), new Vector3(-.008f, .24f, .003f), new Vector3(.005f, .27f, -.005f)
        };
        foreach (var o in offsets)
        {
            int baseIndex = verts.Count;
            foreach (var v in sphere.vertices) verts.Add(v + o);
            foreach (var t in sphere.triangles) tris.Add(t + baseIndex);
        }
        var m = new Mesh { name = "Reference flower clump" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh BuildSphereMesh(int seg, int rings, float r)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int y = 0; y <= rings; y++)
        {
            float v = (float)y / rings;
            float phi = v * Mathf.PI;
            for (int x = 0; x <= seg; x++)
            {
                float u = (float)x / seg;
                float theta = u * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)) * r);
            }
        }
        for (int y = 0; y < rings; y++)
            for (int x = 0; x < seg; x++)
            {
                int a = y * (seg + 1) + x;
                int b = a + seg + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        return m;
    }

    static Mesh CombineFlowers(Mesh source, List<Vector3> positions)
    {
        var verts = new List<Vector3>(source.vertexCount * positions.Count);
        var tris = new List<int>(source.triangles.Length * positions.Count);
        foreach (var p in positions)
        {
            int baseIndex = verts.Count;
            foreach (var v in source.vertices) verts.Add(v + p);
            foreach (var t in source.triangles) tris.Add(t + baseIndex);
        }
        var m = new Mesh { name = "Reference flower field" };
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static GameObject BuildChapelWindow(Material glow)
    {
        var go = new GameObject("Reference chapel window");
        go.transform.position = new Vector3(33.5f, 4.3f, -3.15f);
        go.transform.rotation = Quaternion.Euler(0, 180, 0);
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = glow;
        mr.shadowCastingMode = ShadowCastingMode.Off;

        float w = 1.9f, h = 2.6f, peak = 1.2f;
        var verts = new[]
        {
            new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0),
            new Vector3(0, h + peak, 0)
        };
        var tris = new[] { 0, 2, 1, 0, 3, 2, 3, 4, 2 };
        var mesh = new Mesh { name = "Reference pointed window" };
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mf.sharedMesh = mesh;
        return go;
    }

    static GameObject BuildWaterfall(Material mat)
    {
        var go = new GameObject("Reference waterfall");
        go.transform.position = new Vector3(22f, -2.2f, -22.5f);
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;

        float w = 4.6f, h = 9f;
        var verts = new[]
        {
            new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0)
        };
        var mesh = new Mesh { name = "Reference waterfall plane" };
        mesh.vertices = verts;
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mf.sharedMesh = mesh;
        return go;
    }

    static GameObject BuildAngel(Material stone)
    {
        var root = new GameObject("Reference fountain angel");
        root.transform.position = new Vector3(0, 3.05f, 0);

        void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var p = GameObject.CreatePrimitive(type);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(root.transform, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = rot;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = stone;
        }

        Part(PrimitiveType.Capsule, "Angel robe", new Vector3(0, .75f, 0), new Vector3(.55f, .8f, .55f), Quaternion.identity);
        Part(PrimitiveType.Sphere, "Angel head", new Vector3(0, 1.62f, 0), Vector3.one * .3f, Quaternion.identity);
        Part(PrimitiveType.Cube, "Angel left wing", new Vector3(-.62f, 1.35f, -.12f), new Vector3(.95f, .1f, .42f), Quaternion.Euler(0, 0, 38));
        Part(PrimitiveType.Cube, "Angel right wing", new Vector3(.62f, 1.35f, -.12f), new Vector3(.95f, .1f, .42f), Quaternion.Euler(0, 0, -38));
        Part(PrimitiveType.Capsule, "Angel left arm", new Vector3(-.34f, 1.05f, .08f), new Vector3(.12f, .38f, .12f), Quaternion.Euler(0, 0, 28));
        Part(PrimitiveType.Capsule, "Angel right arm", new Vector3(.34f, 1.05f, .08f), new Vector3(.12f, .38f, .12f), Quaternion.Euler(0, 0, -28));
        return root;
    }

    static void CaptureFlowerCloseups(string dir)
    {
        var camera = GameObject.Find("CameraRig").GetComponent<Camera>();
        var follow = camera.GetComponent<DemoCamera>();
        if (follow) follow.enabled = false;
        camera.orthographic = false;
        camera.fieldOfView = 34;
        string[] wanted = { "Geranium", "Pink_flower_A", "Pink_flower_patch", "Lake_grass_A" };
        int idx = 0;
        foreach (var name in wanted)
        {
            var r = Object.FindObjectsOfType<Renderer>()
                .Where(x => x.name == name)
                .OrderByDescending(x => x.transform.position.x > -12 && x.transform.position.x < 14 &&
                                       x.transform.position.z > -6 && x.transform.position.z < 16)
                .FirstOrDefault();
            if (!r) continue;
            var t = r.bounds.center;
            camera.transform.position = t + new Vector3(2.2f, 1.2f, -2.2f);
            camera.transform.LookAt(t);
            Physics.SyncTransforms();
            var rt = new RenderTexture(1000, 800, 24);
            var tex = new Texture2D(1000, 800, TextureFormat.RGB24, false);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1000, 800), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, "flowers-" + idx++ + "-" + name.Replace(' ', '_') + ".png"), tex.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }

    static void Render(string dir, string name)
    {
        var cam = GameObject.Find("CameraRig").GetComponent<Camera>();
        var follow = cam.GetComponent<DemoCamera>();
        if (follow) follow.enabled = false;
        cam.orthographic = false;
        cam.fieldOfView = 40f;
        cam.transform.position = new Vector3(3f, 52f, -54f);
        cam.transform.LookAt(new Vector3(0f, 2f, 12f));
        Physics.SyncTransforms();

        var rt = new RenderTexture(1536, 1024, 24);
        var tex = new Texture2D(1536, 1024, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 1536, 1024), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }
}
