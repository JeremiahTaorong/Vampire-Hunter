using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.Collections.Generic;

// Only the depth draws for these very large, opaque assets use the reduced meshes.
// Keep the original visible surfaces, physical geometry and navigation intact.
internal sealed class CourtyardShadowBake : IProcessSceneWithReport
{
    const string Folder="Assets/Chapters/Courtyard/RedesignV1/";
    const string Work="Evidence/RC/";
    static readonly string[] Items={"ancient-ruin-c_URP","stone-stairs-fit","balustrade-arch-stone"};
    public int callbackOrder => 50;

    public static void Export()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(CourtyardLibraryConnection.FormalPath);
        foreach(string name in Items)
        {
            var go=GameObject.Find(name);
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;
            Debug.Log($"SHADOW SOURCE {name} {mesh.vertexCount} vertices {mesh.GetIndexCount(0)/3} triangles submeshes={mesh.subMeshCount} world bounds={go.GetComponent<Renderer>().bounds}");
            using(var w=new BinaryWriter(File.Create(Work+name+".source")))
            {
                var vertices=mesh.vertices;
                var tri=mesh.triangles;
                w.Write(vertices.Length); w.Write(tri.Length);
                foreach(var p in vertices) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                foreach(int i in tri) w.Write(i);
            }
        }
    }

    public static void Import()
    {
        foreach(string name in Items)
        {
            string path=Folder+name+" shadows.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh=!mesh;
            if (fresh) mesh=new Mesh {name=name+" shadows"};
            using(var r=new BinaryReader(File.OpenRead(Work+name+".shadow")))
            {
                var vertices=new Vector3[r.ReadInt32()];
                var indices=new int[r.ReadInt32()];
                for(int i=0;i<vertices.Length;i++) vertices[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                for(int i=0;i<indices.Length;i++) indices[i]=r.ReadInt32();
                mesh.Clear();
                mesh.indexFormat=vertices.Length>65534 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices=vertices;
                mesh.triangles=indices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                Debug.Log($"SHADOW RESULT {name} {mesh.vertexCount} vertices {indices.Length/3} triangles {mesh.bounds}");
            }
            if(fresh) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
        }
        AssetDatabase.SaveAssets();
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if(report==null || scene.path!=CourtyardLibraryConnection.FormalPath) return;
        var meshes=Items.ToDictionary(n=>n,n=>AssetDatabase.LoadAssetAtPath<Mesh>(Folder+n+" shadows.asset"));
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Camp blackened iron.mat");
        if(!material) return;
        int replaced=0;
        long before=0,after=0;
        foreach(var root in scene.GetRootGameObjects())
        foreach(var original in root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!original.enabled || original.shadowCastingMode!=ShadowCastingMode.On ||
                !meshes.TryGetValue(original.name,out var proxy) || !proxy) continue;
            var source=original.GetComponent<MeshFilter>().sharedMesh;
            // Leave future art changes alone if the proxy no longer matches.
            if((source.bounds.size-proxy.bounds.size).magnitude>source.bounds.size.magnitude*.02f ||
               (source.bounds.center-proxy.bounds.center).magnitude>source.bounds.size.magnitude*.01f) continue;
            var child=new GameObject(original.name+" silhouette");
            child.layer=original.gameObject.layer;
            child.transform.SetParent(original.transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=proxy;
            var shadow=child.AddComponent<MeshRenderer>();
            shadow.sharedMaterial=material;
            shadow.renderingLayerMask=original.renderingLayerMask;
            shadow.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            shadow.receiveShadows=false;
            shadow.lightProbeUsage=LightProbeUsage.Off;
            shadow.reflectionProbeUsage=ReflectionProbeUsage.Off;
            original.shadowCastingMode=ShadowCastingMode.Off;
            before+=source.GetIndexCount(0)/3;
            after+=proxy.GetIndexCount(0)/3;
            replaced++;
        }
        Debug.Log($"RC SHADOWS {replaced} renderers, {before} to {after} shadow triangles.");
    }
}
