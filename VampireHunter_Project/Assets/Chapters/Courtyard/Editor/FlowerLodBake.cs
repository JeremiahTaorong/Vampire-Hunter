using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

static class FlowerLodBake
{
    const string BasePath = "Assets/Chapters/Courtyard/ThirdParty/Flowers20261125/";
    const string Work = "Evidence/RC/";
    public static void Export()
    {
        var source = AssetDatabase.LoadAllAssetsAtPath(BasePath+"fbx/Geranium.fbx").OfType<Mesh>().Single();
        Debug.Log($"LOD SOURCE {source.name} {source.vertexCount} {source.triangles.Length/3} {source.bounds}");
        var v = source.vertices;
        var uv = source.uv;
        var tri = source.triangles;
        using(var w = new BinaryWriter(File.Create(Work+"flower.bin")))
        {
            w.Write(v.Length); w.Write(tri.Length);
            for(int i=0;i<v.Length;i++)
            {
                w.Write(v[i].x); w.Write(v[i].y); w.Write(v[i].z);
                w.Write(uv[i].x); w.Write(uv[i].y);
            }
            foreach(int index in tri) w.Write(index);
        }
    }

    static Vector3 Read3(BinaryReader reader) => new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
    static Mesh Import(int level)
    {
        string name = "GeraniumLOD" + level;
        var path = BasePath+"prefabs/Upright/"+name+".asset";
        using (var reader = new BinaryReader(File.OpenRead(Work+"lod"+level+".bin")))
        {
            var vertices = new Vector3[reader.ReadInt32()];
            var triangles = new int[reader.ReadInt32()];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                vertices[i]=Read3(reader);
                normals[i]=Read3(reader);
                uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
            }
            for(int i=0;i<triangles.Length;i++) triangles[i]=reader.ReadInt32();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = !mesh;
            if (create) mesh = new Mesh { name=name };
            mesh.Clear();
            mesh.vertices=vertices; mesh.uv=uv; mesh.normals=normals; mesh.triangles=triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Debug.Log($"LOD IMPORT {name} {triangles.Length/3} triangles {mesh.bounds}");
            if (create) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    public static void Bake()
    {
        string path=BasePath+"prefabs/Upright/Geranium.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var material=AssetDatabase.LoadAllAssetsAtPath("Assets/Chapters/Courtyard/Scenes/Courtyard_ReferenceFlowerGlow.asset")
                .OfType<Material>().Single(m=>m.name=="Reference violet glowing petals");
            var high=root.transform.Find("Original upright Geranium");
            var group=root.GetComponent<LODGroup>();
            if (!group) group=root.AddComponent<LODGroup>();
            var levels=new LOD[3];
            levels[0]=new LOD(.19f,new Renderer[]{high.GetComponent<MeshRenderer>()});
            for(int level=1;level<=2;level++)
            {
                var mesh=Import(level);
                var t=root.transform.Find(mesh.name);
                if(!t)t=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                t.SetParent(root.transform,false);
                t.localPosition=high.localPosition;
                t.localRotation=high.localRotation;
                t.localScale=high.localScale;
                t.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=t.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                levels[level]=new LOD(level == 1 ? .065f : .004f,new Renderer[]{renderer});
            }
            group.SetLODs(levels);
            group.RecalculateBounds();
            PrefabUtility.SaveAsPrefabAsset(root,path,out var ok);
            if(!ok) throw new IOException("Geranium LOD save failed");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }
}
