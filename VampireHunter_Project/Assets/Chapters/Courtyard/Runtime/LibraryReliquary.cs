using UnityEngine;
using System.Collections.Generic;

// A chased bronze rose mounted to the west-facing oak leaf. Local +Z faces the reader.
public sealed class LibraryReliquary : MonoBehaviour
{
    Mesh mesh;
    Material[] metals;
    void Awake()
    {
        var door=GameObject.Find("Blood-seal oak door [door_01]");
        if(door && door.TryGetComponent<Renderer>(out var leaf))
        {
            var face=leaf.bounds.center+transform.forward*(leaf.bounds.extents.x+.012f);
            if(Vector3.Distance(face,transform.position)<.8f)transform.position=face;
        }
        // Mount on the clear half of the leaf, away from the projecting bookcase.
        transform.position-=transform.right*.54f;
        transform.localScale=Vector3.one*.73f;
        var v=new List<Vector3>();
        var t=new[]{new List<int>(),new List<int>(),new List<int>()};
        Vector3 Point(float a,float r,float h)=>new Vector3(Mathf.Sin(a)*r,Mathf.Cos(a)*r,h);
        void Quad(int m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){
            int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
            t[m].AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
        }
        void Band(int m,float r,float R,float h,float H,float ripple=0){
            Vector3 P(float a,float rad,float z)=>Point(a,rad*(1+ripple*Mathf.Cos(8*a)),z);
            for(int j=0;j<128;j++){
                float a=j*Mathf.PI/64,b=(j+1)*Mathf.PI/64;
                Quad(m,P(a,r,h),P(a,R,H),P(b,R,H),P(b,r,h));
            }
        }
        Band(0,0,.505f,.045f,.045f,.085f);
        Band(1,.505f,.53f,.045f,-.027f,.085f);
        Band(1,.455f,.47f,.052f,.052f,.085f);
        Band(1,.38f,.395f,.068f,.049f);
        Band(2,.342f,.35f,.052f,.052f);
        for(int i=0;i<8;i++){
            float a=i*Mathf.PI/4;
            foreach(int sign in new[]{-1,1}){
                var root=Point(a,.092f,.081f);var tip=Point(a,.366f,.073f);
                var wing=Point(a+.29f*sign,.225f,.058f);
                var ridge=Point(a,.235f,.104f);
                if(sign>0) Quad(1,root,ridge,tip,wing);else Quad(1,wing,tip,ridge,root);
            }
            Quad(2,Point(a,.397f,.064f),Point(a-.055f,.459f,.073f),Point(a,.521f,.062f),Point(a+.055f,.459f,.073f));
        }
        Band(1,.105f,.139f,.102f,.071f);
        Band(2,0,.105f,.157f,.102f);
        mesh=new Mesh{name="Voss • eightfold seal",subMeshCount=3};
        mesh.SetVertices(v);
        for(int i=0;i<3;i++)mesh.SetTriangles(t[i],i);
        mesh.RecalculateBounds(); mesh.RecalculateNormals();
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        Material Alloy(Color c,float metal){
            var mat=new Material(shader);mat.color=c;mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",.52f);
            mat.SetFloat("_Cull",0);return mat;
        }
        metals=new[]{Alloy(new Color(.145f,.055f,.043f),.48f),Alloy(new Color(.72f,.48f,.22f),.6f),Alloy(new Color(.56f,.02f,.027f),.15f)};
        metals[2].EnableKeyword("_EMISSION");metals[2].SetColor("_EmissionColor",new Color(.82f,.021f,.011f));
        gameObject.AddComponent<MeshRenderer>().sharedMaterials=metals;
    }
    void OnDestroy(){if(mesh)Destroy(mesh);if(metals!=null)foreach(var m in metals)Destroy(m);}
}
