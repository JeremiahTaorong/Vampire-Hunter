using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Bake complete, rotatable exhibits. The world object and inspection camera see the same geometry.
static partial class HeritageLandmarks
{
    const string Props="Assets/Chapters/Courtyard/Resources/";
    const string Slate=Root+"Inscribed slate.mat";
    const string Chalk=Root+"Bone and chalk.mat";
    const string Wax=Root+"Garnet wax.mat";
    const string Tarnish=Root+"Chased silver.mat";

    static void Exhibit(string name, params (Stonework geo,string material)[] parts)
    {
        var mesh=Assemble(name,parts.Select(p=>p.geo).ToArray());
        var temp=new GameObject(name);
        try
        {
            temp.AddComponent<MeshFilter>().sharedMesh=mesh;
            var materials=parts.Select(p=>AssetDatabase.LoadAssetAtPath<Material>(p.material)).ToArray();
            if(materials.Any(m=>!m))throw new InvalidOperationException("Missing surface for "+name);
            temp.AddComponent<MeshRenderer>().sharedMaterials=materials;
            if(!PrefabUtility.SaveAsPrefabAsset(temp,Props+name+".prefab"))throw new InvalidOperationException(name);
        }
        finally { Object.DestroyImmediate(temp); }
    }

    static void Stud(Stonework geo,float x,float y,float z,float r,float h,int count=8,float wobble=0)
    {
        Vector3 Point(int k,float size,float depth)
        {
            float a=k*2*Mathf.PI/count;
            float t=size*(1+wobble*Mathf.Cos(5*a));
            return new Vector3(x+t*Mathf.Sin(a),y+t*Mathf.Cos(a),depth);
        }
        for(int j=0;j<count;j++)
        {
            var a=Point(j,r,z);
            var b=Point(j+1,r,z);
            var c=Point(j+1,r*.9f,z-h);
            var d=Point(j,r*.9f,z-h);
            geo.Quad(a,b,c,d,(b+a)*.5f-new Vector3(x,y,z));
            geo.Quad(d,c,Point(j+1,.0001f,z-h),Point(j,.0001f,z-h),Vector3.back);
        }
    }

    static void Book(Stonework lines,float cx,float cy,float z,float scale)
    {
        foreach(int side in new[]{-1,1})
        {
            float x=cx+side*.156f*scale;
            void Line(float a,float b,float c,float d,float weight) =>
                Strip(lines,a,b,c,d,z,weight*scale,.008f*scale);
            Line(cx,cy-.078f*scale,x,cy-.039f*scale,.018f);
            Line(cx,cy+.049f*scale,x,cy+.09f*scale,.013f);
            Line(x,cy-.045f*scale,x,cy+.092f*scale,.014f);
            for(int i=0;i<2;i++)
                Line(cx+.026f*scale*side,cy+(i*.034f-.019f)*scale,
                    x-.031f*scale*side,cy+(i*.034f+.009f)*scale,.007f);
        }
        lines.Box(cx,cy-.018f*scale,z-.002f*scale,.014f*scale,.149f*scale,.008f*scale);
    }

