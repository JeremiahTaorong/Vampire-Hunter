# 章节修改入口

这是正式整合工程的协作入口。用 Unity **2022.3.62f3** 打开 `VampireHunter_Project/`，从自己章节的分支开始。各分支均包含完整工程，便于保留 Unity 的资源 GUID、共享角色和跨章存档依赖。

| 章节与试玩入口 | 起始分支 | Unity 编辑入口 | 主要修改范围 |
| --- | --- | --- | --- |
| 序章 · 主菜单回车 | [chapter/00-prologue](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/00-prologue) | [Prologue_CastleVista.unity](../VampireHunter_Project/Assets/Demo/Scenes/Prologue_CastleVista.unity) | [序章脚本所在目录](../VampireHunter_Project/Assets/Demo/Scripts)，优先查看 `Prologue*`、`DemoPrologueFlow.cs`、`EvidenceInspection.cs`。 |
| 01 荒废庭院 · 按 `1` | [chapter/01-courtyard](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/01-courtyard) | [Courtyard_LibraryHall.unity](../VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) | [Courtyard](../VampireHunter_Project/Assets/Chapters/Courtyard)，负责庭院环境、线索、城门与通往藏书大厅的动线。 |
| 02 藏书大厅 · 按 `2` | [chapter/02-library-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/02-library-hall) | [Courtyard_LibraryHall.unity](../VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) | [LibraryHall](../VampireHunter_Project/Assets/Chapters/LibraryHall) 和 [CourtyardLibraryArrival.cs](../VampireHunter_Project/Assets/Chapters/Courtyard/Runtime/CourtyardLibraryArrival.cs)，负责书架、调查点和墓穴入口。 |
| 04 地下墓穴入口 · 按 `4` | [chapter/04-crypt-entrance](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/04-crypt-entrance) | [Crypt_04_05.unity](../VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) | [Crypt](../VampireHunter_Project/Assets/Crypt)，主要是入口调查、血印和入场过场。原组员工程 [jidnd/Vampire-Hunter-0405](https://github.com/jidnd/Vampire-Hunter-0405)。 |
| 05 血祭大厅 · 按 `5` | [chapter/05-blood-ritual-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/05-blood-ritual-hall) | [Crypt_04_05.unity](../VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) | [Crypt](../VampireHunter_Project/Assets/Crypt)，主要是备战、战斗、精华和通往 06 的交接。 |
| 06 残破礼拜堂 · 按 `6` | [chapter/06-ruined-chapel](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/06-ruined-chapel) | [Room06_RuinedChapel.unity](../VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity) | [Room06](../VampireHunter_Project/Assets/Room06)，包含执钟者、教堂互动与 HUD。原组员工程 [lovep99/Vampire-Hunter-Room06](https://github.com/lovep99/Vampire-Hunter-Room06)，执钟者来源为 `a28b5af`。 |
| 08 王座大厅 · 按 `8` | [chapter/08-throne-room](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/08-throne-room) | [ThroneRoom.unity](../VampireHunter_Project/Assets/Chapters/ThroneRoom/Scenes/ThroneRoom.unity) | [ThroneRoom](../VampireHunter_Project/Assets/Chapters/ThroneRoom)，包含战前演出、Elias Voss 决斗和结局。原组员工程 [FANSHU-0826/Vampire-Hunter](https://github.com/FANSHU-0826/Vampire-Hunter/tree/finale/throne-room-20261206)。 |

01/02 与 04/05 各共用一份场景文件。同组先协调同一个 `.unity` 文件的改动，轮流保存和提交。当前构建菜单没有独立的 03、07 入口。[查看这两章的设计资料](../README.md#章节下载与编辑入口)。

## 拉取和修改

下面以 06 为例，其他章节把命令里的分支名换成表中的分支。

```bash
git clone --single-branch --branch chapter/06-ruined-chapel https://github.com/JeremiahTaorong/Vampire-Hunter.git
cd Vampire-Hunter
git lfs pull
git switch -c work/room06-update
```

Unity Hub 中添加克隆目录下的 `VampireHunter_Project/`。编辑表中对应场景，体验测试从 [DemoChapterMenu.unity](../VampireHunter_Project/Assets/Demo/Scenes/DemoChapterMenu.unity) 进入对应章节，以便初始化正式存档和跨章状态。章节试玩使用独立存档。

新增、移动或重命名 Unity 资源时一起提交 `.meta`。日志、启动菜单和跨章交接位于 [Demo/Scripts](../VampireHunter_Project/Assets/Demo/Scripts)，正式玩家战斗与角色资源位于 [CombatTest_20261129](../VampireHunter_Project/Assets/Demo/CombatTest_20261129)，改动这些共用模块请在交付时标注影响的章节。提交说明附上试玩入口、改动场景和验证结果。组员可以把工作分支推到自己的 fork，再向正式仓库提交 PR。
