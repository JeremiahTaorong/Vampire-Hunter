using UnityEngine;

public sealed partial class FieldNotesJournal
{
    string MentorAccount()
    {
        if (HasStance) return Note("Elias admitted sacrificing villagers. He believed control of the Blood Source would spare other hunters.",
            "Elias 亲口承认献祭了村民。他相信，掌握血之源就能让其他猎人免于牺牲。");
        if (Has("room06.record")) return Note("The register bears my mentor's signature. He signed away the lives of people he was sworn to protect.",
            "名册末尾是导师的签名。他曾发誓保护这些人，最终却替他们决定了生死。");
        if (Has("room02.diary")) return Note("My mentor came to destroy the Blood Source. The sight of a wound healing made him hesitate.",
            "导师原想摧毁血之源。亲眼见到伤口愈合后，他动摇了。");
        if (Has("room01.warning")) return Note("My mentor left a warning at the mausoleum. Who did he fear I might trust?",
            "导师在陵墓留下警告。他怕我轻信谁？");
        if (Has("mentor")) return Note("The hunter's mark on the ridge belongs to my mentor, Elias Voss.",
            "山道上的猎人刻记出自导师 Elias Voss 之手。");
        if (Has("emblem")) return Note("I found my mentor's cross in the mud. Its clasp was torn open.",
            "我在泥地里找到导师的银十字章，扣环已经被扯开。");
        return Note("Elias Voss taught me the trade. His letters stopped after he rode north.",
            "Elias Voss 是教我成为猎人的人。他北上后，便断了音讯。");
    }

