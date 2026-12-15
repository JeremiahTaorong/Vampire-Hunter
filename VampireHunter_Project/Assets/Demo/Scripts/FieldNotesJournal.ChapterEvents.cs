using UnityEngine;

public sealed partial class FieldNotesJournal
{
    string SectionTitle()
    {
        switch (selected)
        {
            case "crypt": return Note("Chapter III · The Crypt", "第三章 · 地下墓穴");
            case "ritual": return Note("Chapter IV · Ritual Hall", "第四章 · 血祭大厅");
            case "chapel": return Note("Chapter V · Ruined Chapel", "第五章 · 残破礼拜堂");
            default: return Note("Finale · Throne Room", "终章 · 王座大厅");
        }
    }

    float DrawJourneyLeft(float x, float y, float w)
    {
        GUI.Label(new Rect(x,y,w,40),SectionTitle(),TitleInk(26,InkDark));
        y+=48;
        y = DrawInkSection(x,y,w,Note("NEXT STEP","当前目标"),JourneyLead(),true);
        string entries = "";
        void Step(string id, string en, string zh)
        {
            if (Has(id)) entries += (entries.Length == 0 ? "" : "\n") + "✓   " + Note(en,zh);
        }
        switch (selected)
        {
            case "crypt":
                Step("room04.arrival","Descended from the library","抵达地下墓穴");
                Step("room04.seal","Touched the ancient seal","触碰古代血印");
                Step("room04.echo","Attuned the old hunter seal","与旧猎人封印共鸣，开启北门");
                break;
            case "ritual":
                Step("room05.arrival","Entered the ritual hall","进入血祭大厅");
                Step("room05.cleared","Defeated the guardian","击败血祭守卫");
                foreach (var id in chronology)
                {
                    if (id=="room05.fragment") Step(id,"Recovered the sealed vial","拾取祭坛下的药瓶");
                    if (id=="room05.witness") Step(id,"Heard the survivor","听取幸存者的证词");
                }
                break;
            case "chapel":
                Step("room06.forecourt","Forecourt cleared","肃清南侧前庭");
                foreach (var id in chronology)
                {
                    if (id=="room06.archive") Step(id,"Recovered the torn page","收好西侧残页");
                    if (id=="room06.vestry") Step(id,"Found the vestry inventory","收好东侧清单");
                }
                Step("room06.record","Read all three pages","读完中央讲台的三页手记");
                Step("room06.mist","Learned Blood Mist Dash","学会血雾冲刺");
                Step("room06.seal","Crossed the north seal","穿过北侧封印");
                Step("room06.guardian","Defeated the Bell Warden","击败北殿执钟者");
                Step("room06.complete","Entered the throne passage","通过王座通道");
                break;
            case "throne":
                Step("room08.arrival","Met Elias","与导师重逢");
                Step("room08.locked","Sealed the altar","封闭祭坛");
                Step("room08.accept","Accepted the offer","接受提议");
                Step("room08.reject","Refused the offer","拒绝提议");
                break;
        }
        if (entries.Length != 0) y = DrawInkSection(x,y,w,Note("MILESTONES","已完成"),entries,false);
        var bag = UnifiedGameState.LoadCurrent();
        int count = throne ? throne.fragmentsCollected : bag.FragmentCount;
        string stock = Note("Cure fragments  ","解药碎片  ") + count + "/3" + Note("      Ash  ×","      洁净圣灰  ×") + bag.purificationRelics;
        if (Infected) stock += "\n" + StatusLine();
        return DrawInkSection(x,y,w,Note("SATCHEL   ·   SEE THE CASE","随身物品   ·   详见「剧情解析」"),stock,false);
    }