    static void Ledger()
    {
        var oak=new Stonework();
        var iron=new Stonework();
        var bronze=new Stonework();
        var wax=new Stonework();
        var chalk=new Stonework();
        var slate=new Stonework();
        oak.Box(0,0,0,.421f,.297f,.025f);
        slate.Box(0,0,-.014f,.378f,.249f,.01f);
        foreach(int side in new[]{-1,1})
        {
            oak.Box(0,.134f*side,-.016f,.426f,.031f,.018f);
            oak.Box(.196f*side,0,-.016f,.033f,.238f,.018f);
            bronze.Box(0,.119f*side,-.026f,.362f,.003f,.003f);
            bronze.Box(.179f*side,0,-.026f,.003f,.236f,.003f);
            iron.Box(.131f*side,0,.014f,.027f,.29f,.006f);
            foreach(int end in new[]{-1,1})
            {
                iron.Box(.175f*side,.136f*end,-.027f,.077f,.025f,.006f);
                iron.Box(.2f*side,.112f*end,-.027f,.024f,.046f,.006f);
                Stud(bronze,.198f*side,.134f*end,-.030f,.006f,.004f);
                Stud(bronze,.146f*side,.135f*end,-.030f,.0038f,.003f);
                Stud(bronze,.131f*side,.117f*end,.021f,.005f,.004f);
            }
        }
        // The ledger has three rows. The wooden watch-token, belt tags and Library mark
        // repeat the visual vocabulary at the arcade and on the bridge sign.
        bronze.Box(-.082f,0,-.020f,.002f,.193f,.002f);
        for(int row=0;row<3;row++)
        {
            float y=.062f-row*.063f;
            for(int i=0;i<=row;i++)
            {
                float x=-.129f+.014f*(i-row*.5f);
                Strip(chalk,x-.002f,y-.015f,x+.003f,y+.017f,-.021f,.0041f,.002f);
            }
            for(int k=0;k<3;k++)
            {
                float x=-.066f;
                for(int part=0;part<6;part++)
                {
                    float end=x+.009f+((row*11+k*7+part*5)%9)*.0019f;
                    Strip(chalk,x,y+.012f-k*.011f,end,y+.013f-k*.011f+.0015f*Mathf.Sin(row+part),-.0203f,.00185f,.0015f);
                    x=end+.005f;
                }
            }
            if(row<2)bronze.Box(-.043f,y-.032f,-.0202f,.239f,.0015f,.0017f);
        }
        Book(bronze,.125f,.059f,-.021f,.246f);
        foreach(int side in new[]{-1,1})
            Strip(wax,.124f,-.037f,.127f+.027f*side,-.106f,-.022f,.018f,.004f);
        Stud(wax,.125f,-.034f,-.023f,.042f,.009f,24,.085f);
        Stud(bronze,.125f,-.034f,-.032f,.03f,.002f,20);
        Stud(wax,.125f,-.034f,-.034f,.027f,.003f,20);
        foreach(int i in new[]{-1,0,1})
            Strip(bronze,.125f+.009f*i,-.046f,.126f+.009f*i,-.022f,-.038f,.003f,.002f);
        Exhibit("Arcade register",(oak,Wood),(iron,Iron),(bronze,Brass),(slate,Slate),(wax,Wax),(chalk,Chalk));
    }

    static void Shard()
    {
        var stone=new Stonework();
        var silver=new Stonework();
        var stain=new Stonework();
        var cuts=new Stonework();
        // Vary the break edge without touching the three silver cuts or the red trail sign.
        Vector3[] Ring(float w,float low,float high,float z) => new[] {
            new Vector3(-w,low+.035f,z),new Vector3(w-.035f,low,z),
            new Vector3(w,high-.024f,z),new Vector3(-w+.025f,high,z) };
        stone.Block(Ring(.634f,-.285f,.361f,.07f),Ring(.625f,-.277f,.346f,.004f));
        stone.Block(Ring(.625f,-.277f,.346f,.004f),Ring(.592f,-.245f,.318f,-.017f));
        for(int j=0;j<3;j++)
        {
            float y=-.11f+j*.105f;
            Strip(cuts,-.534f,y,-.004f,y+.084f,-.0177f,.033f,.003f);
            Strip(silver,-.513f,y-.004f,-.021f,y+.074f,-.020f,.014f,.0035f);
            Strip(silver,-.46f,y+.006f,-.163f,y+.052f,-.021f,.008f,.0035f);
        }
        void Groove(float x,float y,float u,float v,float width)
        {
            Strip(cuts,x,y,u,v,-.019f,width+.014f,.003f);
            Strip(stain,x,y,u,v,-.022f,width,.0035f);
        }
        Groove(.08f,.26f,.243f,.175f,.026f);
        Groove(.243f,.175f,.303f,.168f,.024f);
        Groove(.303f,.168f,.4916f,.05f,.028f);
        Groove(.4916f,.05f,.077f,-.16f,.028f);
        Groove(.021f,.054f,.4916f,.05f,.021f);
        Groove(.189f,-.101f,.187f,-.153f,.009f);
        Stud(stain,.457f,.040f,-.021f,.027f,.003f,12,.14f);
        Stud(stain,.188f,-.16f,-.0195f,.008f,.003f);
        Exhibit("Marked limestone",(stone,Stone),(silver,Tarnish),(cuts,Iron),(stain,Wax));
    }

