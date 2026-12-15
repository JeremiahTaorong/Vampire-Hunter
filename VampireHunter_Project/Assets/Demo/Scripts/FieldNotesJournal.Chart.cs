using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using VampireHunter.Crypt;
using VampireHunter.Finale;

public sealed partial class FieldNotesJournal
{
    bool requestChart;
    Texture2D survey;
    readonly List<(Vector3 pos,string label,bool done)> landmarks=new List<(Vector3,string,bool)>();
    Vector3 chartOrigin,here;
    float chartSpan;
    string chartName;
    internal void OpenChart()
    {
        if(DemoGameplayGate.WorldBlocked || DemoChapterLauncher.IsOpen)return;
        requestChart=true;
        try { Open(); } finally { requestChart=false; }
    }
    Vector2 ProjectChart(Vector3 p)
    {
        var d=(p-chartOrigin)/chartSpan;
        return new Vector2(.5f+d.x,.5f+d.z);
    }
    void Survey()
    {
        landmarks.Clear();
        void Pin(Transform t,string label,bool done=false){
            if(t)landmarks.Add((t.position,label,done));
        }
        if(throne){
            here=throne.player.transform.position;chartName=Note("Throne hall","王座大厅");
            Pin(throne.preparationAltar,Note("Final altar","终局祭坛"));
            if(throne.entryGate && !throne.FinalArenaLocked)Pin(throne.entryGate.transform,Note("Chapel","返回礼拜堂"));
            foreach(var l in FindObjectsOfType<ThroneRoomLoreMarker>())Pin(l.transform,Note("Evidence","遗留物证"),l.HasBeenRead);
            if(throne.boss)Pin(throne.boss.transform,"Elias Voss");
        }else if(crypt){
            here=crypt.transform.position;
            bool ritual=crypt.CurrentRoom==5;
            chartName=ritual?Note("Ritual hall","血祭大厅"):Note("Underground crypt","地下墓穴");
            foreach(var c in FindObjectsOfType<CryptInteractable>()){
                string caption=c.action switch {
                    "return"=>Note("Library","图书馆阶梯"),"cloth"=>Note("Cloth","衣料"),"chains"=>Note("Chains","锁链"),
                    "seal"=>Note("Blood seal","古代血印"),"echo"=>Note("Hunter seal","猎人封印"),
                    "preparation"=>Note("Preparation","准备区"),"start"=>Note("Rune stone","符文石"),
                    "fragment"=>Note("Vial","祭坛药瓶"),"survivor"=>Note("Survivor","幸存者"),
                    "record"=>Note("Notes","战地手记"),"exit"=>Note("Chapel","礼拜堂出口"),
                    "checkpoint"=>Note("Checkpoint","检查点"),_=>null};
                if(caption==null || (!ritual && c.transform.position.z>33.5f) || (ritual && c.transform.position.z<30))continue;
                if(c.action=="echo"&&!crypt.progress.infected)continue;
                Pin(c.transform,caption,crypt.IsInteractionCompleted(c.action));
            }
            if(ritual)Pin(crypt.preparationSpawn,Note("Back to crypt","返回墓穴方向"));
            else if(crypt.echoGate)Pin(crypt.echoGate.transform,Note("North gate","北门"));
        }else if(InLibraryHall){
            here=library.transform.position;chartName=Note("Library","藏书大厅");
            string[] names={Note("Layout","布局图"),Note("Diary","日记"),Note("Reset","复位杆"),Note("Opener","开门装置"),Note("Crypt stair","墓穴阶梯"),Note("Blood seal","东墙血印")};
            string[] ids={"room02.map","room02.diary","","room02.open","room02.crypt","room02.seal"};
            for(int i=0;i<6;i++)Pin(library.Anchor((CourtyardLibraryArrival.Station)i),names[i],ids[i]!="" && Has(ids[i]));
            if(puzzle){Pin(puzzle.r1.transform,Note("Shelf I","书架一"));Pin(puzzle.r2.transform,Note("Shelf II","书架二"));Pin(puzzle.r3.transform,Note("Shelf III","书架三"));}
        }else if(courtyard){
            here=courtyard.transform.position;chartName=Note("Courtyard","荒废庭院");
            string[] names={Note("Checkpoint","检查点"),Note("Chapel","废墟银痕"),Note("Mausoleum","陵墓碑文"),Note("Library","东桥 · 图书馆"),Note("Ridge","山脊林路"),Note("Arcade","回廊登记板"),Note("Vial","解药碎片"),Note("Ash","洁净圣灰")};
            foreach(var c in courtyard.Interactions)if(c){
                bool done=courtyard.IsInteractionCompleted(c.kind);
                if((int)c.kind>=6 && !done && Vector3.Distance(here,c.transform.position)>7)continue;
                Pin(c.transform,names[(int)c.kind],done);
            }
        }else{
            var flow=FindObjectOfType<DemoPrologueFlow>();
            here=prologue?prologue.transform.position:Vector3.zero;
            chartName=Note("Border village","边境村落与山脊");
            foreach(var c in FindObjectsOfType<DemoInteractable>()){
                string clue=c.clueId switch{"trail"=>Note("Trail","车辙"),"emblem"=>Note("Cross","银章"),"witness"=>Note("Witness","幸存者"),"mentor"=>Note("Mark","猎人刻记"),_=>null};
                if(clue!=null)Pin(c.transform,clue,Has(c.clueId));
            }
            if(flow && Concluded){Pin(flow.checkpoint,Note("Ridge","山道"));var link=flow.GetComponent<CourtyardRegionLink>();if(link)Pin(link.overlookExit,Note("Castle gate","城堡大门"));}
        }
        landmarks.Sort((a,b)=>b.pos.z.CompareTo(a.pos.z));
        var bounds=new Bounds(here,Vector3.one*9);
        foreach(var pt in landmarks)bounds.Encapsulate(pt.pos);
        chartOrigin=bounds.center;
        chartSpan=Mathf.Max(bounds.size.x,bounds.size.z)*1.19f;
        const int n=384;
        if(!survey){survey=new Texture2D(n,n,TextureFormat.RGBA32,false);survey.wrapMode=TextureWrapMode.Clamp;}
        var ink=new Color32[n*n];
        var nav=NavMesh.CalculateTriangulation();
        var v=System.Array.ConvertAll(nav.vertices,p=>ProjectChart(p)*n);
        // Scan-convert the actual traversable floor once on opening, including slopes and bridges.
        float Edge(Vector2 a,Vector2 b,int x,int y)=>(b.x-a.x)*(y-a.y)-(b.y-a.y)*(x-a.x);
        for(int i=0;i<nav.indices.Length;i+=3){
            var a=v[nav.indices[i]];var b=v[nav.indices[i+1]];var c=v[nav.indices[i+2]];
            var lo=Vector2.Max(Vector2.zero,Vector2.Min(a,Vector2.Min(b,c)));
            var hi=Vector2.Min(Vector2.one*(n-1),Vector2.Max(a,Vector2.Max(b,c)));
            for(int y=(int)lo.y;y<=hi.y;y++)for(int x=(int)lo.x;x<=hi.x;x++){
                float p=Edge(a,b,x,y),q=Edge(b,c,x,y),r=Edge(c,a,x,y);
                if((p>=0&&q>=0&&r>=0)||(p<=0&&q<=0&&r<=0))ink[y*n+x]=new Color32(92,71,41,68);
            }
        }
        survey.SetPixels32(ink);survey.Apply(false);
    }
    void DrawSurvey(float x,float y,float w)
    {
        GUI.Label(new Rect(x,y,w,42),chartName,TitleInk(25,InkDark));
        float s=Mathf.Min(w,LeftPageRect.yMax-y-272);
        var area=new Rect(x+(w-s)/2,y+42,s,s);
        StoryUi.Fill(area,new Color(.38f,.26f,.12f,.06f));
        if(survey)GUI.DrawTexture(area,survey);
        DrawInkFrame(area,InkGold);
        GUI.Label(new Rect(area.xMax-64,area.y+6,60,24),Note("N ↑","北 ↑"),BodyInk(16,InkDark));
        Vector2 At(Vector3 world){var p=ProjectChart(world);return new Vector2(area.x+p.x*s,area.yMax-p.y*s);}
        var player=At(here);
        var used=new List<Vector2>{player};
        for(int i=0;i<landmarks.Count;i++){
            var pt=landmarks[i];var at=At(pt.pos);var pin=at;
            for(int j=0;j<80 && used.Exists(o=>(o-pin).sqrMagnitude<625);j++)
            {
                float r=27+5*(j/8);
                pin=at+new Vector2(Mathf.Cos(j*2.4f),Mathf.Sin(j*2.4f))*r;
                pin.x=Mathf.Clamp(pin.x,area.x+14,area.xMax-14);
                pin.y=Mathf.Clamp(pin.y,area.y+14,area.yMax-14);
            }
            used.Add(pin);
            for(int j=0;j<(int)(at-pin).magnitude;j+=3){
                var dot=at+(pin-at).normalized*j;StoryUi.Fill(new Rect(dot.x,dot.y,2,2),InkSepia);
            }
            var rect=new Rect(pin.x-11,pin.y-11,22,22);
            StoryUi.Fill(rect,pt.done?InkFaded:InkDark);
            GUI.Label(rect,(i+1).ToString(),Sans(15,new Color(1,.94f,.8f),TextAnchor.MiddleCenter));
        }
        StoryUi.Fill(new Rect(player.x-8,player.y-8,16,16),InkCrimson);
        StoryUi.Fill(new Rect(player.x-3,player.y-3,6,6),Color.white);
    }
    float DrawSurveyKey(float w)
    {
        float y=DrawRightTitle(w,Note("Area map","章节地图"));
        y=DrawInkSection(0,y,w,Note("OBJECTIVE","当前目标"),JourneyLead(),true);
        y=DrawInkSection(0,y,w,Note("KEY","图例"),Note("Red marks your position. North is up. Floors overlap. M closes the map.","红点是你的位置，上北下南。不同楼层投影在同一张图上。按 M 收起地图。"),false);
        for(int i=0;i<landmarks.Count;i++){
            var item=landmarks[i];Vector3 d=item.pos-here;
            string dir=new[]{"北","东北","东","东南","南","西南","西","西北"}[(Mathf.RoundToInt(Mathf.Atan2(d.x,d.z)*4/Mathf.PI)+8)%8];
            string en=new[]{"N","NE","E","SE","S","SW","W","NW"}[(Mathf.RoundToInt(Mathf.Atan2(d.x,d.z)*4/Mathf.PI)+8)%8];
            GUI.Label(new Rect(0,y,w,30),$"{i+1:00}    {item.label}    {Note(en,dir)}   {Mathf.RoundToInt(d.magnitude)} m"+(item.done?Note("   · checked","   · 已调查"):""),BodyInk(17,item.done?InkFaded:InkDark));
            y+=34;
        }
        return y;
    }
}