    // Each inference depends on evidence the player has actually read.
    internal string AnalysisFor(string id)
    {
        switch (id)
        {
            case "mission":
                if (Has("mentor")) return Note("The trail ended beneath the castle. A hunter's mark placed Elias on the same road as the missing villagers.",
                    "拖痕到了古堡脚下便断了。山道上留下的猎人刻记，让两条线索交汇在一起。失踪的村民和导师都走过这条路。");
                if (Concluded) return Note("The witness and the drag marks agree. Someone hauled the villagers east. The cross alone cannot tell us what Elias did.",
                    "幸存者的证词与向东的拖痕吻合。村民是被带走的。银章能把 Elias 与现场联系起来，却不能证明他带走了谁。");
                if (Has("trail") || Has("witness") || Has("emblem"))
                    return Note("The village fell silent after a violent night. The trail, a personal belonging and a witness can be checked against each other.",
                        "村落在一夜之间沉寂。要弄清人去了哪里，还得把地上的痕迹、遗落的物品和目击者的话对起来。");
                return Mission;
            case "courtyard":
                if (Has("room01.conclusion")) return Note("The numbered bodies had been entered in a register. The slate says it went to the library. Elias's notch points across the same bridge.",
                    "死者腰间拴着编号牌，登记板上写着总簿已送往图书馆。碑文下的刀痕也指向东桥。有人在清点这些人，图书馆里也许有他们的名字。");
                if (Has("room01.tally")) return Note("Three bodies, each with a number. The register was taken to the library. Where does the hunter's trail lead?",
                    "三具遗体都有编号，总簿已送去图书馆。还需查明猎人的踪迹是否也指向那里。");
                if (Has("room01.silver")) return Note("Silver cuts and fresh blood grooves share the same wall. Elias fought here. His opponent is still unknown.",
                    "银痕旁的刻槽里还有新鲜的血。Elias 在这里交过手，对手的身份还不清楚。");
                return Note("The trail enters the courtyard. I need a sign of what happened here.", "循着踪迹进了庭院。先弄清这里发生过什么。");
            case "library":
                if (Has("room02.diary")) return Note("Elias intended to destroy the Blood Source. One wound closing before his eyes changed the question. What if the same blood could save hunters?",
                    "导师原本要摧毁血之源。看见鲜血封合伤口后，他在日记中第一次问，若能约束这股力量，能救回多少同袍？这解释了他为何要继续下探。");
                return Note("A plan can show the route. It cannot explain why Elias took it.", "布局图能说明路怎么走。要知道导师为何走这条路，还得找到他的日记。");
            case "crypt":
                if (Has("room04.echo")) return Note("The old seal answered the blood in me. The infection that threatens me also opened the way north.",
                    "旧猎人封印回应了我体内的血，北门随之开启。我开始明白，这股力量为什么让导师难以放手。");
                if (Has("room04.seal")) return Note("The ancient seal infected me. I can now sense a pulse running back through the tombs.",
                    "触碰古代血印后，我也受到了感染。墓室里原先看不见的血脉开始搏动，指回旧猎人封印。");
                if (Has("room04.chains")) return Note("The shackles were worn smooth by struggling hands. At least some prisoners arrived alive.",
                    "锁链内侧被磨得发亮。至少有一部分人被送到这里时还活着。");
                return Note("The library stair ends among disturbed tombs. What was sealed here?", "图书馆的楼梯通往被翻动过的墓室。这里究竟封着什么？");
            case "ritual":
                if (Has("room05.witness") && Has("room05.fragment"))
                    return Note("A survivor remembers a hunter who knew the symbols. The vial shows Elias once sought a cure. His own records might explain what he did next.",
                        "幸存者记得一个看得懂符号的猎人。祭坛下的药瓶说明 Elias 曾寻找解药。他后来做了什么，还得去看他亲笔留下的记录。");
                if (Has("room05.witness")) return Note("The survivor remembered a hunter who understood the ritual. I still need to examine the altar.",
                    "幸存者说，来过一名熟悉仪式的猎人。祭坛下还藏着什么？");
                if (Has("room05.fragment")) return Note("The vial bears Elias's mark. Someone survived the ritual and may know why the vial was left here.",
                    "药瓶上留着 Elias 的印记。有人从仪式中活了下来，也许知道药瓶为什么会在这里。");
                if (Has("room05.cleared")) return Note("The guardian has fallen. I can examine the altar and hear from the survivor.",
                    "守卫倒下了。现在可以搜查祭坛，听听幸存者怎么说。");
                return Note("The north gate led to a ritual chamber. A guardian stands between me and the altar.", "北门之后是血祭大厅。一名守卫挡在祭坛前。");
            case "chapel":
                if (Has("room06.record")) return Note("Elias wrote that there was time to finish the cure. Two nights before the final entry, he had already ordered villagers north. His own words show he knew they would refuse.",
                    "第一页说，完成解药还来得及。西侧的命令却比最后一页早了两夜。Elias 知道村民会拒绝，仍替他们作了决定。");
                if (Has("room06.archive") && Has("room06.vestry")) return Note("The dated orders and the inventory point to a choice. Only the pages on the central lectern can establish its sequence.",
                    "带日期的命令与未开封的圣水，指向一次选择。要确定事情发生的先后，还得把两份证据和中央讲台的记录对照。");
                if (Has("room06.archive")) return Note("The archive names the villagers sent north. The date matters. I need the inventory before drawing a conclusion.",
                    "西侧残页列着被送往北殿的村民姓名。日期值得留意，还需查阅东侧清单。");
                if (Has("room06.vestry")) return Note("Elias returned the holy water unopened. The archive may tell me when the villagers were taken.",
                    "圣水未开封就被归还，银扣也被留下。还得查西侧档案，弄清村民何时被带走。");
                return Note("The stitching on the abandoned coat is familiar. Two wings of the chapel hold the missing context.",
                    "遗落的猎人外套上有熟悉的针脚。礼拜堂两翼也许还留有导师的记录。");
            case "throne":
                if (Has("room08.ending.Humanity")) return Note("I refused the offer and kept my humanity. The three vials completed the cure.", "我拒绝继承力量，保住了人性。三份碎片终于合成了解药。");
                if (Has("room08.ending.Inheritance")) return Note("I chose to inherit the Blood Source. The infection became part of me.", "我选择继承血之源，接受了体内的血咒。");
                if (Has("room08.ending.TooLate")) return Note("The duel ended, but I could not turn back the infection.", "决战结束了。感染却没有随之消失。");
                if (HasStance) return MentorAccount() + (Has("room08.accept") ? Note(" I accepted his offer.", "我接受了他的提议。") : Note(" I refused him.", "我拒绝了他的提议。"));
                return Note("Elias is alive. The questions in his own handwriting can finally be put to him in person.", "Elias 还活着。那些写在纸上的疑问，终于可以当面问他了。");
        }
        return "";
    }

    float DrawStoryAnalysis(float w)
    {
        float y = DrawRightTitle(w, Note("The case so far", "剧情解析"));
        void Chapter(string id, string en, string zh)
        {
            y = DrawInkSection(0, y, w, Note(en,zh), AnalysisFor(id), false);
        }
        Chapter("mission","PROLOGUE  /  The missing","序章 · 村民去了哪里");
        if (ShowCourtyardEntry) Chapter("courtyard","I  /  Signs in stone","第一章 · 庭院里的痕迹");
        if (ShowLibraryEntry) Chapter("library","II  /  A change of purpose","第二章 · 导师为何深入地下");
        if (ShowCryptEntry) Chapter("crypt","III  /  The seal","第三章 · 墓穴的封印");
        if (ShowRitualEntry) Chapter("ritual","IV  /  The ritual","第四章 · 祭坛前后");
        if (ShowChapelEntry) Chapter("chapel","V  /  The chapel",Has("room06.record") ? "第五章 · 手记中的时间差" : "第五章 · 残破礼拜堂");
        if (ShowThroneEntry) Chapter("throne","FINALE  /  The mentor","终章 · 与导师对峙");
        return y;
    }
}
