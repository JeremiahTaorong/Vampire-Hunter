# 长夜无赦 · The Unshriven Night

正式 Unity 工程来自 2026-12-12 发布的桌面版本，使用 **Unity 2022.3.62f3 / URP**。

## 组员下载和修改章节

| 章节 | 下载分支 | Unity 场景 | 主菜单试玩键 |
| --- | --- | --- | --- |
| 序章 | [chapter/00-prologue](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/00-prologue) | [Prologue_CastleVista.unity](VampireHunter_Project/Assets/Demo/Scenes/Prologue_CastleVista.unity) | 回车 |
| 01 庭院／02 藏书大厅 | [chapter/01-02-courtyard-library](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/01-02-courtyard-library) | [Courtyard_LibraryHall.unity](VampireHunter_Project/Assets/Demo/LibraryConnection/Courtyard_LibraryHall.unity) | `1`／`2` |
| 04 地下墓穴／05 血祭大厅 | [chapter/04-05-crypt](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/04-05-crypt) | [Crypt_04_05.unity](VampireHunter_Project/Assets/Crypt/Generated/Crypt_04_05.unity) | `4`／`5` |
| 06 残破礼拜堂 | [chapter/06-ruined-chapel](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/06-ruined-chapel) | [Room06_RuinedChapel.unity](VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity) | `6` |
| 08 王座大厅 | [chapter/08-throne-room](https://github.com/JeremiahTaorong/Vampire-Hunter/tree/chapter/08-throne-room) | [ThroneRoom.unity](VampireHunter_Project/Assets/Chapters/ThroneRoom/Scenes/ThroneRoom.unity) | `8` |

01/02 共用庭院与藏书大厅场景，04/05 共用墓穴场景。同组成员请协调对同一 `.unity` 文件的修改。各章节分支都包含完整工程及共享资源。

1. **准备工具。** 安装 Git、Git LFS 和 Unity 2022.3.62f3。Windows 可用 Git Bash 或 PowerShell，macOS 可用终端。先执行 `git lfs install`。
2. **下载自己的章节。** 复制上表的分支名。下面以 06 为例，其他章节替换 `--branch` 后的分支名和末尾的本地文件夹名。

   ```bash
   git clone --branch chapter/06-ruined-chapel https://github.com/JeremiahTaorong/Vampire-Hunter.git Vampire-Hunter-06
   cd Vampire-Hunter-06
   git lfs pull
   git switch -c work/room06-update
   ```

3. **打开并修改。** 在 Unity Hub 里选择 **Add → Add project from disk**，添加克隆目录内的 `VampireHunter_Project/`。导入完成后，打开表里的对应场景。新增、移动或重命名资源时，把配套的 `.meta` 一起提交。
4. **试玩验证。** 打开 [`DemoChapterMenu.unity`](VampireHunter_Project/Assets/Demo/Scenes/DemoChapterMenu.unity)，点 Unity 的 **Play**，再按表里的按键进入章节。章节试玩使用独立存档。各章的代码目录和修改范围见[章节修改指南](Docs/CHAPTER_EDITING.md)。
5. **交回改动。** 把工作分支推到自己的 GitHub fork，再向正式仓库的 `main` 开 PR。写明改动场景、验证结果及是否修改了共享系统。fork 的远端地址和提交步骤如下。

   ```bash
   git add -- "VampireHunter_Project/Assets/Room06/Scenes/Room06_RuinedChapel.unity"
   git commit -m "Update Room 06 gameplay"
   git remote add fork https://github.com/YOUR-GITHUB-USERNAME/Vampire-Hunter.git
   git push -u fork work/room06-update
   ```

   执行前请先在 GitHub 上创建自己的 fork，把 `YOUR-GITHUB-USERNAME` 和工作分支名换成自己的。`git add` 后填实际修改的文件和对应 `.meta`。

## 试玩与文档

- macOS 试玩包可从 [GitHub Releases](https://github.com/JeremiahTaorong/Vampire-Hunter/releases/latest) 下载。
- [开发与构建交接](Docs/HANDOFF_20261208.md) · [更新记录](Docs/CHANGE_LOG.md)

Unity 缓存、个人编辑器设置和构建中间产物请留在本地。第三方资产各自保留原许可证。
