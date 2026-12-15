using System.Collections.Generic;
using UnityEngine;

namespace VampireHunter.Crypt
{
    internal static class CryptText
    {
        static Font chineseFont;
        public static Font ChineseFont => chineseFont ? chineseFont : (chineseFont =
            Font.CreateDynamicFontFromOSFont(new[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "STHeiti" }, 20));

        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            { "04 / BENEATH THE SEAL", "第三章 · 封印之下" },
            { "05 / THE LAST RITUAL", "第四章 · 血祭大厅" },
            { "CRYPT  /  VAMPIRE HUNTER", "地下墓穴  /  吸血鬼猎人" },
            { "Field Notes [J]", "调查日志 [J]" },
            { "Preparation / Esc", "战前准备 / P" },
            { "DEFEATED", "已战败" },
            { "SHIELD BROKEN", "血盾已破" },
            { "BLOOD SHIELD", "血盾护体" },
            { "EXIT READY", "出口已开" },
            { "CLEARED", "已清场" },
            { "PREPARATION", "战前准备" },
            { "EXPLORATION", "探索中" },
            { "RITUAL GUARDIAN  /  BLOOD SHIELD", "血祭守卫  /  血盾" },
            { "RITUAL GUARDIAN  /  SHIELD BROKEN", "血祭守卫  /  血盾已破" },
            { "RITUAL PULSE — leave the marked ground", "血祭脉冲 — 离开红色标记区域" },
            { "The seal awakens...", "封印正在苏醒..." },
            { "A trace of the villagers. They were led north.", "村民的痕迹。他们被带往了北方。" },
            { "THE CRYPT CLAIMED YOU", "墓穴吞噬了你" },
            { "Return to checkpoint / Enter", "返回检查点 / Enter" },
            { "Return to checkpoint / R", "返回检查点 / R" },
            { "Continue exploring / Esc", "继续探索 / Esc" },
            { "End playtest", "结束试玩" },
            { "Close / Esc", "关闭 / Esc" },
            { "PREPARATION / CONTROLS", "战前准备 / 操作说明" },
            { "Blood Burst equipped — click to unequip", "已装备「血爆」— 点击卸下" },
            { "Equip Blood Burst", "装备「血爆」" },
            { "Begin ritual fight", "开始血祭战斗" },
            { "DEVELOPMENT ENTRIES / isolated saves / F8 motion library", "开发调试入口 / 独立存档 / F8 动作库" },
            { "Restore normal play save", "恢复正常游玩存档" },
            { "Return to the crypt", "返回墓穴" },
            { "PAUSED", "游戏暂停" },
            { "The game paused when you switched windows.\nResume when you are ready.", "切换窗口时游戏已自动暂停。\n准备好后即可继续。" },
            { "Resume / Esc", "继续游戏 / Esc" },
            { "SAVE COULD NOT BE READ", "无法读取存档" },
            { "Your previous save files have been kept.\nRetry loading, or start again while keeping a recovery copy of the old files.", "先前的存档文件已保留。\n可重试读取，或在保留旧存档备份的情况下重新开始。" },
            { "Retry loading save", "重试读取存档" },
            { "Start new game / keep previous save files", "开始新游戏 / 保留旧存档备份" },
            { "Retry saving progress", "重试保存进度" },
            { "Dismiss", "关闭" },
            { "WASD Move   /   Shift Run   /   Space Dodge   /   LMB Attack   /   E Interact   /   Esc Controls", "WASD 移动  /  Shift 疾跑  /  空格 翻滚  /  左键 攻击  /  E 交互  /  Esc 暂停" },
            { "WASD Move   /   Shift Run   /   Space Dodge   /   F Equip sword\nLMB Attack   /   R Combo   /   Hold RMB Guard   /   MMB Lock target\nE Interact   /   Hold E Absorb essence   /   Q Blood Burst   /   1 Potion   /   2 Regenerate\nTab Release/capture cursor   /   P Prepare   /   L Loadout   /   3 Ash   /   Esc Pause", "WASD 移动  /  Shift 疾跑  /  空格 翻滚  /  F 收拔剑\n左键 攻击  /  R 重击  /  长按右键 防御  /  中键 锁定目标\nE 交互  /  长按 E 吸收精华  /  Q 血爆  /  1 药剂  /  2 再生\nTab 释放/锁定鼠标  /  P 准备  /  L 装配  /  3 洁净圣灰  /  Esc 暂停" },
            { "The crypt lies beyond the library.\nInvestigate the ancient seal and search for the missing villagers.", "墓穴就在藏书大厅之后。\n调查古代血印，搜寻失踪村民的下落。" },
            { "Battle in progress. Q breaks the blood shield; basic hits restore BP.\nWatch the guardian and move out of orange warnings.", "战斗进行中。按 Q 击破血盾；普攻命中可恢复 BP。\n留意守卫动向，避开橙色预警区。" },
            { "The ritual guardian has fallen.\nRecover the antidote fragment, speak to the survivor, then use the north exit.", "血祭守卫已倒下。\n取回解药碎片，与幸存者交谈，然后从北门离开。" },
            { "Equip Blood Burst, then use the Rune Stone to begin the ritual.\nQ breaks the blood shield; basic hits restore BP.\nMove out of orange warnings.", "请先装备「血爆」，然后使用符文石开始血祭战斗。\nQ 可破除血盾；普攻恢复 BP。\n注意躲开橙色预警区域。" },
            { "Follow the disturbed tombs. Investigate the ancient blood seal.", "沿着被翻动过的墓冢前进，调查古代血印。" },
            { "Follow the pulsing veins back to the old hunter seal.", "沿着搏动的血脉返回旧猎人封印。" },
            { "Follow the lit torches toward the opening north gate.", "沿着点亮的火把前往正在开启的北门。" },
            { "Cross the north gate.\nEnter the ritual hall.", "穿过北门。\n进入血祭大厅。" },
            { "Shield down: attack now.\nMove out of orange warnings.", "血盾已破：趁现在攻击！\n注意避开橙色预警区。" },
            { "Q: break the blood shield.\nBasic hits restore BP.\nMove out of orange warnings.", "Q：击破血盾。\n普攻命中恢复 BP。\n注意避开橙色预警区。" },
            { "Go to the preparation area at the hall entrance.", "前往大厅入口处的战前准备区。" },
            { "Open Preparation [P].\nEquip Blood Burst.", "打开战前准备 [P]。\n装备「血爆」。" },
            { "Use the Rune Stone or Preparation [P] to begin the ritual fight.", "使用符文石或在战前准备 [P]中开始血祭战斗。" },
            { "Recover the antidote fragment from the altar.", "从祭坛取回解药碎片。" },
            { "Speak to the survivor on the right.", "与右侧的幸存者交谈。" },
            { "Follow the north passage to the ruined chapel.", "从北侧通道前往残破礼拜堂。" },
            { "Q the red conduit to interrupt. Catch the shield in the same blast.", "对准红色导管按 Q 打断脉冲，同时波及血盾。" },
            { "Q the red conduit to interrupt the pulse.", "对准红色导管按 Q 打断血祭脉冲。" },
            { "Aim at visible ground within 8 metres.", "请瞄准 8 米内可见的地面。" },
            { "The walls have veins. Follow their heartbeat back through the tombs.", "墙壁上浮现了血脉。循着心跳声返回墓室深处。" },
            { "Essence absorbed. No Corruption gained.", "已吸收精华，未增加腐化值。" },
            { "Defeated. Press Enter to return to the checkpoint.", "已战败。按 Enter 返回检查点。" },
            { "Defeated. Press R to return to the checkpoint.", "已战败。按 R 返回检查点。" },
            { "The old seal answers. Follow the light toward the northern gate.", "旧封印做出了回应。沿着光亮前往北门。" },
            { "Checkpoint recorded. Already used supplies do not return.", "检查点已记录。已消耗的补给不会复原。" },
            { "The ritual guardian is still watching.", "血祭守卫仍在注视着这里。" },
            { "Defeat the ritual guardian before leaving.", "离开前必须击败血祭守卫。" },
            { "The Library route is unavailable.", "藏书大厅路线暂不可用。" },
            { "Equip Blood Burst before beginning the ritual fight.", "开始血祭战斗前请先装备「血爆」。" },
            { "Break the blood shield with Q. Basic hits restore a little BP, even against the shield.", "用 Q 击破血盾。普攻命中血盾也能恢复少量 BP。" },
            { "The northern passage is open. Continue north to the ritual hall.", "北方通道已开启。继续向北前往血祭大厅。" },
            { "Ritual silenced. Speak to the survivor and recover the antidote fragment.", "血祭已平息。与幸存者交谈并取回解药碎片。" },
            { "BLOOD SEAL / Already investigated", "古代血印 / 已调查" },
            { "ANCIENT BLOOD SEAL / Left click to investigate", "古代血印 / 左键调查" },
            { "OLD HUNTER SEAL / Gate opening", "旧猎人封印 / 大门正在开启" },
            { "OLD HUNTER SEAL / Attuned - passage open", "旧猎人封印 / 已共鸣 · 通道已开" },
            { "OLD HUNTER SEAL / Left click to attune", "旧猎人封印 / 左键共鸣" },
            { "UNAVAILABLE", "不可用" },
            { "NO POTIONS", "无药剂" },
            { "FULL HP", "生命已满" },
            { "READY", "就绪" },
            { "Potions cannot be used in Fallen form.", "堕落形态下无法使用药剂。" },
            { "No potions remain.", "已无剩余药剂。" },
            { "Health is already full.", "生命值已满。" },
            { "Skill is cooling down.", "技能冷却中。" },
            { "Not enough BP. Land basic hits to recover blood.", "BP 不足。普攻命中敌人可恢复血能。" },
            { "INFECTED", "已感染" },
            { "WASD Move   /   Shift Run   /   Space Dodge   /   LMB Attack   /   E Interact   /   J Notes   /   Esc Pause", "WASD 移动  /  Shift 疾跑  /  空格 翻滚  /  左键 攻击  /  E 交互  /  J 调查日志  /  Esc 暂停" },
            { "LMB Strike   Hold RMB Guard   Space Dodge   R Combo   F Sword   T Torch   MMB Lock   E Interact   J Notes   Esc Pause", "左键 攻击   长按右键 防御   空格 翻滚   R 重击   F 收拔剑   T 火把   中键 锁定   E 交互   J 日志   Esc 暂停" },
            { "Voss field notes", "Elias Voss 的战地手记" },
            { "Torn hunter cloth", "撕裂的猎人布片" },
            { "Antidote fragment", "解药碎片" },
            { "Ancient seal — investigate", "古代血印 — 调查" },
            { "Surviving villager", "幸存村民" },
            { "Rune Stone — begin ritual fight", "符文石 — 开始血祭战斗" },
            { "Passage to the chapel", "通往礼拜堂" },
            { "Empty prisoner chains", "空铁链" },
            { "Hunter checkpoint", "猎人检查点" },
            { "Forgotten hunter seal — attune", "旧猎人封印 — 血脉共鸣" },
            { "Preparation lectern", "战前准备讲台" },
            { "Return to library", "返回藏书大厅" },
            { "Hold E / Absorb guardian essence", "长按 E / 吸收守卫精华" },
            { "Essence blocked / Move around the obstacle", "精华被阻挡 / 请绕开障碍物" },
            { "Returned to safe ground.", "已返回安全地面。" },
            { "SHIELD SHATTERED / RITUAL INTERRUPTED", "血盾破碎 / 血祭被打断" },
            { "RITUAL INTERRUPTED — source silenced", "血祭被打断 — 能量源已平息" },
            { "A HUNTER'S TORN CLOTH", "猎人的撕裂布片" },
            { "A strip of familiar black fabric caught beneath the fallen stones.\n\nSomeone passed this way recently. The old seals were disturbed from within.", "一块压在落石下的熟悉黑色教团布料。\n\n不久前曾有人经过这里，旧封印是从内部被惊动的。" },
            { "CHAINS WITHOUT PRISONERS", "空无一人的铁链" },
            { "The iron is worn bright where hands pulled against it. Small belongings lie among the links.\n\nThe missing villagers were brought down alive.", "铁链在双手拉扯处磨得发亮，链环间散落着些许随身物品。\n\n失踪的村民是被活生生带到地下的。" },
            { "A VOICE IN THE DARK", "黑暗中的声音" },
            { "Most of us never left the altar. A few were kept alive.\n\nThere was a hunter here. He knew the symbols. I thought he had come to save us.\n\nFind his records. Please.", "我们大多数人都没能离开祭坛，只有少数人被留了活口。\n\n曾有一位猎人来过这里，他认识这些符文……我原以为他是来救我们的。\n\n请务必找到他的记录。" },
            { "ELIAS VOSS — FIELD NOTES", "Elias Voss — 战地手记" },
            { "I once thought the first use would be the last.\n\nThe seal answers living blood. Do not mistake its gift for freedom. The cost remains, even when the pain has passed.", "我曾以为第一次使用就会是最后一次。\n\n血印只会回应活人的鲜血。不要把它的馈赠误认作自由——即便痛苦消退，代价依然存在。" },
            { "E / Voss field notes", "E / Elias Voss 的战地手记" },
            { "E / Torn hunter cloth", "E / 撕裂的猎人布片" },
            { "E / Antidote fragment", "E / 拾取解药碎片" },
            { "E / Ancient seal — investigate", "E / 古代血印 — 调查" },
            { "E / Surviving villager", "E / 幸存村民" },
            { "E / Rune Stone — begin ritual fight", "E / 符文石 — 开始血祭战斗" },
            { "E / Passage to the chapel", "E / 前往礼拜堂" },
            { "E / Empty prisoner chains", "E / 空铁链" },
            { "E / Hunter checkpoint", "E / 猎人检查点" },
            { "E / Forgotten hunter seal — attune", "E / 旧猎人封印 — 血脉共鸣" },
            { "E / Preparation lectern", "E / 战前准备讲台" },
            { "E / Return to library", "E / 返回藏书大厅" },
            { "Hold E to absorb the guardian's essence.", "长按 E 吸收守卫的精华。" },
            { "The old seals were disturbed from within.", "旧封印是从内部被惊动的。" },
            { "Something is sealed beneath these stones.", "这片石阶之下封印着某种东西。" },
            { "The altar feeds the guardian's blood shield.", "祭坛正在为守卫的血盾提供能量。" },
            { "A few were kept alive.", "有几个人被留了活口。" },
            { "Prepare before you approach the ritual.", "靠近血祭前请先做好战前准备。" },
            { "The seal answers living blood.", "血印只会回应活人的鲜血。" },
            { "Follow the pulse back to the old hunter seal.", "顺着搏动的血脉返回旧猎人封印。" },
        };

