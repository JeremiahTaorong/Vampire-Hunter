using UnityEngine;
namespace VampireHunter.Finale
{
public partial class ThroneRoomDirector
{
    bool leavingBook;
    internal void PreviewBook()
    {
        if(!RunStorage.Isolated)return;
        stage=ChapterStage.Ending;
        endingTitle="Humanity";
    }
    internal void DrawChronicle()
    {
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        var old=GUI.matrix;
        float scale=Mathf.Min(Screen.width/1440f,Screen.height/900f);
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-scale*1440)*.5f,(Screen.height-scale*900)*.5f,0),Quaternion.identity,Vector3.one*scale);
        string T(string en,string zh)=>CourtyardText.Get(en,zh);
        StoryUi.Fill(new Rect(0,0,1440,900),new Color(.055f,.039f,.038f));
        GUI.Label(new Rect(0,48,1440,45),T("THE UNSHRIVEN NIGHT    /    EPILOGUE","长夜无赦    ·    故事全卷"),StoryUi.Text(23,true,true));
        GUI.Label(new Rect(0,96,1440,80),FinaleText.T(endingTitle),StoryUi.Text(48,true));
        StoryUi.GoldLine(new Rect(166,185,1108,5));
        void Entry(int i,string name,string body){
            float x=i<4?145:765,y=195+125*(i%4);
            GUI.Label(new Rect(x,y,535,32),name,StoryUi.Text(20,false,true));
            GUI.Label(new Rect(x,y+36,535,94),body,StoryUi.Text(CourtyardText.Chinese?21:18));
        }
        Entry(0,T("Prelude  ·  The torch","旧事  ·  火把"),T("After the siege the Blood Source still stirred. Elias sheltered an orphan in his cloak and taught the child to hunt.","旧战过后，古堡地下的血源仍在搏动。雪夜里，沃斯用斗篷裹住一个孩子，后来教他做猎人。"));
        Entry(1,T("Prologue  ·  The missing","序章  ·  失踪者"),T("Elias rode north and vanished. His apprentice followed the drag marks and a witness’s account into the pines.","入秋后导师独自进山，村民相继失踪。徒弟循着车辙、银章和幸存者的证词，走上山脊林路。"));
        Entry(2,T("I  ·  The courtyard","第一章  ·  荒废庭院"),T("The dead had numbers. Their register went to the library. The hunter’s mark pointed across the same bridge.","庭院里，死者身上系着编号。登记板记下了总簿的去向，导师留下的刀痕也指向东桥。"));
        Entry(3,T("II  ·  The diary","第二章  ·  藏书大厅"),T("Elias had come to destroy the Source. When he saw a wound close, he began to imagine the lives he could save.","导师原本要摧毁血源。可他亲眼见到伤口愈合，开始想象自己能救回多少同袍。日记写下了最初的动摇。"));
        Entry(4,T("III  ·  Infection","第三章  ·  地下墓穴"),T("Blood infected the apprentice. The old seal answered. What had tempted the master now opened the pupil’s way.","触碰血印后，徒弟也感染了血咒。旧封印回应了他体内的血。曾诱惑导师的力量，如今替徒弟打开了门。"));
        Entry(5,T("IV  ·  The survivor","第四章  ·  血祭大厅"),T("A vial bore Elias’s seal. A survivor remembered a hunter who knew the rite and had seemed to promise rescue.","守卫倒下后，祭坛下的药瓶证明导师曾找过解药。幸存者记得一个看懂仪式的猎人，还以为那人会救他们。"));
        Entry(6,T("V  ·  The register","第五章  ·  残破礼拜堂"),T("The holy water was untouched. An order signed two nights before the final entry sent the villagers north without their consent.","圣水原封归还。把残页与手记一对，送村民北上的命令早了两夜。导师明知他们会拒绝，仍替他们决定了生死。"));
        Entry(7,T("Finale  ·  The choice","终章  ·  王座大厅"),T("Elias confessed to sacrificing the villagers to end the war. ","沃斯承认为了终结战争献祭了村民。")+
          (endingTitle=="Humanity"?T("I refused his power. Three vials cured me.","我拒绝了他的力量。三份碎片合成解药，我保住了人性。"):
           endingTitle=="Inheritance"?T("I accepted. The Source answers to me now.","我接受了力量。战斗结束，血源有了新的主人。"):
           checkpoint!=null && checkpoint.permanentlyFallen?T("The corruption had already taken root. No cure could reach me.","血咒已深植骨髓。即使找到解药，也已为时太晚。"):
           T("I lacked the last of the cure and left still infected.","我没能集齐解药。离开王座时，感染依然跟着我。")));
        string rule=endingTitle=="Humanity" ? T("Refuse the power, collect all three cure fragments and win without a permanent fall.","拒绝力量，集齐三份解药碎片，且获胜时未永久堕落。"):
          endingTitle=="Inheritance" ? T("Reach the altar without a permanent fall, accept the power and win.","到达祭坛时未永久堕落，接受力量并赢得决战。"):
          T("Already fallen at the altar, or refuse the power and win fallen or with fewer than three fragments.","抵达祭坛时已永久堕落，或拒绝力量后在胜利时已永久堕落或未集齐三份解药碎片。");
        GUI.Label(new Rect(64,711,1312,64),T("UNLOCKED BY   ·   ","触发条件   ·   ")+rule,StoryUi.Text(20,true,true));
        bool Button(int x,string text){
            var r=new Rect(x,780,262,60);
            StoryUi.Panel(r);
            GUI.Label(new Rect(x,796,262,38),text,StoryUi.Text(23,true,r.Contains(Event.current.mousePosition)));
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        if(Button(433,T("Start again","重新开始"))&&!leavingBook){leavingBook=true;DemoChapterLauncher.RestartStory();}
        if(Button(745,T("Quit","退出游戏"))&&!leavingBook)Application.Quit();
        GUI.matrix=old;
    }
}
}
