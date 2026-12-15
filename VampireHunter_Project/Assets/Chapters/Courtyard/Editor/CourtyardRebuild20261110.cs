using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Rebuilds the courtyard against the 2026-11-10 reference: an open fountain plaza, a raised
// western loggia over the camp, a four-metre tomb terrace with an arcaded retaining face and a
// two-flight staircase, a chapel on its own plinth facing the plaza, and a bridge over the gorge.
// Lighting and water remain provisional.
public static class CourtyardRebuild20261110
{
    const string R = "Assets/Chapters/Courtyard/";
    const string A = R + "RedesignV1/";
    const string N = R + "ThirdParty/CourtyardRuins20261110/";
    const string NA = R + "ThirdParty/NewAssets20261111/";
    const string IVY = R + "ThirdParty/Ivy20261111/";
    const string LowerAssets = R + "ThirdParty/LowerCourtyard20261113/";
    const string SW = R + "ThirdParty/Stonework20261111/";
    const string ScenePath = R + "Scenes/Courtyard_Presentation.unity";
    const string Evidence = "Evidence/courtyard-full-rebuild-20261110/";

    static Transform env, decor, collision;
    static System.Random rng;
    static Material stone, dark, paving, soil, wood, cloth, water, iron, silver, blood, rock, banner, bannerMat, glowMat, wallStone, wallA, wallB, wallC;
    static readonly Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
    static int groundLayer;

