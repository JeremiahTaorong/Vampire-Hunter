# 长夜无赦 · The Unshriven Night

正式整合工程使用 **Unity 2022.3.62f3 / URP**。[下载 macOS 试玩版](https://github.com/JeremiahTaorong/Vampire-Hunter/releases/latest)。

## 章节下载与编辑入口

每个可独立试玩的章节都有自己的 Git 分支。分支包含完整 Unity 工程，保留该章需要的共享角色、素材 GUID 和跨章存档。组员只需下载表里自己的分支，修改自己负责的场景和脚本。

| 章节 | 章节下载分支 | Unity 场景与修改范围 | 主菜单试玩 |
| --- | --- | --- | --- |
| 00 序章 | [chapter/00-prologue](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/00-prologue) | [序章场景](VampireHunter_Project/Assets/Demo/Scenes/Prologue_CastleVista.unity) · 调查失踪村民、与幸存者对话、收集证物，沿山路前往古堡。逻辑在 [Demo/Scripts](VampireHunter_Project/Assets/Demo/Scripts) 的 `Prologue*`、`DemoPrologueFlow.cs` 和 `EvidenceInspection.cs`。 | 回车开始新游戏，Esc 跳过开场 CG |
| 01 荒废庭院 | [chapter/01-courtyard](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/01-courtyard) | [庭院与藏书大厅场景](VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) · 庭院环境、调查线索、城门和前往藏书大厅的路线。脚本与资源见 [Courtyard](VampireHunter_Project/Assets/Chapters/Courtyard)。 | `1` |
| 02 藏书大厅 | [chapter/02-library-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/02-library-hall) | [庭院与藏书大厅场景](VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) · 旋转书架谜题、调查点和墓穴入口。脚本与资源见 [LibraryHall](VampireHunter_Project/Assets/Chapters/LibraryHall)。 | `2` |
| 04 地下墓穴入口 | [chapter/04-crypt-entrance](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/04-crypt-entrance) | [地下墓穴与血祭大厅场景](VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) · 墓穴入口调查、血印和入场过场。脚本见 [Crypt/Runtime](VampireHunter_Project/Assets/Crypt/Runtime)。 | `4` |
| 05 血祭大厅 | [chapter/05-blood-ritual-hall](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/05-blood-ritual-hall) | [地下墓穴与血祭大厅场景](VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) · 战前准备、血祭战斗、精华和前往礼拜堂的交接。脚本见 [Crypt/Runtime](VampireHunter_Project/Assets/Crypt/Runtime)。 | `5` |
| 06 残破礼拜堂 | [chapter/06-ruined-chapel](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/06-ruined-chapel) | [礼拜堂场景](VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity) · 教堂互动、执钟者战斗、演出和 HUD。脚本与资源见 [Room06](VampireHunter_Project/Assets/Room06)。 | `6` |
| 08 王座大厅 | [chapter/08-throne-room](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/08-throne-room) | [王座厅场景](VampireHunter_Project/Assets/Chapters/ThroneRoom/Scenes/ThroneRoom.unity) · 战前对话、Elias Voss 决斗和结局演出。脚本与资源见 [ThroneRoom](VampireHunter_Project/Assets/Chapters/ThroneRoom)。 | `8` |

当前试玩版为 03、07 提供设计资料，主菜单没有这两章的独立入口。

- [03 图书馆密室](Docs/Vampire_Hunter_Complete_Story_Narrative_v2_2026-10-28.md?plain=1#L161) · 感染后回访书库，使用血系能力进入密室，调查导师日记和解药碎片。
- [07 钟楼上层](Docs/Vampire_Hunter_Complete_Story_Narrative_v2_2026-10-28.md?plain=1#L209) · 根据导师遗书和钟面线索推断敲钟顺序，调查导师私信和解药碎片。

01 与 02 共用一个 `.unity` 文件，04 与 05 也共用一个。负责相邻章节的组员请先协调对共有场景的修改，避免两个 PR 同时改同一份场景。

## 下载、修改和交回

1. 安装 Git、Git LFS 和 Unity 2022.3.62f3。把下面的 `chapter/06-ruined-chapel` 换成自己章节的完整分支名，最后的目录名也可以自定。每个章节只需克隆一次。

   ```bash
   git lfs install
   git clone --single-branch --branch chapter/06-ruined-chapel https://github.com/JeremiahTaorong/Vampire-Hunter.git Vampire-Hunter-06
   cd Vampire-Hunter-06
   git lfs pull
   git switch -c work/room06-update
   ```

2. 在 Unity Hub 选择 **Add → Add project from disk**，添加克隆目录里的 `VampireHunter_Project/`。打开表中的场景进行编辑。新增、移动或重命名资源时，提交对应的 `.meta` 文件。
3. 从 [DemoChapterMenu.unity](VampireHunter_Project/Assets/Demo/Scenes/DemoChapterMenu.unity) 进入 Play 模式，再按各章试玩键，确保正常初始化该章状态。编号章节速选使用独立存档。
4. 在 GitHub fork 本仓库，将工作分支推到自己的 fork，再向本仓库的 `main` 提交 Pull Request。PR 写明改动场景、试玩结果和受影响的共享功能。以下继续以 06 为例。

   ```bash
   git add -- "VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity"
   git commit -m "Update Room 06 gameplay"
   git remote add fork https://github.com/YOUR-GITHUB-USERNAME/Vampire-Hunter.git
   git push -u fork work/room06-update
   ```

[章节修改指南](Docs/CHAPTER_EDITING.md) · [开发与构建交接](Docs/HANDOFF_20261208.md) · [更新记录](Docs/CHANGE_LOG.md)