        public static string T(string text)
        {
            if (!CourtyardText.Chinese || string.IsNullOrEmpty(text)) return text;
            if (Map.TryGetValue(text, out var zh)) return zh;
            if (text.StartsWith("HP  ")) return "生命  " + text.Substring(4);
            if (text.StartsWith("BP  ")) return "血能  " + text.Substring(4);
            if (text.StartsWith("STA ")) return "体力 " + text.Substring(4);
            if (text.StartsWith("OBJECTIVE / ")) return "当前目标 / " + T(text.Substring(12));
            if (text.StartsWith("TARGET / ")) return "目标 / " + text.Substring(9);
            if (text.StartsWith("CD ")) return "冷却 " + text.Substring(3);
            if (text.StartsWith("NEED ") && text.EndsWith(" BP")) return "需要 " + text.Substring(5, text.Length - 8) + " BP";
            if (text.StartsWith("C  "))
            {
                return text.Replace("C  ", "腐化  ")
                    .Replace("FALLEN", "永久堕落")
                    .Replace("TEMPORARY", "临时堕落")
                    .Replace("INFECTED", "已感染");
            }
            if (text.StartsWith("BLOOD  ")) return text.Replace("BLOOD  ", "血能  ").Replace("CORRUPTION  ", "腐化  ");
            if (text.StartsWith("Left click / ")) return "左键 / " + text.Substring(13);
            return text;
        }
    }
}
