using UnityEngine;
using UnityEngine.Rendering;

// Scenery only: no colliders, navmesh sources, chapter triggers or new interaction sites.
public sealed partial class Room06World
{
    void BuildValley()
    {
        Material crag=Shade(kit.stone,"Wet basalt","3C4653");
        Material ridge=Shade(kit.plain,"Distant slate","42506A");
        Material fir=Shade(kit.plain,"Silver fir silhouettes","182730");
        Material slate=Shade(kit.plain,"Weathered spire lead","26283A");
        Material glass=Shade(kit.plain,"Distant votive windows","F49B51",2.4f);
        var rng=new System.Random(4317);
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
        // Different radii for the long and short arms of the cloister.
        for(int band=0;band<3;band++)
        {
            var m=new Room06WorldMesh();
            const int count=112;
            Vector3 Point(int index)
            {
                float a=(index%count)*Mathf.PI*2/count;
                float x=Mathf.Sin(a),z=Mathf.Cos(a);
                float n=Mathf.PerlinNoise(8+x*5+band*17,4+z*5);
                float distance=band==0 ? 39 : band==1 ? 61 : 101;
                float height=band==0 ? -7+n*11 : band==1 ? 1+n*18 : 5+n*39;
                return P(x*(distance+9*n),height,z*(distance+18+13*n));
            }
            for(int i=0;i<count;i++)
            {
                var a=Point(i);var b=Point(i+1);
                Vector3 Foot(Vector3 v,float r,float y)=>P(v.x*r,y,v.z*r);
                float Drop(Vector3 v)=>4+Mathf.PerlinNoise(33+v.x*.35f,12+v.z*.32f)*9;
                var l=Foot(a,.9f,a.y-Drop(a));var r=Foot(b,.9f,b.y-Drop(b));
                var normal=-(a+b).normalized;
                var mat=band==2?ridge:crag;
                m.Tri(a,l,b,mat,normal);m.Tri(b,l,r,mat,normal);
                m.Quad(l,Foot(l,.86f,-40),Foot(r,.86f,-40),r,mat,normal);
                if(band==2)continue;
                int trees=band==0?2:1;
                for(int j=0;j<trees;j++)
                {
                    Vector3 root=Vector3.Lerp(a,b,(j+Range(.05f,.94f))/trees);
                    root.y-=1.2f;
                    float height=Range(3.6f,11f);
                    Pine(m,root,height,fir,rng);
                }
            }
            Background(m,"Ravine • "+band);
        }
        // A broken viaduct along the west ravine, with visible gaps in the arches.
        var arcade=new Room06WorldMesh();
        arcade.FrameAt(P(-35,-6,-5),90);
        for(int i=-6;i<=6;i++)
        {
            float x=i*7;
            arcade.Block(x,-4,0,2.1f,21,3.4f,shadeStone);
            arcade.Block(x,6.15f,0,2.55f,.5f,3.95f,foundation);
            if(i==6 || i==-3 || i==2)continue;
            for(int j=0;j<14;j++)
            {
                Vector2 A(int k,float rad)
                {
                    float t=k*Mathf.PI/14;
                    return new Vector2(x+3.5f+rad*Mathf.Cos(t),6.4f+rad*Mathf.Sin(t));
                }
                arcade.CarvedBlock(A(j,2.56f),A(j,3.52f),A(j+1,3.52f),A(j+1,2.56f),0,3.4f,foundation);
                arcade.CarvedBlock(A(j,3.52f),new Vector2(A(j,3.52f).x,10),
                    new Vector2(A(j+1,3.52f).x,10),A(j+1,3.52f),0,3.15f,shadeStone);
            }
            arcade.Block(x+3.5f,10,0,7,.4f,3.72f,foundation);
        }
        Background(arcade,"Old processional way");
        var abbey=new Room06WorldMesh();
        void Belfry(float x,float z,float height,float width)
        {
            abbey.FrameAt(P(x,0,z),Mathf.Atan2(-x,-z)*Mathf.Rad2Deg);
            abbey.Block(0,height*.5f-5,0,width,height+10,width,foundation);
            float w=width*.5f;
            foreach(float s in new[]{-1f,1f})
            foreach(float t in new[]{-1f,1f})
            {
                abbey.Block(s*w,height*.48f,t*w,.48f,height*1.06f,.48f,shadeStone);
                abbey.Column(P(s*w,height,t*w),.52f,.025f,width*.88f,6,slate);
            }
            foreach(float y in new[]{height,height-4.6f,height-5.1f})
                abbey.Block(0,y,0,width+.6f,.32f,width+.6f,edge);
            for(int side=0;side<4;side++)
            {
                var saved=abbey.Frame;
                abbey.Frame*=Matrix4x4.Rotate(Quaternion.Euler(0,side*90,0));
                for(int j=-1;j<=1;j++)
                {
                    float u=j*width*.235f;
                    var color=Range(0,1)>.55f?glass:slate;
                    abbey.Block(u,height-2.6f,w+.03f,width*.112f,2.22f,.05f,color);
                    abbey.Tri(P(u-width*.056f,height-1.49f,w+.05f),P(u,height-.89f,w+.05f),P(u+width*.056f,height-1.49f,w+.05f),color,Vector3.forward);
                    abbey.Block(u,height-2.7f,w+.08f,width*.13f,.09f,.1f,iron);
                }
                abbey.Frame=saved;
            }
            abbey.Column(P(0,height+.05f,0),width*.77f,.045f,width*1.9f,8,slate);
            float tip=height+width*1.9f;
            abbey.Block(0,tip+.6f,0,.12f,2,.12f,iron);abbey.Block(0,tip+.98f,0,1.05f,.12f,.12f,iron);
        }
        Belfry(-35,-19,10,4.8f); Belfry(-35,23,15,5.6f);
        Belfry(28,28,16,6.3f); Belfry(34,20,10,4.3f);
        Belfry(24,-26,11,4.2f);Belfry(-15,54,16,6);Belfry(-7,59,11,4.3f);
        Belfry(19,-61,12,5.7f);Belfry(34,-54,16,6.8f);
        Background(abbey,"The nine bell towers");
        var near=new Room06WorldMesh();
        // Broken branches below the low walls give the foreground some parallax.
        foreach(int side in new[]{-1,1})
        for(int i=0;i<24;i++)
        {
            float z=i<12?Range(-48,-17):Range(18,46);
            Pine(near,P(side*Range(14,29),-6,z),Range(7,15),fir,rng);
        }
        Background(near,"Ravine • foreground firs");
    }
    static void Pine(Room06WorldMesh mesh,Vector3 origin,float height,Material mat,System.Random rng)
    {
        mesh.Column(origin,height*.022f,height*.006f,height*.77f,5,mat);
        float turn=(float)rng.NextDouble()*6.28f;
        float spread=.92f+.33f*(float)rng.NextDouble();
        for(int tier=0;tier<8;tier++)
        {
            float t=tier/8f;
            float y=height*(.16f+.77f*t);
            float w=height*(.185f-.162f*t)*spread;
            var tip=origin+Vector3.up*(y+height*(.18f-.016f*t));
            var joint=origin+Vector3.up*(y+.039f*height);
            for(int j=0;j<8;j++)
            {
                float a=j*.785398f+t*3.8f+turn;
                var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Vector3.Cross(d,Vector3.up)*w*.51f;
                var branch=origin+Vector3.up*y+d*w*(.65f+(float)rng.NextDouble()*.5f);
                var end=branch-Vector3.up*(w*(float)rng.NextDouble()*.56f);
                var toe=Vector3.Lerp(end,joint,.34f);
                mesh.Tri(tip,toe-side,end,mat,d);
                mesh.Tri(tip,end,toe+side,mat,d);
                mesh.Tri(toe-side,joint,end,mat,-Vector3.up);
                mesh.Tri(end,joint,toe+side,mat,-Vector3.up);
            }
        }
    }
    void Background(Room06WorldMesh mesh,string title)
    {
        Commit(mesh,title);
        var renderer=scenery.transform.Find(title).GetComponent<MeshRenderer>();
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }
}
