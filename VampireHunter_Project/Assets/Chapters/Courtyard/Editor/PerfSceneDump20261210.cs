using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Read-only scene statistics dump used for the 2026-12-10 FPS investigation.
// Writes to Evidence/perf-20261210 and never modifies assets or the open scene.
public static class PerfSceneDump20261210
{
    const string OutRoot = "Evidence/perf-20261210";
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly StringBuilder Json = new StringBuilder();

    public static void DumpBoth()
    {
        DumpPrologue();
        DumpCourtyard();
    }

    public static void DumpPrologue() =>
        Dump("Assets/Demo/Scenes/Prologue_CastleVista.unity", "Prologue");

    public static void DumpCourtyard() =>
        Dump("Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity", "Courtyard");

    static void Dump(string scenePath, string label)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var roots = scene.GetRootGameObjects();
        var all = new List<GameObject>();
        foreach (var root in roots) Collect(root.transform, all);

        var sb = new StringBuilder();
        sb.AppendLine("SCENE STATS · " + label);
        sb.AppendLine("scene=" + scene.name + " path=" + scenePath);
        sb.AppendLine("unity=" + Application.unityVersion + " platform=" + Application.platform);
        sb.AppendLine("qualityLevel=" + QualitySettings.GetQualityLevel() + " (" + QualitySettings.names[QualitySettings.GetQualityLevel()] + ")" +
                      " pixelLightCount=" + QualitySettings.pixelLightCount + " shadows=" + QualitySettings.shadows +
                      " shadowDistance=" + QualitySettings.shadowDistance + " antiAliasing=" + QualitySettings.antiAliasing +
                      " vSync=" + QualitySettings.vSyncCount);
        sb.AppendLine("roots=" + roots.Length + " gameObjects=" + all.Count + " active=" + all.Count(go => go.activeInHierarchy));
        sb.AppendLine();

        DumpRenderers(sb, all);
        DumpLights(sb, all);
        DumpCamerasAndVolumes(sb, all);
        DumpEffects(sb, all);
        DumpStaticAndOcclusion(sb, all);
        DumpPipeline(sb);
        DumpKeyComponents(sb, roots);
        DumpAnchors(scene);