    static float Rand(float a, float b) { return a + (b - a) * (float)rng.NextDouble(); }
    static Vector3 V(float x, float z, float y = 0) { return new Vector3(x, y, z); }
    static Transform Group(string name, Transform parent) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
    static void Save(UnityEngine.Object obj, string name)
    {
        if (obj == null) { Debug.LogError("Save called with null object: " + name); return; }
        string p = A + name;
        if (AssetDatabase.LoadMainAssetAtPath(p)) AssetDatabase.DeleteAsset(p);
        AssetDatabase.CreateAsset(obj, p);
    }
    static Material Mat(string name, Color color, Material source = null)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(A + name + ".mat");
        bool create = !m;
        if (!m) m = source ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        else if (source) m.CopyPropertiesFromMaterial(source);
        m.name = name; m.color = color; m.enableInstancing = true;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .22f);
        if (create) Save(m, name + ".mat"); else EditorUtility.SetDirty(m);
        return m;
    }
    static GameObject Shape(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
        PrimitiveType type = PrimitiveType.Cube, bool solid = false)
    {
        var o = GameObject.CreatePrimitive(type);
        o.name = name;
        o.transform.SetParent(parent);
        o.transform.position = pos;
        o.transform.localScale = scale;
        o.GetComponent<Renderer>().sharedMaterial = mat;
        if (!solid) UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());
        o.isStatic = true;
        return o;
    }
    static void Block(string name, Vector3 pos, Vector3 size)
    {
        var t = Group(name, collision);
        t.position = pos;
        t.gameObject.layer = groundLayer;
        var c = t.gameObject.AddComponent<BoxCollider>();
        c.size = size;
    }
    static Bounds Bounds(GameObject obj)
    {
        var rs = obj.GetComponentsInChildren<Renderer>(true);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
    static Material Convert(Material src)
    {
        if (!src) return stone;
        if (converted.ContainsKey(src)) return converted[src];
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.name = "Reuse_" + src.name;
        Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
        if (!tex && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
        if (!tex && src.HasProperty("_BaseColorMap")) tex = src.GetTexture("_BaseColorMap");
        m.SetTexture("_BaseMap", tex);
        Color color = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
        m.color = color;
        if (src.name.ToLower().Contains("leaf") || src.name.ToLower().Contains("grass") ||
            src.name.ToLower().Contains("fern") || src.name.ToLower().Contains("bush"))
            m.color = new Color(.36f, .45f, .3f, 1);
        if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap"))
        {
            m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
            m.EnableKeyword("_NORMALMAP");
        }
        bool alpha = src.IsKeywordEnabled("_ALPHATEST_ON") || src.renderQueue >= 2450 || src.name.ToLower().Contains("foliage");
        if (alpha)
        {
            m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .38f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450;
        }
        m.SetFloat("_Cull", 0); m.SetFloat("_Smoothness", .12f); m.enableInstancing = true;
        Save(m, "Reuse_" + converted.Count + ".mat");
        converted[src] = m;
        return m;
    }
    static GameObject Reuse(string path, Transform parent, Vector3 pos, float maxSize, float yaw = 0)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!source) throw new Exception("Missing " + path);
        var o = UnityEngine.Object.Instantiate(source);
        o.name = source.name;
        o.transform.SetParent(parent);
        o.transform.position = Vector3.zero;
        o.transform.rotation = Quaternion.identity;
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var c in o.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var c in o.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
        foreach (var r in o.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = r.sharedMaterials.Select(Convert).ToArray();
            r.shadowCastingMode = maxSize >= 2.2f ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        var b = Bounds(o);
        o.transform.localScale *= maxSize / Mathf.Max(b.size.x, b.size.y, b.size.z);
        b = Bounds(o);
        o.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        var pivot = Group(o.name + " placement", parent);
        o.transform.SetParent(pivot, true);
        pivot.position = pos;
        pivot.rotation = Quaternion.Euler(0, yaw, 0);
        o.isStatic = true;
        return pivot.gameObject;
    }

    static GameObject Architecture(string name, Vector3 pos, Vector3 size, float yaw = 0)
    {
        string dir = R + "ThirdParty/CourtyardAssets/" + name + "/";
        var parent = Group(name, env);
        parent.position = pos;
        parent.rotation = Quaternion.Euler(0, yaw, 0);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(dir + "Courtyard_URP.mat");
        var tint = Mat("Stone_" + name, new Color(.8f, .84f, .76f), mat);
        tint.SetFloat("_Smoothness", .16f);
        var lods = new List<LOD>();
        for (int i = 0; i < 2; i++)
        {
            string path = dir + "LOD" + i + ".fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!imp) throw new Exception("Optimized FBX not imported: " + path);
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false; imp.importLights = false; imp.SaveAndReimport();
            var child = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            child.transform.SetParent(parent, false);
            child.transform.localPosition = Vector3.zero;
            var rs = child.GetComponentsInChildren<Renderer>();
            foreach (var rr in rs) { rr.sharedMaterials = rr.sharedMaterials.Select(x => tint).ToArray(); rr.shadowCastingMode = ShadowCastingMode.On; }
            var rot = parent.rotation; parent.rotation = Quaternion.identity;
            var b = Bounds(child);
            child.transform.localScale = Vector3.Scale(child.transform.localScale, new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z));
            b = Bounds(child);
            child.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            parent.rotation = rot;
            lods.Add(new LOD(i == 0 ? .18f : .009f, rs));
            child.isStatic = true;
        }
        var group = parent.gameObject.AddComponent<LODGroup>();
        group.SetLODs(lods.ToArray());
        group.RecalculateBounds();
        return parent.gameObject;
    }

    static GameObject PrefabFit(string path, Vector3 pos, float width, float yaw = 0, float roll = 0)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!source) throw new Exception("Missing prefab " + path);
        var o = UnityEngine.Object.Instantiate(source);
        o.name = source.name;
        o.transform.SetParent(env);
        o.transform.position = Vector3.zero;
        o.transform.rotation = path.Contains("ruined-elden-ring-church") ? source.transform.rotation : Quaternion.Euler(0,0,roll);
        var b = Bounds(o);
        o.transform.localScale *= width / Mathf.Max(.001f, b.size.x);
        b = Bounds(o);
        o.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z);
        var pivot = Group(o.name + " placement", env);
        o.transform.SetParent(pivot, true);
        pivot.position = pos;
        pivot.rotation = Quaternion.Euler(0, yaw, 0);
        o.isStatic = true;
        return pivot.gameObject;
    }

    static GameObject Stonework(string prefab, Vector3 scale, float yaw)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SW + "prefabs/" + prefab + ".prefab");
        if (!source) throw new Exception("Missing stonework prefab " + prefab);
        var o = UnityEngine.Object.Instantiate(source);
        o.name = prefab;
        o.transform.SetParent(env);
        o.transform.position = Vector3.zero;
        // The stone-pillar FBX carries a 100x import scale and a -90 deg X rotation on its root, so
        // scale is multiplied and yaw is applied on top of the imported rotation; overwriting
        // either one shrank the pillar to a centimetre or laid it on its side.
        var importRotation = o.transform.rotation;
        o.transform.localScale = Vector3.Scale(o.transform.localScale, scale);
        o.transform.rotation = Quaternion.Euler(0, yaw, 0) * importRotation;
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        o.isStatic = true;
        return o;
    }

    // Grounds the piece by its own bounds so every stonework asset sits on pos.
    static GameObject StoneworkGround(string prefab, Vector3 pos, Vector3 scale, float yaw = 0)
    {
        var o = Stonework(prefab, scale, yaw);
        var b = Bounds(o);
        o.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        return o;
    }

    static void RailGuard(string name, Vector3 a, Vector3 b, float thickness)
    {
        var d = b - a;
        var t = Group(name, collision);
        t.position = (a + b) * .5f;
        t.rotation = Quaternion.Euler(0, -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg, 0);
        t.gameObject.AddComponent<BoxCollider>().size = new Vector3(d.magnitude + .06f, 1.3f, thickness);
    }

    static GameObject PackPiece(string pieceName, Vector3 pos, float targetHeight, float yaw)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(N + "ancient-ruins-pack/source/RuinsPack.fbx");
        var holder = UnityEngine.Object.Instantiate(source);
        holder.name = "kit";
        var found = holder.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == pieceName);
        if (found == null)
        {
            UnityEngine.Object.DestroyImmediate(holder);
            throw new Exception("Kit piece not found: " + pieceName);
        }
        var piece = found.gameObject;
        piece.transform.SetParent(null, true);
        UnityEngine.Object.DestroyImmediate(holder);
        piece.name = "Ruins kit " + pieceName;
        piece.transform.SetParent(env);
        foreach (var c in piece.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var r in piece.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = new[] { stone };
        var b = Bounds(piece);
        piece.transform.localScale *= targetHeight / Mathf.Max(.001f, b.size.y);
        b = Bounds(piece);
        piece.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        piece.transform.rotation = Quaternion.Euler(0, yaw, 0);
        piece.isStatic = true;
        return piece;
    }

    // ---------- ground ----------
    static float ForegroundEdge(float x)
    {
        if(x < -26f)return Mathf.Lerp(-31f,-28f,Mathf.Clamp01((x+50f)/24f));
        if(x < -10f)return Mathf.Lerp(-28f,-25f,(x+26f)/16f);
        if(x < 7f)return Mathf.Lerp(-25f,-14f,Mathf.SmoothStep(0,1,(x+10f)/17f));
        return -14f;
    }
    static float H(float x, float z)
    {
        float h = 0;
        h -= 12f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ForegroundEdge(x), ForegroundEdge(x)-.75f, z));
        float gx = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(14f, 18f, x)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(28f, 33f, x)));
        float gz = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-8.5f, -10.5f, z));
        h -= 14f * gx * gz;
        h += 4.2f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(29f, 40f, z));
        h += 3.6f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(37f, 46f, Mathf.Abs(x))) * (x<0 ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(-12f,-3f,z)) : 1f);
        h += (Mathf.PerlinNoise(x * .1f + 7.3f, z * .1f + 2.1f) - .5f) * .25f;
        return h;
    }

    static Collider Terrain(int layer)
    {
        const int nx = 104, nz = 108;
        var vs = new List<Vector3>();
        var ts = new List<int>();
        for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
                vs.Add(V(x - 56, z - 40, H(x - 56, z - 40) - .04f));
        for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x;
                ts.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 });
            }
        var ground = MeshObject("Playable rock shelf and southern gorge", env, vs, ts, soil, true);
        ground.layer = layer;
        var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
        var tops=new List<int>(); var slopes=new List<int>();
        for(int i=0;i<ts.Count;i+=3)
        {
            var normal=Vector3.Cross(vs[ts[i+1]]-vs[ts[i]],vs[ts[i+2]]-vs[ts[i]]).normalized;
            var target=Mathf.Abs(normal.y)<.75f?slopes:tops;
            target.AddRange(new[]{ts[i],ts[i+1],ts[i+2]});
        }
        mesh.subMeshCount=2;mesh.SetTriangles(tops,0);mesh.SetTriangles(slopes,1);
        ground.GetComponent<MeshRenderer>().sharedMaterials=new[]{soil,rock};
        mesh.colors = vs.Select(v =>
        {
            float g = .48f + .3f * Mathf.PerlinNoise(v.x * .2f + 41, v.z * .2f + 17);
            if (PlazaMask(v.x, v.z) > .1f) g = .86f;
            return new Color(g, 0f, 0f, 1);
        }).ToArray();
        EditorUtility.SetDirty(mesh);
        return ground.GetComponent<Collider>();
    }

    static float PlazaMask(float x, float z)
    {
        return 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12f, 13.5f, Mathf.Sqrt(x * x + z * z)));
    }

    static GameObject MeshObject(string name, Transform parent, List<Vector3> verts, List<int> tris, Material mat, bool solid = false)
    {
        var mesh = new Mesh();
        mesh.name = name;
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.SetUVs(0, verts.Select(v => new Vector2(v.x * .25f, v.z * .25f)).ToList());
        mesh.RecalculateNormals();
        Save(mesh, name + ".asset");
        var o = Group(name, parent).gameObject;
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        o.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (solid) o.AddComponent<MeshCollider>().sharedMesh = mesh;
        o.isStatic = true;
        return o;
    }

    // ---------- terraces ----------
    static void Platform(string name, float x0, float x1, float z0, float z1, float top, Material topMat, Material sideMat)
    {
        var c = new Vector3((x0 + x1) * .5f, (top - 1.4f) * .5f, (z0 + z1) * .5f);
        var body = Shape(name + " body", env, c, new Vector3(x1 - x0, top + 1.4f, z1 - z0), sideMat, PrimitiveType.Cube, true);
        body.layer = groundLayer;
        var cap = Shape(name + " paving", env, new Vector3(c.x, top, c.z), new Vector3(x1 - x0, .08f, z1 - z0), topMat);
        cap.layer = groundLayer;
    }

    static float UpperEdge(float x) { return 14f + 11f * Mathf.Sqrt(Mathf.Max(0f, 1f-x*x/(34f*34f))); }
    static void CurvedUpperStorey()
    {
        var vs = new List<Vector3>(); var ts = new List<int>();
        // Tessellated solid platform with a concave, circular front edge.
        for (int i=0;i<110;i++)
        {
            float a=-33f+i*.5f,b=a+.5f, za=UpperEdge(a),zb=UpperEdge(b);
            int k=vs.Count;
            vs.AddRange(new[]{new Vector3(a,7,za),new Vector3(a,7,54),new Vector3(b,7,54),new Vector3(b,7,zb)});
            ts.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            // Structural body extends into the ground; collision follows the arc exactly.
            var body=Shape("Curved second storey solid",env,new Vector3((a+b)/2,2.8f,(Mathf.Min(za,zb)+54)/2),new Vector3(.51f,8.4f,54-Mathf.Min(za,zb)),stone,PrimitiveType.Cube,true);
            body.GetComponent<Renderer>().enabled=false;body.layer=groundLayer;
        }
        var top=MeshObject("SECOND STOREY curved paving",env,vs,ts,paving,true);top.layer=groundLayer;
        // Ashlar face with varied block sizes, depths and material variants so the 2k wall texture
        // does not read as one repeating stamp. Solid collision is carried by the invisible bodies.
        var wallMats = new[] { wallStone, wallA, wallB, wallC };
        for (int row = 0; row < 12; row++)
        {
            float rowY = .28f + row * .56f;
            float x = -32.8f + (row % 2) * .55f;
            int col = 0;
            while (x < 22f)
            {
                float w = Rand(.82f, 1.38f);
                float h = Rand(.42f, .60f);
                float d = Rand(.55f, .88f);
                float cx = x + w * .5f;
                float z = UpperEdge(cx) + Rand(-.02f, .06f);
                bool ruinedTop = row >= 10 && Rand(0f, 1f) > .62f;
                if (!ruinedTop && Rand(0f, 1f) > .035f)
                {
                    float derivative = (UpperEdge(cx + .05f) - UpperEdge(cx - .05f)) / .1f;
                    float yaw = -Mathf.Atan(derivative) * Mathf.Rad2Deg;
                    var block = Shape("Arc retaining masonry", env,
                        new Vector3(cx, rowY + Rand(-.02f, .02f), z), new Vector3(w, h, d),
                        wallMats[Mathf.Abs(col * 7 + row * 3) % wallMats.Length]);
                    block.transform.rotation = Quaternion.Euler(0, yaw + Rand(-1.6f, 1.6f), 0);
                    if (Rand(0f, 1f) > .9f)
                    {
                        var face = Shape("Protruding facing stone", env,
                            new Vector3(cx, rowY, z - d * .5f - .04f), new Vector3(w * .7f, h * .75f, .18f),
                            wallMats[(col + 2) % wallMats.Length]);
                        face.transform.rotation = block.transform.rotation;
                    }
                }
                x += w + Rand(.015f, .07f);
                col++;
            }
        }
        foreach(float x in new[]{-29f,-22f,-17f,-10f,-5f,10f,16f,20f})
        {
            float z=UpperEdge(x)-.5f;
            var niche=Group("Curved terrace blind arcade",env);
            ArchRing(niche,Vector3.zero,2.05f,2.45f,-.35f,.35f,wallStone,18);
            niche.position=new Vector3(x,2.2f,z);
            niche.rotation=Quaternion.Euler(0,-Mathf.Atan((UpperEdge(x+.05f)-UpperEdge(x-.05f))/.1f)*Mathf.Rad2Deg,0);
            var av=new List<Vector3>{new Vector3(x,2.2f,z-.04f),new Vector3(x-2.05f,0,z-.04f),new Vector3(x+2.05f,0,z-.04f)};
            var at=new List<int>{0,2,1};
            av.Add(new Vector3(x-2.05f,2.2f,z-.04f));av.Add(new Vector3(x+2.05f,2.2f,z-.04f));
            at.AddRange(new[]{1,4,3,1,2,4});
            for(int j=0;j<=20;j++)av.Add(new Vector3(x+2.05f*Mathf.Cos(j*Mathf.PI/20),2.2f+2.05f*Mathf.Sin(j*Mathf.PI/20),z-.05f));
            for(int j=0;j<20;j++)at.AddRange(new[]{0,5+j,6+j});
            MeshObject("Blind arcade recessed arch silhouette",env,av,at,dark);
            foreach(float dx in new[]{-2.3f,2.3f})Shape("Arcade base pier",env,new Vector3(x+dx,1.1f,z),new Vector3(.65f,2.2f,.75f),wallStone);
        }
        // Bottle balustrade module (Stonework20261111) replaces the procedural balusters along the
        // terrace edge. The module is 2.21 m long with a post at each end, so runs read as one post
        // per bay; a matching guard keeps the player on the upper floor.
        Vector3? terraceRail = null;
        for(float x=-32f;x<22f;x+=2.19f)
        {
            if(x>-1.5f&&x<6.5f){terraceRail=null;continue;}
            float z=UpperEdge(x);
            float yaw=-Mathf.Atan((UpperEdge(x+.05f)-UpperEdge(x-.05f))/.1f)*Mathf.Rad2Deg;
            StoneworkGround("balustrade-arch-stone",new Vector3(x,7f,z),Vector3.one,yaw);
            var p=new Vector3(x,7f+.7f,z);
            if(terraceRail.HasValue) RailGuard("Terrace edge balustrade guard",terraceRail.Value,p,.4f);
            terraceRail=p;
        }
        foreach(float x in new[]{-28f,-19f,-8f,13f,19f})
            StoneUrn(new Vector3(x,8.02f,UpperEdge(x)),1.0f);
        foreach (float x in new[]{-25f,-10f,5f,17f})
            BannerEmblem(new Vector3(x, 4.0f, UpperEdge(x) - .35f), 0f, 1.3f, 2.7f);
        foreach (float x in new[] { -30f, -25f, -15f, -7.5f, 8f, 13f })
        {
            float z = UpperEdge(x) - .45f;
            float derivative = (UpperEdge(x + .05f) - UpperEdge(x - .05f)) / .1f;
            float yaw = -Mathf.Atan(derivative) * Mathf.Rad2Deg;
            var shaft = Shape("Curved wall buttress", env, new Vector3(x, 3.3f, z), new Vector3(.95f, 6.6f, .95f), wallB);
            shaft.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Shape("Buttress base", env, new Vector3(x, .25f, z), new Vector3(1.3f, .5f, 1.3f), wallB).transform.rotation = Quaternion.Euler(0, yaw, 0);
            Shape("Buttress capital", env, new Vector3(x, 6.55f, z), new Vector3(1.35f, .35f, 1.35f), wallB).transform.rotation = Quaternion.Euler(0, yaw, 0);
        }
        for (float x = -32f; x < 22f; x += 1.05f)
        {
            if (x > -.8f && x < 5.8f) continue;
            float z = UpperEdge(x);
            float derivative = (UpperEdge(x + .05f) - UpperEdge(x - .05f)) / .1f;
            float yaw = -Mathf.Atan(derivative) * Mathf.Rad2Deg;
            var c = Shape("Wall cornice", env, new Vector3(x, 6.78f, z), new Vector3(1.1f, .22f, 1.0f), wallA);
            c.transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (((int)((x + 50f) * 3f)) % 2 == 0)
                Shape("Wall dentil", env, new Vector3(x, 6.52f, z - .35f), new Vector3(.22f, .22f, .28f), wallA);
        }
        for (float x = -32f; x < 22f; x += 1.2f)
        {
            if (x > -.8f && x < 5.8f) continue;
            float z = UpperEdge(x);
            float derivative = (UpperEdge(x + .05f) - UpperEdge(x - .05f)) / .1f;
            var s = Shape("Wall string course", env, new Vector3(x, 3.62f, z - .12f), new Vector3(1.25f, .14f, .8f), wallA);
            s.transform.rotation = Quaternion.Euler(0, -Mathf.Atan(derivative) * Mathf.Rad2Deg, 0);
        }
        foreach (float x in new[] { -26f, -12f, 10f, 18f })
        {
            float z = UpperEdge(x) - .38f;
            Shape("Urn corbel", env, new Vector3(x, 5.25f, z), new Vector3(.5f, .3f, .55f), wallA);
            StoneUrn(new Vector3(x, 5.42f, z), .7f);
        }
        foreach (float x in new[] { -28f, -6f, 16f })
            Reuse("Assets/Chapters/Courtyard/ThirdParty/RockPacks20261111/prefabs/rock_moss_set_02_2k.prefab",
                decor, V(x, UpperEdge(x) - 1.1f), 4.0f, Rand(0, 360));
    }

    // Arcaded retaining face, matching the arches under the reference's upper terraces.
    static void ArcadeFace(string name, float x0, float x1, float z, float topY, Material bodyMat)
    {
        float springY0 = Mathf.Max(.7f, topY * .32f);
        float r0 = Mathf.Max(.4f, topY - springY0 - .6f);
        int bays = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / Mathf.Max(2.8f, r0 * 2.2f + 1.2f)));
        float w = (x1 - x0) / bays;
        float springY = springY0;
        float r = Mathf.Min(r0, w * .5f - .42f);
        for (int i = 0; i <= bays; i++)
        {
            float x = x0 + i * w;
            Shape(name + " pier", env, V(x, z, (springY + topY) * .5f), new Vector3(.7f, topY - springY + .4f, .8f), bodyMat, PrimitiveType.Cube, true);
        }
        for (int i = 0; i < bays; i++)
        {
            float cx = x0 + (i + .5f) * w;
            Shape(name + " spandrel", env, V(cx, z, (springY + r + topY) * .5f), new Vector3(w, topY - springY - r + .2f, .8f), bodyMat);
            var ring = Group(name + " arch " + i, env);
            ArchRing(ring, new Vector3(cx, springY, z), r - .35f, r, -.45f, .45f, bodyMat);
            Shape(name + " backing", env, V(cx, z + .35f, springY * .5f), new Vector3(w - .1f, springY, .2f), dark, PrimitiveType.Cube, true);
        }
    }

    static void ArchRing(Transform parent, Vector3 center, float rIn, float rOut, float zmin, float zmax, Material mat, int seg = 20)
    {
        var vs = new List<Vector3>();
        var ts = new List<int>();
        int per = 2 * (seg + 1);
        for (int zi = 0; zi < 2; zi++)
        {
            float z = zi == 0 ? zmin : zmax;
            for (int s = 0; s <= seg; s++)
            {
                float th = Mathf.PI * s / seg;
                vs.Add(new Vector3(center.x + Mathf.Cos(th) * rIn, center.y + Mathf.Sin(th) * rIn, center.z + z));
                vs.Add(new Vector3(center.x + Mathf.Cos(th) * rOut, center.y + Mathf.Sin(th) * rOut, center.z + z));
            }
        }
        int a = 0, b = per;
        for (int s = 0; s < seg; s++)
        {
            int i0 = a + s * 2, i1 = a + (s + 1) * 2, j0 = b + s * 2, j1 = b + (s + 1) * 2, o0 = i0 + 1, o1 = i1 + 1, p0 = j0 + 1, p1 = j1 + 1;
            ts.AddRange(new[] { i0, i1, j0, i1, j1, j0 });
            ts.AddRange(new[] { o0, p0, o1, o1, p0, p1 });
            ts.AddRange(new[] { i0, o0, i1, i1, o0, o1 });
            ts.AddRange(new[] { j0, j1, p0, j1, p1, p0 });
        }
        MeshObject("Arcade arch", parent, vs, ts, mat);
    }

    // The imported stone-stairs asset is a two-flight stair with a mid landing. Its walk surface
    // climbs 9.13 m over 18.9 m at 1:1 scale (top platform y 4.98, bottom step y -4.15 in model
    // space), so the scale below lands the upper flight exactly on the 7 m terrace.
    static void StoneworkStairs(float topY)
    {
        const float sx = .58f, sy = .767f, sz = .70f;
        float climb = 9.13f;
        float platformY = topY - .04f;
        // stone-stairs-fit is the same asset with both flights stretched along the stair axis so
        // each falls to about 40 degrees (see StoneworkStairsFit20261111). The raw asset's 45-49
        // degree flights are outside the navmesh agent's slope limit and left the terrace isolated.
        var o = Stonework("stone-stairs-fit", new Vector3(sx, sy, sz), 180f);
        // Local z is negated by the 180 turn, so local z -9.87 (top platform north edge) must land
        // 0.83 m onto the terrace, outside the tomb's 3.2 m forecourt.
        o.transform.position = new Vector3(2.5f, platformY - 4.98f * sy, 25.8f - 9.87f * sz);
        // The model's own origin is off-centre in x, so re-centre the whole piece on the plaza axis.
        o.transform.position += new Vector3(2.5f - Bounds(o).center.x, 0f, 0f);
        var stairMat = new Material(AssetDatabase.LoadAssetAtPath<Material>(SW + "materials/StoneStairs.mat"));
        stairMat.name = "Stone stairs weathered";
        stairMat.SetColor("_BaseColor", new Color(.74f, .72f, .66f));
        Save(stairMat, "StoneStairsWeathered.mat");
        foreach (var r in o.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stairMat;
        var b = Bounds(o);
        float pivotZ = 25.8f - 9.87f * sz;
        float midY = platformY - 4.98f * sy;
        float bottomY = midY - 4.15f * sy;
        float zBottom = pivotZ - 9.6315f * sz;    // bottom step of the fitted mesh
        float zMidSouth = pivotZ - 4.2029f * sz;  // mid landing south end
        float zMidNorth = pivotZ - 1.3457f * sz;  // mid landing north end
        float zTop = pivotZ + 4.94f * sz;         // upper flight top (platform south edge)
        float walkWidth = 7.0f;
        Ramp("Stair lower flight", new Vector3(2.5f, bottomY, zBottom), new Vector3(2.5f, midY, zMidSouth), walkWidth);
        Block("Stair mid landing", new Vector3(2.5f, midY - .1f, (zMidSouth + zMidNorth) * .5f),
              new Vector3(walkWidth, .2f, zMidNorth - zMidSouth));
        Ramp("Stair upper flight", new Vector3(2.5f, midY, zMidNorth), new Vector3(2.5f, platformY, zTop), walkWidth);
        // The asset's own top platform carries no collider, so the walk from the upper flight to the
        // terrace paving would be a hole in the navmesh; this slab closes it.
        Block("Stair top platform",
              new Vector3(2.5f, platformY - .85f, (zTop - .25f + 25.9f) * .5f),
              new Vector3(walkWidth, 1.7f, 25.9f - (zTop - .25f)));
        File.WriteAllText(Evidence + "stonework-stairs.txt",
            "stone-stairs scale=" + new Vector3(sx, sy, sz) +
            " bounds=" + b.size + " minY=" + b.min.y.ToString("F2") + " climb=" + (climb * sy).ToString("F2") +
            "m toe z=" + zBottom.ToString("F2") + " mid landing z=" + zMidSouth.ToString("F2") + ".." +
            zMidNorth.ToString("F2") + " at y=" + midY.ToString("F2") +
            " upper flight top z=" + zTop.ToString("F2") + " terrace edge z=" + UpperEdge(2.5f).ToString("F2") +
            " stair x=" + (b.center.x - 2.5f).ToString("F2") + " width=" + b.size.x.ToString("F2") + "m\n");
    }

    static void Stairs(string name, float xCenter, float zStart, float zEnd, float width, float y0, float y1, int steps)
    {
        float run = zEnd - zStart;
        for (int i = 0; i < steps; i++)
        {
            float t = (i + .5f) / steps;
            float y = Mathf.Lerp(y0, y1, t);
            float z = Mathf.Lerp(zStart, zEnd, (i + .5f) / steps);
            var step = Shape(name + " step", env, new Vector3(xCenter, y - .1f, z), new Vector3(width, .2f, Mathf.Abs(run) / steps * 1.06f), stone, PrimitiveType.Cube, true);
            step.name = name + " step " + i;
            step.layer = groundLayer;
        }
        var ramp = Group(name + " ramp", collision);
        float len = Mathf.Sqrt(run * run + (y1 - y0) * (y1 - y0));
        ramp.position = new Vector3(xCenter, (y0 + y1) * .5f - .07f, (zStart + zEnd) * .5f);
        ramp.rotation = Quaternion.Euler(-Mathf.Atan2(y1 - y0, run) * Mathf.Rad2Deg, 0, 0);
        ramp.gameObject.layer = groundLayer;
        ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, .2f, len);
    }

    static void VisibleRamp(string name, Vector3 from, Vector3 to, float width, Material mat)
    {
        var dir = to - from;
        float run = new Vector2(dir.x, dir.z).magnitude;
        var o = Shape(name, env, (from + to) * .5f - Vector3.up * .1f,
                      new Vector3(width, .2f, dir.magnitude), mat);
        o.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z).normalized) *
                               Quaternion.Euler(-Mathf.Atan2(dir.y, run) * Mathf.Rad2Deg, 0, 0);
    }

    static void SlopedParapet(string name, Vector3 from, Vector3 to, float height, Material mat)
    {
        var dir = to - from;
        float run = new Vector2(dir.x, dir.z).magnitude;
        var o = Shape(name, env, (from + to) * .5f + Vector3.up * (height * .5f - .1f),
                      new Vector3(.4f, height, dir.magnitude * 1.02f), mat);
        o.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z).normalized) *
                               Quaternion.Euler(-Mathf.Atan2(dir.y, run) * Mathf.Rad2Deg, 0, 0);
    }

    static void Ramp(string name, Vector3 from, Vector3 to, float width)
    {
        var dir = to - from;
        var ramp = Group(name, collision);
        ramp.position = (from + to) * .5f - Vector3.up * .07f;
        ramp.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z).normalized) *
                        Quaternion.Euler(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, 0, 0);
        ramp.gameObject.layer = groundLayer;
        ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, .2f, dir.magnitude);
    }

    // ---------- dressing ----------
    static void Ring(string name, Vector3 center, float inner, float outer, float height, Material material, int segments = 80)
    {
        var vs = new List<Vector3>();
        var ts = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2 / segments;
            foreach (var r in new[] { inner, outer })
                foreach (var y in new[] { 0f, height })
                    vs.Add(center + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r));
            if (i > 0)
            {
                int n = i * 4;
                ts.AddRange(new[] { n - 3, n + 1, n - 1, n - 1, n + 1, n + 3, n - 4, n, n - 3, n - 3, n, n + 1, n - 2, n - 1, n + 2, n + 2, n - 1, n + 3 });
            }
        }
        for (int k = 0; k < ts.Count; k += 3) { int temp = ts[k + 1]; ts[k + 1] = ts[k + 2]; ts[k + 2] = temp; }
        MeshObject(name, env, vs, ts, material);
    }

    // ---------- placeholder helpers (hero pieces to be replaced by real assets later) ----------
    static void Beam(string name, Transform parent, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        Vector3 dir = b - a;
        var o = Shape(name, parent, (a + b) * .5f, new Vector3(thickness, thickness, dir.magnitude), mat);
        if (dir.sqrMagnitude > .0001f) o.transform.rotation = Quaternion.LookRotation(dir.normalized);
    }

    static Material MatFromTextures(string name, string diffuse, string normal, string rough, string ao, Color tint, Vector2 tiling)
    {
        var ni = AssetImporter.GetAtPath(normal) as TextureImporter;
        if (ni && ni.textureType != TextureImporterType.NormalMap)
        {
            ni.textureType = TextureImporterType.NormalMap;
            ni.SaveAndReimport();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(A + name + ".mat");
        bool create = !m;
        if (!m) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = name; m.color = tint; m.enableInstancing = true;
        var d = AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse);
        if (d) m.SetTexture("_BaseMap", d);
        var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        var a = string.IsNullOrEmpty(ao) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(ao);
        if (a) { m.SetTexture("_OcclusionMap", a); m.EnableKeyword("_OCCLUSIONMAP"); }
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTextureScale("_BumpMap", tiling);
        m.SetFloat("_Smoothness", .2f);
        m.SetFloat("_Metallic", 0f);
        if (create) Save(m, name + ".mat"); else EditorUtility.SetDirty(m);
        return m;
    }

    static Material TransparentMat(string name, Color color, float alpha)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(A + name + ".mat");
        if (existing) return existing;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = name;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.color = new Color(color.r, color.g, color.b, alpha);
        m.SetFloat("_Smoothness", .75f);
        Save(m, name + ".mat");
        return m;
    }

    static Material AdditiveMat(string name, Color color, float alpha)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(A + name + ".mat");
        if (existing) return existing;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = name;
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.One);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.color = new Color(color.r, color.g, color.b, alpha);
        Save(m, name + ".mat");
        return m;
    }

    static void Lathe(string name, Vector3 pos, Vector2[] profile, Material mat, float scale = 1f, int seg = 20)
    {
        var vs = new List<Vector3>(); var ts = new List<int>();
        for (int i = 0; i < profile.Length; i++)
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                vs.Add(pos + new Vector3(Mathf.Sin(a) * profile[i].x * scale, profile[i].y * scale, Mathf.Cos(a) * profile[i].x * scale));
            }
        for (int i = 0; i < profile.Length - 1; i++)
            for (int s = 0; s < seg; s++)
            {
                int a = i * (seg + 1) + s, b = a + 1, c = a + seg + 1, d = c + 1;
                ts.AddRange(new[] { a, c, b, b, c, d });
            }
        MeshObject(name, env, vs, ts, mat);
    }

    static void StoneUrn(Vector3 pos, float scale = 1f)
    {
        string n = "PLACEHOLDER_Urn_" + Mathf.RoundToInt(pos.x) + "_" + Mathf.RoundToInt(pos.z);
        Lathe(n, pos, new[]
        {
            new Vector2(.26f, 0f), new Vector2(.3f, .08f), new Vector2(.17f, .18f),
            new Vector2(.34f, .42f), new Vector2(.38f, .62f), new Vector2(.28f, .8f), new Vector2(.34f, .92f)
        }, stone, scale);
        Shape(n + " foot", env, pos + Vector3.up * .04f * scale, new Vector3(.62f, .08f, .62f) * scale, stone);
    }

    static void Tombstone(Vector3 pos, float yaw, float width = .9f, float height = 1.4f)
    {
        var t = Group("PLACEHOLDER_Tombstone", decor);
        t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0);
        Shape("Weathered slab", t, pos + Vector3.up * height * .5f, new Vector3(width, height, .18f), stone);
        if ((int)(Mathf.Abs(pos.x * 7f + pos.z * 3f)) % 3 == 0)
        {
            Shape("Cross upright", t, pos + Vector3.up * (height + .35f), new Vector3(.14f, .7f, .14f), stone);
            Shape("Cross arm", t, pos + Vector3.up * (height + .55f), new Vector3(.5f, .14f, .14f), stone);
        }
    }

    static void Sarcophagus(Vector3 pos, float yaw)
    {
        var t = Group("PLACEHOLDER_Sarcophagus", decor);
        t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0);
        Shape("Sarcophagus base", t, pos + Vector3.up * .24f, new Vector3(2.1f, .48f, 1f), stone);
        Shape("Sarcophagus lid", t, pos + Vector3.up * .6f, new Vector3(2.28f, .22f, 1.14f), stone);
        var effigy = Shape("Sarcophagus effigy", t, pos + Vector3.up * .82f, new Vector3(.42f, 1.5f, .42f), stone, PrimitiveType.Capsule);
        effigy.transform.rotation = Quaternion.Euler(0, yaw, 90);
    }

    static void CampaignTent(Vector3 pos, float yaw, float scale = 1f, string variant = "medieval-tent")
    {
        string newPath = NA + "prefabs/" + variant + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(newPath))
        {
            var placed = PlaceNewAsset(newPath, pos, 2.9f * scale, yaw);
            if (placed)
            {
                placed.name = "Campaign tent " + variant;
                var warm = Group("Tent warm interior", decor).gameObject.AddComponent<Light>();
                warm.type = LightType.Point;
                warm.transform.position = pos + Vector3.up * 1.4f * scale;
                warm.color = new Color(1f, .62f, .3f);
                warm.range = 6f * scale;
                warm.intensity = 1.4f;
                warm.shadows = LightShadows.None;
                return;
            }
        }
        var t = Group("PLACEHOLDER_Tent campaign tent", decor);
        t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0);
        float hw = 1.9f, hl = 2.4f, eave = .35f, ridge = 3.05f;
        var vs = new List<Vector3>
        {
            new Vector3(-hw, eave, -hl), new Vector3(0, ridge, -hl), new Vector3(hw, eave, -hl),
            new Vector3(-hw, eave, hl), new Vector3(0, ridge, hl), new Vector3(hw, eave, hl)
        };
        var ts = new List<int> { 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4, 0, 2, 1, 3, 4, 5 };
        var mesh = new Mesh(); mesh.name = "Campaign tent canvas";
        mesh.SetVertices(vs); mesh.SetTriangles(ts, 0); mesh.uv = vs.Select(v => new Vector2(v.x * .2f + .5f, v.z * .2f + .5f)).ToArray();
        mesh.RecalculateNormals();
        var canvas = Group("Canvas", t).gameObject;
        canvas.AddComponent<MeshFilter>().sharedMesh = mesh;
        canvas.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        canvas.transform.localScale = Vector3.one * scale;
        var door = Shape("Tent door flap", t, pos + t.rotation * new Vector3(-.75f * scale, 1.25f * scale, hl * scale + .06f),
            new Vector3(1.9f, 2.3f, .06f) * scale, cloth);
        door.transform.rotation = Quaternion.Euler(-12f, yaw + 8f, 0f);
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sz in new[] { -1f, 1f })
                Shape("Tent corner pole", t, pos + t.rotation * new Vector3(sx * hw * .96f * scale, eave * scale + .6f * scale, sz * hl * .96f * scale),
                    new Vector3(.09f, (eave + 1.2f) * scale, .09f) * 1f, wood, PrimitiveType.Cylinder);
            Beam("Tent ridge pole", t, pos + t.rotation * new Vector3(0, ridge * scale, -hl * scale * 1.08f),
                pos + t.rotation * new Vector3(0, ridge * scale, hl * scale * 1.08f), .08f * scale, wood);
            foreach (float sz in new[] { -1f, 1f })
                Beam("Tent guy rope", decor, pos + t.rotation * new Vector3(sx * 0, ridge * scale, sz * hl * scale),
                    pos + t.rotation * new Vector3(sx * (hw + 1.1f) * scale, .05f, sz * (hl + .9f) * scale), .025f, cloth);
        }
        var tl = Group("Tent warm interior", decor).gameObject.AddComponent<Light>();
        tl.type = LightType.Point; tl.transform.position = pos + Vector3.up * 1.6f * scale;
        tl.color = new Color(1f, .62f, .3f); tl.range = 6f * scale; tl.intensity = 1.1f; tl.shadows = LightShadows.None;
    }

    static GameObject PlaceNewAsset(string path, Vector3 pos, float targetHeight, float yaw)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!source) return null;
        var o = UnityEngine.Object.Instantiate(source);
        o.name = source.name;
        o.transform.SetParent(env);
        o.transform.position = Vector3.zero;
        o.transform.rotation = Quaternion.Euler(0, yaw, 0);
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var mb in o.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(mb);
        foreach (var l in o.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);
        var b = Bounds(o);
        o.transform.localScale *= targetHeight / Mathf.Max(.001f, b.size.y);
        b = Bounds(o);
        o.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        o.isStatic = true;
        return o;
    }

    static void HunterStatue(Vector3 pos, float yaw, float height = 2.4f)
    {
        string newPath = NA + "prefabs/hooded-figure-statue.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(newPath))
        {
            var placed = PlaceNewAsset(newPath, pos, height, yaw);
            if (placed) { placed.name = "Hooded figure statue"; return; }
        }
        var t = Group("PLACEHOLDER_Statue robed hunter", env);
        t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Demo/Characters/Hunter/Hunter_PlayerCandidate.prefab");
        if (!source) return;
        var o = UnityEngine.Object.Instantiate(source);
        o.name = "Robed hunter statue mesh";
        o.transform.SetParent(t, false);
        o.transform.localPosition = Vector3.zero;
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var mb in o.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(mb);
        foreach (var an in o.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(an);
        var b = Bounds(o);
        float s = height / Mathf.Max(.001f, b.size.y);
        o.transform.localScale *= s;
        b = Bounds(o);
        o.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        foreach (var r in o.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = r.sharedMaterials.Select(m => stone).ToArray();
            r.shadowCastingMode = ShadowCastingMode.On;
        }
    }

    static Material StainedGlassMat()
    {
        string path = A + "StainedGlassWindow.png";
        var tex = new Texture2D(128, 256, TextureFormat.RGBA32, false);
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 128; x++)
            {
                float g = Mathf.Abs(x - 64f) / 64f;
                Color c = Color.Lerp(new Color(1f, .45f, .12f), new Color(1f, .82f, .45f), 1f - g);
                if (x < 5 || x > 122 || y < 5 || y > 250 || Mathf.Abs(x - 64) < 3 ||
                    Mathf.Abs(y - 128) < 3 || Mathf.Abs(y - 64) < 2 || Mathf.Abs(y - 192) < 2)
                    c = new Color(.06f, .04f, .03f);
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var m = AssetDatabase.LoadAssetAtPath<Material>(A + "StainedGlassWindow.mat");
        bool create = !m;
        if (!m) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = "StainedGlassWindow"; m.color = Color.white;
        if (t) { m.SetTexture("_BaseMap", t); m.SetTexture("_EmissionMap", t); }
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(.7f, .42f, .18f));
        m.SetFloat("_Smoothness", .6f);
        m.SetFloat("_Cull", 0f);
        if (create) Save(m, "StainedGlassWindow.mat"); else EditorUtility.SetDirty(m);
        return m;
    }

    static void EmissiveWindow(Vector3 pos, float yaw, float width, float height, Color color)
    {
        glowMat = glowMat ? glowMat : StainedGlassMat();
        float half = width * .5f, shoulder = height * .56f;
        var rot = Quaternion.Euler(0, yaw, 0);
        var vs = new List<Vector3>
        {
            pos + rot * new Vector3(-half, 0f, 0f),
            pos + rot * new Vector3(half, 0f, 0f),
            pos + rot * new Vector3(half, shoulder, 0f),
            pos + rot * new Vector3(-half, shoulder, 0f),
            pos + rot * new Vector3(0f, height, 0f)
        };
        var ts = new List<int> { 0, 1, 2, 0, 2, 3, 3, 2, 4 };
        MeshObject("PLACEHOLDER_Glowing window", env, vs, ts, glowMat);
        var l = Group("Chapel window light", decor).gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.transform.position = pos + rot * Vector3.forward * 1.2f;
        l.color = color; l.range = 16f; l.intensity = 5f; l.shadows = LightShadows.None;
    }

    static void LilyPad(Vector3 pos)
    {
        var m = Mat("Lily pad green", new Color(.16f, .3f, .14f));
        Shape("Lily pad", decor, pos, new Vector3(Rand(.45f, .85f), .02f, Rand(.45f, .85f)), m, PrimitiveType.Cylinder);
        if (Rand(0f, 1f) > .65f)
            Shape("Lily flower", decor, pos + Vector3.up * .06f, new Vector3(.12f, .08f, .12f), Mat("Lily flower pale", new Color(.8f, .82f, .76f)), PrimitiveType.Sphere);
    }

    static void FountainJet(Vector3 from, Vector3 to, float thickness)
    {
        var m = Mat("Fountain spray", new Color(.58f, .72f, .78f));
        m.SetFloat("_Smoothness", .95f);
        Beam("PLACEHOLDER_Fountain jet", decor, from, to, thickness, m);
    }

    static void Waterfall(Vector3 pos, float width, float height, float yaw)
    {
        var veil = TransparentMat("Waterfall veil", new Color(.6f, .76f, .84f), .32f);
        var sheet = Shape("PLACEHOLDER_Waterfall", decor, pos + Vector3.up * height * .5f, new Vector3(width, height, .06f), veil);
        sheet.transform.rotation = Quaternion.Euler(0, yaw, 0);
        for (int i = 0; i < 6; i++)
        {
            float x = pos.x + Rand(-width * .38f, width * .38f);
            var strip = Shape("Waterfall streak", decor, new Vector3(x, pos.y + height * .5f, pos.z + .08f),
                new Vector3(Rand(.1f, .26f), height * Rand(.85f, .98f), .04f), veil);
            strip.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }
    }

    static Material BannerMaterial()
    {
        string path = A + "BannerEmblem.png";
        var tex = new Texture2D(256, 512, TextureFormat.RGBA32, false);
        var baseCol = new Color(.3f, .035f, .025f);
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 256; x++)
            {
                var c = baseCol * Rand(.82f, 1.08f);
                if ((x >= 104 && x < 152) || (y >= 156 && y < 204))
                    c = Color.Lerp(new Color(.84f, .82f, .76f), baseCol, Rand(0f, .14f));
                if (x < 8 || x >= 248 || y < 8 || y >= 504) c *= .45f;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var m = AssetDatabase.LoadAssetAtPath<Material>(A + "Crimson cross banner.mat");
        bool create = !m;
        if (!m) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.name = "Crimson cross banner";
        m.color = Color.white;
        if (t) m.SetTexture("_BaseMap", t);
        m.SetFloat("_Smoothness", .1f);
        m.SetFloat("_Cull", 0f);
        if (create) Save(m, "Crimson cross banner.mat"); else EditorUtility.SetDirty(m);
        return m;
    }

    static void BannerEmblem(Vector3 pos, float yaw, float width = 1.4f, float height = 3f)
    {
        var t = Group("Crimson cross banner", decor);
        t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0);
        var cloth = Shape("Hanging banner", t, pos + Vector3.up * height * .5f, new Vector3(width, height, .04f), bannerMat);
        cloth.transform.rotation = Quaternion.Euler(0, yaw, 0);
        Shape("Banner pole", t, pos + Vector3.up * (height + .1f), new Vector3(.08f, .12f, width + .5f), iron);
    }

    // ---------- reference layout dressing ----------
    static void UpperLoggia()
    {
        const float y = 7f;
        // Gothic arcade bays (Stonework20261111) replace the plain cylinder colonnade: 0.16 scale
        // gives a 4.85 m bay on a 2.80 m axis, meeting the architrave at y+4.85.
        for (int i = 0; i < 7; i++)
            StoneworkGround("gothic-arch-bay", new Vector3(-31f + 1.4f + i * 2.8f, y, 23.4f),
                            new Vector3(.16f, .16f, .16f), 90f);
        var frontRoof = Shape("Loggia roof front slope", env, new Vector3(-21.5f, y + 5.5f, 24.2f), new Vector3(20.4f, .22f, 3.4f), stone);
        frontRoof.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        var backRoof = Shape("Loggia roof back slope", env, new Vector3(-21.5f, y + 5.5f, 27.0f), new Vector3(20.4f, .22f, 3.4f), stone);
        backRoof.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
        Beam("Loggia ridge beam", env, new Vector3(-31f, y + 6.1f, 25.6f), new Vector3(-12f, y + 6.1f, 25.6f), .3f, wood);
        Shape("Loggia architrave", env, new Vector3(-21.5f, y + 4.85f, 23.4f), new Vector3(20.2f, .4f, .55f), stone);
        var ll = Group("Loggia warm light", decor).gameObject.AddComponent<Light>();
        ll.type = LightType.Point; ll.transform.position = new Vector3(-21.5f, y + 3.5f, 25.5f);
        ll.color = new Color(1f, .6f, .28f); ll.range = 16f; ll.intensity = 8f; ll.shadows = LightShadows.None;
        for (float x = -30.5f; x <= -12.5f; x += 2.7f)
            Beam("Loggia roof beam", env, new Vector3(x, y + 4.8f, 23.2f), new Vector3(x, y + 4.8f, 28.2f), .28f, wood);
        Beam("Loggia ridge beam", env, new Vector3(-31f, y + 5.3f, 25.7f), new Vector3(-12f, y + 5.3f, 25.7f), .3f, wood);
        for (float x = -30.5f; x <= -13f; x += 5.4f)
            PackPiece("Wall2", new Vector3(x, y, 28.2f), 3.2f, 0f);
        for (float x = -29.6f; x <= -13f; x += 5.4f)
            BannerEmblem(new Vector3(x, y + 2.2f, 23.0f), 180f, 1.2f, 2.6f);
    }

    static void TombForecourt(float tombCenterX)
    {
        const float y = 7f;
        Sarcophagus(new Vector3(tombCenterX - 6.3f, y + .1f, 27.2f), 8f);
        Sarcophagus(new Vector3(tombCenterX + 6.3f, y + .1f, 27.2f), -8f);
        HunterStatue(new Vector3(tombCenterX - 3.3f, y + .05f, 28.3f), 180f, 2.6f);
        HunterStatue(new Vector3(tombCenterX + 3.3f, y + .05f, 28.3f), 180f, 2.6f);
        Vector3? forecourtRail = null;
        for (float x = -1.5f; x <= 18.5f; x += 2.19f)
        {
            if (Mathf.Abs(x - 2.5f) < 3.6f) { forecourtRail = null; continue; }
            StoneworkGround("balustrade-arch-stone", new Vector3(x, y, 28.8f), Vector3.one, 0f);
            var p = new Vector3(x, y + .7f, 28.8f);
            if (forecourtRail.HasValue) RailGuard("Tomb forecourt balustrade guard", forecourtRail.Value, p, .4f);
            forecourtRail = p;
        }
        Torch(new Vector3(-1.8f, y, 26.6f), 4.2f);
        Torch(new Vector3(18.8f, y, 26.6f), 4.2f);
    }

    static void ChapelGraveyard()
    {
        for (int i = 0; i < 5; i++)
            Tombstone(new Vector3(25.5f + i * 3.4f, 1f, -1.4f + Rand(-.3f, .3f)), Rand(-10f, 10f), Rand(.6f, 1.1f), Rand(.9f, 1.7f));
        for (int i = 0; i < 4; i++)
            Tombstone(new Vector3(41.6f, 1f, 2f + i * 2.6f), 90f + Rand(-10f, 10f), Rand(.6f, 1f), Rand(.9f, 1.6f));
        for (int i = 0; i < 5; i++)
            Shape("PLACEHOLDER_Bone pile", decor, V(25.5f + i * 2.9f, -2.2f, 1.02f), new Vector3(.5f, .24f, .5f), stone, PrimitiveType.Sphere);
        for (int i = 0; i < 4; i++)
            Tombstone(new Vector3(16f + i * 2.6f, 0f, 1.5f + Rand(-.4f, .4f)), Rand(-10f, 10f), Rand(.5f, .9f), Rand(.8f, 1.4f));
    }

    static void CampProps()
    {
        var table = Group("Camp table", decor);
        table.position = V(-20.5f, 2.4f);
        CampTimberBake.Apply(Shape("Table top", table, table.position + Vector3.up * .95f, new Vector3(2.8f, .14f, 1.5f), wood, PrimitiveType.Cube, true), "Oak camp tabletop");
        foreach (float x in new[] { -1.1f, 1.1f })
        {
            CampTimberBake.Apply(Shape("Table trestle", table, table.position + new Vector3(x, .45f, 0f), new Vector3(.18f, .9f, 1.3f), wood), "Camp trestle");
            var bench = Shape("Bench", table, table.position + new Vector3(0, .42f, Mathf.Sign(x)*1.12f), new Vector3(.4f, .12f, 2.4f), wood);
            bench.transform.rotation = Quaternion.Euler(0,90,0);
            CampTimberBake.Apply(bench,"Oak camp bench");
        }
        Reuse("Assets/Viking Village/Prefabs/Props/pf_barrels_01.prefab", decor, V(-26f, -.2f), 1.7f, Rand(0, 360));
        Reuse("Assets/Viking Village/Prefabs/Props/pf_barrels_02.prefab", decor, V(-25f, 1.4f), 1.5f, Rand(0, 360));
        Reuse("Assets/Viking Village/Prefabs/Props/pf_barrels_01.prefab", decor, V(-12.5f, 2.2f), 1.4f, Rand(0, 360));
        Reuse("Assets/Viking Village/Prefabs/Props/pf_logpile_01.prefab", decor, V(-16.4f, -1.2f), 1.9f, Rand(0, 360));
        Reuse("Assets/Viking Village/Prefabs/Props/pf_shed_01.prefab", decor, V(-29.5f, -4f), 4.2f, 90);
        Reuse("Assets/Viking Village/Prefabs/Props/pf_sword_01.prefab", decor, V(-19.4f, -.6f), 1.1f, 40);
        Reuse("Assets/Viking Village/Prefabs/Props/pf_shield_01.prefab", decor, V(-18.5f, -.6f), 1f, 60);
        for (int i = 0; i < 4; i++)
        {
            Vector3 pos = i == 1 ? V(-22.6f,3.12f,.35f) : i == 2 ? V(-23.56f,2.12f,.35f) :
                V(-22.6f,2.14f,i==3 ? 1.05f : .35f);
            var c = Shape("Camp crate", decor, pos, new Vector3(.8f, .7f, .8f), wood);
            CampTimberBake.Apply(c,"Bound supply crate");
            c.transform.rotation = Quaternion.Euler(0, Rand(-10f, 10f), 0);
        }
        BannerEmblem(V(-28.5f, 3.5f), 90f, 1.2f, 2.8f);
        BannerEmblem(V(-11.2f, 3f), 180f, 1f, 2.4f);

        string prop = "Assets/Chapters/Courtyard/ThirdParty/Props20261111/FBX/";
        Reuse(prop + "Cart.fbx", decor, V(-30f, 3f), 3.0f, 20f);
        Reuse(prop + "Well.fbx", decor, V(-32f, -1f), 2.6f, 0f);
        Reuse(prop + "Crate.fbx", decor, V(-24f, 3.5f), 1.0f, 15f);
        Reuse(prop + "Crate.fbx", decor, V(-23.1f, 4.4f), .9f, -20f);
        Reuse(prop + "Fence.fbx", decor, V(-31f, 10f), 2.6f, 0f);
        Reuse(prop + "Fence.fbx", decor, V(-15f, 11f), 2.6f, 180f);
        Reuse(prop + "Bench_2.fbx", decor, V(-21f, 5f), 1.6f, 0f);
        Reuse(prop + "Bags.fbx", decor, V(-18f, 4.6f), 1.2f, 30f);
        Reuse(prop + "Cauldron.fbx", decor, V(-16f, 2.2f), 1.1f, 0f);
        Reuse(prop + "Package_1.fbx", decor, V(-22.5f, 6f), 1.0f, -10f);
    }

    static void GateDressing()
    {
        for (int i = 0; i < 6; i++)
            Shape("Gate door plank", decor, new Vector3(-35.1f, 1.7f, -4.2f + i * .48f), new Vector3(.14f, 3.2f, .46f), wood);
        for (int i = 0; i < 3; i++)
            Shape("Gate iron band", decor, new Vector3(-35f, .6f + i * .9f, -3f), new Vector3(.06f, .12f, 2.6f), iron);
        BannerEmblem(new Vector3(-34.4f, -6.6f), 90f, 1.1f, 2.6f);
        BannerEmblem(new Vector3(-34.4f, .6f), 90f, 1.1f, 2.6f);
        var shrine = Group("PLACEHOLDER_Shrine", decor);
        shrine.position = V(-31f, -7f);
        Shape("Shrine body", shrine, shrine.position + Vector3.up * .8f, new Vector3(1.4f, 1.6f, 1.1f), stone);
        Shape("Shrine roof", shrine, shrine.position + Vector3.up * 1.75f, new Vector3(1.8f, .25f, 1.5f), stone);
        Shape("Shrine roof peak", shrine, shrine.position + Vector3.up * 2f, new Vector3(1.2f, .3f, .9f), stone);
        var l = Group("Shrine candle", decor).gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.transform.position = shrine.position + Vector3.up * 1.2f;
        l.color = new Color(1f, .55f, .25f); l.range = 6f; l.intensity = 2.2f; l.shadows = LightShadows.None;
    }

    static void RiverAndWaterfalls()
    {
        var vs = new List<Vector3>
        {
            new Vector3(4f, -11.6f, -40f), new Vector3(46f, -11.6f, -40f),
            new Vector3(46f, -11.6f, -7f), new Vector3(4f, -11.6f, -7f)
        };
        var ts = new List<int> { 0, 2, 1, 0, 3, 2 };
        var river = Mat("Gorge river water", new Color(.035f, .1f, .11f));
        river.SetFloat("_Smoothness", .9f);
        river.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Chapters/Courtyard/ThirdParty/PolyHaven/mossy_stone_wall/mossy_stone_wall_nor_gl_2k.jpg"));
        river.EnableKeyword("_NORMALMAP");
        river.SetTextureScale("_BumpMap", new Vector2(4f, 4f));
        MeshObject("Gorge river surface", env, vs, ts, river);
    }

    static void WarmPool(Vector3 pos, float range, float intensity, Color color)
    {
        var parent = GameObject.Find("Courtyard").transform.Find("Lighting");
        var l = Group("Warm light pool", parent).gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.transform.position = pos; l.color = color;
        l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
    }

    static void Shaft(Vector3 from, Vector3 to, Color color, float range, float intensity)
    {
        var parent = GameObject.Find("Courtyard").transform.Find("Lighting");
        var l = Group("Volumetric light shaft", parent).gameObject.AddComponent<Light>();
        l.type = LightType.Spot; l.transform.position = from;
        l.transform.rotation = Quaternion.LookRotation((to - from).normalized);
        l.color = color; l.range = range; l.spotAngle = 26f; l.innerSpotAngle = 12f;
        l.intensity = intensity; l.shadows = LightShadows.None;
    }

    static void LightShaftMesh(Vector3 top, Vector3 bottom, float width)
    {
        var m = AdditiveMat("God ray veil", new Color(1f, .82f, .55f), .1f);
        Vector3 mid = (top + bottom) * .5f;
        float len = Vector3.Distance(top, bottom);
        for (int k = 0; k < 2; k++)
        {
            var q = Shape("God ray beam", decor, mid, new Vector3(width, len, .02f), m);
            q.transform.rotation = Quaternion.LookRotation((bottom - top).normalized) * Quaternion.Euler(0, 0, k * 90f);
        }
    }

    static void Torch(Vector3 pos, float strength = 3.5f)
    {
        var t = Group("Warm iron brazier", decor);
        Shape("Iron post", t, pos + Vector3.up * .7f, new Vector3(.12f, .7f, .12f), iron, PrimitiveType.Cylinder);
        Shape("Stone foot", t, pos + Vector3.up * .12f, new Vector3(.6f, .24f, .6f), stone);
        HeritageLandmarks.FinishIronwork(Shape("Brazier bowl", t, pos + Vector3.up * 1.45f, new Vector3(.5f, .18f, .5f), iron, PrimitiveType.Sphere));
        BrazierFire(t, pos + new Vector3(.1284f, 1.21f, .1536f), strength);
    }

    static void BrazierFire(Transform parent, Vector3 flame, float strength)
    {
        var fire = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Demo/Characters/Hunter/Torch/Hunter_TorchVisual.prefab"));
        fire.name = "Reused prologue fire and sparks";
        fire.transform.SetParent(parent, false);
        fire.transform.position = flame;
        fire.transform.localScale = Vector3.one * 1.2f;
        foreach (var script in fire.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
        foreach (var light in fire.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(light);
        foreach (var mesh in fire.GetComponentsInChildren<MeshRenderer>(true)) mesh.enabled = false;
        foreach (var ps in fire.GetComponentsInChildren<ParticleSystem>(true)) { ps.Simulate(1.5f, true, true, true); ps.Play(true); }
        var l = Group("Warm fire pool", parent).gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.transform.position = flame + Vector3.up * .65f;
        l.color = new Color(1, .55f, .23f);
        l.range = 9;
        l.intensity = strength;
        l.shadows = LightShadows.None;
    }

    static void Tent(Vector3 pos, float yaw, float scale = 1f)
    {
        var t = Group("Torn campaign tent", decor);
        t.position = pos;
        t.rotation = Quaternion.Euler(0, yaw, 0);
        var vs = new List<Vector3> { new Vector3(-2, 0, -2), new Vector3(0, 2.35f, -2), new Vector3(2, 0, -2), new Vector3(-2, 0, 2), new Vector3(0, 2.35f, 2), new Vector3(2, 0, 2) };
        var mesh = new Mesh();
        mesh.vertices = vs.ToArray();
        mesh.triangles = new[] { 0, 3, 1, 3, 4, 1, 1, 4, 2, 4, 5, 2, 3, 5, 4 };
        mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.zero, Vector2.up, Vector2.right };
        mesh.RecalculateNormals();
        Save(mesh, "Tent_" + yaw + ".asset");
        var go = Group("Canvas", t).gameObject;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        go.transform.localScale = new Vector3(scale, scale * .95f, scale);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        foreach (float z in new[] { -2f, 2f })
            Shape("Tent support", t, pos + new Vector3(0, 1.5f * scale, z * scale), new Vector3(.12f, 3.2f * scale, .12f), wood);
    }

    static void Banner(Vector3 pos, float yaw, float width = 1.4f, float height = 3.2f)
    {
        var t = Group("Faded crimson banner", decor);
        t.position = pos;
        t.rotation = Quaternion.Euler(0, yaw, 0);
        Shape("Hanging banner", t, pos + Vector3.up * height * .5f, new Vector3(width, height, .04f), banner).transform.rotation = Quaternion.Euler(0, yaw, 0);
        Shape("Banner pole", t, pos + Vector3.up * (height + .1f), new Vector3(.08f, .12f, width + .5f), iron);
    }

    static void Campfire(Vector3 pos)
    {
        var t = Group("Camp fire", decor);
        t.position = pos;
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.PI * 2 / 9;
            var s = Shape("Fire ring stone", t, pos + new Vector3(Mathf.Sin(a) * 1.05f, .1f, Mathf.Cos(a) * 1.05f), new Vector3(.34f, .2f, .3f), stone);
            s.transform.rotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
        }
        var fire = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Demo/Characters/Hunter/Torch/Hunter_TorchVisual.prefab"));
        fire.transform.SetParent(t, false);
        fire.transform.position = pos + Vector3.up * .2f;
        fire.transform.localScale = Vector3.one * 2.2f;
        foreach (var script in fire.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(script);
        foreach (var light in fire.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(light);
        foreach (var mesh in fire.GetComponentsInChildren<MeshRenderer>(true)) mesh.enabled = false;
        foreach (var ps in fire.GetComponentsInChildren<ParticleSystem>(true)) { ps.Simulate(2f, true, true, true); ps.Play(true); }
        var l = Group("Campfire glow", t).gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1, .52f, .2f); l.range = 12; l.intensity = 8; l.shadows = LightShadows.None;
        l.transform.position = pos + Vector3.up * 1.2f;
    }

    static void Fountain(Vector3 c)
    {
        // The plaza used to reach r=11 m and its outer setts ran under the bridge's west landing.
        // The fountain and its paving are scaled back so the two no longer overlap.
        const float F = .85f;
        Shape("Plaza circular paving", env, V(c.x, c.z, .02f), new Vector3(18f, .06f, 18f), paving, PrimitiveType.Cylinder).layer = groundLayer;
        for(int row=0;row<9;row++)
        {
            float radius=4.75f+row*.5f;int count=Mathf.RoundToInt(2*Mathf.PI*radius/.95f);
            for(int j=0;j<count;j++)
            {
                float angle=2*Mathf.PI*(j+(row%2)*.5f)/count;
                var slab=Shape("Circular plaza individual sett",env,new Vector3(Mathf.Sin(angle)*radius,.095f,Mathf.Cos(angle)*radius),new Vector3(.88f,.08f,.66f),stone);
                slab.transform.rotation=Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
            }
        }
        Ring("Fountain apron", c, 4.6f*F, 6.6f*F, .05f, paving);
        Ring("Fountain basin wall", c, 3.9f*F, 4.5f*F, .8f, stone);
        Ring("Fountain coping", c + Vector3.up * .78f, 3.8f*F, 4.65f*F, .2f, stone);
        var fountainWater = Mat("Fountain water teal", new Color(.08f, .24f, .26f));
        fountainWater.SetFloat("_Smoothness", .9f);
        fountainWater.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Chapters/Courtyard/ThirdParty/PolyHaven/mossy_stone_wall/mossy_stone_wall_nor_gl_2k.jpg"));
        fountainWater.EnableKeyword("_NORMALMAP");
        fountainWater.SetTextureScale("_BumpMap", new Vector2(2f, 2f));
        fountainWater.EnableKeyword("_EMISSION");
        fountainWater.SetColor("_EmissionColor", new Color(.012f, .045f, .05f));
        Shape("Fountain water", env, c + Vector3.up * .38f, new Vector3(7.8f*F, .04f, 7.8f*F), fountainWater, PrimitiveType.Cylinder);
        Shape("Fountain pedestal", env, c + Vector3.up * .7f, new Vector3(1.7f*F, 1.4f, 1.7f*F), stone, PrimitiveType.Cylinder);
        Shape("Fountain stem", env, c + Vector3.up * 1.9f, new Vector3(.55f*F, 1.2f, .55f*F), stone, PrimitiveType.Cylinder);
        Ring("Fountain capital", c + Vector3.up * 2.55f, .12f*F, .85f*F, .18f, stone, 32);
        HunterStatue(c + Vector3.up * 2.66f, 180f, 3.2f);
        var statueLight = Group("Fountain statue fill", decor).gameObject.AddComponent<Light>();
        statueLight.type = LightType.Point; statueLight.transform.position = c + new Vector3(0f, 5.4f, -2.4f);
        statueLight.color = new Color(1f, .82f, .62f); statueLight.range = 12f; statueLight.intensity = 9f; statueLight.shadows = LightShadows.None;
        for (int i = 0; i < 12; i++)
        {
            float a = Rand(0f, Mathf.PI * 2f), r = Rand(1.1f, 3.4f) * F;
            LilyPad(c + new Vector3(Mathf.Sin(a) * r, .46f, Mathf.Cos(a) * r));
        }
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            FountainJet(c + new Vector3(Mathf.Sin(a) * .55f * F, 2.2f, Mathf.Cos(a) * .55f * F),
                        c + new Vector3(Mathf.Sin(a) * 2.4f * F, 1.0f, Mathf.Cos(a) * 2.4f * F), .05f);
        }
        HeritageLandmarks.FinishBasin(env,decor,c);
        Block("Basin collision", c + Vector3.up * .45f, new Vector3(8.6f * F, .9f, 8.6f * F));
    }

    static void Bridge()
    {
        var previous = new HashSet<Transform>(env.GetComponentsInChildren<Transform>(true));
        float z = -11.5f, x0 = 6f, x1 = 32f, deckY = .6f, halfDepth = 3.1f;
        var archStone = new Material(stone) { name = "Bridge arch stone" };
        archStone.SetFloat("_Cull", 0);
        // The deck was a 0.44 m slab while the arch ring's crown reached y=1.8, so the arch poked
        // through the walking surface as a black patch. The body is now 1.6 m deep and the arch is
        // lowered so its crown sits inside it.
        var deck = Shape("Stone bridge deck", env, new Vector3((x0 + x1) * .5f, deckY - .8f, z), new Vector3(x1 - x0, 1.6f, halfDepth * 2f), stone, PrimitiveType.Cube, true);
        deck.layer = groundLayer;
        // The two end torches are 9 m from mid-span, so the deck went black in the night lighting;
        // this keeps a warm pool in the middle like the reference's lit crossing.
        var deckLight = Group("Bridge deck warm light", env).gameObject.AddComponent<Light>();
        deckLight.type = LightType.Point;
        deckLight.transform.position = new Vector3((x0 + x1) * .5f, 3.4f, z);
        deckLight.color = new Color(1f, .64f, .32f);
        deckLight.range = 22f; deckLight.intensity = 6f; deckLight.shadows = LightShadows.None;

        var coping = Shape("Bridge coping", env, new Vector3((x0 + x1) * .5f, deckY + .02f, z), new Vector3(x1 - x0 + .4f, .08f, halfDepth * 2f + .3f), paving);
        // The plate sits just over the deck cube; receiving shadows there produced a solid acne
        // block across the whole deck in the night lighting.
        coping.GetComponent<Renderer>().receiveShadows = false;
        coping.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // Keep the abutment below the approach where its western edge crosses the slope.
        Shape("Bridge abutment west", env, new Vector3(x0 + 1.2f, -3.9f, z), new Vector3(3.8f, 8.6f, halfDepth * 2f), stone, PrimitiveType.Cube, true);
        Shape("Bridge abutment east", env, new Vector3(x1 - 1.2f, -3.6f, z), new Vector3(3.8f, 9.2f, halfDepth * 2f), stone, PrimitiveType.Cube, true);
        var ringRoot = Group("Bridge arch", env);
        ArchRing(ringRoot, new Vector3((x0 + x1) * .5f, -10.1f, z), 9f, 10.3f, -halfDepth, halfDepth, archStone, 28);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3? parapetRail = null;
            for (float x = x0 + .55f; x < x1 - .1f; x += 2.19f)
            {
                StoneworkGround("balustrade-arch-stone", new Vector3(x, deckY, z + side * halfDepth), Vector3.one, 0f);
                var p = new Vector3(x, deckY + .6f, z + side * halfDepth);
                if (parapetRail.HasValue) RailGuard("Bridge parapet balustrade guard", parapetRail.Value, p, .45f);
                parapetRail = p;
            }
            foreach (float xe in new[] { x0 + 1.4f, x1 - 1.4f })
                BridgeBrazier(V(xe, z + side * (halfDepth + .06f), deckY + .015f), Rand(-8f, 8f));
        }
        Ramp("Bridge approach west", new Vector3(x0 - 2.4f, 0f, z), new Vector3(x0, deckY, z), 6.4f);
        Ramp("Bridge approach east", new Vector3(x1, deckY, z), new Vector3(x1 + 2.4f, .3f, z), 6.4f);
        // The deck sits 0.66 m above the land, so the approaches carried collision only and the
        // bridge read as floating with its parapet ending in mid-air. These give both ends a
        // visible sloped deck and a sloping stone parapet that continues the balustrade line.
        VisibleRamp("Bridge approach west deck", new Vector3(x0 - 2.7f, .02f, z), new Vector3(x0 + .45f, deckY, z), halfDepth * 2f, paving);
        VisibleRamp("Bridge approach east deck", new Vector3(x1 - .45f, deckY, z), new Vector3(x1 + 2.7f, .32f, z), halfDepth * 2f, paving);
        foreach (float side in new[] { -1f, 1f })
        {
            SlopedParapet("Bridge west approach parapet",
                new Vector3(x0 - 2.7f, .02f, z + side * halfDepth),
                new Vector3(x0 + .45f, deckY, z + side * halfDepth), .95f, stone);
            SlopedParapet("Bridge east approach parapet",
                new Vector3(x1 - .45f, deckY, z + side * halfDepth),
                new Vector3(x1 + 2.7f, .32f, z + side * halfDepth), .95f, stone);
        }
        var bridgePivot=Group("Diagonal stone bridge",env); bridgePivot.position=new Vector3(19,0,-11.5f);
        foreach(var t in env.GetComponentsInChildren<Transform>(true))
            if(t!=bridgePivot && !previous.Contains(t) && (t.parent==env || t.parent==collision))t.SetParent(bridgePivot,true);
        // A -12 deg swing put the west end's seaward edge about 3 m past the headland edge, so the
        // bridge hung over the gorge instead of landing on the land and its parapet missed the land
        // railing. +3 deg lands the west end on the headland and keeps the east end over the gorge.
        bridgePivot.rotation=Quaternion.Euler(0,3f,0);
    }

    static void BridgeBrazier(Vector3 foot, float yaw)
    {
        var pier = Group("Bridge stone brazier pier", env);
        pier.position = foot;
        var shaft = StoneworkGround("stone-pillar", foot + Vector3.up * .12f,
            // The imported pillar uses local Z as its height axis.
            new Vector3(.65f, .65f, .42f), yaw);
        shaft.transform.SetParent(pier, true);
        Shape("Pier stepped foot", pier, foot + Vector3.up * .085f, new Vector3(.92f, .19f, .92f), wallB);
        HeritageLandmarks.FinishIronwork(Shape("Pier thick cap", pier, foot + Vector3.up * 1.46f, new Vector3(1.02f, .27f, .94f), wallA));
        HeritageLandmarks.FinishIronwork(Shape("Pier raised cap rim", pier, foot + Vector3.up * 1.615f, new Vector3(.86f, .10f, .81f), stone));
        Shape("Brazier foot", pier, foot + Vector3.up * 1.72f, new Vector3(.31f, .10f, .31f), iron, PrimitiveType.Cylinder);
        HeritageLandmarks.FinishIronwork(Shape("Brazier iron bowl", pier, foot + Vector3.up * 1.81f, new Vector3(.57f, .14f, .57f), iron, PrimitiveType.Sphere));
        BrazierFire(pier, foot + new Vector3(.1284f, 1.5464f, .1536f), 4.4f);
    }

    static readonly Vector2[] Promenade = {new Vector2(-49,-26),new Vector2(-40,-24),new Vector2(-30,-22),new Vector2(-20,-20),new Vector2(-9,-17),new Vector2(4,-15)};
    static float PromenadeDistance(float x,float z)
    {
        float d=999;for(int i=1;i<Promenade.Length;i++)d=Mathf.Min(d,SegmentDistance(new Vector2(x,z),Promenade[i-1],Promenade[i]));return d;
    }
    static void SouthwestPromenade()
    {
        // Solid headland is the terrain itself. Railing is on its OUTER cliff edge.
        // No paving or walkway is generated outside this boundary.
        var flower=Mat("Southwest small pale flowers",new Color(.72f,.74f,.65f));
        for(float x=-49f;x<6.5f;x+=2.19f)
        {
            float z=ForegroundEdge(x)+.5f;
            float yaw=-Mathf.Atan((ForegroundEdge(x+.05f)-ForegroundEdge(x-.05f))/.1f)*Mathf.Rad2Deg;
            StoneworkGround("balustrade-arch-stone",new Vector3(x,.2f,z),Vector3.one,yaw);
        }
        for(float x=-49f;x<6.5f;x+=2.1f)
        {
            float z=ForegroundEdge(x)+.5f;
            float nextX=Mathf.Min(7f,x+2.1f),nextZ=ForegroundEdge(nextX)+.5f;
            Vector3 mid=new Vector3((x+nextX)*.5f,1.15f,(z+nextZ)*.5f);
            float length=Vector2.Distance(new Vector2(x,z),new Vector2(nextX,nextZ));
            float yaw=-Mathf.Atan2(nextZ-z,nextX-x)*Mathf.Rad2Deg;
            var plinth=Shape("Cliff edge stone plinth",env,new Vector3(mid.x,.15f,mid.z),new Vector3(length,.3f,.55f),stone,PrimitiveType.Cube,true);
            plinth.transform.rotation=Quaternion.Euler(0,yaw,0);
            // Continuous collision also closes visual gaps between the slim balusters.
            var guard=Group("Outer cliff safety collision",collision);guard.position=new Vector3(mid.x,.7f,mid.z);guard.rotation=Quaternion.Euler(0,yaw,0);
            guard.gameObject.AddComponent<BoxCollider>().size=new Vector3(length+.05f,1.4f,.4f);
        }
        foreach(float x in new[]{-43f,-31f,-19f,-7f})
            StoneUrn(new Vector3(x,1.35f,ForegroundEdge(x)+.5f),1.0f);
        // Paving is wholly inside the railing, spread into the land rather than an exterior catwalk.
        for(float x=-48f;x<5f;x+=1f)
        {
            float edge=ForegroundEdge(x);
            for(int row=0;row<5;row++)
            {
                float z=edge+2.1f+row*.8f;
                if(H(x,z)<-.2f)continue;
                var slab=Shape("Inside headland paving",env,V(x+Rand(-.08f,.08f),z,H(x,z)+.055f),new Vector3(.88f,.08f,.7f),stone);
                slab.transform.rotation=Quaternion.Euler(0,Rand(-5f,5f),0);
            }
        }
        foreach(float x in new[]{-34f,-23f,-10f})
        {
            float z=ForegroundEdge(x)+.75f;
            float s=x==-23?1f:.8f;
            StoneworkGround("stone-pillar",V(x,z,.2f),new Vector3(s,s,s),Rand(-18f,18f));
        }
        for(int i=0;i<12;i++)
        {
            float x=-49+i*4.6f,z=ForegroundEdge(x);
            var cliff=Reuse("Assets/Viking Village/Prefabs/Props/pf_boulder_01.prefab",decor,V(x,z-1.5f,-11.5f),Rand(6,8),Rand(0,360));
            cliff.transform.localScale=new Vector3(.9f,1.45f,.7f);
            if(i%2==0)
            {
                float inside=z+1.5f;
                Reuse("Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab",decor,V(x,inside),Rand(1.5f,2.3f),Rand(0,360));
                for(int j=0;j<12;j++)Shape("Headland pale flowers",decor,V(x+Rand(-1,1),inside+Rand(-.5f,.5f),Rand(.15f,.3f)),new Vector3(.1f,.06f,.1f),flower,PrimitiveType.Sphere);
            }
        }
    }

    // ---------- layout ----------
    static void BuildLayout()
    {
        Fountain(V(0, 0));

        const float tombTop = 7f;
        CurvedUpperStorey();
        StoneworkStairs(tombTop);
        UpperLoggia();
        ArcadeFace("Lower loggia arcade", -31f, -13f, 22.0f, 6.6f, stone);
        ArcadeFace("Right wall arcade", 7.5f, 19.5f, 23.0f, 6.6f, stone);

        Platform("Chapel plinth", 24f, 43f, -3f, 15f, 1f, paving, stone);
        Stairs("Chapel stairs", 31f, -6.8f, -3f, 8f, 0f, 1f, 5);
        Architecture("collapsed-gothic-chapel-ruin", V(31f, 5f, 1f), new Vector3(14f, 15.5f, 12f), 220);
        Block("Chapel footprint", V(31f, 5f, 6f), new Vector3(10f, 12f, 8f));
        // The ruined arch is open to the sky.
        ChapelGraveyard();

        Platform("East exit ledge", 29f, 40f, -22f, -7f, .3f, paving, stone);
        Ramp("Exit ledge ramp", new Vector3(29.2f, .3f, -6.4f), new Vector3(29.2f, 0f, -5.2f), 7f);

        Bridge();

        var tomb=PrefabFit(N+"ancient-ruin-c/ancient-ruin-c_URP.prefab",V(13f,39f,tombTop),18f,0f);
        // Use the actual rendered front edge, not an assumed model pivot.
        float stairTop=UpperEdge(2.5f)+.1f;
        var tombBounds=Bounds(tomb);
        tomb.transform.position+=Vector3.forward*(stairTop+3.2f-tombBounds.min.z);
        tombBounds=Bounds(tomb);
        Block("Tomb rear solid core",new Vector3(tombBounds.center.x,tombTop+3f,tombBounds.max.z-4f),new Vector3(14f,6f,8f));
        File.WriteAllText(Evidence+"tomb-clearance.txt","stairs top z="+stairTop.ToString("F2")+" tomb front z="+tombBounds.min.z.ToString("F2")+" clear landing="+(tombBounds.min.z-stairTop).ToString("F2")+"m tomb width="+tombBounds.size.x.ToString("F2")+"m; bounds x="+tombBounds.min.x.ToString("F2")+".."+tombBounds.max.x.ToString("F2")+"m\n");
        TombForecourt(tombBounds.center.x);

        Architecture("ruined-aqueduct-arches-segment", V(-21f, 32f, tombTop), new Vector3(26f, 10.5f, 3.8f), 0);
        Block("Back arcade footprint", V(-21f, 32f, tombTop + 2f), new Vector3(26f, 9f, 3.8f));
        var upright=PrefabFit(N+"ruined-elden-ring-church/ruined-elden-ring-church_URP.prefab",V(44f,12f,1f),9f,205f,0f);
        upright.name="Upright chapel ruin - far right beyond the chapel";
        Shape("Elden rotunda base", env, V(44f, 12f, .8f), new Vector3(10f, .4f, 10f), paving, PrimitiveType.Cylinder);
        Shape("Elden rotunda step", env, V(44f, 12f, .35f), new Vector3(12f, .3f, 12f), stone, PrimitiveType.Cylinder);
        var uprightBounds=Bounds(upright);
        File.WriteAllText(Evidence+"chapel-orientation.txt","Prefab keeps its imported upright rotation; placement yaw=205; grounded minY="+uprightBounds.min.y+" bounds="+uprightBounds.size+"\n");
        // Side piers only: keep the opening in the freestanding arch traversable.
        Block("Right arch west pier",V(41.5f,12f,4f),new Vector3(1f,7f,3f));
        Block("Right arch east pier",V(46.5f,12f,4f),new Vector3(1f,7f,3f));
        Architecture("ancient-stone-gate-ruin-moss-covered", V(-36.5f, -3f, 0f), new Vector3(8.4f, 8.4f, 4f), 90);
        Block("West gate footprint", V(-36.5f, -3f, 4f), new Vector3(4f, 8.4f, 8.4f));
        GateDressing();
        Architecture("ancient-stone-gate-ruin-moss-covered", V(36f, -14f, .3f), new Vector3(7.4f, 7.4f, 3.8f), 90);
        Block("East gate footprint", V(36f, -14f, 3.8f), new Vector3(3.8f, 7.6f, 7.4f));

        CampaignTent(V(-26f, 6f), -18f, 1.05f, "medieval-tent");
        CampaignTent(V(-19.5f, 8.5f), 8f, 1f, "medieval-market-tent-02");
        CampaignTent(V(-13.5f, 5.5f), 24f, .9f, "medieval-tent");
        Campfire(V(-17f, 1f));
        CampProps();

        Torch(V(-33f, -1f), 6f);
        Torch(V(-12.6f, 4.4f), 4f);
        Torch(V(5.2f, 3.6f), 4f);
        Torch(V(12.2f, 3.6f), 4f);
        Torch(V(11.8f, 25.4f, tombTop), 4f);
        Torch(V(.4f, 6.4f), 3.2f);
        Torch(V(11.6f, 6.4f), 3.2f);
        Torch(V(.4f, 10.6f, 2.2f), 3f);
        Torch(V(11.6f, 10.6f, 2.2f), 3f);
        Torch(V(14.2f, -2.6f), 3.5f);
        Torch(V(31f, -8f), 3.2f);
        Torch(V(18f, 24.2f, tombTop), 3.5f);
        Torch(V(-3f, 25.6f, tombTop), 3.5f);

        RiverAndWaterfalls();
    }

    static void IvyDressing()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IVY + "low-poly-ivy.prefab");
        if (!prefab) throw new Exception("Missing courtyard ivy prefab");
        var broad = prefab.transform.Find("ivy 1 lod 0");
        var shortWide = prefab.transform.Find("ivy 2 lod 0");
        var narrow = prefab.transform.Find("small ivy");
        if (!broad || !shortWide || !narrow) throw new Exception("Missing individual courtyard ivy meshes");

        var ivy = Group("Surface-attached ivy", decor);
        var report = new List<string>();
        int attempts = 0;
        void Dress(string label, IEnumerable<MeshFilter> faces, Func<MeshFilter, Vector3> outward,
                   Func<MeshFilter, Transform> variant, float maxWidth, float widthFraction)
        {
            foreach (var face in faces)
            {
                attempts++;
                if (AttachIvy(ivy, face, variant(face), outward(face), maxWidth, widthFraction, out var anchor))
                    report.Add(label + " | " + face.name + " | " + anchor.ToString("F2"));
            }
        }

        var meshes = env.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh).ToArray();
        IEnumerable<MeshFilter> Named(string name) => meshes.Where(m => m.name == name);
        IEnumerable<MeshFilter> Spaced(IEnumerable<MeshFilter> group, int step) =>
            group.OrderBy(m => m.GetComponent<Renderer>().bounds.center.x)
                 .Where((m, i) => i % step == 0);
        Vector3 Front(MeshFilter m) => -m.transform.forward;

        Dress("retaining wall", Named("Arc retaining masonry")
                .Where(m => m.transform.position.y > 2f && m.transform.position.y < 5.5f)
                .Where(m => m.transform.position.x < -2f || m.transform.position.x > 7f)
                .Where((m, i) => i % 11 == 0), Front, m => narrow, .85f, .84f);
        Dress("wall cornice", Spaced(Named("Wall cornice"), 4), Front, m => broad, 1.35f, .94f);
        Dress("loggia", Named("Loggia architrave"), Front, m => broad, 2.4f, .9f);
        Dress("chapel plinth", Named("Chapel plinth body"), Front, m => broad, 2.4f, .9f);
        Dress("west gate", Named("Gate door plank").Where((m, i) => i == 1 || i == 5),
                m => Vector3.right, m => narrow, .5f, .9f);

        var rails = Named("balustrade-arch-stone").ToArray();
        var bridge = rails.Where(m => m.transform.parent.name == "Diagonal stone bridge").ToArray();
        Dress("bridge parapet", Spaced(bridge.Where(m => m.transform.localPosition.z < 0f), 3)
                .Concat(Spaced(bridge.Where(m => m.transform.localPosition.z > 0f), 4)),
                m => m.transform.forward * Mathf.Sign(m.transform.localPosition.z),
                m => broad, 1.9f, .82f);
        var upperRails = rails.Where(m => m.transform.position.y > 5f).ToArray();
        Dress("terrace rail", Spaced(upperRails.Where(m => m.transform.position.z < 27f), 2),
                Front, m => shortWide, 1.8f, .82f);
        Dress("tomb forecourt", Spaced(upperRails.Where(m => m.transform.position.z > 27f), 2),
                Front, m => shortWide, 1.7f, .8f);
        Dress("headland rail", Spaced(rails.Except(bridge).Except(upperRails), 2),
                Front, m => broad, 1.9f, .82f);
        Dress("cliff-edge plinth", Spaced(Named("Cliff edge stone plinth"), 4),
                Front, m => broad, 1.65f, .78f);

        if (report.Count == 0) throw new Exception("No supported courtyard ivy placements");
        report.Insert(0, $"Surface-attached ivy: {report.Count}/{attempts} sampled supports hit.");
        File.WriteAllLines(Evidence + "ivy-attachment.txt", report);
    }

    static bool AttachIvy(Transform parent, MeshFilter surface, Transform variant,
                          Vector3 outward, float maxWidth, float widthFraction, out Vector3 anchor)
    {
        anchor = default;
        outward = Vector3.ProjectOnPlane(outward, Vector3.up).normalized;
        var tangent = Vector3.Cross(Vector3.up, outward);
        var bounds = surface.GetComponent<Renderer>().bounds;
        float extent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(tangent.x), 0, Mathf.Abs(tangent.z)));
        if (extent < .08f) return false;

        // Probe only the intended support, including decorative stone with no gameplay collider.
        // Remove the temporary collider before the navigation bake or scene save.
        var probe = new GameObject("Ivy surface probe");
        RaycastHit hit = default;
        bool found = false;
        try
        {
            probe.transform.SetParent(surface.transform, false);
            var collider = probe.AddComponent<MeshCollider>();
            collider.sharedMesh = surface.sharedMesh;
            Physics.SyncTransforms();
            float reach = bounds.extents.magnitude + .5f;
            foreach (float height in new[] { .92f, .8f, .66f, .5f })
            {
                foreach (float offset in new[] { 0f, -.2f, .2f })
                {
                    var origin = bounds.center + tangent * (extent * offset) + outward * reach;
                    origin.y = Mathf.Lerp(bounds.min.y, bounds.max.y, height);
                    if (!collider.Raycast(new Ray(origin, -outward), out hit, 2f * reach)) continue;
                    if (Vector3.Dot(hit.normal, outward) < .25f) continue;
                    found = true;
                    break;
                }
                if (found) break;
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(probe);
        }
        if (!found) return false;

        // The source prefab is a catalogue of disconnected samples. Use one mesh per hit and
        // place the upper foliage at the hit, with its centre plane just inside the stone face.
        var piece = UnityEngine.Object.Instantiate(variant.gameObject, parent);
        piece.name = "Low-poly ivy - " + surface.name;
        piece.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(-outward) * variant.localRotation);
        var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
        var local = mesh.bounds;
        float width = local.size.x * Mathf.Abs(piece.transform.localScale.x);
        float scale = Mathf.Min(maxWidth, extent * 2f * widthFraction) / width;
        piece.transform.localScale *= scale;
        var top = new Vector3(local.center.x, Mathf.Lerp(local.min.y, local.max.y, .88f), local.center.z);
        anchor = hit.point;
        piece.transform.position += anchor - outward * .015f - piece.transform.TransformPoint(top);
        piece.isStatic = true;
        return true;
    }

    static void Nature()
    {
        string props="Assets/Viking Village/Prefabs/Props/";
        // Continuous rock backdrop; all cliff bases are grounded rather than floating skyline fragments.
        for(int row=0;row<2;row++)
        for(int i=0;i<12;i++)
        {
            float x=-45+i*8f,z=59+row*5f;
            var cliff=Reuse(props+"pf_boulder_01.prefab",decor,V(x,z,1f+row*4),Rand(12,17),Rand(0,360));
            cliff.transform.localScale=new Vector3(1.25f,1.1f,1f);
        }
        for(int i=0;i<24;i++)
        {
            float x=i<12?-42f:43f,z=-15+(i%12)*4.5f;
            if(i>=12 && z>-4f && z<23f)continue;
            // The new landing cuts through the older line of background rocks.
            var basePoint = i==13 ? new Vector3(44,-5.31f,-10.5f) :
                i==14 ? new Vector3(44.2f,-3.37f,-6.85f) : V(x,z,H(x,z)-2);
            Reuse(props+"pf_boulder_01.prefab",decor,basePoint,Rand(8,13),Rand(0,360));
        }
        for(int i=0;i<60;i++)
        {
            float x=Rand(-38,36),z=Rand(-18,33);
            if(Clear(x,z))continue;
            Reuse(props+"pf_boulder_01.prefab",decor,V(x,z,Surface(x,z)-.15f),Rand(.7f,2f),Rand(0,360));
        }
        string bush="Assets/NatureManufacture Assets/";
        // Reuse the original valid bush source discovered by the earlier generator.
        var bushPaths=AssetDatabase.FindAssets("GreenBush_Var01_Prefab t:Prefab");
        if(bushPaths.Length>0)
        for(int i=0;i<110;i++)
        {
            float x=Rand(-38,36),z=Rand(-17,33);if(Clear(x,z))continue;
            Reuse(AssetDatabase.GUIDToAssetPath(bushPaths[0]),decor,V(x,z,Surface(x,z)-.05f),Rand(.7f,1.7f),Rand(0,360));
        }
        for(int i=0;i<20;i++)
        {
            float x=-44+i*4.5f,z=Rand(59,64);
            Reuse("Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab",decor,V(x,z,9f),Rand(8,13),Rand(0,360));
        }
    }

    static void DressNaturalEdges(Collider ground)
    {
        const string packs = R + "ThirdParty/RockPacks20261111/prefabs/";
        const string plants = "Assets/Viking Village/Book of the Dead/Vegetation/";
        const string nature = "Assets/Polyeler/EssentialNaturePack/Prefabs/";
        var moss = AssetDatabase.LoadAssetAtPath<GameObject>(packs + "rock_moss_set_02_2k.prefab");
        if (!moss) throw new Exception("Missing mossy rock collection");
        var rocks = moss.GetComponentsInChildren<MeshRenderer>().OrderBy(r => r.name).Select(r => r.gameObject).ToArray();
        if (rocks.Length != 7) throw new Exception("Expected seven independent mossy rocks");
        var random = new System.Random(32001112);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        var dressing = Group("Courtyard trees, cliff faces and ground cover", decor);
        var report = new List<string>();
        var occupied = new List<(Vector2 point, float radius)>();

        GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new Exception("Missing courtyard nature asset: " + path);
            return asset;
        }

        void Place(string area, GameObject source, Vector3 foot, float size, float yaw, bool nativeMaterial)
        {
            var instance = UnityEngine.Object.Instantiate(source, dressing);
            instance.name = source.name;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, yaw, 0) * source.transform.localRotation);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (!nativeMaterial)
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    {
                        var convertedMaterial = Convert(material);
                        bool grassCard = material && material.name == "grassmesh";
                        bool alphaCutoff = material && material.HasProperty("_AlphaCutoffEnable") &&
                                           material.GetFloat("_AlphaCutoffEnable") > .5f;
                        if (grassCard || alphaCutoff)
                        {
                            convertedMaterial.SetFloat("_AlphaClip", 1);
                            convertedMaterial.SetFloat("_Cutoff", grassCard ? .5f : .35f);
                            convertedMaterial.EnableKeyword("_ALPHATEST_ON");
                            convertedMaterial.SetOverrideTag("RenderType", "TransparentCutout");
                            convertedMaterial.renderQueue = (int)RenderQueue.AlphaTest;
                            convertedMaterial.color = new Color(.64f, .73f, .54f);
                            EditorUtility.SetDirty(convertedMaterial);
                        }
                        return convertedMaterial;
                    }).ToArray();
                if (size < 1.1f) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            var bounds = Bounds(instance);
            instance.transform.localScale *= size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            bounds = Bounds(instance);
            instance.transform.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            instance.isStatic = true;
            report.Add(area + " | " + source.name + " | " + foot.ToString("F2"));
        }

        bool GroundAt(float x, float z, out RaycastHit hit) =>
            ground.Raycast(new Ray(V(x, z, 24f), Vector3.down), out hit, 50f);

        // Use solid boulders at the exposed edge and embed thin cliff panels in the distant backdrop.
        var cliff = Load(packs + "rock_face_02_1k.prefab");
        foreach (var (x, z, size, yaw) in new[]
        {
            (-35f, ForegroundEdge(-35f) - .9f, 10.5f, -12f),
            (-24f, ForegroundEdge(-24f) - 1.2f, 11.5f, 18f),
            (-14f, ForegroundEdge(-14f) - 1.0f, 10.5f, -18f),
            (-5f, ForegroundEdge(-5f) - 1.0f, 10.5f, -26f),
            (2f, ForegroundEdge(2f) - 1.3f, 10f, -27f),
            (12f, -18f, 10f, 22f),
            (29f, -18f, 10f, -20f),
            (27f, 58f, 12f, 22f),
            (36f, 57f, 12f, -21f)
        })
        {
            if (!GroundAt(x, z, out var hit)) continue;
            bool backdrop = z > 50f;
            var rock = backdrop ? cliff : rocks[random.Next(rocks.Length)];
            var basePoint = hit.point - Vector3.up * (backdrop ? 1.2f : 1.1f);
            if (!backdrop) basePoint += Vector3.forward * 1.1f;
            Place(backdrop ? "backdrop cliff" : "ravine boulder", rock, basePoint, size, yaw, true);
        }

        foreach (var (x, z, size, path) in new[]
        {
            (-43f, 11f, 11.5f, nature + "SawtoothOak.prefab"),
            (-39f, 22f, 13f, nature + "PlaneTree.prefab"),
            (-42f, 36f, 15f, nature + "SawtoothOak.prefab"),
            (-34f, 46f, 14f, nature + "JapaneseCedar.prefab"),
            (-21f, 54f, 14f, nature + "PlaneTree.prefab"),
            (-6f, 55f, 17f, nature + "JapaneseCypress.prefab"),
            (21f, 57f, 14f, nature + "SawtoothOak.prefab"),
            (32f, 50f, 16f, nature + "JapaneseCedar.prefab"),
            (40f, 37f, 13f, nature + "PlaneTree.prefab"),
            (42f, 24f, 11f, nature + "SawtoothOak.prefab"),
            (-28f, -17f, 8.5f, nature + "SawtoothOak.prefab"),
            (-48f, -24f, 7f, nature + "SawtoothOak.prefab"),
            (-38f, -33f, 10f, nature + "PlaneTree.prefab")
        })
        {
            if (GroundAt(x, z, out var hit)) Place("framing tree", Load(path), hit.point - Vector3.up * .16f, size, Range(0, 360), true);
        }

        var ferns = Enumerable.Range(1, 3).Select(i => Load(plants + $"Ferns/Fern_var{i:00}_Prefab.prefab")).ToArray();
        var grasses = Enumerable.Range(1, 6).Select(i => Load(plants + $"MeadowGrass_01/Meadow_Grass_01_Var{i}_Prefab.prefab")).ToArray();
        var shrubs = new[] { Load(nature + "JapaneseLaurel.prefab"), Load(nature + "JapaneseEurya.prefab") };
        var grassTuft = Load("Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/grass01.prefab");
        var perennial = Load(plants + "Plant_Perennials/PH_Plant_Perennials_a4_1x1x0_PF.prefab");
        var flowers = Load(nature + "ViolaGrypoceras.prefab");
        var rubble = "ABCD".Select(letter => Load(nature + $"Rock_{letter}.prefab")).ToArray();
        var accents = new List<(string area, float x, float z)>();
        foreach (float x in new[] { -46f, -40f, -34f, -28f, -22f, -16f, -10f, -4f, 1f })
            accents.Add(("headland", x, ForegroundEdge(x) + 2.2f));
        foreach (float x in new[] { -30f, -25f, -20f, -15f, -10f, -5f, 9f, 14f, 19f })
            accents.Add(("retaining wall foot", x, UpperEdge(x) - 2.2f));
        accents.AddRange(new[]
        {
            ("camp margin", -32f, 6.5f), ("camp margin", -26f, 11.5f), ("camp margin", -17f, 12.5f),
            ("camp margin", -30f, -10.5f), ("camp margin", -24f, -8f),
            ("chapel margin", 22f, 4.5f), ("chapel margin", 22f, 10f), ("chapel margin", 23f, 15f),
            ("bridge banks", -.9f, -17.9f), ("bridge banks", 38.4f, -20.2f)
        });
        var bridge = env.Find("Diagonal stone bridge");
        var exitLedge = env.Find("East exit ledge body").GetComponent<Collider>();
        foreach (var (area, cx, cz) in accents)
        {
            for (int i = 0; i < 25; i++)
            {
                float angle = Range(0f, Mathf.PI * 2f), distance = Range(0f, 2.4f);
                float x = cx + Mathf.Cos(angle) * distance, z = cz + Mathf.Sin(angle) * distance;
                var point = new Vector2(x, z);
                bool eastBank = area == "bridge banks" && cx > 30f;
                if (!eastBank && z < ForegroundEdge(x) + .55f) continue;
                if (point.sqrMagnitude < 9.8f * 9.8f) continue;
                if (x > -2.3f && x < 7.3f && z > 10.5f && z < 26f) continue;
                if (x > -33f && x < 22f && z >= UpperEdge(x) - .7f) continue;
                if (x > 24f && x < 43f && z > -7.4f && z < 15.5f) continue;
                var bridgeLocal = bridge.InverseTransformPoint(V(x, z));
                if (Mathf.Abs(bridgeLocal.x) < 16.2f && Mathf.Abs(bridgeLocal.z) < 3.8f) continue;
                if (PathDistance(x, z) < 2.2f || PromenadeDistance(x, z) < 1.35f) continue;
                var ray = new Ray(V(x, z, 24f), Vector3.down);
                if (!(eastBank ? exitLedge : ground).Raycast(ray, out var hit, 50f) ||
                    hit.normal.y < .87f || hit.point.y < -.4f) continue;

                bool native = false;
                GameObject source;
                float size;
                if (i < 2) { source = rocks[random.Next(rocks.Length)]; size = Range(1f, 2.1f); native = true; }
                else if (i < 5) { source = rubble[random.Next(rubble.Length)]; size = Range(.32f, .72f); native = true; }
                else if (i < 9) { source = ferns[random.Next(ferns.Length)]; size = Range(1.1f, 1.8f); }
                else if (i == 9 || i == 13) { source = shrubs[i == 9 ? 0 : 1]; size = Range(1.15f, 1.85f); native = true; }
                else if (i < 13 && area == "headland") { source = flowers; size = Range(.43f, .68f); native = true; }
                else
                {
                    source = i % 4 == 0 ? perennial : i % 2 == 0 ? grasses[random.Next(grasses.Length)] : grassTuft;
                    size = Range(.68f, 1.25f);
                }
                float radius = size * .39f;
                if (occupied.Any(item => Vector2.Distance(item.point, point) < radius + item.radius)) continue;
                occupied.Add((point, radius));
                Place(area, source, hit.point - Vector3.up * (i < 5 ? .07f : .035f), size, Range(0, 360), native);
            }
        }
        // The upper slope between the tomb and chapel is visible from the plaza. Break it
        // into rock shelves and stagger the canopy behind the chapel's silhouette.
        var eastRandom = new System.Random(6111317);
        float EastRange(float min, float max) => Mathf.Lerp(min, max, (float)eastRandom.NextDouble());
        foreach (var (x, z, size, variant, yaw) in new[]
        {
            (26f, 34f, 7f, 4, -24f), (30.5f, 32.5f, 8f, 6, 52f),
            (36.5f, 30f, 9f, 3, -34f), (43f, 31.5f, 10f, 5, 17f),
            (27.5f, 43f, 9f, 2, 41f), (34f, 43.5f, 12f, 6, 11f),
            (41.5f, 43f, 13f, 4, -45f), (46f, 39f, 10f, 1, 77f),
            (30f, 51f, 10f, 5, 64f), (42.5f, 51f, 14f, 6, 34f),
            (46f, 57f, 12f, 3, -39f), (45f, 63f, 12f, 4, 22f),
            (46.5f, 18f, 9f, 2, 25f), (47f, 23f, 11f, 5, -31f)
        })
        {
            if (!GroundAt(x, z, out var hit)) throw new Exception("Missing east cliff support");
            Place("east cliff boulder", rocks[variant], hit.point - Vector3.up * .95f, size, yaw, true);
        }

        var eastTrees = new[] { "SawtoothOak", "PlaneTree", "JapaneseCedar", "JapaneseCypress" }
            .Select(name => Load(nature + name + ".prefab")).ToArray();
        foreach (var (x, z, size) in new[]
        {
            (25.7f, 24.8f, 5f), (29f, 26f, 7f), (33.4f, 25.2f, 7.5f), (37.4f, 24.6f, 8f),
            (41f, 23.8f, 8.4f), (45.9f, 22.5f, 9f), (46.3f, 27.4f, 11f),
            (24.8f, 39.5f, 8f), (31f, 38.2f, 10f), (36.8f, 37.5f, 12f),
            (42f, 37f, 11.5f), (46.5f, 35.5f, 13f),
            (25f, 49f, 11f), (29f, 47f, 11.5f), (35.5f, 48.5f, 12f),
            (39f, 47f, 13f), (45.8f, 47f, 15f), (46.4f, 53.4f, 15f),
            (28f, 55.5f, 13f), (34.7f, 54f, 14.5f), (39.5f, 55f, 15f),
            (44f, 59.5f, 17f), (47f, 61.5f, 15f), (34f, 64f, 15f),
            (39.7f, 64f, 16f), (46.8f, 66f, 17f),
            (47.2f, 16.5f, 9f), (47.6f, 19.2f, 12f), (45.2f, 20.8f, 11f),
            (47.4f, 25.4f, 12f), (44.6f, 27.6f, 12.5f)
        })
        {
            if (!GroundAt(x, z, out var hit)) throw new Exception("Missing east woodland support");
            Place("east woodland tree", eastTrees[eastRandom.Next(eastTrees.Length)],
                hit.point - Vector3.up * .14f, size, EastRange(0f, 360f), true);
        }

        // The lower slope needs its own canopy and undergrowth. Keep trunks behind the chapel
        // platform and leave the route to the freestanding arch open.
        var frontTrees = new[] { "Pine", "DawnRedwood", "JapaneseCedar", "SawtoothOak", "PlaneTree" }
            .Select(name => Load(nature + name + ".prefab"))
            .Concat(new[] { Load("Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/tree_1.prefab") })
            .ToArray();
        var frontGrove = new[]
        {
            (25.3f, 19.4f, 7.6f, 3), (28.6f, 17.8f, 7.9f, 5), (32.1f, 18.9f, 10.0f, 0),
            (35.7f, 17.6f, 8.7f, 4), (39.4f, 18.9f, 9.1f, 3), (43.3f, 19.5f, 8.6f, 5),
            (24.4f, 22.1f, 7.2f, 2), (27.7f, 22.9f, 10.6f, 1), (30.7f, 21.5f, 8.7f, 3),
            (34.6f, 22.4f, 10.5f, 1), (38.2f, 22.0f, 8.3f, 0), (41.7f, 21.1f, 8.1f, 4),
            (26.8f, 28.6f, 10.7f, 4), (29.8f, 29.1f, 9.4f, 2), (33.2f, 27.6f, 9.5f, 5),
            (35.8f, 28.7f, 10.8f, 3), (39.0f, 27.8f, 10.7f, 1), (42.7f, 26.4f, 10.2f, 0),
            (23.8f, 31.0f, 8.6f, 2), (31.7f, 34.8f, 11.2f, 0), (37.7f, 34.2f, 12.2f, 4)
        };
        foreach (var (x, z, size, variant) in frontGrove)
        {
            if (!GroundAt(x, z, out var hit)) throw new Exception("Missing east foreground tree support");
            Place("east foreground tree", frontTrees[variant], hit.point - Vector3.up * .13f,
                size, EastRange(0f, 360f), variant != frontTrees.Length - 1);
        }

        // Clusters of low boulders, stones and shrubs bridge the gaps between the trunks.
        var forestFloor = new List<(Vector2 point, float radius)>();
        foreach (var (x, z) in new[]
        {
            (24.5f, 17.9f), (27f, 20.2f), (30.1f, 18.2f), (33.3f, 20.1f), (36.7f, 19.0f),
            (40.1f, 18.5f), (43.4f, 20.8f), (25.8f, 25.9f), (30.6f, 24.0f), (33.6f, 26.5f),
            (37.8f, 25.6f), (41.6f, 24.9f), (27.7f, 30.4f), (33.9f, 31.7f), (39.8f, 31.7f)
        })
        {
            for (int i = 0; i < 10; i++)
            {
                float angle = EastRange(0f, 2f * Mathf.PI);
                float spread = i == 0 ? 0f : EastRange(.55f, 2.0f);
                var point = new Vector2(x + Mathf.Cos(angle) * spread, z + Mathf.Sin(angle) * spread);
                if (point.x < 23.5f || point.y < 16.7f ||
                    (point.x > 39f && point.y < 18f) ||
                    !GroundAt(point.x, point.y, out var hit) || hit.normal.y < .76f) continue;
                float size = i == 0 ? EastRange(2.6f, 4.8f) : i < 5 ? EastRange(.52f, 1.5f) : EastRange(.85f, 2.15f);
                float radius = size * .40f;
                if (forestFloor.Any(item => Vector2.Distance(item.point, point) < item.radius + radius)) continue;
                forestFloor.Add((point, radius));
                var source = i == 0 ? rocks[eastRandom.Next(rocks.Length)] :
                    i < 5 ? rubble[eastRandom.Next(rubble.Length)] : shrubs[eastRandom.Next(shrubs.Length)];
                float sink = i == 0 ? .32f : .08f;
                Place(i < 5 ? "east forest floor stone" : "east forest undergrowth",
                    source, hit.point - Vector3.up * sink, size, EastRange(0f, 360f), true);
            }
        }

        if (report.Count < 120) throw new Exception("Courtyard nature dressing is unexpectedly sparse: " + report.Count);
        report.Insert(0, "Courtyard nature dressing | " + report.Count + " placed on sampled surfaces");
        File.WriteAllLines(Evidence + "nature-dressing.txt", report);
    }

    sealed class SampleMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] faces;

        public SampleMesh(int slots)
        {
            faces = Enumerable.Range(0, slots).Select(_ => new List<int>()).ToArray();
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 au, Vector2 bu, Vector2 cu, int slot)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-10f) return;
            faces[slot].AddRange(new[] { vertices.Count, vertices.Count + 1, vertices.Count + 2 });
            vertices.AddRange(new[] { a, b, c });
            uv.AddRange(new[] { au, bu, cu });
        }

        public void Face(Vector3 a, Vector3 b, Vector3 c, int slot)
        {
            var n = Vector3.Cross(b - a, c - a);
            Vector2 Project(Vector3 p) => Mathf.Abs(n.y) >= Mathf.Max(Mathf.Abs(n.x), Mathf.Abs(n.z))
                ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > Mathf.Abs(n.z)
                ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            Triangle(a, b, c, Project(a) * .68f, Project(b) * .68f, Project(c) * .68f, slot);
        }

        public GameObject Build(string name, Transform parent, params Material[] materials)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Save(mesh, name + ".asset");
            var go = Group(name, parent).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            go.isStatic = true;
            return go;
        }
    }

    static Texture2D LowerNormal(string name)
    {
        string path = LowerAssets + name;
        if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
            importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BuildPavingSample(Collider terrain)
    {
        var random = new System.Random(6111205);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        var root = Group("Southwest paving and column study", env);
        var plants = Group("Stone joints and ruin edges", root);
        var bridge = env.Find("Diagonal stone bridge");
        var landing = bridge.TransformPoint(new Vector3(-15.68f, 0f, 0f));
        Vector2[] west = { new Vector2(-5.8f, -6.45f), new Vector2(-10.8f, -11.4f),
            new Vector2(-17.8f, -16.5f), new Vector2(-24.5f, -21.4f), new Vector2(-34f, -24.7f), new Vector2(-37.4f, -25.1f) };
        Vector2[] east = { new Vector2(3.7f, -8.15f), new Vector2(4.1f, -9.2f),
            new Vector2(landing.x, landing.z) };
        float Distance(Vector2 p, Vector2[] line) => Enumerable.Range(1, line.Length - 1)
            .Min(i => SegmentDistance(p, line[i - 1], line[i]));
        bool Ground(Vector2 p, out RaycastHit hit) =>
            terrain.Raycast(new Ray(V(p.x, p.y, 10f), Vector3.down), out hit, 20f);
        Vector3 OnGround(Vector2 p, float lift)
        {
            if (!Ground(p, out var hit)) throw new Exception("Missing sample terrain below " + p);
            return hit.point + Vector3.up * lift;
        }
        bool CliffStrip(Vector2 p) => p.x >= -37f && p.x < 3f &&
            p.y > ForegroundEdge(p.x) + 1.6f && p.y < ForegroundEdge(p.x) + 6.3f;
        Vector2 Point(Transform t) => new Vector2(t.position.x, t.position.z);
        var oldPaving = env.Cast<Transform>().Where(t => t.name == "Plaza circular paving" ||
            t.name == "Circular plaza individual sett" || t.name == "Fountain apron" ||
            (t.name == "Inside headland paving" && (CliffStrip(Point(t)) || Distance(Point(t), west) < 1.45f))).ToArray();
        foreach (var t in oldPaving) UnityEngine.Object.DestroyImmediate(t.gameObject);
        var oldDecor = decor.Find("Courtyard trees, cliff faces and ground cover");
        foreach (var t in oldDecor.Cast<Transform>().ToArray())
        {
            var p = Point(t);
            if (t.position.y > -.4f && Bounds(t.gameObject).size.y < 2.3f &&
                (Distance(p, east) < 1.45f || Distance(p, west) < 1.45f || CliffStrip(p)))
                UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        const string rockTextures = R + "ThirdParty/RockPacks20261111/rock_face_02_1k/textures/";
        var rockDiffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(rockTextures + "rock_face_02_diff_1k.jpg");
        var rockNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(rockTextures + "rock_face_02_nor_gl_1k.exr");
        var pale = Mat("Sample worn limestone", new Color(.88f, .87f, .81f), paving);
        var grey = Mat("Sample damp grey limestone", new Color(.76f, .79f, .76f), paving);
        var warm = Mat("Sample brown limestone", new Color(.85f, .79f, .70f), paving);
        foreach (var material in new[] { pale, grey, warm })
        {
            material.SetTexture("_BaseMap", rockDiffuse);
            material.SetTexture("_BumpMap", rockNormal);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureScale("_BumpMap", Vector2.one);
            material.SetFloat("_Smoothness", .28f);
            EditorUtility.SetDirty(material);
        }
        var slabs = new SampleMesh(3);
        var mossCenters = new List<(Vector2 point, float radius)>();
        var joints = new List<Vector2>();
        var footprints = new List<Vector2[]>();
        var variants = new int[3];

        void Slab(Vector2[] corners, int variant, float height)
        {
            var poly = new List<Vector2>(corners);
            if (variant == 1)
            {
                int corner = random.Next(poly.Count);
                var original = poly[corner];
                var left = Vector2.Lerp(original, poly[(corner + poly.Count - 1) % poly.Count], .32f);
                var right = Vector2.Lerp(original, poly[(corner + 1) % poly.Count], .26f);
                poly[corner] = left;
                poly.Insert(corner + 1, right);
            }
            else if (variant == 2)
            {
                poly[2] = Vector2.Lerp(poly[2], poly[1], .38f);
                poly[3] = Vector2.Lerp(poly[3], poly[0], .2f);
                joints.Add((corners[2] + corners[3] + poly[2] + poly[3]) * .25f);
            }
            var center = poly.Aggregate(Vector2.zero, (a, b) => a + b) / poly.Count;
            var top = poly.Select(p => OnGround(p, height)).ToArray();
            var middle = OnGround(center, height + .006f);
            if (Vector3.Cross(top[0] - middle, top[1] - middle).y < 0) Array.Reverse(top);
            int slot = random.Next(3);
            for (int i = 0; i < top.Length; i++)
            {
                var a = top[i]; var b = top[(i + 1) % top.Length];
                var bottomA = a - Vector3.up * .11f;
                var bottomB = b - Vector3.up * .11f;
                slabs.Face(middle, a, b, slot);
                slabs.Face(a, bottomA, b, slot);
                slabs.Face(b, bottomA, bottomB, slot);
            }
            footprints.Add(poly.ToArray());
            variants[variant]++;
        }

        const float inner = 4.08f;
        const float pitch = .984f;
        Vector2 Polar(float r, float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        for (int row = 0; row < 5; row++)
        {
            float r0 = inner + row * pitch + .025f;
            float r1 = r0 + pitch - .055f;
            int count = Mathf.RoundToInt(Mathf.PI * (r0 + r1) / 1.14f);
            float arc = Mathf.PI * 2f / count;
            for (int i = 0; i < count; i++)
            {
                float a0 = (i + (row % 2) * .5f) * arc + .022f / r0;
                float a1 = a0 + arc - .047f / r0;
                float roll = Range(0f, 1f);
                if (row >= 3 && roll < (row == 4 ? .16f : .07f))
                {
                    joints.Add(Polar((r0 + r1) * .5f, (a0 + a1) * .5f));
                    continue;
                }
                int variant = row < 2 ? 0 : roll < .30f ? 2 : roll < .62f ? 1 : 0;
                Slab(new[] { Polar(r0, a0), Polar(r1, a0), Polar(r1, a1), Polar(r0, a1) },
                     variant, Range(.026f, .052f));
                if (row >= 2 && i % 3 == 0) joints.Add(Polar(r0 - .023f, (a0 + a1) * .5f));
            }
        }

        void PathTiles(Vector2[] line, float width, Vector2[] junction = null, bool weathered = false)
        {
            var lengths = new float[line.Length];
            for (int i = 1; i < line.Length; i++) lengths[i] = lengths[i - 1] + Vector2.Distance(line[i - 1], line[i]);
            Vector2 Along(float d)
            {
                int i = 1;
                while (i < line.Length - 1 && d > lengths[i]) i++;
                return Vector2.Lerp(line[i - 1], line[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], d));
            }
            float length = lengths[lengths.Length - 1];
            int rows = Mathf.CeilToInt(length / .68f);
            for (int row = 0; row < rows; row++)
            {
                float start = length * row / rows;
                float end = length * (row + 1) / rows;
                var a = Along(start + .025f);
                var b = Along(end - .021f);
                var dir = (b - a).normalized;
                var normal = new Vector2(-dir.y, dir.x);
                float split = Range(-.25f, .25f);
                var edges = new[] { -width / 2, -width / 6 + split, width / 6 + split, width / 2 };
                for (int lane = 0; lane < 3; lane++)
                {
                    float left = edges[lane] + .018f, right = edges[lane + 1] - .018f;
                    if (weathered && lane != 1)
                    {
                        float wear = Range(-.10f, .27f);
                        if (lane == 0) left += wear;
                        else right -= wear;
                        if (Range(0f, 1f) < .10f) continue;
                    }
                    var corners = new[] { a + normal * left, b + normal * left, b + normal * right, a + normal * right };
                    if (corners.Any(p => p.magnitude < 8.99f || p.y < ForegroundEdge(p.x) + 1.25f ||
                        (junction != null && Distance(p, junction) < 1.27f))) continue;
                    if (lane != 1 && row % 3 == 0) joints.Add((a + b) * .5f + normal * (lane == 0 ? left - .10f : right + .10f));
                    int variant = lane == 1 || Range(0, 1) > .55f ? 0 : 1;
                    if (weathered && lane != 1 && Range(0f, 1f) < .18f) variant = 2;
                    Slab(corners, variant, Range(.022f, .048f));
                }
            }
        }
        PathTiles(west, 2.65f);
        PathTiles(east, 2.4f);
        Vector2[][] links =
        {
            new[] { new Vector2(-8f, -.8f), new Vector2(-15f, -1.8f), new Vector2(-24f, -2.65f),
                new Vector2(-33.6f, -3.9f) },
            new[] { new Vector2(-24f, -2.65f), new Vector2(-23f, .4f), new Vector2(-22f, 3.4f) },
            new[] { new Vector2(1.3f, 8.15f), new Vector2(1.85f, 10.1f), new Vector2(2.5f, 12.1f) },
            new[] { new Vector2(8f, 1.9f), new Vector2(14f, 2.8f), new Vector2(20.5f, .2f),
                new Vector2(26.1f, -4.9f), new Vector2(30.9f, -6.65f) }
        };
        float RoadDistance(Vector2 p) => Mathf.Min(Mathf.Min(Distance(p, west), Distance(p, east)),
            links.Min(link => Distance(p, link)));
        int originalStoneCount = variants.Sum();
        // Save the original stone ring and southwest paths as their own mesh and batch the new routes together.
        var paved = slabs.Build("Sample ring and path stonework", root, pale, grey, warm);
        paved.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        slabs = new SampleMesh(3);
        var routeRandom = new System.Random(6111319);
        var originalRandom = random;
        random = routeRandom;
        for (int i = 0; i < links.Length; i++) PathTiles(links[i], 2.6f, i == 1 ? links[0] : null, weathered: true);
        random = originalRandom;
        var route = slabs.Build("Lower courtyard connecting stone paths", root, pale, grey, warm);
        route.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        foreach (var item in oldDecor.Cast<Transform>().ToArray())
            if (item.position.y < 1.1f && RoadDistance(Point(item)) < 1.45f &&
                Bounds(item.gameObject).size.y < 2.3f)
                UnityEngine.Object.DestroyImmediate(item.gameObject);

        bool OnSlab(Vector2 p)
        {
            foreach (var poly in footprints)
            {
                bool inside = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                    if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                        p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                        inside = !inside;
                if (inside) return true;
            }
            return false;
        }

        foreach (float x in new[] { -31f, -19f, -7f })
        {
            float z = ForegroundEdge(x) + .5f;
            string name = "PLACEHOLDER_Urn_" + Mathf.RoundToInt(x) + "_" + Mathf.RoundToInt(z);
            var groundPoint = OnGround(new Vector2(x, z + 1.13f), -.02f);
            var offset = groundPoint - V(x, z, 1.35f);
            env.Find(name).position += offset;
            env.Find(name + " foot").position += offset;
        }
        var centers = BuildSampleColumns(root, terrain);
        var edgesToPlant = new List<Vector2>(centers.Select(p => new Vector2(p.x + .52f, p.z + .65f)));
        foreach (float x in new[] { -36f, -32f, -28f, -24f, -20f, -16f, -12f, -8f, -4f })
            edgesToPlant.Add(new Vector2(x, ForegroundEdge(x) + 1.72f));
        for (int i = 0; i < 12; i++)
            edgesToPlant.Add(Polar(9.3f, Mathf.Lerp(3.03f, 5.72f, i / 11f)));
        edgesToPlant.Add(new Vector2(landing.x - 1.4f, landing.z + 2.15f));
        edgesToPlant.Add(new Vector2(landing.x - 1.4f, landing.z - 2.15f));
        const string botanical = "Assets/Viking Village/Book of the Dead/Vegetation/";
        const string natural = "Assets/Polyeler/EssentialNaturePack/Prefabs/";
        var grassPath = "Assets/Fantasy Forest Environment Free Sample/Meshes/Prefabs/grass01.prefab";
        string fernPath = botanical + "Ferns/Fern_var02_Prefab.prefab";
        string flowerPath = natural + "ViolaGrypoceras.prefab";
        string chipsPath = natural + "Rock_B.prefab";
        bool Safe(Vector2 p) => p.magnitude > 4.03f && p.y > ForegroundEdge(p.x) + 1f &&
            (p.y < 9f || p.x < -3.3f || p.x > 7.2f) &&
            OutsideBridge(p);
        bool OutsideBridge(Vector2 p)
        {
            var local = bridge.InverseTransformPoint(V(p.x, p.y));
            return local.x < -15.65f || Mathf.Abs(local.z) > 3.25f;
        }
        int planted = 0;
        foreach (var seed in edgesToPlant)
        {
            for (int i = 0; i < 10; i++)
            {
                var p = seed + Polar(Range(.12f, 1.5f), Range(0f, Mathf.PI * 2f));
                if (!Safe(p) || OnSlab(p) || Distance(p, west) < 1.46f || Distance(p, east) < 1.35f ||
                    !Ground(p, out var hit) || hit.normal.y < .87f) continue;
                mossCenters.Add((p, Range(.7f, 1.48f)));
                string path = i < 2 ? fernPath : i < 4 ? flowerPath : i == 4 ? chipsPath : grassPath;
                float size = i < 2 ? Range(.72f, 1.12f) : Range(.29f, .62f);
                Reuse(path, plants, hit.point - Vector3.up * .022f, size, Range(0f, 360f));
                planted++;
            }
        }
        foreach (var p in joints)
        {
            if (!Safe(p) || OnSlab(p) || Range(0, 1) > .48f) continue;
            mossCenters.Add((p, .75f));
            Reuse(grassPath, plants, OnGround(p, -.015f), Range(.12f, .28f), Range(0f, 360f));
            planted++;
        }
        var clumps = new List<Vector2>();
        foreach (float x in new[] { -30f, -25f, -20f, -14f, -9f, 9f, 14f, 19f })
            clumps.Add(new Vector2(x, UpperEdge(x) - 1.80f));
        clumps.AddRange(new[] { new Vector2(25.5f, -3.95f), new Vector2(37.9f, -4.15f),
            new Vector2(40f, -3.55f) });
        foreach (var basePoint in centers)
            clumps.Add(new Vector2(basePoint.x + .35f, basePoint.z + 1.1f));
        foreach (float x in new[] { -34f, -30f, -24f, -19f, -14f, -9f, -5f })
            clumps.Add(new Vector2(x, ForegroundEdge(x) + 1.85f));

        var pockets = Group("Wall foot and ruin planting pockets", plants);
        var placed = new List<Vector2>();
        int pocketCount = 0;
        foreach (var seed in clumps)
        {
            int countBefore = placed.Count;
            for (int i = 0; i < 24; i++)
            {
                var p = seed + Polar(Range(.18f, 1.45f), Range(0f, Mathf.PI * 2f));
                bool wallFoot = seed.y > 10f;
                bool chapelFoot = seed.x > 24f;
                if ((wallFoot && p.y > UpperEdge(p.x) - 1.05f) ||
                    (chapelFoot && p.y > -3.10f) ||
                    (p.x > 25.9f && p.x < 35.6f && p.y > -7.35f && p.y < -2f) ||
                    !Safe(p) || OnSlab(p) || Distance(p, west) < 1.62f || Distance(p, east) < 1.48f ||
                    PathDistance(p.x, p.y) < 1.45f ||
                    !Ground(p, out var hit) || hit.normal.y < .89f ||
                    placed.Any(q => (p - q).sqrMagnitude < .37f * .37f)) continue;
                placed.Add(p);
                mossCenters.Add((p, Range(1.3f, 2.2f)));
                string path = i % 8 < 2 ? fernPath : i % 8 < 4 ? flowerPath : grassPath;
                float size = path == fernPath ? Range(.65f, 1.05f) : Range(.33f, .66f);
                Reuse(path, pockets, hit.point - Vector3.up * .028f, size, Range(0f, 360f));
            }
            if (placed.Count > countBefore) pocketCount++;
        }
        planted += placed.Count;
        File.WriteAllLines(Evidence + "ground-cover-pockets.txt", new[]
        {
            $"{pocketCount}/{clumps.Count} established planting pockets; {placed.Count} supplemental grounded plants.",
            "Stone faces and path centers remain clear; terrain soil and moss blend connects the pockets."
        });

        var lower = Group("Lower courtyard ground detail", root);
        var bases = new[] {
            new Vector3(-32f, .43f, ForegroundEdge(-32f) + 1.05f),
            new Vector3(-18f, .40f, ForegroundEdge(-18f) + 1.05f),
            new Vector3(-30f, 2.0f, -.2f), new Vector3(-27f, 1.1f, -5.2f),
            new Vector3(26f, 1.4f, -3.85f), new Vector3(36.7f, .4f, -4.5f)
        };
        for (int i = 0; i < bases.Length; i++)
        {
            var b = bases[i];
            var point = new Vector2(b.x, b.z);
            var foot = OnGround(point, -.05f);
            var column = Group("Weathered column fragment " + (i + 1), lower);
            column.SetPositionAndRotation(foot, Quaternion.Euler(0, 19f * i - 27f, 0));
            Shape("Weathered square footing", column, foot + Vector3.up * .09f,
                new Vector3(.92f, .24f, .88f), wallB);
            Shape("Rounded plinth", column, foot + Vector3.up * .24f,
                new Vector3(.69f, .07f, .69f), stone, PrimitiveType.Cylinder);
            const int sides = 12;
            var section = new SampleMesh(2);
            var rim = new Vector3[sides];
            var bottom = new Vector3[sides];
            for (int j = 0; j < sides; j++)
            {
                float angle = j * Mathf.PI * 2f / sides;
                Vector2 edge = Polar(.29f + .025f * Mathf.Sin(j * 4.1f), angle);
                bottom[j] = new Vector3(edge.x, .29f, edge.y);
                rim[j] = new Vector3(edge.x * .94f, b.y + .2f * edge.x + .032f * Mathf.Sin(j * 5f + i), edge.y * .94f);
            }
            var fracture = Vector3.up * (b.y - .035f);
            for (int j = 0; j < sides; j++)
            {
                int next = (j + 1) % sides;
                section.Face(bottom[j], rim[j], rim[next], 0);
                section.Face(bottom[j], rim[next], bottom[next], 0);
                section.Face(fracture, rim[next], rim[j], 1);
            }
            section.Build("Weathered shaft fracture " + (i + 1), column, wallA, grey);
            if (b.y > .5f)
            {
                var obstacle = column.gameObject.AddComponent<CapsuleCollider>();
                obstacle.center = Vector3.up * (b.y * .5f);
                obstacle.height = b.y;
                obstacle.radius = .29f;
            }
            mossCenters.Add((point, 1.8f));
        }

        var fernModel = AssetDatabase.LoadAssetAtPath<GameObject>(LowerAssets + "fern_02.fbx");
        var fernSources = fernModel ? fernModel.GetComponentsInChildren<MeshFilter>() : Array.Empty<MeshFilter>();
        var fernMaterial = MatFromTextures("Lower courtyard Fern 02", LowerAssets + "fern_02_rgba.png",
            LowerAssets + "fern_02_nor_gl_1k.exr", null, null, Color.white, Vector2.one);
        fernMaterial.SetFloat("_AlphaClip", 1f);
        fernMaterial.SetFloat("_Cutoff", .42f);
        fernMaterial.SetFloat("_Cull", 0f);
        fernMaterial.EnableKeyword("_ALPHATEST_ON");
        fernMaterial.SetOverrideTag("RenderType", "TransparentCutout");
        fernMaterial.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(fernMaterial);
        void PlaceFern(MeshFilter source, Vector3 foot, float size, float yaw)
        {
            var obj = Group("Fern 02 - " + source.name, lower);
            obj.rotation = Quaternion.Euler(0, yaw, 0) * source.transform.rotation;
            obj.localScale = source.transform.lossyScale;
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = obj.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(fernMaterial, source.sharedMesh.subMeshCount).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            obj.gameObject.isStatic = true;
            var bounds = renderer.bounds;
            obj.localScale *= size / bounds.size.y;
            bounds = renderer.bounds;
            obj.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        var floraSeeds = new[] {
            new Vector2(-33f, -6.8f), new Vector2(-29f, -.2f), new Vector2(-26f, 2.1f),
            new Vector2(-26f, 10.3f), new Vector2(-20f, 11.5f), new Vector2(-13f, 10.1f),
            new Vector2(-6f, 12.3f), new Vector2(7.3f, 12f), new Vector2(10f, 14f),
            new Vector2(17f, 10f), new Vector2(22f, 7f), new Vector2(25f, -1.7f),
            new Vector2(37f, -4f), new Vector2(40f, -4.6f), new Vector2(22f, -5.2f),
            new Vector2(10f, -5.2f), new Vector2(-13f, -5.1f), new Vector2(-15f, 2.8f)
        }.Concat(bases.Select(b => new Vector2(b.x, b.z + .7f))).ToArray();
        var extra = new int[3];
        var requested = new[] { 180, 48, 24 };
        var spacing = new List<Vector2>();
        int importedFerns = 0;
        random = routeRandom;
        for (int type = 1; type >= 0; type--)
        {
            int category = type == 1 ? 1 : 0;
            for (int i = 0; i < 4200 && extra[category] < requested[category]; i++)
            {
                var seed = floraSeeds[i % floraSeeds.Length];
                var point = seed + Polar(Range(.35f, 2.25f), Range(0, Mathf.PI * 2f));
                float size = type == 1 ? Range(.46f, .72f) : Range(.24f, .46f);
                float clearance = type == 1 ? size : size * .55f;
                if (!Safe(point) || point.magnitude < 9.1f || OnSlab(point) ||
                    RoadDistance(point) < 1.28f + clearance ||
                    (point.x >= 24f && point.x <= 43f && point.y >= -3f && point.y <= 15f) ||
                    !Ground(point, out var hit) || hit.normal.y < .87f ||
                    bases.Any(b => Vector2.Distance(point, new Vector2(b.x, b.z)) < .52f) ||
                    spacing.Any(q => (q - point).sqrMagnitude < clearance * clearance)) continue;
                spacing.Add(point);
                mossCenters.Add((point, Range(.9f, 1.6f)));
                float yaw = Range(0f, 360f);
                var foot = hit.point - Vector3.up * .024f;
                if (type == 1 && fernSources.Length > 0 && extra[1] % 3 == 0)
                {
                    PlaceFern(fernSources[importedFerns % fernSources.Length], foot, size * .85f, yaw);
                    importedFerns++;
                }
                else if (type == 1)
                {
                    int variant = extra[1] % 3 + 1;
                    Reuse(botanical + $"Ferns/Fern_var{variant:00}_Prefab.prefab", lower, foot, size * 1.6f, yaw);
                }
                else if (extra[2] < requested[2] && i % 3 == 0)
                {
                    Reuse(flowerPath, lower, foot, size, yaw);
                    extra[2]++;
                    continue;
                }
                else
                {
                    int variant = extra[0] % 6 + 1;
                    Reuse(botanical + $"MeadowGrass_01/Meadow_Grass_01_Var{variant}_Prefab.prefab", lower, foot, size, yaw);
                }
                extra[category]++;
            }
        }
        random = originalRandom;
        planted += extra.Sum();
        File.WriteAllLines(Evidence + "lower-detail.txt", new[] {
            $"Original paving {originalStoneCount}; lower links {variants.Sum() - originalStoneCount}; six new column pieces.",
            $"Short grass {extra[0]}/{requested[0]}; ferns {extra[1]}/{requested[1]} ({importedFerns} Fern 02); flowers {extra[2]}/{requested[2]}."
        });

        // Blend the existing soil texture into the terrain instead of laying opaque moss discs over it.
        var groundMesh = terrain.GetComponent<MeshFilter>().sharedMesh;
        var vertices = groundMesh.vertices;
        var colors = groundMesh.colors;
        for (int i = 0; i < vertices.Length; i++)
        {
            var p = new Vector2(vertices[i].x, vertices[i].z);
            float influence = 0f;
            foreach (var (point, radius) in mossCenters)
                influence = Mathf.Max(influence, 1f - Vector2.Distance(p, point) / radius);
            float road = RoadDistance(p);
            colors[i].g = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.85f, 2.1f, road))) *
                          (p.magnitude > 8.2f && p.magnitude < 42f ? 1f : 0f);
            colors[i].b = Mathf.Clamp01(influence * 1.8f) * (.45f + .55f * Mathf.PerlinNoise(p.x * .51f, p.y * .51f));
            if (influence <= 0f) continue;
            influence = Mathf.Clamp01(influence * 1.42f);
            float variation = Mathf.PerlinNoise(p.x * .61f + 16f, p.y * .61f) * .20f;
            colors[i].r = Mathf.Lerp(colors[i].r, .09f + variation, Mathf.SmoothStep(0f, 1f, influence));
        }
        groundMesh.colors = colors;
        EditorUtility.SetDirty(groundMesh);
        File.WriteAllLines(Evidence + "paving-sample.txt", new[]
        {
            $"Five rings within 9.00 m; bridge approach nominal width 2.40 m.",
            $"Paving: {variants[0]} whole, {variants[1]} chipped, {variants[2]} broken-edge stones; two meshes, three material slots each.",
            $"{planted} terrain-grounded plants and chips.",
            "Column heights: 1.50, 2.70, 0.40 m; one fallen section; six new pieces, with simple collision on the three upright shafts."
        });
    }

    static Vector3[] BuildSampleColumns(Transform root, Collider terrain)
    {
        var old = env.Cast<Transform>().Where(t => t.name == "stone-pillar" && t.position.x < -5f)
            .OrderBy(t => t.position.x).ToArray();
        if (old.Length != 3) throw new Exception("Expected three existing headland stone pillars");
        var centers = old.Select(t =>
        {
            var b = Bounds(t.gameObject);
            var p = b.center;
            if (!terrain.Raycast(new Ray(new Vector3(p.x, 6f, p.z), Vector3.down), out var hit, 10f))
                throw new Exception("Missing terrain beneath headland pillar " + p);
            return hit.point;
        }).ToArray();

        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SW + "prefabs/stone-pillar.prefab");
        var filter = source.GetComponentInChildren<MeshFilter>();
        var mesh = filter.sharedMesh;
        var matrix = filter.transform.localToWorldMatrix;
        var originalMaterial = filter.GetComponent<Renderer>().sharedMaterial;
        var capMaterial = Mat("Sample rough column fracture", new Color(.72f, .69f, .61f), stone);
        capMaterial.SetFloat("_Smoothness", .1f);
        using var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
        using var verts = new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount, Unity.Collections.Allocator.Temp);
        using var uv = new Unity.Collections.NativeArray<Vector2>(mesh.vertexCount, Unity.Collections.Allocator.Temp);
        data[0].GetVertices(verts);
        data[0].GetUVs(0, uv);
        var points = verts.ToArray().Select(p => matrix.MultiplyPoint3x4(p)).ToArray();
        var b0 = new Bounds(points[0], Vector3.zero);
        foreach (var p in points) b0.Encapsulate(p);
        var bottom = new Vector3(b0.center.x, b0.min.y, b0.center.z);
        for (int i = 0; i < points.Length; i++) points[i] -= bottom;
        using var indices = new Unity.Collections.NativeArray<int>(data[0].GetSubMesh(0).indexCount, Unity.Collections.Allocator.Temp);
        data[0].GetIndices(indices, 0);

        GameObject Slice(string name, float low, float high, float rake)
        {
            var section = new SampleMesh(2);
            var lower = new List<Vector3>();
            var upper = new List<Vector3>();
            float Top(Vector3 p) => high - Mathf.Abs(rake) * .5f + p.x * rake;
            List<(Vector3 p, Vector2 uv)> Clip(List<(Vector3 p, Vector2 uv)> polygon,
                Func<Vector3, float> distance, List<Vector3> rim)
            {
                var result = new List<(Vector3, Vector2)>();
                for (int i = 0; i < polygon.Count; i++)
                {
                    var a = polygon[i]; var b = polygon[(i + 1) % polygon.Count];
                    float da = distance(a.p), db = distance(b.p);
                    if (da >= 0) result.Add(a);
                    if ((da >= 0) == (db >= 0)) continue;
                    float t = da / (da - db);
                    var p = Vector3.Lerp(a.p, b.p, t);
                    result.Add((p, Vector2.Lerp(a.uv, b.uv, t)));
                    rim.Add(p);
                }
                return result;
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                var triangle = new List<(Vector3 p, Vector2 uv)>();
                for (int k = 0; k < 3; k++)
                {
                    int index = indices[i + k];
                    triangle.Add((points[index], uv[index]));
                }
                if (low > 0) triangle = Clip(triangle, p => p.y - low, lower);
                triangle = Clip(triangle, p => Top(p) - p.y, upper);
                for (int k = 1; k + 1 < triangle.Count; k++)
                    section.Triangle(triangle[0].p, triangle[k].p, triangle[k + 1].p,
                        triangle[0].uv, triangle[k].uv, triangle[k + 1].uv, 0);
            }

            void Cap(List<Vector3> rim, bool up)
            {
                if (rim.Count < 3) throw new Exception("Missing cut outline for " + name);
                var origin = rim.Aggregate(Vector3.zero, (a, p) => a + p) / rim.Count;
                var sorted = rim.GroupBy(p => (Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.z * 10000f)))
                    .Select(g => g.First()).OrderBy(p => p.x).ThenBy(p => p.z).ToArray();
                var hull = new List<Vector3>();
                void AddHull(Vector3 p, int minCount)
                {
                    while (hull.Count >= minCount &&
                        Vector3.Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]).y <= 0f)
                        hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                foreach (var p in sorted) AddHull(p, 2);
                int start = hull.Count + 1;
                for (int j = sorted.Length - 2; j >= 0; j--) AddHull(sorted[j], start);
                hull.RemoveAt(hull.Count - 1);
                if (hull.Count < 3) throw new Exception("Invalid fracture outline for " + name);
                for (int i = 0; i < hull.Count; i++)
                {
                    var a = hull[i]; var b = hull[(i + 1) % hull.Count];
                    section.Face(origin, up ? a : b, up ? b : a, 1);
                }
            }
            Cap(upper, true);
            if (low > 0) Cap(lower, false);
            return section.Build(name, root, originalMaterial, capMaterial);
        }

        var names = new[] { "Sample broken half column", "Sample tall column remnant", "Sample column footing" };
        var heights = new[] { 1.50f, 2.70f, .40f };
        for (int i = 0; i < old.Length; i++)
        {
            var column = Slice(names[i], 0f, heights[i], i == 0 ? -.22f : i == 2 ? .04f : .22f);
            column.transform.SetPositionAndRotation(centers[i] - Vector3.up * .028f, Quaternion.Euler(0, 13f * i - 18f, 0));
            UnityEngine.Object.DestroyImmediate(old[i].gameObject);
        }
        var fallen = Slice("Sample fallen column section", .65f, 2.0f, -.13f);
        var fall = Quaternion.Euler(0f, -18f, 0f) * Vector3.right;
        fallen.transform.rotation = Quaternion.FromToRotation(Vector3.up, fall);
        var target = centers[0] + fall * 1.52f;
        if (terrain.Raycast(new Ray(target + Vector3.up * 5f, Vector3.down), out var fallHit, 10f)) target = fallHit.point;
        var box = Bounds(fallen);
        fallen.transform.position += target - new Vector3(box.center.x, box.min.y + .075f, box.center.z);
        const string fragment = "Assets/Polyeler/EssentialNaturePack/Prefabs/Rock_C.prefab";
        for (int i = 0; i < 3; i++)
        {
            var foot = centers[0] + fall * (2.1f + i * .32f) + Vector3.forward * (.22f + i % 2 * .24f);
            if (terrain.Raycast(new Ray(foot + Vector3.up * 4f, Vector3.down), out var chip, 8f))
                Reuse(fragment, root, chip.point - Vector3.up * .035f, .37f - i * .06f, 21f + i * 27f);
        }
        return centers;
    }

    static void DressWallFootings(Collider ground)
    {
        var root = Group("Retaining and chapel masonry footings", env);
        var random = new System.Random(6111219);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        var report = new List<string>();

        void Bay(string name, float x, float z, float yaw, float radius, float spring, float depth)
        {
            if (!ground.Raycast(new Ray(V(x, z - depth, 6f), Vector3.down), out var hit, 12f))
                throw new Exception("Missing ground at " + name);

            var bay = Group(name, root);
            bay.SetPositionAndRotation(V(x, z, hit.point.y - .03f), Quaternion.Euler(0f, yaw, 0f));
            float band = Mathf.Clamp(radius * .25f, .17f, .38f);
            var ashlar = new[] { wallStone, wallA, wallB };
            GameObject BlockAt(string label, Vector3 local, Vector3 size, Material material, float turn = 0f)
            {
                var block = Shape(label, bay, bay.TransformPoint(local), size, material);
                block.transform.rotation = bay.rotation * Quaternion.Euler(0f, turn, 0f);
                return block;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float sx = side * (radius + band * .55f);
                BlockAt("Projected wall footing", new Vector3(sx, .125f, -depth * .32f),
                    new Vector3(band * 2.65f, .29f, depth * 1.55f), wallB);
                BlockAt("Stepped footing course", new Vector3(sx, .27f, -depth * .25f),
                    new Vector3(band * 2.15f, .18f, depth * 1.27f), wallA);
                int courses = Mathf.Max(1, Mathf.RoundToInt((spring - .31f) / .40f));
                float course = (spring - .27f) / courses;
                for (int i = 0; i < courses; i++)
                {
                    float w = band * Range(1.2f, 1.55f);
                    BlockAt("Weathered niche jamb", new Vector3(sx + Range(-.026f, .026f),
                            .27f + (i + .5f) * course, -depth * .22f),
                        new Vector3(w, course - .013f, depth), ashlar[(i + (side < 0 ? 1 : 0)) % ashlar.Length],
                        Range(-1.8f, 1.8f));
                }
            }

            // The original masonry remains the back of the recess. Individual arch blocks stand
            // forward from it and expose a visible return at the inside edge.
            var ring = new SampleMesh(3);
            int count = radius > 1f ? 13 : 7;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * (i + .025f) / count, b = Mathf.PI * (i + .975f) / count;
                float outer = radius + band * Range(.90f, 1.12f);
                Vector3 Arc(float r, float t, float d) => new Vector3(r * Mathf.Cos(t), spring + r * Mathf.Sin(t), d);
                float front = -depth * Range(.71f, .80f);
                var f0 = Arc(radius, a, front); var f1 = Arc(radius, b, front);
                var f2 = Arc(outer, b, front); var f3 = Arc(outer, a, front);
                var b0 = Arc(radius, a, .06f); var b1 = Arc(radius, b, .06f);
                var b2 = Arc(outer, b, .06f); var b3 = Arc(outer, a, .06f);
                int slot = i % ashlar.Length;
                void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
                {
                    ring.Face(p, q, r, slot);
                    ring.Face(p, r, s, slot);
                }
                Quad(f0, f1, f2, f3);
                Quad(b0, b1, f1, f0);
                Quad(f3, f2, b2, b3);
                Quad(f0, f3, b3, b0);
                Quad(f1, b1, b2, f2);
            }
            ring.Build(name + " carved arch", bay, ashlar);
            BlockAt("Stone sill", new Vector3(0f, .14f, -depth * .22f),
                new Vector3(radius * 1.92f, .24f, depth * 1.07f), wallB);
            if (radius < 1f)
            {
                foreach (float side in new[] { -1f, 1f })
                    for (int course = 0; course < 3; course++)
                    {
                        float xx = side * (radius + band * 1.9f + .12f * course);
                        BlockAt("Chapel plinth facing course", new Vector3(xx, .115f + .21f * course, -.08f),
                            new Vector3(.52f - .08f * course, .195f, .32f - .045f * course),
                            ashlar[(course + (side > 0 ? 1 : 0)) % ashlar.Length], side * (course - 1) * 1.9f);
                    }
            }
            for (int i = 0; i < 6; i++)
            {
                float side = i < 4 ? -1f : 1f;
                float lateral = side * (radius * Range(.62f, 1.32f));
                var probe = bay.TransformPoint(new Vector3(lateral, 3f, -depth * Range(.86f, 1.6f)));
                if (!ground.Raycast(new Ray(probe, Vector3.down), out var debris, 6f) || debris.normal.y < .84f) continue;
                var fragment = Shape("Fallen facing block", bay, debris.point + Vector3.up * .09f,
                    new Vector3(Range(.20f, .45f), Range(.12f, .25f), Range(.18f, .34f)), ashlar[i % ashlar.Length]);
                fragment.transform.rotation = bay.rotation * Quaternion.Euler(Range(-15f, 14f), Range(-42f, 48f), Range(-16f, 16f));
            }
            report.Add(name + " | " + hit.point.ToString("F2") + " | projected depth " + depth.ToString("F2"));
        }

        var oldCenterPier = env.Cast<Transform>().Single(t => t.name == "Lower loggia arcade pier" &&
            Mathf.Abs(t.position.x + 22f) < .05f);
        var oldPierRenderer = oldCenterPier.GetComponent<Renderer>();
        oldPierRenderer.enabled = false;
        Shape("Upper arcade pier above recessed bay", root,
            new Vector3(oldCenterPier.position.x, 5.48f, oldCenterPier.position.z),
            new Vector3(.7f, 2.32f, .8f), oldPierRenderer.sharedMaterial);

        foreach (float x in new[] { -22f, -10f, 16f })
        {
            float z = UpperEdge(x) - .92f;
            float derivative = (UpperEdge(x + .05f) - UpperEdge(x - .05f)) / .1f;
            Bay("Retaining niche " + x, x, z, -Mathf.Atan(derivative) * Mathf.Rad2Deg, 1.8f, 1.93f, .66f);
        }
        Bay("Chapel west footing niche", 25.5f, -3.04f, 0f, .37f, .43f, .46f);
        Bay("Chapel east footing niche", 37.45f, -3.04f, 0f, .38f, .42f, .46f);
        File.WriteAllLines(Evidence + "wall-footings.txt", report);
    }

    static float Surface(float x, float z)
    {
        if (x > -33 && x < 22 && z > UpperEdge(x) && z < 54) return 7f;
        
        if (x > 18 && x < 41 && z > -3 && z < 18) return 1f;
        if (x > 29 && x < 40 && z > -22 && z < -7) return .3f;
        return H(x, z);
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
        return Vector2.Distance(p, a + t * d);
    }

    static float PathDistance(float x, float z)
    {
        var p = new Vector2(x, z);
        Vector2[] path =
        {
            new Vector2(-36, -4), new Vector2(-28, -2), new Vector2(-18, -1), new Vector2(-8, 0),
            new Vector2(2, 0), new Vector2(12, 1), new Vector2(20, 4), new Vector2(28, -2),
            new Vector2(32, -8), new Vector2(24, -12), new Vector2(10, -10)
        };
        float d = 999;
        for (int i = 1; i < path.Length; i++) d = Mathf.Min(d, SegmentDistance(p, path[i - 1], path[i]));
        return d;
    }

    static bool Clear(float x, float z)
    {
        var p = new Vector2(x, z);
        if (PromenadeDistance(x,z)<3f) return true;
        if (PlazaMask(x, z) > .02f) return true;
        if (Vector2.Distance(p, new Vector2(-14.5f, -2.5f)) < 5.2f) return true;
        if (Vector2.Distance(p, new Vector2(6f, 7f)) < 6f) return true;
        if (PathDistance(x, z) < 2.9f) return true;
        if (x > 6 && x < 30 && z > -16 && z < -10) return true;
        return false;
    }

    static void Detail()
    {
        for (int i = 0; i < 55; i++)
        {
            float x = Rand(-40, 40), z = Rand(-20, 32);
            if (Clear(x, z)) continue;
            if (Mathf.Abs(x) < 16 && z > -14 && z < 12) continue;
            var rubble = Shape("Broken facing stone", decor, V(x, z, Surface(x, z) + Rand(.06f, .2f)),
                new Vector3(Rand(.15f, .65f), Rand(.15f, .5f), Rand(.2f, .7f)), i % 3 == 0 ? dark : stone);
            rubble.transform.rotation = Quaternion.Euler(Rand(-12, 12), Rand(0, 360), Rand(-15, 15));
        }
    }

    // ---------- lighting (provisional) ----------
    static void Lighting()
    {
        var lighting = GameObject.Find("Lighting");
        if (lighting) UnityEngine.Object.DestroyImmediate(lighting);
        var lights = Group("Lighting", GameObject.Find("Courtyard").transform);
        var skySource = AssetDatabase.LoadAssetAtPath<Material>("Assets/Demo/Environment/Materials/NightSky.mat");
        var sky = new Material(skySource) { name = "Courtyard night sky" };
        sky.SetFloat("_Exposure", 1.2f);
        Save(sky, "CourtyardNightSky.mat");
        RenderSettings.skybox = sky;
        var sun = Group("Warm dusk moon", lights).gameObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(.72f, .64f, .56f);
        sun.intensity = 1.35f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .7f;
        sun.transform.rotation = Quaternion.Euler(32, 28, 0);
        RenderSettings.sun = sun;
        var fill = Group("Cool sky bounce", lights).gameObject.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(.45f, .55f, .72f);
        fill.intensity = .75f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(55, 150, 0);
        var southFill = Group("Cool south fill", lights).gameObject.AddComponent<Light>();
        southFill.type = LightType.Directional;
        southFill.color = new Color(.42f, .52f, .68f);
        southFill.intensity = .35f;
        southFill.shadows = LightShadows.None;
        southFill.transform.rotation = Quaternion.Euler(60, -140, 0);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.ambientSkyColor = new Color(.24f, .28f, .38f);
        RenderSettings.ambientEquatorColor = new Color(.32f, .25f, .19f);
        RenderSettings.ambientGroundColor = new Color(.09f, .08f, .07f);
        RenderSettings.reflectionIntensity = .45f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(.1f, .11f, .14f);
        RenderSettings.fogDensity = .0035f;
        WarmPool(new Vector3(0, 4, 0), 30f, 14f, new Color(1f, .6f, .28f));
        WarmPool(new Vector3(-17, 3, 2), 22f, 12f, new Color(1f, .52f, .2f));
        WarmPool(new Vector3(22, 6, 4), 26f, 14f, new Color(1f, .66f, .34f));
        WarmPool(new Vector3(8.5f, 10, 28), 34f, 20f, new Color(1f, .65f, .32f));
        WarmPool(new Vector3(8.5f, 8, 31), 18f, 12f, new Color(1f, .7f, .4f));
        WarmPool(new Vector3(20, 2, -11), 24f, 10f, new Color(1f, .55f, .24f));
        WarmPool(new Vector3(19, 1, -11.5f), 26f, 15f, new Color(1f, .6f, .3f));
        WarmPool(new Vector3(-26, 3, 22.5f), 9f, 3f, new Color(1f, .62f, .3f));
        WarmPool(new Vector3(-17, 3, 22.5f), 9f, 3f, new Color(1f, .62f, .3f));
        WarmPool(new Vector3(13, 3, 23f), 9f, 3f, new Color(1f, .62f, .3f));
        WarmPool(new Vector3(-21f, 10.5f, 25f), 20f, 12f, new Color(1f, .62f, .3f));
        WarmPool(new Vector3(8.5f, 9f, 27f), 18f, 10f, new Color(1f, .7f, .38f));
        Shaft(new Vector3(30, 30, 10), new Vector3(0, 0, 2), new Color(1f, .78f, .5f), 70f, 60f);
        Shaft(new Vector3(-26, 28, 8), new Vector3(-8, 0, 12), new Color(1f, .8f, .55f), 60f, 50f);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var color = profile.Add<ColorAdjustments>();
        color.postExposure.Override(1.35f);
        color.contrast.Override(14f);
        color.saturation.Override(10f);
        color.colorFilter.Override(new Color(1.04f, .99f, .93f));
        profile.Add<Bloom>().intensity.Override(.8f);
        profile.Add<Vignette>().intensity.Override(.18f);
        var fog = profile.Add<VolumetricFogVolumeComponent>();
        fog.enabled.Override(true);
        fog.distance.Override(160f);
        fog.baseHeight.Override(-14f);
        fog.maximumHeight.Override(34f);
        fog.enableGround.Override(true);
        fog.density.Override(.05f);
        fog.attenuationDistance.Override(42f);
        fog.enableMainLightContribution.Override(true);
        fog.anisotropy.Override(.6f);
        fog.scattering.Override(.3f);
        fog.tint.Override(new Color(.28f, .25f, .22f));
        fog.enableAdditionalLightsContribution.Override(true);
        fog.maxSteps.Override(96);
        fog.blurIterations.Override(2);
        Save(profile, "RebuildDuskVolume.asset");
        var volume = lights.gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static void EnemyVisuals(CourtyardChapter chapter)
    {
        foreach (var e in new[] { chapter.thrall, chapter.beast })
            foreach (var child in e.transform.Cast<Transform>().ToArray())
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        var zombie = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Demo/Characters/Zombie/ShirtlessZombie_Visual.prefab"));
        zombie.name = "Blood thrall animated visual";
        zombie.transform.SetParent(chapter.thrall.transform, false);
        foreach (var c in zombie.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
        var b = Bounds(zombie);
        zombie.transform.localScale *= 2f / b.size.y;
        b = Bounds(zombie);
        zombie.transform.position += Vector3.up * (chapter.thrall.transform.position.y - b.min.y);
        var beast = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(A + "BloodBeast.fbx"));
        beast.name = "Blood beast sculpted demo visual";
        beast.transform.SetParent(chapter.beast.transform, false);
        var flesh = Mat("Blood beast dark sinew", new Color(.28f, .055f, .028f));
        flesh.SetFloat("_Smoothness", .2f);
        foreach (var renderer in beast.GetComponentsInChildren<Renderer>())
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => renderer.name.Contains("bone") ? stone : flesh).ToArray();
        var beastBounds = Bounds(beast);
        beast.transform.localScale *= 3.7f / Mathf.Max(beastBounds.size.x, beastBounds.size.z);
        beastBounds = Bounds(beast);
        beast.transform.position += Vector3.up * (chapter.beast.transform.position.y - beastBounds.min.y);
    }

    [MenuItem("Vampire Demo/Rebuild Courtyard Tomb and Chapel")]
    public static void RunLive()
    {
        if(EditorApplication.isPlaying){Debug.LogError("Stop Play Mode before rebuilding courtyard");return;}
        EditorSceneManager.SaveOpenScenes();
        Run();
    }
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Evidence);
            string projectRoot = Directory.GetCurrentDirectory();
            string backupDir = Path.GetFullPath(Path.Combine(projectRoot, "../Backups/Courtyard_Rebuild_20261110"));
            Directory.CreateDirectory(backupDir);
            AssetDatabase.Refresh();
            rng = new System.Random(90211);
            converted.Clear();

            if (File.Exists(ScenePath))
                File.Copy(ScenePath, Path.Combine(backupDir, "Courtyard_Presentation_before.unity"), true);

            EditorSceneManager.OpenScene(ScenePath);
            var scene = EditorSceneManager.GetActiveScene();
            var root = GameObject.Find("Courtyard").transform;
            var chapter = UnityEngine.Object.FindObjectOfType<CourtyardChapter>();

            var oldEnv = root.Find("Environment");
            if (oldEnv) UnityEngine.Object.DestroyImmediate(oldEnv.gameObject);
            var oldAudio = root.Find("Audio");
            if (oldAudio) UnityEngine.Object.DestroyImmediate(oldAudio.gameObject);
            root.rotation = Quaternion.identity;
            var game = root.Find("Gameplay");
            game.position = Vector3.zero;
            game.rotation = Quaternion.identity;

            env = Group("Environment", root);
            decor = Group("Reused prologue nature and storytelling", env);
            collision = Group("Simplified collision", env);

            const string PH = "Assets/Chapters/Courtyard/ThirdParty/PolyHaven/";
            stone = MatFromTextures("PolyHaven mossy wall",
                PH + "mossy_stone_wall/mossy_stone_wall_Diffuse_2k.jpg",
                PH + "mossy_stone_wall/mossy_stone_wall_nor_gl_2k.jpg",
                PH + "mossy_stone_wall/mossy_stone_wall_Rough_2k.jpg",
                PH + "mossy_stone_wall/mossy_stone_wall_AO_2k.jpg",
                new Color(.92f, .93f, .87f), new Vector2(1.4f, 1.4f));
            dark = Mat("Weathered limestone variation", new Color(.26f, .28f, .25f), stone); dark.SetFloat("_Cull",0);
            const string ROCKPACK = "Assets/Chapters/Courtyard/ThirdParty/RockPacks20261111/";
            wallStone = MatFromTextures("Wall mossy stone 2k",
                ROCKPACK + "mossy_stone_wall_2k/textures/mossy_stone_wall_diff_2k.jpg",
                ROCKPACK + "mossy_stone_wall_2k/textures/mossy_stone_wall_nor_gl_2k.exr",
                null, null, new Color(1f, 1f, 1f), new Vector2(.5f, .5f));
            wallA = Mat("Wall mossy stone A", Color.white, wallStone);
            wallA.SetTextureScale("_BaseMap", new Vector2(.38f, .38f));
            wallA.SetTextureScale("_BumpMap", new Vector2(.38f, .38f));
            wallB = Mat("Wall mossy stone B", new Color(.82f, .84f, .8f), wallStone);
            wallB.SetTextureScale("_BaseMap", new Vector2(.62f, .62f));
            wallB.SetTextureScale("_BumpMap", new Vector2(.62f, .62f));
            wallC = Mat("Wall mossy stone C", new Color(1.06f, 1.04f, .98f), wallStone);
            wallC.SetTextureScale("_BaseMap", new Vector2(.28f, .28f));
            wallC.SetTextureScale("_BumpMap", new Vector2(.28f, .28f));
            paving = MatFromTextures("PolyHaven grassy cobble",
                PH + "grassy_cobblestone/grassy_cobblestone_Diffuse_2k.jpg",
                PH + "grassy_cobblestone/grassy_cobblestone_nor_gl_2k.jpg",
                PH + "grassy_cobblestone/grassy_cobblestone_Rough_2k.jpg",
                PH + "grassy_cobblestone/grassy_cobblestone_AO_2k.jpg",
                new Color(.84f, .85f, .78f), new Vector2(1.6f, 1.6f));
            rock = MatFromTextures("PolyHaven broken wall",
                PH + "broken_wall/broken_wall_Diffuse_2k.jpg",
                PH + "broken_wall/broken_wall_nor_gl_2k.jpg",
                PH + "broken_wall/broken_wall_Rough_2k.jpg",
                PH + "broken_wall/broken_wall_AO_2k.jpg",
                new Color(.6f, .62f, .58f), new Vector2(1.2f, 1.2f));
            soil = Mat("Moss earth", Color.white);
            soil.shader = Shader.Find("Courtyard/WeatheredGround");
            soil.SetTexture("_StoneTex", paving.GetTexture("_BaseMap"));
            soil.SetTexture("_StoneNormal", paving.GetTexture("_BumpMap"));
            var mossLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/Demo/Environment/Ground_Forest_GreenGround.terrainlayer");
            soil.SetTexture("_SoilTex", mossLayer.diffuseTexture);
            soil.SetTexture("_RoadTex", AssetDatabase.LoadAssetAtPath<Texture2D>(LowerAssets + "cobblestone_floor_001_diff_2k.jpg") ?? paving.GetTexture("_BaseMap"));
            soil.SetTexture("_RoadNormal", LowerNormal("cobblestone_floor_001_nor_gl_2k.exr") ?? paving.GetTexture("_BumpMap"));
            soil.SetTexture("_EarthTex", AssetDatabase.LoadAssetAtPath<Texture2D>(LowerAssets + "forest_ground_04_diff_2k.jpg") ?? mossLayer.diffuseTexture);
            soil.SetTexture("_EarthNormal", LowerNormal("forest_ground_04_nor_gl_2k.exr") ?? paving.GetTexture("_BumpMap"));
            EditorUtility.SetDirty(soil);
            soil.SetColor("_Color", new Color(.5f, .55f, .47f));
            wood = Mat("Camp timber", new Color(.29f, .2f, .11f));
            cloth = Mat("Weathered tent canvas", new Color(.62f, .56f, .46f));
            cloth.SetFloat("_Cull", 0);
            banner = Mat("Faded crimson banner", new Color(.34f, .045f, .03f));
            banner.SetFloat("_Cull", 0);
            bannerMat = BannerMaterial();
            banner = bannerMat;
            water = new Material(Shader.Find("Courtyard/ReflectiveWater"));
            water.name = "Courtyard reflective water";
            water.SetColor("_DeepColor", new Color(.015f, .05f, .06f));
            water.SetColor("_ShallowColor", new Color(.05f, .12f, .13f));
            water.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PH + "grassy_cobblestone/grassy_cobblestone_nor_gl_2k.jpg"));
            water.SetFloat("_NormalScale", .5f);
            water.SetFloat("_Scale", .22f);
            water.SetFloat("_Smoothness", .88f);
            water.SetFloat("_Gloss", 1.2f);
            Save(water, "CourtyardReflectiveWater.mat");
            iron = Mat("Aged wrought iron", new Color(.07f, .08f, .08f));
            silver = Mat("Mentor silver traces", new Color(.45f, .7f, .9f));
            silver.EnableKeyword("_EMISSION");
            silver.SetColor("_EmissionColor", new Color(.15f, .7f, 1) * 1.4f);
            blood = Mat("Dried blood", new Color(.15f, .018f, .012f));

            int mask = chapter.GetComponent<DemoMovement>().groundMask.value;
            int layer = Enumerable.Range(0, 32).First(i => (mask & (1 << i)) != 0);
            groundLayer = layer;
            var terrainCollider = Terrain(layer);
            BuildLayout();
            SouthwestPromenade();
            Nature();
            Detail();
            Physics.SyncTransforms();
            DressWallFootings(terrainCollider);
            IvyDressing();
            Physics.SyncTransforms();
            DressNaturalEdges(terrainCollider);
            BuildPavingSample(terrainCollider);

            foreach (var item in UnityEngine.Object.FindObjectsOfType<CourtyardInteraction>())
            {
                switch (item.kind)
                {
                    case CourtyardInteraction.Kind.Checkpoint: item.transform.position = V(-30f, -1.5f, 0f); break;
                    case CourtyardInteraction.Kind.ReturnDoor: item.transform.position = V(-33.4f, -4.6f, 0f); item.prompt = "Return to the prologue"; break;
                    case CourtyardInteraction.Kind.Evidence: item.transform.position = V(22.6f, -2.5f, 1f); break;
                    case CourtyardInteraction.Kind.Inscription: item.transform.position = V(23.5f, -5f, .5f); break;
                    case CourtyardInteraction.Kind.LibraryDoor: item.transform.position = V(36f, -19f, .3f); break;
                }
                foreach (var renderer in item.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            }
            chapter.spawn.position = V(-32.5f, -5f, 0f);
            chapter.transform.position = chapter.spawn.position;
            chapter.transform.rotation = Quaternion.Euler(0, 90, 0);
            chapter.thrall.transform.position = V(-19f, 0f, 0f);
            chapter.beast.transform.position = V(-3f, -7f, 0f);
            foreach (var c in new[] { chapter.entranceBarrier, chapter.libraryBarrier })
            {
                c.transform.position = c == chapter.entranceBarrier ? V(-32.8f, -6.4f, 0f) : V(36f, -19f, .3f);
                c.transform.rotation = Quaternion.Euler(0, 90, 0);
                c.enabled = false;
                c.GetComponent<NavMeshObstacle>().enabled = false;
            }
            EnemyVisuals(chapter);
            Lighting();

            var cam = GameObject.Find("CameraRig").GetComponent<Camera>();
            cam.orthographic = false;
            cam.fieldOfView = 55;
            cam.GetComponent<DemoCamera>().offset = new Vector3(0, 9f, -9f);
            cam.transform.position = chapter.transform.position + cam.GetComponent<DemoCamera>().offset;
            cam.transform.LookAt(chapter.transform.position);
            cam.backgroundColor = new Color(.08f, .13f, .17f);
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideTileSize = true;
            surface.tileSize = 128;
            var navBoundary = Group("Navigation boundary", env);
            void NavVolume(string name, Vector3 center, Vector3 size)
            {
                var t = Group(name, navBoundary);
                var v = t.gameObject.AddComponent<NavMeshModifierVolume>();
                v.center = center;
                v.size = size;
                v.area = 1;
            }
            NavVolume("West hill boundary", new Vector3(-50f, -5f, 14f), new Vector3(20f, 60f, 52f));
            NavVolume("West outer boundary", new Vector3(-53f, -5f, -22f), new Vector3(14f, 60f, 20f));
            NavVolume("East boundary", new Vector3(53f, -5f, 2f), new Vector3(12f, 60f, 120f));
            NavVolume("North boundary", new Vector3(3.5f, -5f, 52.5f), new Vector3(120f, 60f, 35f));
            NavVolume("South boundary", new Vector3(3.5f, -5f, -39.5f), new Vector3(120f, 60f, 15f));
            NavVolume("Tomb east slope boundary", new Vector3(32f, 7f, 24f), new Vector3(12f, 14f, 12f));
            NavVolume("Stair underside boundary", new Vector3(2.5f, 6.35f, 23.9f), new Vector3(7.0f, .5f, 4.2f));
            surface.BuildNavMesh();
            Save(surface.navMeshData, "CourtyardRebuildNavMesh.asset");

            var checks = new List<string>();
            var eastBank = Group("V2 east bank wayfinding", env);
            var route = new[] { V(29f, -11f), V(31f, -7.5f), V(22.6f, -2.5f, 1f),
                V(23.5f, -5f, .5f), V(36f, -19f, .3f) };
            for (int leg = 1; leg < route.Length; leg++)
            {
                var path = new NavMeshPath();
                bool connected = NavMesh.SamplePosition(route[leg - 1], out var origin, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(route[leg], out var destination, 2f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(origin.position, destination.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete;
                var corners = path.corners;
                float length = 0f;
                for (int corner = 1; corner < corners.Length; corner++)
                    length += Vector3.Distance(corners[corner - 1], corners[corner]);
                bool direct = connected && length <= Vector3.Distance(route[leg - 1], route[leg]) * 1.65f + 2f;
                checks.Add((direct ? "PASS " : "FAIL ") + "V2 east bank leg " + leg + " length=" + length.ToString("F1") + "m");
                if (!direct) continue;
                for (int corner = 1; corner < corners.Length; corner++)
                {
                    var direction = corners[corner] - corners[corner - 1];
                    for (float offset = .65f; offset < direction.magnitude - .4f; offset += .92f)
                    {
                        var point = corners[corner - 1] + direction.normalized * offset;
                        if (!Physics.Raycast(point + Vector3.up * .45f, Vector3.down, out var hit,
                            .85f, 1 << groundLayer, QueryTriggerInteraction.Ignore) || hit.normal.y < .9f) continue;
                        var sett = Shape("East bank directional sett", eastBank, hit.point + hit.normal * .025f,
                            new Vector3(.68f, .07f, .58f), paving);
                        sett.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, hit.normal), hit.normal);
                    }
                }
            }
            Vector3[] targets =
            {
                V(0, -8f), V(-20f, -1f), V(22.6f, -2.5f), V(23.5f, -5f, .5f), V(36f, -19f),
                V(18f, 26f, 7f), V(2.5f, 26.5f, 7f), V(-20f, 26f, 7f), V(18f, -13f),
                V(-33.4f, -4.6f), V(-30f, -1.5f), V(2.5f,13f), V(-24f,12f), V(17f,8f), V(-44f,ForegroundEdge(-44f)+4f), V(-32f,ForegroundEdge(-32f)+4f), V(-18f,ForegroundEdge(-18f)+4f), V(2.5f,27f,7f), V(42f,3f,1f), V(44f,13f,1f),
                V(31f, -7.5f), V(-22f, 24f, 7f), V(-34f, -3f), V(29f, -11f), V(-20f, 7f)
            };
            string[] labels = { "fountain", "camp", "evidence", "inscription", "library", "tomb-terrace", "tomb-front", "loggia", "bridge", "return-door", "checkpoint", "fountain-stair-clearance", "lower-floor-west", "lower-floor-east", "southwest-outer", "southwest-middle", "southwest-plaza-link", "tomb-clear-landing", "chapel-arch-link", "upright-arch-opening", "chapel-front", "loggia-floor", "gate-door", "bridge-east-landing", "camp-tents" };
            for (int i = 0; i < targets.Length; i++)
            {
                var path = new NavMeshPath();
                bool ok = NavMesh.SamplePosition(targets[i], out var destination, 3f, NavMesh.AllAreas) &&
                          NavMesh.CalculatePath(chapter.spawn.position, destination.position, NavMesh.AllAreas, path) &&
                          path.status == NavMeshPathStatus.PathComplete;
                float length = 0;
                if (ok) for (int k = 1; k < path.corners.Length; k++) length += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                checks.Add((ok ? "PASS " : "FAIL ") + labels[i] + " y=" + DestY(targets[i]) + " path=" + length.ToString("F1") + "m");
            }
            // Check the stair axis itself rather than accepting a path that detours around the tomb.
            var stairExit = V(2.5f, 25.2f, 7f);
            var beyondTombFront = V(2.5f, 32f, 7f);
            bool straightExit = NavMesh.SamplePosition(stairExit, out var stairHit, .18f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(beyondTombFront, out var terraceHit, .18f, NavMesh.AllAreas) &&
                !NavMesh.Raycast(stairHit.position, terraceHit.position, out _, NavMesh.AllAreas);
            checks.Add((straightExit ? "PASS " : "FAIL ") + "stairs-straight-exit x=2.5 z=25.2..32.0 y=7");

            foreach(float x in new[]{-44f,-32f,-18f,-4f})
            {
                bool outside=NavMesh.SamplePosition(new Vector3(x,0f,ForegroundEdge(x)-2f),out var outsideHit,.4f,NavMesh.AllAreas);
                checks.Add((outside?"FAIL ":"PASS ")+"outside-railing-no-walkable-shelf x="+x);
            }
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            var overview = CaptureViews();
            EditorSceneManager.SaveScene(scene,ScenePath);
            File.WriteAllText(Evidence+"layout-clearance.txt", "Fountain basin outer radius 3.95m; plaza paving radius 9m (shrunk from 11m so it clears the bridge landing); stone-stairs asset toe z=12.15m, width=6.82m, terrace edge z=24.97m. Lower floor west/east and gap are independently navigation-probed. Upper edge is analytic arc z=14+11*sqrt(1-x*x/1156), y=7m.\n");
            File.WriteAllText(Evidence + "build.txt", string.Join("\n", checks) + "\n" + overview + "\n");
            if (checks.Any(c => c.StartsWith("FAIL"))) { if(Application.isBatchMode) EditorApplication.Exit(1); return; }
            if(Application.isBatchMode) EditorApplication.Exit(0);
            else Debug.Log("COURTYARD_REBUILD_COMPLETE "+Evidence);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            try { File.WriteAllText(Evidence + "build-error.txt", e.ToString()); } catch { }
            if(Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    static string DestY(Vector3 target)
    {
        return NavMesh.SamplePosition(target, out var hit, 4f, NavMesh.AllAreas) ? hit.position.y.ToString("F2") : "none";
    }

    static string CaptureViews()
    {
        var camera = GameObject.Find("CameraRig").GetComponent<Camera>();
        var follow = camera.GetComponent<DemoCamera>();
        var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;
        bool savedOrtho=camera.orthographic,savedFollow=follow.enabled;float savedFov=camera.fieldOfView,savedSize=camera.orthographicSize;
        follow.enabled = false;
        camera.orthographic = false; camera.fieldOfView = 52;
        camera.transform.position = new Vector3(-6f, 22f, -32f);
        camera.transform.LookAt(new Vector3(2f, 2f, 6f));
        Capture(camera, Evidence + "reference.png", 1800, 1000);
        camera.transform.position = new Vector3(-2f, 35f, -48f);
        camera.transform.LookAt(new Vector3(0f, 5f, 12f));
        camera.fieldOfView = 55;
        camera.orthographic = true; camera.orthographicSize = 35f;
        Capture(camera, Evidence + "overview.png", 1800, 1000);
        camera.orthographic = true;
        camera.orthographicSize = 50;
        camera.transform.position = new Vector3(-2f, 100f, 10f);
        camera.transform.rotation = Quaternion.Euler(90, 0, 0);
        Capture(camera, Evidence + "plan.png", 1600, 1400);
        camera.orthographic = false;
        camera.fieldOfView = 55;
        camera.transform.position = new Vector3(-2f, 10f, -24f);
        camera.transform.LookAt(new Vector3(4f, 4f, 14f));
        Capture(camera, Evidence + "plaza.png", 1600, 1000);
        camera.transform.position = new Vector3(28f, 12f, -14f);
        camera.transform.LookAt(new Vector3(6f, 5f, 10f));
        Capture(camera, Evidence + "east.png", 1600, 1000);
        camera.transform.position = new Vector3(-30f, 10f, 2f);
        camera.transform.LookAt(new Vector3(4f, 5f, 16f));
        Capture(camera, Evidence + "west.png", 1600, 1000);
        camera.transform.position = new Vector3(2f, 9f, 6f);
        camera.transform.LookAt(new Vector3(7f, 8f, 20f));
        Capture(camera, Evidence + "tomb.png", 1600, 1000);
        camera.orthographic=false;
        camera.transform.position=new Vector3(-9f,17f,19f);camera.transform.LookAt(new Vector3(2.5f,8f,30f));Capture(camera,Evidence+"tomb-landing.png",1600,1000);
        camera.transform.position=new Vector3(8f,14f,-14f);camera.transform.LookAt(new Vector3(24f,6f,4f));Capture(camera,Evidence+"chapel-group.png",1600,1000);
        camera.transform.position=new Vector3(9f,9f,-5f);camera.transform.LookAt(new Vector3(21f,8f,6f));Capture(camera,Evidence+"chapel-front.png",1600,1000);
        camera.transform.position=new Vector3(48f,9f,-2f);camera.transform.LookAt(new Vector3(41f,5f,6f));Capture(camera,Evidence+"upright-chapel.png",1280,1000);
        camera.transform.position=new Vector3(-34f,8f,-18f);camera.transform.LookAt(new Vector3(-22f,9f,24f));Capture(camera,Evidence+"loggia.png",1600,1000);
        camera.orthographic=false;
        camera.transform.position=new Vector3(-34f,15f,-39f);camera.transform.LookAt(new Vector3(-20f,0f,-20f));
        camera.fieldOfView=55;Capture(camera,Evidence+"southwest.png",1600,1000);
        camera.transform.SetPositionAndRotation(savedPosition,savedRotation);camera.orthographic=savedOrtho;camera.fieldOfView=savedFov;camera.orthographicSize=savedSize;follow.enabled=savedFollow;
        return "captured reference/overview/plan/plaza/east/west/tomb/southwest/loggia";
    }

    static void Capture(Camera camera, string file, int width = 1280, int height = 900)
    {
        foreach (var ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            if (ps.gameObject.activeInHierarchy) ps.Simulate(1.5f, true, true, true);
        var rt = new RenderTexture(width, height, 24);
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }
}