    static void Memorial()
    {
        var stone=new Stonework();
        var lead=new Stonework();
        var silver=new Stonework();
        stone.Box(0,.085f,0,.643f,.17f,.243f);
        stone.Box(0,.18f,0,.606f,.055f,.202f);
        stone.Box(0,.49f,0,.535f,.594f,.111f);
        stone.Box(0,.762f,0,.597f,.073f,.163f);
        for(int k=0;k<13;k++)
        {
            float a=k*Mathf.PI/13,b=(k+1)*Mathf.PI/13;
            Vector3 P(float t,float r,float z)=>new Vector3(r*Mathf.Cos(t),.79f+.61f*r*Mathf.Sin(t),z);
            Vector3[] Face(float z)=>new[]{P(a,.002f,z),P(b,.002f,z),P(b,.27f,z),P(a,.27f,z)};
            stone.Block(Face(-.067f),Face(.067f));
            Strip(silver,P(a,.227f,0).x,P(a,.227f,0).y,P(b,.227f,0).x,P(b,.227f,0).y,-.07f,.009f,.006f);
        }
        foreach(int side in new[]{-1,1})
        {
            stone.Box(.242f*side,.452f,-.058f,.052f,.52f,.058f);
            lead.Box(.212f*side,.459f,-.059f,.009f,.512f,.009f);
            Stud(silver,.247f*side,.661f,-.086f,.012f,.005f);
        }
        // Initials only. The established bilingual warning remains in the inspection text.
        void Letter(float x,float y,float u,float v) =>
            Strip(silver,x,y,u,v,-.059f,.009f,.006f);
        Letter(-.063f,.696f,-.063f,.603f);
        Letter(-.064f,.695f,-.007f,.695f);
        Letter(-.064f,.651f,-.018f,.651f);
        Letter(-.064f,.604f,-.007f,.604f);
        Letter(.004f,.695f,.034f,.604f);
        Letter(.034f,.604f,.068f,.695f);
        for(int row=0;row<3;row++)
        {
            float y=.55f-.041f*row;
            for(int j=0;j<5;j++)
            {
                float x=-.178f+j*.072f;
                Strip(silver,x,y,x+.046f+.014f*Mathf.Sin(j+row),y+.003f,-.059f,.006f,.005f);
            }
        }
        Strip(silver,-.138f,.405f,.146f,.324f,-.059f,.015f,.006f);
        Strip(silver,.146f,.324f,-.125f,.253f,-.059f,.015f,.006f);
        Strip(silver,-.161f,.324f,.143f,.324f,-.059f,.013f,.006f);
        Exhibit("Elias marker",(stone,Slate),(silver,Tarnish),(lead,Iron));
    }

    static void Wayfinding()
    {
        var oak=new Stonework();
        var iron=new Stonework();
        var brass=new Stonework();
        var glass=new Stonework();
        oak.Box(0,.659f,0,.107f,1.346f,.107f);
        iron.Box(0,.168f,0,.151f,.352f,.151f);
        foreach(float y in new[]{.318f,.945f,1.487f})brass.Box(0,y,0,.158f,.033f,.162f);
        for(int j=0;j<3;j++)oak.Box(0,1.10f+j*.12f,-.08f,.665f,.118f,.077f);
        foreach(int side in new[]{-1,1})
        {
            iron.Box(.302f*side,1.22f,-.127f,.054f,.41f,.024f);
            iron.Box(0,1.22f+.193f*side,-.084f,.731f,.039f,.151f);
            for(int j=0;j<3;j++)Stud(brass,.302f*side,1.11f+.11f*j,-.142f,.013f,.006f);
            brass.Box(0,1.22f+side*.165f,-.128f,.547f,.009f,.016f);
            for(int k=0;k<2;k++)iron.Box(side*.064f,1.596f,.062f*(k*2-1),.017f,.202f,.017f);
        }
        Book(brass,0,1.22f,-.126f,1.36f);
        glass.Box(0,1.596f,0,.124f,.168f,.121f);
        iron.Box(0,1.689f,0,.198f,.034f,.198f);
        iron.Box(0,1.718f,0,.126f,.036f,.126f);
        brass.Box(0,1.757f,0,.051f,.082f,.051f);
        Exhibit("Library waypost",(oak,Wood),(iron,Iron),(brass,Brass),(glass,Embers));
    }

    static void Investigation()
    {
        Surface(Chalk,new Color(.91f,.814f,.632f));
        Surface(Wax,new Color(.426f,.026f,.017f),.38f);
        Surface(Tarnish,new Color(.74f,.753f,.746f),.38f,.29f);
        var slate=new Material(AssetDatabase.LoadAssetAtPath<Material>(Stone));
        slate.SetColor("_BaseColor",new Color(.343f,.422f,.512f));
        slate.SetFloat("_Smoothness",.26f);
        Save(slate,"Inscribed slate.mat");
        Ledger(); Shard(); Memorial(); Wayfinding();
    }
}
