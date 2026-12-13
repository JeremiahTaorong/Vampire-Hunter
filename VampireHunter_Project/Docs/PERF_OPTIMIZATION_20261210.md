# 2026-12-10 性能优化记录（雾 / 草 / 植被遮挡）

> 历史性能实验记录；这里的配置和测试结果不代表当前正式发布包。原始测试数据及回退目录保留在本地。

## 目标与约束

- 目标：在不明显降低观感的前提下提高 Prologue 与 Courtyard 的帧率。
- 约束：所有改动可回溯、可回退；不改剧情、玩法数值与正式桌面交付包。
- 备份与回退：`Backups/PerfOptimization_20261210/`
  - `before/`：11 个原始文件（5 个脚本/配置 + 6 个草 Prefab）
  - `before/MANIFEST.sha256`：修改前 SHA-256
  - `restore.sh` / `RESTORE.md`：一键校验并恢复

## 改动清单

### 1. 体积雾（GPU 主要成本）

| 文件 | 修改前 | 修改后 |
|---|---|---|
| `Assets/Demo/Environment/CastleVista/Valley fog.asset` | distance 62 / maxSteps 96 / blur 2 | **distance 55 / maxSteps 64 / blur 1** |
| `Assets/Chapters/Courtyard/RedesignV1/CourtyardPrologueAtmosphere.asset` | distance 180 / maxSteps 96 / blur 2 | **distance 130 / maxSteps 64 / blur 1** |
| `Assets/Demo/ThirdParty/SkyshinVolumeFog/Runtime/VolumetricFogRenderPass.cs` | 半分辨率雾缓冲（Half=2） | **保持半分辨率（Quarter 尝试失败，已回退）** |

- 保留 density、attenuation、软阴影、附加光/主光贡献，避免雾的颜色/密度/高度层明显变化；只降低采样步数、作用距离与模糊次数。
- **失败尝试记录**：曾把雾缓冲从 Half 改为 Quarter（4×更低分辨率）。实测 P0 出现雾完全消失、日志大量 `Failed Allocations`，属于不可接受的画质/稳定性问题，已从备份恢复 `VolumetricFogRenderPass.cs` 原文件。最终不使用四分之一分辨率。
- `Assets/Demo/Scripts/SettlementFogManager.cs`：每帧仍更新所有雾灯状态，但**只上传相机 60 m 内的雾体积**到 Shader（`_SettlementFogCount`），减少每步 raymarch 的体积循环；远处雾灯不再参与逐像素循环。

### 2. 草 LOD 与远景阴影（GPU 顶点/阴影成本）

对象：`Assets/Viking Village/Book of the Dead/Vegetation/MeadowGrass_01/Meadow_Grass_01_Var1..6_Prefab.prefab`

- LOD 切换点按各 Prefab 原始阈值统一**提前到 65%**（LOD0、LOD1），LOD2/cull 保持原值；近处 LOD0 不变，远处更早进入 LOD1/2。
  - 例：Var5/6 由 0.25 / 0.125 / 0.01 → **0.1625 / 0.08125 / 0.01**。
- LOD1/LOD2 的 Renderer 关闭 `shadowCastingMode`（LOD0 保留实时阴影），减少草地远景阴影绘制。
- 未修改全局 `lodBias`，避免波及非草资产。

### 3. 序章植被遮挡脚本降频（CPU）

| 文件 | 修改前 | 修改后 |
|---|---|---|
| `Assets/Demo/Scripts/SettlementVegetationFade.cs` | 每个 `LateUpdate` 全量扫描 1080 组 | **每 0.1 s 扫描一次**，累计 delta 后按原 fadeSpeed 更新 |
| `Assets/Demo/Scripts/OrbitUnderstoryVisibility.cs` | 每个 `LateUpdate` 全量扫描 1405 组 | **每 0.1 s 扫描一次** |

- 使用 `Time.time/Time.deltaTime`，暂停时行为与原版一致。
- 近处遮挡渐隐仍然生效，仅更新频率从每帧降为 10 Hz；视觉上几乎不可察觉。

### 4. 未改动项

- 未修改花朵 Geranium、全局 QualitySettings、正式场景、正式桌面 `.app`。
- 遗物粒子警告（`GothicRelicModels.cs:239`）已确认但不是帧率主因，本次未改。

## 实测对比（Release 20261210-235815074，fast 基线 180 帧）

