using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

static partial class HeritageLandmarks
{
    const string Glass = Root + "Porch amber glass.mat";
    const string Embers = Root + "Banked coals.mat";
    const string Brass = Root + "Old brass.mat";
    const string Wood = Root + "Camp oak.mat";

    static Mesh Assemble(string file, params Stonework[] pieces)
    {
        var submeshes=pieces.Select(x=>x.Mesh()).ToArray();
        var combined=new Mesh();
        combined.CombineMeshes(submeshes.Select(m=>new CombineInstance{mesh=m,transform=Matrix4x4.identity}).ToArray(),false,true);
        foreach(var part in submeshes) Object.DestroyImmediate(part);
        Debug.Log($"HERITAGE {file} {combined.triangles.Length/3} tris {combined.bounds}");
        return Save(combined,file+".asset");
    }

    static Material Surface(string file, Color colour, float smoothness=.22f, float metal=0, Color emission=default)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing=true };
        m.SetColor("_BaseColor",colour);
        m.SetFloat("_Smoothness",smoothness);
        m.SetFloat("_Metallic",metal);
        if(emission.maxColorComponent>0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",emission);
            m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
        }
        return Save(m,System.IO.Path.GetFileName(file));
    }

    // Joinery in the front elevation. All four corners are in the same local reference as the stonework.
    static void Strip(Stonework m,float x,float y,float endX,float endY,float z,float width,float depth)
    {
        var a=new Vector3(x,y,z);
        var b=new Vector3(endX,endY,z);
        var n=Vector3.Cross(b-a,Vector3.forward).normalized*width*.5f;
        Vector3[] Plane(float d) => new[] {a+n+Vector3.forward*d,b+n+Vector3.forward*d,b-n+Vector3.forward*d,a-n+Vector3.forward*d};
        m.Block(Plane(-depth*.5f),Plane(depth*.5f));
    }

    // The imported gatehouse has two skewed openings and a deep, unlined recess.
    // Keep the playable passage and its trigger clear. All dimensions here are local metres.
    static void Porch(Stonework blocks, Stonework iron, Stonework glass)
    {
        var shader=Shader.Find("Unshriven/Leaded castle glass");
        if(!shader || !shader.isSupported)throw new InvalidOperationException("Castle glass shader unavailable");
        Save(new Material(shader),"Porch amber glass.mat");
        const float offset=-.0574f;
        // The door gets narrower above the spring. Fill both spandrels behind the cut stones.
        blocks.Box(0,2.333f,.147f,2.571f,.345f,.359f);
        for(int row=0;row<14;row++)
        {
            float floor=.314f*row;
            float pitch=.57f;
            // Alternate the joints above the portal, leaving the small opening unobstructed.
            for(int i=-3;i<=3;i++)
            {
                float x=pitch*(i+(row%2)*.5f);
                if(Mathf.Abs(x)>1.93f || (floor<2.24f && Mathf.Abs(x)<1.08f))continue;
                blocks.Box(x,floor+.155f,.118f,.561f,.307f,.273f+.008f*((i+row+3)%4));
            }
        }
        foreach(int sign in new[]{-1,1})
        {
            float X(float r) => offset+sign*r;
            float pier=X(1.858f);
            // Rounded reveal, jointed springers, impost, plinth and shallow tunnel lining.
            for(int j=0;j<9;j++)
            {
                blocks.Box(pier,(j+.5f)*.327f,-2.201f,.535f,.319f,.38f+.025f*(j%2));
                blocks.Box(X(1.702f),(j+.5f)*.327f,-2.415f,.138f,.322f,.143f);
                for(int k=0;k<3;k++)
                    blocks.Box(X(1.708f),(j+.5f)*.327f,-.388f-k*.662f,.33f,.319f,.654f);
            }
            blocks.Box(pier,.122f,-2.21f,.744f,.317f,.646f);
            blocks.Box(pier,.305f,-2.23f,.669f,.083f,.574f);
            blocks.Box(pier,2.914f,-2.225f,.727f,.148f,.558f);
            blocks.Box(pier,2.794f,-2.225f,.637f,.083f,.504f);
            for(int j=0;j<3;j++)
                blocks.Box(X(3.939f),.128f+.258f*j,-2.075f,1.974f,.249f,.303f);
            blocks.Box(X(3.94f),.798f,-2.076f,2.076f,.093f,.466f);
            var a=new Vector3(X(3.201f),.816f,-2.021f);
            var b=new Vector3(X(4.716f),.816f,-2.021f);
            var c=new Vector3(X(4.716f),3.943f,-2.021f);
            var d=new Vector3(X(3.201f),2.659f,-2.021f);
            glass.Quad(a,b,c,d,Vector3.back,true);
            for(int j=0;j<=4;j++)
            {
                float x=X(3.226f+j*.363f), top=2.68f+j*.312f;
                iron.Box(x,(.83f+top)*.5f,-2.05f,j%2==0?.052f:.028f,top-.828f,.062f);
            }
            foreach(float y in new[]{.91f,1.674f,2.537f})
                iron.Box(X(3.951f),y,-2.062f,1.485f,.051f,.063f);
            Strip(iron,a.x,2.636f,c.x,3.916f,-2.051f,.075f,.079f);
            for(int j=0;j<5;j++)
            {
                float x=X(3.112f+.31f*j);
                Strip(blocks,x,2.758f+.275f*j,x+sign*.303f,3.026f+.275f*j,-2.125f,.213f,.248f);
            }
            for(int row=0;row<11;row++)
            {
                float x=X(2.585f);
                blocks.Box(x,.16f+.323f*row,-2.066f,.912f,.315f,.222f+(row%2)*.037f);
                blocks.Box(X(4.887f),.16f+.323f*row,-2.06f,.342f,.315f,.305f);
            }
            blocks.Box(X(2.605f),3.608f,-2.093f,1.058f,.109f,.419f);
            blocks.Box(X(2.559f),3.724f,-2.055f,.917f,.118f,.328f);
            blocks.Box(X(2.58f),.162f,-2.112f,1.067f,.365f,.44f);
            blocks.Box(X(2.554f),.389f,-2.14f,1.06f,.099f,.416f);
        }
        for(int j=0;j<19;j++)
        {
            float a=j*Mathf.PI/19+.0026f,b=(j+1)*Mathf.PI/19-.0026f;
            bool key=j==9;
            Vector3 P(float r,float angle,float z) =>
                new Vector3(offset+r*Mathf.Cos(angle),2.948f+r*.966f*Mathf.Sin(angle),z);
            Vector3[] Ring(float z,float inside,float outside) =>
                new[]{P(inside,a,z),P(inside,b,z),P(outside,b,z),P(outside,a,z)};
            float top=key?2.291f:2.117f;
            blocks.Block(Ring(key?-2.535f:-2.421f-(j%2)*.023f,1.528f,top),Ring(-2.02f,1.528f,top));
            blocks.Block(Ring(-2.399f,1.461f,1.593f),Ring(-2.166f,1.461f,1.593f));
            blocks.Block(Ring(-2.47f,1.566f,1.667f),Ring(-2.376f,1.566f,1.667f));
            for(int k=0;k<3;k++)
                blocks.Block(Ring(-2.018f+k*.666f,1.528f,1.719f),Ring(-1.359f+k*.666f,1.528f,1.719f));
        }
    }

    // The basket fits the original transforms. Its highest rim is still the particle origin.
    static void FireAndStone()
    {
        var frame=new Stonework();
        var coals=new Stonework();
        var trim=new Stonework();
        Vector3 R(float a,float r,float y) => new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r);
        void Wall(Stonework part,int i,float inner,float y,float outer,float top,bool reverse=false)
        {
            float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
            part.Quad(R(a,inner,y),R(b,inner,y),R(b,outer,top),R(a,outer,top),R((a+b)*.5f,top-y,inner-outer)*(reverse?-1:1));
        }
        for(int i=0;i<24;i++)
        {
            Wall(frame,i,.09f,-.94f,.184f,-.94f);
            Wall(frame,i,.184f,-.94f,.19f,-.715f);
            Wall(frame,i,.19f,-.715f,.35f,-.445f);
            Wall(frame,i,.35f,-.445f,.45f,-.098f);
            Wall(frame,i,.45f,-.098f,.46f,.095f);
            Wall(trim,i,.459f,-.06f,.464f,.048f);
            Wall(frame,i,.46f,.091f,.387f,.108f);
            Wall(frame,i,.387f,.108f,.381f,-.093f);
            Wall(coals,i,.411f,-.023f,.0001f,.219f);
            if(i%2==0)
            {
                float a=i*Mathf.PI/12-.074f,b=a+.148f;
                Vector3[] Brace(float y,float r)=> new[]{R(a,r,y),R(b,r,y),R(b,r-.053f,y),R(a,r-.053f,y)};
                frame.Block(Brace(-.53f,.313f),Brace(.049f,.477f));
                frame.Block(Brace(.049f,.477f),Brace(.475f,.507f));
                trim.Block(Brace(.175f,.499f),Brace(.290f,.508f));
            }
        }
        frame.Course(.433f,.521f,.349f,.118f,24);
        trim.Course(.449f,.499f,.467f,.033f,24);
        var random=new System.Random(932);
        for(int j=0;j<41;j++)
        {
            float a=2.4f*j, r=.353f*Mathf.Sqrt(j/41f);
            float h=.19f+.142f*(float)random.NextDouble()-.095f*r;
            var pos=R(a,r,h-.14f);
            (j%3==0?frame:coals).Box(pos.x,pos.y,pos.z,.079f+.045f*(float)random.NextDouble(),h+.066f,.093f);
        }
        Assemble("Wrought fire basket",frame,coals,trim);
        Surface(Embers,new Color(.38f,.078f,.031f),.1f,0,new Color(1.48f,.185f,.021f));
        Surface(Brass,new Color(.62f,.419f,.194f),.43f,.68f);

        var cap=new Stonework();
        Vector3[] Square(float y,float r) => new[] {
            new Vector3(-r,y,-r),new Vector3(r,y,-r),new Vector3(r,y,r),new Vector3(-r,y,r) };
        cap.Block(Square(-.5f,.33f),Square(-.358f,.377f));
        cap.Block(Square(-.358f,.394f),Square(-.215f,.394f));
        cap.Block(Square(-.215f,.356f),Square(.191f,.469f));
        cap.Block(Square(.191f,.493f),Square(.365f,.493f));
        cap.Block(Square(.365f,.5f),Square(.5f,.461f));
        Save(cap.Mesh(),"Bell pier capital.asset");
        var coping=new Stonework();
        coping.Block(Square(-.5f,.5f),Square(-.173f,.5f));
        coping.Block(Square(-.173f,.5f),Square(.5f,.423f));
        Save(coping.Mesh(),"Bevelled pier cap.asset");
    }

    internal static void FinishIronwork(GameObject item)
    {
        string file = item.name=="Pier thick cap" ? "Bell pier capital" :
            item.name=="Pier raised cap rim" ? "Bevelled pier cap" : "Wrought fire basket";
        item.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+file+".asset");
        item.GetComponent<MeshRenderer>().sharedMaterials=(file=="Wrought fire basket" ? new[]{Iron,Embers,Brass} : new[]{Stone})
            .Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
    }
}