    float DrawJourneyRight(float w)
    {
        float y = DrawRightTitle(w,Note("Field observations","现场记录"));
        y = DrawInkNote(y,w,AnalysisFor(selected),false);
        void Entry(string en, string zh, string bodyEn, string bodyZh)
        {
            y = DrawInkSection(0,y,w,Note(en,zh),Note(bodyEn,bodyZh),false);
        }
        foreach (var id in chronology)
        {
            if (ArticleFor(id) != selected) continue;
            switch (id)
            {
                case "room04.cloth":
                    Entry("TORN CLOTH","猎人衣料","A strip of familiar black cloth caught under fallen stone. Someone disturbed the seal from within.",
                        "坍落的石块下压着一条熟悉的黑色布料。旧封印曾从内部被惊动。"); break;
                case "room04.chains":
                    Entry("CHAINS","空锁链","Hands wore the links bright. Personal belongings lie nearby.",
                        "锁链上有人奋力挣扎留下的磨痕，旁边还散落着随身物品。"); break;
                case "room04.seal":
                    Entry("THE MARK","血印与感染","Blood Burst is available. Equip it with [P] or [L]. Blood skills can raise Corruption.",
                        "感染后获得血爆，可用 [P] 或 [L] 装配。使用血系技能会增加腐化。"); break;
                case "room04.echo":
                    Entry("RESONANCE","封印共鸣","The veins led back to the hunter seal. Touching it opened the north gate.",
                        "沿搏动的血脉折返，与旧猎人封印共鸣后，北门开启。"); break;
                case "room05.record":
                    Entry("ELIAS'S NOTES","导师的战地手记","He thought he would use the blood only once. When the pain subsided, the cost remained.",
                        "他曾以为自己只会用一次。痛苦退去，代价却没有消失。"); break;
                case "room05.cleared":
                    Entry("RITUAL GUARDIAN","血祭守卫","The guardian fell. The altar can now be examined.","守卫已倒下，可以调查祭坛了。"); break;
                case "room05.fragment":
                    Entry("CURE FRAGMENT","祭坛下的药瓶","The vial bore Elias's seal. I kept it with my supplies.","瓶上有 Elias 的封印。解药碎片已收好。"); break;
                case "room05.witness":
                    Entry("SURVIVOR","幸存者证词","A hunter knew the symbols. The survivor hoped he had come to save them and asked me to find his records.",
                        "幸存者以为那个熟悉符号的猎人是来救人的，托我找出他留下的记录。"); break;
                case "room06.archive":
                    Entry("WEST ARCHIVE","西侧档案室 · 残页","The order names the villagers to be taken north. A date survives beside Elias's signature.",
                        "送往北殿的村民逐一列在残页上。Elias 的签名旁还留着日期。"); break;
                case "room06.vestry":
                    Entry("EAST VESTRY","东侧圣器室 · 清单","A sealed vial of holy water was returned and a silver clasp left behind.",
                        "清单写着，圣水一瓶，未开封归还。银扣一枚，留在原处。"); break;
                case "room06.record":
                    Entry("LECTERN","中央讲台 · 三页手记","First he wrote of finishing a cure. Then he weighed one life against a hundred. The last page assigns a time to each name.",
                        "第一页写洗礼池缓解了颤抖，第二页问能否牺牲一人救一百人。到了末页，村民的名字旁已经逐一标上时间。"); break;
                case "room06.stair":
                    Entry("WEST STAIR","西侧断阶","The tower is blocked. The inscription points a few steps north to an alcove.",
                        Has("room06.fragment") ? "通往钟楼的阶梯已坍塌，北侧壁龛的药瓶已取走。" : "不要攀登断阶。顺着石柱往北走几步，查看壁龛。"); break;
                case "room06.fragment":
                    Entry("ALCOVE","断阶旁的壁龛","The hunter's vial is in my pack.","刻着猎人印记的解药碎片已收好。"); break;
                case "room06.ash":
                    Entry("SILVER BOX","银匣","I recovered one measure of ash from the vestry.","曾在圣器室取走一份洁净圣灰。现有数量见左页。"); break;
                case "room06.holy":
                    Entry("VIGIL VOW","圣誓","I took the silver clasp. The chalice crumbled.","我戴上银扣，血杯化为尘土。"); break;
                case "room06.blood":
                    Entry("BLOOD VOW","血誓","I drank from the chalice. My maximum Blood rose by 20.","我饮下杯中之血，血能上限提高了 20。"); break;
                case "room06.font":
                    Entry("FONT","洗礼池","The last measure of holy water is gone.","池中的圣水已经用尽。这次净化没有消耗洁净圣灰。"); break;
                case "room06.mist":
                    Entry("TRAINING RACK","训练架","I learned Blood Mist Dash. With it equipped, move toward a seal and press [C].",
                        "已学会血雾冲刺。装配后，朝封印另一侧移动并按 [C]。"); break;
                case "room06.seal":
                    Entry("NORTH SEAL","北侧封印","The blood barrier has opened.","血雾穿过了封印，北殿的路已经打通。"); break;
                case "room06.guardian":
                    Entry("BELL WARDEN","执钟者","With the guardian down, the northern passage is clear.","执钟者倒下，通往王座大厅的路已畅通。"); break;
                case "room08.lore.empty-shackles":
                    Entry("SHACKLES","空镣铐","Restraints sized for villagers lie empty.","这里的镣铐按村民的身量制成，如今空无一人。"); break;
                case "room08.lore.broken-emblem":
                    Entry("EMBLEM","破损的徽章","Someone cut the Voss crest away.","徽章上的 Voss 家纹被人割去了。"); break;
                case "room08.lore.blood-trail":
                    Entry("BLOOD TRAIL","血迹","Red veins run from the throne toward the ritual chambers.","红色血脉从王座延伸向仪式所在的房间。"); break;
            }
        }
        if (selected == "throne" && !Has("room08.locked"))
        {
            var bag = UnifiedGameState.LoadCurrent();
            if (bag.FragmentCount < 3)
                y = DrawInkSection(0,y,w,Note("MISSING VIALS","尚缺的解药碎片"),bag.MissingVials(),true);
            y = DrawInkNote(y,w,Note("Sealing the altar ends travel and ash use. Gathering all three vials does not undo a permanent fall.",
                "封闭祭坛后，退路和圣灰都不可再用。集齐三份解药也无法逆转永久堕落。"),true);
        }
        return y;
    }
}
