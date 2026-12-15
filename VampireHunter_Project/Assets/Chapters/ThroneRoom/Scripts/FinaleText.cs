using System.Collections.Generic;
using UnityEngine;

namespace VampireHunter.Finale
{
    internal static class FinaleText
    {
        static Font chineseFont;
        public static Font ChineseFont => chineseFont ? chineseFont : (chineseFont =
            Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "STHeiti" }, 22));

        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            { "Elias Voss", "Elias Voss" },
            { "ELIAS VOSS", "Elias Voss" },
            { "Hunter", "猎人" },
            { "BLOOD SOURCE AWAKENING", "血源觉醒" },
            { "HUNTER’S LEGACY", "猎人遗志" },
            { "FINAL PART", "终章" },
            { "Humanity", "人性" },
            { "Inheritance", "继承" },
            { "Too Late", "为时已晚" },
            { "Victory", "胜利" },
            { "Retry saving", "重试保存" },
            { "Esc  ·  Skip", "Esc  ·  跳过" },
            { "Final preparations", "终战准备" },
            { "E  ·  Final preparations", "E  ·  终战准备" },
            { "E  ·  Seal the route", "E  ·  封印退路（开启终战）" },
            { "Esc  ·  Keep preparing", "Esc  ·  继续准备" },
            { "E  —  Return to the chapel", "E  —  返回礼拜堂" },
            { "H  ·  Controls", "H  ·  操作说明" },
            { "Defeated", "已战败" },
            { "Dash across the red line with C, then close in and left-click to attack.", "用 C 血雾冲刺穿过红线，随后贴近并按左键攻击。" },
            { "Enter  ·  Retry duel", "Enter  ·  重新决斗" },
            { "1  ·  Accept the power", "1  ·  接受这份力量" },
            { "2  ·  Refuse the offer", "2  ·  拒绝提议" },
            { "E  ·  Finish conversation", "E  ·  结束对话" },
            { "E  ·  Continue", "E  ·  继续" },
            { "WASD Move · Shift Sprint · Mouse Look · Tab Toggle mouse capture\nLMB Attack · RMB Deflect / Hold Guard · Space Roll · MMB Target lock\nF Sword · R Sword Combo · K Silver Bolt · X Leap · T Torch (preparation)\nQ Blood Burst · C Mist Dash · E Interact · J Journal · Esc Pause", "WASD 移动 · Shift 疾跑 · 鼠标 转镜头 · Tab 捕获／释放鼠标\n左键 攻击 · 右键 弹反／长按格挡 · 空格 翻滚 · 中键 锁敌\nF 收拔剑 · R 剑术连招 · K 银弩箭 · X 跃击 · T 火把（战前）\nQ 血爆 · C 血雾冲刺 · E 交互 · J 调查日志 · Esc 暂停" },
            { "RMB  ·  Deflect", "右键  ·  弹反" },
            { "The mentor waits beneath the throne.", "导师正在王座之下等待。" },
            { "The return route remains open. You can still prepare.", "退路仍然敞开，你还可以继续准备。" },
            { "Approach the gate to reopen it, or inspect the altar when ready.", "靠近大门可返回礼拜堂，准备好后请前往祭坛。" },
            { "Move close to the preparation altar to inspect it.", "靠近战前准备祭坛即可查看。" },
            { "Corruption critical. Another blood act may make the change permanent.", "腐化值已达临界，再使用血术将导致永久堕落。" },
            { "You know what the blood can take. Now see what it can give.", "你已见识过鲜血能夺走什么。现在看看它能赐予什么。" },
            { "You understand now. Let me show you what our strength can do.", "你终于明白了。让我展示这股力量真正的模样。" },
            { "Still holding to that vow? You know what the blood has taken.", "还在坚守那份誓言吗？你明明知道鲜血夺走了什么。" },
            { "Then prove your old vows can survive this power.", "那就证明你的旧誓言能在这股力量下存续吧。" },
            { "You still keep the torch low. Good. Your sword arm is free.", "你依然把火把放得很低。很好，这样持剑的手臂才够灵活。" },
            { "I came looking for you. After all these months, I thought I'd find a grave.", "我一路追寻着你。过了这么久，我原以为找到的只会是一座坟墓。" },
            { "Come to the altar when you're ready. We can talk then. The way back is still open.", "准备好后到祭坛来，我们再谈。身后的退路依然为你敞开。" },
            { "You've used it, haven't you? Wounds that should have killed you closed. Enemies you couldn't beat fell.", "你也用过它了，对吧？本该致命的伤口愈合了，本该赢不了的敌人倒下了。" },
            { "And the missing villagers? Did you sacrifice them for the Blood Source?", "那失踪的村民呢？是你把他们献祭给了血源吗？" },
            { "I did. I thought if I could command it, I could end this war. No more hunters would have to die for it.", "是我做的。我以为只要能掌控它，就能终结这场战争，再也不会有猎人为此丧命。" },
            { "You taught me that what sets us apart is knowing when to lay down the blade.", "是你教会我，我们之所以异于怪物，在于懂得何时放下屠刀。" },
            { "With this power, you need never face the dark as a human again.", "有了这股力量，你再也不必以凡人之躯面对黑暗。" },
            { "Join me. Or draw your blade and stand by your oath.", "加入我。或者拔出你的剑，坚守你的誓言。" },
            { "Look at your hands. The cure can't take you back now. You can still decide what to do with the blood.", "看看你的双手。解药已经救不回你了。但你仍能决定该如何处置这股血脉。" },
            { "LMB  ·  Attack now", "左键  ·  立即攻击" },
            { "Space  ·  Dodge out of the red circle", "空格  ·  翻滚躲出红圈" },
            { "Step off the line, then dash across", "先退开红线，再冲刺穿过" },
            { "Move closer to the red line", "靠近红色血线" },
            { "WASD + C  ·  Dash across the red line", "WASD + C  ·  穿过红线" },
            { "Space  ·  Dodge, then counter", "空格  ·  闪避后反击" },
            { "LMB  ·  Attack Elias", "左键  ·  攻击 Elias Voss" },
            { "Close in, then left-click", "拉近距离后按左键" },
            { "Space  ·  Dodge the next attack", "空格  ·  闪避下一次攻击" },
            { "The Blood Source waited for a new master.", "血源正在等待它的新主人。" },
            { "I swore to end this. Now it answers to me.", "我曾发誓终结这一切。如今，它听命于我。" },
            { "Elias's hold on the blood was gone.", "Elias Voss 对鲜血的掌控已然消散。" },
            { "The blood changed me. It never got to choose who I became.", "鲜血改变了我，但它没能决定我将成为谁。" },
            { "His hold was broken. The marks were still there.", "他的枷锁已碎，但印记依然留存。" },
            { "The cure had come too late.", "解药……终究来得太迟。" },
            { "I never found enough to make the cure.", "我未能集齐足够的解药碎片。" },
            { "I left the throne behind. The infection came with me.", "我离开了王座，而感染也随我一同离去。" },
        };

        public static string T(string text)
        {
            if (!CourtyardText.Chinese || string.IsNullOrEmpty(text)) return text;
            if (Map.TryGetValue(text, out var zh)) return zh;
            if (text.StartsWith("You have already studied: "))
                return "你已经查看过：" + text.Substring(26);
            if (text.StartsWith("HP   ")) return "生命   " + text.Substring(5);
            if (text.StartsWith("HP  ")) return "生命  " + text.Substring(4);
            if (text.StartsWith("BP ")) return text.Replace("BP ", "血能 ").Replace("Corruption ", "腐化 ");
            if (text.StartsWith("Blood Mist Dash recharges in "))
                return "血雾冲刺冷却中：" + text.Substring(29);
            if (text.Contains("\nAccept to strengthen Blood Burst"))
            {
                int idx = text.IndexOf("\nAccept to strengthen Blood Burst");
                return T(text.Substring(0, idx)) + "\n接受将强化「血爆」但大幅增加腐化；拒绝将强化弹反与反击。";
            }
            return text;
        }
    }
}
