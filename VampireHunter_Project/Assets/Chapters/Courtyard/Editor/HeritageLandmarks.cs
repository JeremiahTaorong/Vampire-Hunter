using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Pre-bake the small architectural details to avoid rebuilding geometry on scene load.
static partial class HeritageLandmarks
{
    const string Root = "Assets/Chapters/Courtyard/RedesignV1/";
    const string Imported = "Assets/Chapters/ThroneRoom/Generated/Materials/M_Imported_";
    const string Door = "Assets/Chapters/ThroneRoom/ThirdParty/PolyHaven/large_castle_door/large_castle_door_2k.fbx";
    const string GateMesh = "Ironbound mountain gate";
    const string Stone = Imported + "MedievalMasonry.mat";
    const string DoorSurface = Imported + "CastleDoor.mat";
    const string Iron = Root + "Camp blackened iron.mat";

    sealed class Stonework
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> faces = new List<int>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, bool aligned=false)
        {
            int start=vertices.Count;
            float w = Vector3.Distance(a,b)*.48f;
            float h = Vector3.Distance(b,c)*.48f;
            var offset = aligned ? Vector2.zero : new Vector2((start/4 % 7)*.17f,(start/4 % 9)*.12f);
            vertices.AddRange(new[] {a,b,c,d});
            uv.AddRange(new[] { offset,offset+new Vector2(w,0),offset+new Vector2(w,h),offset+new Vector2(0,h) });
            int[] order = Vector3.Dot(Vector3.Cross(b-a,c-a),outwards)>0
                ? new[]{0,1,2,0,2,3} : new[]{0,2,1,0,3,2};
            foreach(int id in order) faces.Add(start+id);
        }

        // Two corresponding rings of a convex block. Independent UVs preserve grain on risers.
        public void Block(Vector3[] a,Vector3[] b)
        {
            Vector3 centre=Vector3.zero;
            for(int i=0;i<4;i++) centre+=(a[i]+b[i])*.125f;
            Quad(a[0],a[1],a[2],a[3],a[0]-centre);
            Quad(b[0],b[1],b[2],b[3],b[0]-centre);
            for(int i=0;i<4;i++)
            {
                int j=(i+1)%4;
                Quad(a[i],a[j],b[j],b[i],(a[i]+b[j])*.5f-centre);
            }
        }

        public void Box(float x,float y,float z,float w,float h,float d)
        {
            Vector3[] Corners(float depth) => new[] {
                new Vector3(x-w/2,y-h/2,depth),new Vector3(x+w/2,y-h/2,depth),
                new Vector3(x+w/2,y+h/2,depth),new Vector3(x-w/2,y+h/2,depth) };
            Block(Corners(z-d/2),Corners(z+d/2));
        }

        public void Course(float inner,float outer,float floor,float height,int count,float offset=0)
        {
            for(int k=0;k<count;k++)
            {
                float a=(k+offset)*Mathf.PI*2/count+.0018f;
                float b=(k+1+offset)*Mathf.PI*2/count-.0018f;
                Vector3 R(float angle,float radius,float y) => new Vector3(Mathf.Sin(angle)*radius,y,Mathf.Cos(angle)*radius);
                Vector3[] CourseAt(float y) => new[] { R(a,inner,y),R(b,inner,y),R(b,outer,y),R(a,outer,y) };
                Block(CourseAt(floor),CourseAt(floor+height));
            }
        }

        public Mesh Mesh()
        {
            var mesh=new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static T Save<T>(T value,string file) where T: Object
    {
        value.name=System.IO.Path.GetFileNameWithoutExtension(file);
        var existing=AssetDatabase.LoadAssetAtPath<T>(Root+file);
        if (!existing) { AssetDatabase.CreateAsset(value,Root+file); return value; }
        EditorUtility.CopySerialized(value,existing);
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(value);
        return existing;
    }

    static void Gate()
    {
        var ashlar=new Stonework();
        var metal=new Stonework();
        // Segmental arch and alternating jambs flank the original 1.56 x 2.20 m threshold.
        const float spring=1.42f;
        foreach(int sign in new[]{-1,1})
        {
            for(int j=0;j<5;j++)
                ashlar.Box(sign*1.051f,(j+.5f)*.284f,-.024f,.502f,.277f,.49f+(j%2)*.034f);
            ashlar.Box(sign*1.051f,1.42f,-.03f,.60f,.11f,.59f);
            ashlar.Box(sign*1.051f,.099f,-.03f,.611f,.232f,.61f);
            float x=1.45f*sign;
            // The wall-mounted lamps keep their existing emissive panes and spot light.
            metal.Box(x,1.706f,-.34f,.23f,.039f,.23f);
            metal.Box(x,1.87f,-.16f,.10f,.10f,.32f);
            metal.Box(x,1.86f,-.07f,.28f,.53f,.055f);
            foreach(float dx in new[]{-.069f,.069f})
            foreach(float dz in new[]{-.069f,.069f})
                metal.Box(x+dx,1.85f,-.34f+dz,.018f,.26f,.018f);
            for(int row=0;row<8;row++)
            {
                float width=(row%2==0?.62f:.59f);
                ashlar.Box(sign*1.59f,(row+.5f)*.365f,.046f,width,.359f,.295f);
            }
        }
        for(int j=0;j<17;j++)
        {
            float a=j*Mathf.PI/17+.0035f,b=(j+1)*Mathf.PI/17-.0035f;
            bool key=j==8;
            float outer=key?1.44f:1.31f;
            Vector3 Point(float r,float angle,float z) => new Vector3(Mathf.Cos(angle)*r,spring+Mathf.Sin(angle)*r,z);
            Vector3[] Wedge(float z) => new[]{Point(.80f,a,z),Point(.80f,b,z),Point(outer,b,z),Point(outer,a,z)};
            ashlar.Block(Wedge(key?-.38f:-.27f-(j%2)*.027f),Wedge(.235f));
        }
        var glazing = new Stonework();
        Porch(ashlar,metal,glazing);
        var source=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Door));
        source.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        source.transform.localScale=Vector3.one;
        var pieces=new List<CombineInstance>();
        foreach(var f in source.GetComponentsInChildren<MeshFilter>())
        {
            f.transform.localRotation=Quaternion.Euler(-90,0,0);
            // The model's frame is centred at +44 mm, with the origin at the sill.
            var fit=Matrix4x4.TRS(new Vector3(-.037f,-.017f,-.125f),Quaternion.identity,new Vector3(.827f,.775f,.91f));
            pieces.Add(new CombineInstance {mesh=f.sharedMesh,transform=fit*f.transform.localToWorldMatrix});
        }
        var door=new Mesh();
        door.CombineMeshes(pieces.ToArray(),true,true);
        Object.DestroyImmediate(source);
        var all=new Mesh();
        var parts=new[]{ashlar.Mesh(),door,metal.Mesh(),glazing.Mesh()};
        all.CombineMeshes(parts.Select(m=>new CombineInstance{mesh=m,transform=Matrix4x4.identity}).ToArray(),false,true);
        Debug.Log($"GATE BAKE {door.bounds} total {all.triangles.Length/3} triangles");
        foreach(var m in parts) Object.DestroyImmediate(m);
        Save(all,GateMesh+".asset");
    }

    static void Fountain()
    {
        var basin=new Stonework();
        basin.Course(3.31f,3.88f,.016f,.165f,38);
        basin.Course(3.31f,3.785f,.18f,.307f,38,.5f);
        basin.Course(3.31f,3.785f,.487f,.273f,38);
        basin.Course(3.29f,3.865f,.76f,.06f,38,.5f);
        Save(basin.Mesh(),"Fountain ashlar.asset");
        var coping=new Stonework();
        coping.Course(3.23f,3.95f,.818f,.142f,44);
        coping.Course(3.265f,3.919f,.96f,.034f,44);
        Save(coping.Mesh(),"Fountain capstones.asset");
        var part=new Stonework();
        part.Course(.1f,.48f,2.148f,.10f,12);
        part.Course(.1f,.60f,2.384f,.127f,12,.5f);
        part.Course(.1f,.722f,2.51f,.204f,12);
        Save(part.Mesh(),"Fountain spring stone.asset");
        // Constant horizontal velocity, gravity vertically, with a narrowing jet.
        var jet = new Mesh();
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        const int slices=24, sides=8;
        for(int j=0;j<=slices;j++)
        {
            float t=(float)j/slices;
            var p=new Vector3(0,2.20f+.64f*t-2.44f*t*t, .43f+1.61f*t);
            var up=new Vector3(0,1.61f,4.88f*t-.64f).normalized;
            float radius=.033f/Mathf.Sqrt(1+1.45f*t*t);
            for(int k=0;k<=sides;k++)
            {
                float a=k*2*Mathf.PI/sides;
                int i=v.Count;
                v.Add(p+radius*(Vector3.right*Mathf.Sin(a)+up*Mathf.Cos(a)));
                uv.Add(new Vector2((float)k/sides,t));
                if(j>0&&k>0) triangles.AddRange(new[]{i,i-1,i-sides-2,i,i-sides-2,i-sides-1});
            }
        }
        jet.SetVertices(v); jet.SetUVs(0,uv); jet.SetTriangles(triangles,0);
        jet.RecalculateNormals(); jet.RecalculateBounds();
        Save(jet,"Fountain parabolic jet.asset");
        var shader=Shader.Find("Unshriven/Fountain flow");
        if(!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported fountain surface");
        foreach(bool stream in new[]{false,true})
        {
            var mat=new Material(shader);
            mat.SetFloat("_Jet",stream?1:0);
            mat.enableInstancing=true;
            Save(mat,stream?"Fountain flowing spray.mat":"Fountain ripples.mat");
        }
    }

    public static void BakeGate()
    {
        Gate();
        AssetDatabase.SaveAssets();
    }

    public static void Bake()
    {
        Gate();
        Fountain();
        FireAndStone();
        Investigation();
        AssetDatabase.SaveAssets();
    }

    internal static void FinishGate(Transform gate)
    {
        foreach(Transform part in gate)
        {
            if (part.name=="Iron crossbar" || part.name=="Oak gate stave" || part.name=="Stone jamb")
                part.gameObject.SetActive(false);
            if(part.name!="Cut stone arch") continue;
            part.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+GateMesh+".asset");
            part.GetComponent<Renderer>().sharedMaterials=new[]{ Stone,DoorSurface,Iron,Glass }
                .Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
        }
    }

    internal static void FinishBasin(Transform environment, Transform decor, Vector3 centre)
    {
        foreach(Transform part in environment)
        {
            string mesh = part.name=="Fountain basin wall" ? "Fountain ashlar" :
                part.name=="Fountain coping" ? "Fountain capstones" :
                part.name=="Fountain capital" ? "Fountain spring stone" : null;
            if(mesh!=null)
            {
                part.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+mesh+".asset");
                part.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Stone);
                part.position=centre;
            }
            if(part.name=="Fountain water")
                part.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"Fountain ripples.mat");
        }
        int count=0;
        foreach(Transform t in decor)
        {
            if(t.name!="PLACEHOLDER_Fountain jet") continue;
            t.name="Fountain arc";
            t.SetPositionAndRotation(centre,Quaternion.Euler(0,60*count++,0));
            t.localScale=Vector3.one;
            t.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"Fountain parabolic jet.asset");
            t.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"Fountain flowing spray.mat");
        }
    }
}
