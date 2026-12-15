using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Build render meshes in metres, then bake into the scale of each existing prop.
// The table keeps its original BoxCollider and other props remain decoration only.
static class CampTimberBake
{
    const string Root = "Assets/Chapters/Courtyard/RedesignV1/";
    const string Wood = Root + "Camp oak.mat";
    const string Iron = Root + "Camp blackened iron.mat";

    sealed class Joinery
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] indices = { new List<int>(), new List<int>() };
        readonly Vector3 scale;
        public Joinery(float x, float y, float z) { scale = new Vector3(1/x,1/y,1/z); }

        void Side(Vector3 centre, Vector3 u, Vector3 v, int slot)
        {
            if (v.sqrMagnitude > u.sqrMagnitude) { var temp = u; u = v; v = -temp; }
            int n = vertices.Count;
            float x = .124f * (n/4 % 7), y = .164f * (n/4 % 5);
            for (int i=0; i<4; i++)
            {
                float a = i == 1 || i == 2 ? 1 : 0;
                float b = i >= 2 ? 1 : 0;
                vertices.Add(Vector3.Scale(centre + (a-.5f)*u + (b-.5f)*v, scale));
                uv.Add(new Vector2(x+a*u.magnitude*.57f, y+b*v.magnitude*.48f));
            }
            indices[slot].AddRange(new[]{ n,n+1,n+2, n,n+2,n+3 });
        }

        public void Beam(Vector3 position, Vector3 size, float yaw=0, float roll=0, int slot=0)
        {
            var q = Quaternion.Euler(0,yaw,roll);
            var u=q*Vector3.right*size.x; var v=q*Vector3.up*size.y; var w=q*Vector3.forward*size.z;
            Side(position+w*.5f, u,v,slot); Side(position-w*.5f,-u,v,slot);
            Side(position+u*.5f, v,w,slot); Side(position-u*.5f,-v,w,slot);
            Side(position+v*.5f, w,u,slot); Side(position-v*.5f,-w,u,slot);
        }

        public void Save(string name)
        {
            var path=Root+name+".asset";
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh=!m;
            if (fresh) m=new Mesh { name=name };
            m.Clear();
            m.SetVertices(vertices); m.SetUVs(0,uv);
            m.subMeshCount=2;
            for(int i=0;i<2;i++) m.SetTriangles(indices[i],i);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(m,path);
            else EditorUtility.SetDirty(m);
            Debug.Log($"CAMP MESH {name} {m.triangles.Length/3} tris {m.bounds}");
        }
    }

    public static void Bake()
    {
        MakeMaterial(Wood,false);
        MakeMaterial(Iron,true);
        var crate=new Joinery(.8f,.7f,.8f);
        for (int i=0; i<4; i++)
        {
            float yaw=i*90;
            var q=Quaternion.Euler(0,yaw,0);
            for(int j=0;j<5;j++)
                crate.Beam(q*new Vector3(0,(j-2)*.119f,.341f),new Vector3(.69f,.116f,.037f),yaw);
            foreach (int sign in new[]{-1,1})
            {
                crate.Beam(q*new Vector3(0,.31f*sign,.358f),new Vector3(.71f,.078f,.07f),yaw);
                crate.Beam(q*new Vector3(.326f*sign,0,.368f),new Vector3(.078f,.542f,.05f),yaw);
                foreach (int side in new[]{-1,1})
                    crate.Beam(q*new Vector3(.312f*side,.31f*sign,.394f),new Vector3(.023f,.023f,.01f),yaw,45,1);
            }
            crate.Beam(q*new Vector3(0,0,.375f),new Vector3(.714f,.068f,.029f),yaw,i%2==0?43:-43);
            crate.Beam(q*new Vector3(.36f,0,.36f),new Vector3(.05f,.698f,.05f),yaw,0,1);
        }
        for(int j=0;j<6;j++)
            crate.Beam(new Vector3(0,.32f,(j-2.5f)*.106f),new Vector3(.649f,.046f,.103f));
        crate.Save("Bound supply crate");

        var top=new Joinery(2.8f,.14f,1.5f);
        for(int i=0;i<7;i++)
        {
            float z=(i-3)*.214f;
            top.Beam(new Vector3(0,0,z),new Vector3(2.8f,.14f,.209f));
            foreach(float x in new[]{-1.1f,1.1f})
                top.Beam(new Vector3(x,.071f,z),new Vector3(.026f,.009f,.026f),45,0,1);
        }
        top.Save("Oak camp tabletop");

        var stand=new Joinery(.18f,.9f,1.3f);
        foreach(int sign in new[]{-1,1})
        {
            stand.Beam(new Vector3(0,0,.43f*sign),new Vector3(.85f,.123f,.158f),90,90+sign*12);
            stand.Beam(new Vector3(0,sign*.386f,0),new Vector3(.18f,.12f,1.3f));
            stand.Beam(new Vector3(0,-.32f,.50f*sign),new Vector3(.171f,.064f,.163f),0,0,1);
        }
        stand.Beam(new Vector3(0,-.14f,0),new Vector3(.10f,.08f,.9f));
        stand.Save("Camp trestle");

        var bench=new Joinery(.4f,.12f,2.4f);
        foreach(int sign in new[]{-1,1})
        {
            bench.Beam(new Vector3(sign*.101f,0,0),new Vector3(.196f,.12f,2.4f));
            bench.Beam(new Vector3(0,-.236f,.874f*sign),new Vector3(.363f,.368f,.11f));
            foreach(float x in new[]{-.11f,.11f})
                bench.Beam(new Vector3(x,.061f,.874f*sign),new Vector3(.019f,.009f,.019f),45,0,1);
        }
        bench.Beam(new Vector3(0,-.26f,0),new Vector3(.068f,.074f,1.82f));
        bench.Save("Oak camp bench");
        AssetDatabase.SaveAssets();
    }

    static void MakeMaterial(string path, bool metal)
    {
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        bool fresh=!m;
        if(fresh) m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.enableInstancing=true;
        m.SetFloat("_Metallic",metal?.64f:0f);
        m.SetFloat("_Smoothness",metal?.42f:.2f);
        m.SetColor("_BaseColor",metal?new Color(.24f,.213f,.20f):new Color(.91f,.78f,.65f));
        if(!metal)
        {
            const string src="Assets/Viking Village/Textures/wood_tiled_02_";
            m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(src+"a.tif"));
            m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(src+"n.tif"));
            m.SetFloat("_BumpScale",.48f);
            m.EnableKeyword("_NORMALMAP");
        }
        if (fresh) AssetDatabase.CreateAsset(m,path);
        else EditorUtility.SetDirty(m);
    }

    internal static void Apply(GameObject obj, string name)
    {
        var m=AssetDatabase.LoadAssetAtPath<Mesh>(Root+name+".asset");
        if (!m) throw new InvalidOperationException("Run CampTimberBake.Bake first.");
        obj.GetComponent<MeshFilter>().sharedMesh=m;
        obj.GetComponent<MeshRenderer>().sharedMaterials=new[] {
            AssetDatabase.LoadAssetAtPath<Material>(Wood), AssetDatabase.LoadAssetAtPath<Material>(Iron) };
    }
}
