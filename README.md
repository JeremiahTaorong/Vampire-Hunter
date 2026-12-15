# 长夜无赦 · The Unshriven Night

> *"Humanity, or corruption — make your choice."*
> 「人性，还是堕落——做出你的选择。」

**当前正式版本 / Official Release**: `v1.1.0` · **Unity 2022.3.62f3 / URP** · **macOS Universal (`arm64` + `x86_64`)**

- **[下载 macOS 正式版 / Download macOS v1.1.0](https://github.com/JeremiahTaorong/Vampire-Hunter/releases/tag/v1.1.0)**
- **[第三方素材署名与授权说明 / Third-Party Notices](THIRD_PARTY_NOTICES.txt)** · **[素材核对清单](Docs/2026-12-15_发行候选/素材核对.md)**
- **[更新日志 / Change Log](Docs/CHANGE_LOG.md)** · **[开发记录](Docs/开发记录.md)** · **[正式发行交付报告](Docs/2026-12-15_正式发行交付报告_v1.1.0.md)**

---

## 游戏简介 / Overview

《长夜无赦》（*The Unshriven Night*）是一款暗黑奇幻第三人称动作调查游戏。你扮演圣团猎人学徒，循着失踪村民与导师 Elias Voss 的踪迹踏入被血源笼罩的古堡。在不得不借用血系力量求生的同时，每一次调查、净化与抉择都将决定你最终守住人性，还是彻底堕落。

*The Unshriven Night* is a dark-fantasy third-person action-investigation game. Playing as an apprentice hunter of the Order, you follow the trail of missing villagers and your mentor Elias Voss into a blood-haunted castle. Forced to wield forbidden blood power to survive, your clues, purifications, and final choice determine whether you preserve your humanity or succumb to corruption.

### 完整游玩顺序 / Playthrough Order

1. **序章（Prologue）** — 调查林边村庄、盘问证人、收集证物并推理线索，穿过山门前往古堡。
2. **第一章 · 荒废庭院（Courtyard）** — 双层遗迹探索、圣系技能与血仆/血兽战斗，收集首份解药碎片与洁净圣灰。
3. **第二章 · 藏书大厅（Library Hall）** — 追查导师手记与线性代数旋转书架谜题，开启通往地下的北门。
4. **第三章 · 地下墓穴（Crypt Entrance）** — 感染与旧封印共鸣、血系能力觉醒，首次直面腐化值代价。
5. **第四章 · 血祭大厅（Blood Ritual Hall）** — 祭坛决战、幸存者证词与主线解药碎片收集。
6. **第五章 · 残破礼拜堂（Ruined Chapel）** — 双翼探索、执钟者首领战、第三份解药碎片与圣灰补给。
7. **终章 · 王座大厅（Throne Room）** — 封闭祭坛、与导师 Elias Voss 决战（含二阶段变奏配乐），根据立场、解药碎片与永久堕落状态触发 **三种结局（Humanity / Inheritance / Too Late）** 与完整八段故事回顾。

### v1.1.0 核心特性 / Key Features

- 哥特式主菜单原画与 7 张独立章节选择卡图；首次启动无有效正式存档时自动隐藏「继续」，正式存档与章节试玩存档完全隔离。
- 中文默认、英文可实时切换的双语系统（主菜单设置首项切换），覆盖菜单、片头字幕、对话、手札、地图、剧情解析与结局回顾。
- 英文开场旁白、序章证人与猎人配音及终章完整配音；8 首场景配乐（含终章二阶段配乐）、怪物音效、脚步声与战斗音效。
- 全章节可行走区域地图（`M` 键或手札内切换）与跨章剧情解析系统（`J` 键打开羊皮古籍手札）。
- 完整解药碎片（3 份）、洁净圣灰（`3` 使用 / `L` 预览净化效果）、腐化值与永久堕落判定机制。
- 原生全屏启动、统一 `ESC` 暂停菜单、交互结束后鼠标自动回锁与流畅章节过渡。

---

## 操作键位 / Controls

| 功能 / Action | 键位 / Key |
| --- | --- |
| 移动 / Move | `W` `A` `S` `D` |
| 疾跑 / Sprint | `Shift` |
| 翻滚闪避 / Roll | `Space` |
| 普攻 / Light Attack | 鼠标左键 (`LMB`) |
| 格挡 / 弹反 / Block & Parry | 长按/点按鼠标右键 (`RMB`) |
| 锁定敌人 / Lock-On | 鼠标中键 (`MMB`) |
| 互动 / 调查 / Interact | `E` |
| 收拔剑 / Sheathe / Draw | `F` |
| 圣水 / 血爆 / Skill 1 | `Q` |
| 银光冲刺 / 血雾冲刺 / Skill 2 | `C` |
| 剑术连招 / Combo | `R` |
| 银弩箭 / Silver Bolt | `K` |
| 火把 / Torch | `T` |
| 生命药剂 / 血能再生 / 洁净圣灰 | `1` / `2` / `3`（`L` 预览圣灰净化效果） |
| 羊皮古籍手札 & 剧情解析 / Journal | `J` |
| 章节地图 / Map | `M` |
| 切换光标捕获 / Toggle Cursor Lock | `Tab` |
| 暂停 / 返回 / Pause & Back | `Esc` |

---

## 系统要求与安装 / Requirements & Installation

- **系统 / OS**: macOS 12+（Apple Silicon `arm64` 与 Intel `x86_64` 双架构通用包）
- **开发工程 / Unity**: Unity `2022.3.62f3` (URP)
- **安装说明**: 从 [Releases](https://github.com/JeremiahTaorong/Vampire-Hunter/releases/tag/v1.1.0) 下载 `长夜无赦-macOS-v1.1.0.zip`，解压后双击 `长夜无赦.app` 启动。首次运行如遇 macOS 未公证拦截，请右键应用选择「打开」，或在终端执行 `xattr -dr com.apple.quarantine 长夜无赦.app`。

---

## 章节下载与编辑入口 / Chapter Editing Branches

每个可独立试玩的章节均有对应的 Git 分支（保留共享角色、素材 GUID 与跨章存档）：

| 章节 | 章节分支 | Unity 场景与主要脚本 |
| --- | --- | --- |
| 00 序章 | [chapter/00-prologue](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/00-prologue) | [Prologue_CastleVista.unity](VampireHunter_Project/Assets/Demo/Scenes/Prologue_CastleVista.unity) · [Demo/Scripts](VampireHunter_Project/Assets/Demo/Scripts) |
| 01 荒废庭院 | [chapter/01-courtyard](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/01-courtyard) | [Courtyard_LibraryHall.unity](VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) · [Chapters/Courtyard](VampireHunter_Project/Assets/Chapters/Courtyard) |
| 02 藏书大厅 | [chapter/02-library-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/02-library-hall) | [Courtyard_LibraryHall.unity](VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) · [Chapters/LibraryHall](VampireHunter_Project/Assets/Chapters/LibraryHall) |
| 04 地下墓穴入口 | [chapter/04-crypt-entrance](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/04-crypt-entrance) | [Crypt_04_05.unity](VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) · [Crypt/Runtime](VampireHunter_Project/Assets/Crypt/Runtime) |
| 05 血祭大厅 | [chapter/05-blood-ritual-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/05-blood-ritual-hall) | [Crypt_04_05.unity](VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) · [Crypt/Runtime](VampireHunter_Project/Assets/Crypt/Runtime) |
| 06 残破礼拜堂 | [chapter/06-ruined-chapel](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/06-ruined-chapel) | [Room06_RuinedChapel.unity](VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity) · [Room06](VampireHunter_Project/Assets/Room06) |
| 08 王座大厅 | [chapter/08-throne-room](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/08-throne-room) | [ThroneRoom.unity](VampireHunter_Project/Assets/Chapters/ThroneRoom/Scenes/ThroneRoom.unity) · [Chapters/ThroneRoom](VampireHunter_Project/Assets/Chapters/ThroneRoom) |

克隆与本地打开工程：

```bash
git lfs install
git clone https://github.com/JeremiahTaorong/Vampire-Hunter.git
cd Vampire-Hunter
git lfs pull
```

在 Unity Hub 中选择 **Add → Add project from disk**，打开 `VampireHunter_Project/`，从 [DemoChapterMenu.unity](VampireHunter_Project/Assets/Demo/Scenes/DemoChapterMenu.unity) 进入 Play Mode。更多协作说明见 [章节修改指南](Docs/CHAPTER_EDITING.md)。

---

## 第三方素材与授权边界说明 / Third-Party Assets & Licensing

- 已确认来源的第三方模型、音乐、音效、字体与开源组件（CC BY 4.0、CC0 1.0、MIT、SIL OFL 1.1、Unity Companion License）已完整收录于 [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt)。
- **源码仓库与编译游戏包的授权差异提示**：本项目部分场景沿用了 Unity Asset Store 标准 EULA 素材（如 Viking Village、Essential Nature Pack、Conifers [BOTD]、URP Medieval Fantasy、FREE Shirtless Zombie 等）及若干来源待补齐的旧石作/场景模型（详见 [素材核对清单](Docs/2026-12-15_发行候选/素材核对.md)）。上述 Asset Store 素材可合法随编译后的游戏安装包分发，但不建议将其原始工程文件作为公开模板二次分发；如需面向商业或公开开源模板长期分发，请先完成核对清单中待查证项目的溯源或替换。