测试条件与优化前一致：Apple M5 Pro / macOS Metal / 3024×1898 / `MaximizedWindow`，每点位稳定后采样 180 帧；同一点位、同一相机、同一探针。优化前数据取 `runtime-chapter0|1|1b` 与 `dev-chapter1`（C4b 旧值因 Release 窗口节流无效，使用 Dev 有效值）。

### Prologue

| 点位 | 优化前 FPS | 优化后 FPS | 变化 |
|---|---:|---:|---:|
| P0 森林出生点 | 19.5 | **25.2** | **+29%** |
| P1 林间小径中段 | 37.1 | **46.0** | **+24%** |
| P2 追踪猎杀点 | 68.5 | **84.7** | **+24%** |
| P3 导师线索刻记 | 73.8 | **107.0** | **+45%** |
| P4 城堡远眺入口 | 74.8 | **120.0** | **+60%** |
| P5 城堡大门 | 119.3 | 119.3 | 0% |

### Courtyard

| 点位 | 优化前 FPS | 优化后 FPS | 变化 |
|---|---:|---:|---:|
| C0 庭院入口 | 27.6 | **30.0** | **+9%** |
| C1 前庭广场 | 28.4 | **31.5** | **+11%** |
| C1b 中央喷泉 | 46.0 | **50.3** | **+9%** |
| C2 血仆战斗点 | 30.1 | **33.3** | **+11%** |
| C3 礼拜堂证据 | 118.7 | 118.7 | 0% |
| C4 西侧回廊遗体 | 119.6 | 119.4 | 0% |
| C4b 西回廊俯瞰 | 28.9（Dev 有效值） | **35.2** | **+22%** |
| C5 陵墓顶层石碑 | 119.5 | 119.4 | 0% |
| C5b 陵墓高台俯瞰 | 23.0 | **35.4** | **+54%** |
| C6 东桥桥头 | 119.4 | 118.7 | 0% |
| C6b 东桥回望庭院 | 24.5 | **30.9** | **+26%** |
| C7 图书馆大门 | 119.4 | 118.7 | 0% |
| C8 藏书大厅入口 | 119.3 | 119.4 | 0% |

### 结论与边界

- 雾重的村口/林道、庭院中后段高台与桥头收益明显：**P0 +29%、P1 +24%、P3 +45%、P4 +60%、C5b +54%、C6b +26%**。
- 庭院入口/前庭/喷泉/战斗点（C0–C2）只提升约 **9–11%**。这些点的视锥内 Renderer 达 1.28–1.44 万、三角面上限 41–46 M，主要限制是 **Draw Call/几何提交**，不是雾或草；仅靠雾/草 LOD 无法让它们到 60 FPS。
- 画质：截图中雾仍完整存在，色调/密度/高度层未变；近处草 LOD0 未改，仅远处更早切 LOD1/2，且远景草不再投实时阴影。模糊次数 2→1 使雾略硬一点，但未出现块状/断层。
- 失败的扩展实验（均已回退，不计入最终收益）：
  - 雾缓冲 Half→Quarter：P0 雾完全消失并出现大量 `Failed Allocations`，不可接受，已恢复 `VolumetricFogRenderPass.cs`。
  - 开启静态合批：C0/C1/C1b 无收益（约 30.0→29.9、31.5→31.2、50.3→50.3），但构建体积 2.36→4.52 GB，已回退。
  - 全局 `lodBias 2→1.5`：C0 +12% 但 C1b 变差、C3–C5 出现不可解释卡顿，且属于全局画质调整，已回退。
- 要进一步大幅提升庭院前庭：需要遮挡剔除烘焙、HLOD/远景剔除、降低花朵/草丛实例量或更系统地处理 Draw Call；这超出本次“雾与草”范围，建议作为下一轮单独任务。

## 最终构建与回退

- 最终 QA 包：`Builds/ChapterDemo/20261210-235815074/Vampire Hunter Chapter Demo.app`
- 最终逐帧数据：`Evidence/perf-20261210/opt3-chapter0/`、`opt3-chapter1/`
- 正式桌面交付包未替换；未修改剧情/玩法数值。

## 回退方法

关闭 Unity 后，在工程根目录执行：

```bash
bash Backups/PerfOptimization_20261210/restore.sh
```

然后重新打开 Unity 触发资源重导入。