        Directory.CreateDirectory(OutRoot);
        File.WriteAllText(Path.Combine(OutRoot, label + "-scene-stats.txt"), sb.ToString());
        File.WriteAllText(Path.Combine(OutRoot, label + "-anchors.json"), Json.ToString());
        Json.Clear();
        Debug.Log("PERF SCENE DUMP WRITTEN " + label);
    }

    static void Collect(Transform t, List<GameObject> list)
    {
        list.Add(t.gameObject);
        foreach (Transform child in t) Collect(child, list);
    }

    static void DumpRenderers(StringBuilder sb, List<GameObject> all)
    {
        var renderers = all.SelectMany(go => go.GetComponents<Renderer>()).Where(r => r).ToList();
        int mesh = 0, skinned = 0, particle = 0, trail = 0, other = 0, enabled = 0, shadowCast = 0, shadowOff = 0;
        long triangles = 0;
        var byMesh = new Dictionary<Mesh, int>();
        var byMaterial = new Dictionary<Material, int>();
        var byShader = new Dictionary<string, int>();
        var materialSet = new HashSet<Material>();
        var shaderSet = new HashSet<string>();
        int transparentMaterials = 0;
        var topRenderers = new List<(string name, long tris, int instances)>();
        var materialTris = new Dictionary<Material, long>();

        foreach (var r in renderers)
        {
            if (r.enabled && r.gameObject.activeInHierarchy) enabled++;
            if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCast++; else shadowOff++;
            if (r is MeshRenderer) mesh++;
            else if (r is SkinnedMeshRenderer) skinned++;
            else if (r is ParticleSystemRenderer) particle++;
            else if (r is TrailRenderer) trail++;
            else other++;

            var filters = r.GetComponents<MeshFilter>();
            Mesh shared = null;
            if (r is SkinnedMeshRenderer smr) shared = smr.sharedMesh;
            else if (filters.Length > 0) shared = filters[0].sharedMesh;

            long tris = 0;
            if (shared)
            {
                int subs = shared.subMeshCount;
                for (int i = 0; i < subs; i++)
                {
                    try { tris += (long)(shared.GetIndexCount(i) / 3u); }
                    catch { tris += shared.triangles.Length / 3; break; }
                }
                byMesh.TryGetValue(shared, out int count);
                byMesh[shared] = count + 1;
                if (r.enabled && r.gameObject.activeInHierarchy) triangles += tris;
            }

            foreach (var m in r.sharedMaterials)
            {
                if (!m) continue;
                materialSet.Add(m);
                byMaterial.TryGetValue(m, out int mcount);
                byMaterial[m] = mcount + 1;
                materialTris.TryGetValue(m, out long mtris);
                materialTris[m] = mtris + tris;
                string shaderName = m.shader ? m.shader.name : "(null)";
                shaderSet.Add(shaderName);
                byShader.TryGetValue(shaderName, out int scount);
                byShader[shaderName] = scount + 1;
                if (IsTransparent(m)) transparentMaterials++;
            }

            topRenderers.Add((r.name, tris, 1));
        }

        var grouped = renderers
            .Where(r => r)
            .GroupBy(r => r.sharedMaterials.Length > 0 && r.sharedMaterials[0] ? r.sharedMaterials[0].name : r.name)
            .Select(g => new { name = g.Key, count = g.Count(), tris = g.Sum(r =>
            {
                var mf = r.GetComponent<MeshFilter>();
                var ms = r is SkinnedMeshRenderer sk ? sk.sharedMesh : mf ? mf.sharedMesh : null;
                if (!ms) return 0L;
                long sum = 0;
                for (int i = 0; i < ms.subMeshCount; i++)
                {
                    try { sum += ms.GetIndexCount(i) / 3u; } catch { return 0; }
                }
                return sum;
            }) })
            .OrderByDescending(g => g.tris)
            .Take(15)
            .ToList();

        sb.AppendLine("RENDERERS total=" + renderers.Count + " enabledActive=" + enabled +
                      " mesh=" + mesh + " skinned=" + skinned + " particle=" + particle + " trail=" + trail + " other=" + other);
        sb.AppendLine("  shadowCastingOn=" + shadowCast + " shadowCastingOff=" + shadowOff);
        sb.AppendLine("  uniqueMeshes=" + byMesh.Count + " enabledActiveTriangles=" + triangles);
        sb.AppendLine("  uniqueMaterials=" + materialSet.Count + " materialAssignments=" + byMaterial.Values.Sum() +
                      " transparentAssignments=" + transparentMaterials);
        sb.AppendLine("  shaders=" + shaderSet.Count);
        foreach (var kv in byShader.OrderByDescending(k => k.Value).Take(15))
            sb.AppendLine("    shader " + kv.Key + " x" + kv.Value);
        sb.AppendLine("  top mesh instances (by material name):");
        foreach (var g in grouped)
            sb.AppendLine("    " + g.name + " count=" + g.count + " tris=" + g.tris);
        var heavy = byMesh.OrderByDescending(k => k.Value).Take(12).ToList();
        sb.AppendLine("  most instanced meshes:");
        foreach (var kv in heavy)
        {
            long tris = 0;
            for (int i = 0; i < kv.Key.subMeshCount; i++) { try { tris += kv.Key.GetIndexCount(i) / 3u; } catch { break; } }
            sb.AppendLine("    " + kv.Key.name + " instances=" + kv.Value + " trisEach=" + tris +
                          " totalTris=" + (tris * kv.Value) + " readable=" + kv.Key.isReadable);
        }
        var bigMeshes = byMesh.Keys.OrderByDescending(m =>
        {
            long t = 0; for (int i = 0; i < m.subMeshCount; i++) { try { t += m.GetIndexCount(i) / 3u; } catch { break; } } return t;
        }).Take(10);
        sb.AppendLine("  heaviest unique meshes:");
        foreach (var m in bigMeshes)
        {
            long t = 0; for (int i = 0; i < m.subMeshCount; i++) { try { t += m.GetIndexCount(i) / 3u; } catch { break; } }
            byMesh.TryGetValue(m, out int inst);
            sb.AppendLine("    " + m.name + " tris=" + t + " instances=" + inst + " readable=" + m.isReadable);
        }
        sb.AppendLine();
    }

    static bool IsTransparent(Material m)
    {
        if (!m) return false;
        if (m.renderQueue >= (int)RenderQueue.Transparent) return true;
        if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f) return true;
        string n = m.shader ? m.shader.name.ToLowerInvariant() : "";
        return n.Contains("transparent") || n.Contains("fade") || n.Contains("particle");
    }

    static void DumpLights(StringBuilder sb, List<GameObject> all)
    {
        var lights = all.SelectMany(go => go.GetComponents<Light>()).Where(l => l).ToList();
        var enabled = lights.Where(l => l.enabled && l.gameObject.activeInHierarchy && l.intensity > 0).ToList();
        int shadows = enabled.Count(l => l.shadows != LightShadows.None);
        sb.AppendLine("LIGHTS total=" + lights.Count + " enabledActive=" + enabled.Count + " withRealtimeShadows=" + shadows);
        foreach (var group in lights.GroupBy(l => l.type + "/" + l.shadows))
            sb.AppendLine("  " + group.Key + " x" + group.Count());
        foreach (var l in lights.OrderByDescending(l => l.intensity * Mathf.Max(1f, l.range)).Take(40))
        {
            var p = l.transform.position;
            sb.AppendLine("  LIGHT " + PathOf(l.transform) + " @" + F(p) +
                          " type=" + l.type + " shadows=" + l.shadows + " intensity=" + l.intensity.ToString("F2", Inv) +
                          " range=" + l.range.ToString("F1", Inv) + " spot=" + l.spotAngle.ToString("F0", Inv) +
                          " cookie=" + (l.cookie ? l.cookie.name : "-") +
                          " enabled=" + (l.enabled && l.gameObject.activeInHierarchy));
        }
        sb.AppendLine();
    }

    static void DumpCamerasAndVolumes(StringBuilder sb, List<GameObject> all)
    {
        var cameras = all.SelectMany(go => go.GetComponents<Camera>()).Where(c => c).ToList();
        sb.AppendLine("CAMERAS total=" + cameras.Count);
        foreach (var c in cameras)
            sb.AppendLine("  CAMERA " + PathOf(c.transform) + " @" + F(c.transform.position) + " depth=" + c.depth +
                          " fov=" + c.fieldOfView.ToString("F1", Inv) + " far=" + c.farClipPlane.ToString("F1", Inv) +
                          " hdr=" + c.allowHDR + " msaa=" + c.allowMSAA + " post=" + c.GetUniversalAdditionalCameraData().renderPostProcessing +
                          " shadows=" + c.GetUniversalAdditionalCameraData().renderShadows + " enabled=" + c.enabled);
        var volumes = all.SelectMany(go => go.GetComponents<Volume>()).Where(v => v).ToList();
        sb.AppendLine("VOLUMES total=" + volumes.Count);
        foreach (var v in volumes)
        {
            sb.AppendLine("  VOLUME " + PathOf(v.transform) + " @" + F(v.transform.position) + " priority=" + v.priority +
                          " weight=" + v.weight + " global=" + v.isGlobal + " profile=" + (v.sharedProfile ? v.sharedProfile.name : "-"));
            if (v.sharedProfile)
                foreach (var c in v.sharedProfile.components.Where(c => c))
                    sb.AppendLine("    component " + c.GetType().Name + " active=" + c.active);
        }
        sb.AppendLine();
    }

    static void DumpEffects(StringBuilder sb, List<GameObject> all)
    {
        var particles = all.SelectMany(go => go.GetComponents<ParticleSystem>()).Where(p => p).ToList();
        long maxParticles = 0; int playing = 0;
        foreach (var p in particles)
        {
            maxParticles += p.main.maxParticles;
            if (p.isPlaying) playing++;
        }
        sb.AppendLine("PARTICLES total=" + particles.Count + " playing=" + playing + " sumMaxParticles=" + maxParticles);
        foreach (var p in particles.OrderByDescending(p => p.main.maxParticles).Take(12))
            sb.AppendLine("  PARTICLE " + PathOf(p.transform) + " @" + F(p.transform.position) +
                          " max=" + p.main.maxParticles + " playing=" + p.isPlaying +
                          " renderMode=" + p.GetComponent<ParticleSystemRenderer>().renderMode);
        var terrains = all.SelectMany(go => go.GetComponents<Terrain>()).Where(t => t).ToList();
        sb.AppendLine("TERRAINS total=" + terrains.Count);
        foreach (var t in terrains)
        {
            var d = t.terrainData;
            sb.AppendLine("  TERRAIN " + PathOf(t.transform) + " size=" + (d ? d.size.ToString() : "-") +
                          " heightmap=" + (d ? d.heightmapResolution : 0) + " detail=" + (d ? d.detailResolution : 0) +
                          " trees=" + (d ? d.treeInstanceCount : 0) + " drawTrees=" + t.drawTreesAndFoliage);
        }
        var lodGroups = all.SelectMany(go => go.GetComponents<LODGroup>()).Where(l => l).ToList();
        int lodLevels = 0;
        foreach (var l in lodGroups) lodLevels += l.GetLODs().Length;
        sb.AppendLine("LODGROUPS total=" + lodGroups.Count + " levels=" + lodLevels);
        sb.AppendLine();
    }

    static void DumpStaticAndOcclusion(StringBuilder sb, List<GameObject> all)
    {
        int batching = 0, occluder = 0, occludee = 0, contributeGi = 0, navigation = 0, reflection = 0, anyStatic = 0;
        foreach (var go in all)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            if (flags == 0) continue;
            anyStatic++;
            if ((flags & StaticEditorFlags.BatchingStatic) != 0) batching++;
            if ((flags & StaticEditorFlags.OccluderStatic) != 0) occluder++;
            if ((flags & StaticEditorFlags.OccludeeStatic) != 0) occludee++;
            if ((flags & StaticEditorFlags.ContributeGI) != 0) contributeGi++;
            if ((flags & StaticEditorFlags.NavigationStatic) != 0) navigation++;
            if ((flags & StaticEditorFlags.ReflectionProbeStatic) != 0) reflection++;
        }
        int umbra = 0;
        try { umbra = StaticOcclusionCulling.umbraDataSize; } catch { }
        sb.AppendLine("STATIC objects=" + anyStatic + " batching=" + batching + " occluder=" + occluder + " occludee=" + occludee +
                      " contributeGI=" + contributeGi + " navigation=" + navigation + " reflectionProbe=" + reflection);
        sb.AppendLine("OCCLUSION umbraDataSize=" + umbra);
        var probes = all.SelectMany(go => go.GetComponents<ReflectionProbe>()).Where(p => p).ToList();
        sb.AppendLine("REFLECTION_PROBES total=" + probes.Count + " realtime=" + probes.Count(p => p.mode == UnityEngine.Rendering.ReflectionProbeMode.Realtime));
        var audio = all.SelectMany(go => go.GetComponents<AudioSource>()).Where(a => a).ToList();
        sb.AppendLine("AUDIO_SOURCES total=" + audio.Count + " playing=" + audio.Count(a => a.isPlaying));
        var animators = all.SelectMany(go => go.GetComponents<Animator>()).Where(a => a).ToList();
        sb.AppendLine("ANIMATORS total=" + animators.Count);
        sb.AppendLine();
    }

    static void DumpPipeline(StringBuilder sb)
    {
        var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        sb.AppendLine("PIPELINE " + (asset ? asset.name : "(built-in)"));
        if (asset)
        {
            sb.AppendLine("  renderScale=" + asset.renderScale + " msaa=" + asset.msaaSampleCount + " hdr=" + asset.supportsHDR +
                          " mainLightShadowmap=" + asset.mainLightShadowmapResolution + " additionalLightShadowmap=" + asset.additionalLightsShadowmapResolution +
                          " shadowDistance=" + asset.shadowDistance + " cascadeCount=" + asset.shadowCascadeCount +
                          " softShadows=" + asset.supportsSoftShadows + " additionalLightsPerObject=" + asset.maxAdditionalLightsCount +
                          " srpBatcher=" + asset.useSRPBatcher + " dynamicBatching=" + asset.supportsDynamicBatching +
                          " opaqueTexture=" + asset.supportsCameraOpaqueTexture + " depthTexture=" + asset.supportsCameraDepthTexture);
            try
            {
                var so = new SerializedObject(asset);
                var list = so.FindProperty("m_RendererDataList");
                if (list != null)
                {
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        var data = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                        sb.AppendLine("  renderer[" + i + "]=" + (data ? data.name : "null"));
                        if (!data) continue;
                        var dataSo = new SerializedObject(data);
                        var features = dataSo.FindProperty("m_RendererFeatures");
                        var map = dataSo.FindProperty("m_RendererFeatureMap");
                        if (features != null)
                            for (int j = 0; j < features.arraySize; j++)
                            {
                                var f = features.GetArrayElementAtIndex(j).objectReferenceValue as ScriptableRendererFeature;
                                var active = "?";
                                if (f)
                                {
                                    var fso = new SerializedObject(f);
                                    var a = fso.FindProperty("m_Active");
                                    active = a != null ? a.boolValue.ToString() : "?";
                                }
                                sb.AppendLine("    feature " + (f ? f.name + " (" + f.GetType().Name + ")" : "null") + " active=" + active);
                            }
                    }
                }
            }
            catch (Exception e) { sb.AppendLine("  renderer-feature dump failed: " + e.Message); }
        }
        sb.AppendLine();
    }

    static void DumpKeyComponents(StringBuilder sb, GameObject[] roots)
    {
        sb.AppendLine("KEY COMPONENTS");
        foreach (var flow in roots.SelectMany(r => r.GetComponentsInChildren<DemoPrologueFlow>(true)))
            DumpSerialized(sb, "DemoPrologueFlow", flow);
        foreach (var chapter in roots.SelectMany(r => r.GetComponentsInChildren<CourtyardChapter>(true)))
            DumpSerialized(sb, "CourtyardChapter", chapter);
        foreach (var link in roots.SelectMany(r => r.GetComponentsInChildren<CourtyardRegionLink>(true)))
            DumpSerialized(sb, "CourtyardRegionLink", link);
        foreach (var interaction in roots.SelectMany(r => r.GetComponentsInChildren<CourtyardInteraction>(true)))
            DumpSerialized(sb, "CourtyardInteraction", interaction);
        foreach (var fade in roots.SelectMany(r => r.GetComponentsInChildren<SettlementVegetationFade>(true)))
            DumpSerialized(sb, "SettlementVegetationFade", fade);
        foreach (var fade in roots.SelectMany(r => r.GetComponentsInChildren<ForestCameraFade>(true)))
            DumpSerialized(sb, "ForestCameraFade", fade);
        foreach (var vis in roots.SelectMany(r => r.GetComponentsInChildren<OrbitUnderstoryVisibility>(true)))
            DumpSerialized(sb, "OrbitUnderstoryVisibility", vis);
        foreach (var vis in roots.SelectMany(r => r.GetComponentsInChildren<CourtyardCloisterVisibility>(true)))
            DumpSerialized(sb, "CourtyardCloisterVisibility", vis);
        foreach (var fog in roots.SelectMany(r => r.GetComponentsInChildren<SettlementFogManager>(true)))
            DumpSerialized(sb, "SettlementFogManager", fog);
        foreach (var hud in roots.SelectMany(r => r.GetComponentsInChildren<DemoMovement>(true)).Take(4))
            DumpSerialized(sb, "DemoMovement", hud);
        sb.AppendLine();
    }

    static void DumpSerialized(StringBuilder sb, string label, Component c)
    {
        if (!c) return;
        sb.AppendLine("  " + label + " on " + PathOf(c.transform) + " @" + F(c.transform.position));
        var so = new SerializedObject(c);
        var it = so.GetIterator();
        int guard = 0;
        while (it.NextVisible(true) && guard++ < 120)
        {
            if (it.name == "m_Script" || it.name == "m_ObjectHideFlags" || it.name == "m_GameObject") continue;
            string value;
            switch (it.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    var o = it.objectReferenceValue;
                    value = o ? o.name + (o is Component comp ? " @" + F(comp.transform.position) : "") : "null";
                    break;
                case SerializedPropertyType.Vector3:
                    value = F(it.vector3Value); break;
                case SerializedPropertyType.ArraySize:
                    value = it.intValue.ToString(Inv); break;
                default:
                    value = it.propertyType == SerializedPropertyType.String ? it.stringValue : it.ToString();
                    break;
            }
            sb.AppendLine("    " + it.name + "=" + value);
        }
    }

    static void DumpAnchors(Scene scene)
    {
        Json.Clear();
        Json.Append("{");
        J("scene", scene.name, true);
        var player = UnityEngine.Object.FindObjectOfType<DemoMovement>();
        if (player) J("player", player.transform.name + "@" + F(player.transform.position), false);
        var flow = UnityEngine.Object.FindObjectOfType<DemoPrologueFlow>();
        if (flow)
        {
            J("flow", flow.transform.name, false);
            JRef("flow.enemy", flow, "enemy");
            JRef("flow.mentorClue", flow, "mentorClue");
            JRef("flow.checkpoint", flow, "checkpoint");
            JRef("flow.castleRevealArrival", flow, "castleRevealArrival");
        }
        var link = UnityEngine.Object.FindObjectOfType<CourtyardRegionLink>();
        if (link) JRef("overlookExit", link, "overlookExit");
        var chapter = UnityEngine.Object.FindObjectOfType<CourtyardChapter>();
        if (chapter)
        {
            J("chapter", chapter.transform.name, false);
            JRef("chapter.spawn", chapter, "spawn");
            JRef("chapter.thrall", chapter, "thrall");
            JRef("chapter.beast", chapter, "beast");
        }
        var interactions = UnityEngine.Object.FindObjectsOfType<CourtyardInteraction>(true);
        Json.Append(",\"interactions\":[");
        for (int i = 0; i < interactions.Length; i++)
        {
            var it = interactions[i];
            if (i > 0) Json.Append(",");
            Json.Append("{\"kind\":\"" + Escape(it.kind.ToString()) + "\",\"name\":\"" + Escape(it.name) +
                        "\",\"pos\":\"" + F(it.transform.position) + "\",\"range\":" + it.range.ToString("F2", Inv) + "}");
        }
        Json.Append("]");
        var bridge = GameObject.Find("Bridge bend wayfinding anchor");
        J("bridgeWayfinding", bridge ? F(bridge.transform.position) : "null", false);
        var facade = UnityEngine.Object.FindObjectOfType<CourtyardLibraryFacade>();
        J("libraryFacade", facade ? facade.name + "@" + F(facade.transform.position) : "null", false);
        Json.Append("}");
    }

    static void J(string key, string value, bool first)
    {
        if (!first) Json.Append(",");
        Json.Append("\"" + key + "\":\"" + Escape(value) + "\"");
    }

    static void JRef(string key, Component owner, string field)
    {
        var so = new SerializedObject(owner);
        var p = so.FindProperty(field);
        var o = p != null ? p.objectReferenceValue : null;
        J(key, o ? o.name + "@" + F(o is Component c ? c.transform.position : Vector3.zero) : "null", false);
    }

    static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    static string F(Vector3 v) => v.x.ToString("F2", Inv) + "," + v.y.ToString("F2", Inv) + "," + v.z.ToString("F2", Inv);
    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (var x = t; x && parts.Count < 4; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }
}
