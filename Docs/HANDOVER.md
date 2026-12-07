# 交接文档

> **⚠️ 本文是 2026-11-28 的历史版本，状态已过时。**
> **当前最新交接：[HANDOVER_2026-12-07.md](./HANDOVER_2026-12-07.md)**；总计划见 [MASTER_PLAN.md](./MASTER_PLAN.md)。
> 本文仅保留当时的踩坑与设计记录，不要按这里的“当前状态/下一步”排期。
>
> 用途：换新对话 / 隔天继续开发时快速恢复上下文。
> 最后更新：2026-11-28 21:10
>
> **本版对着代码核实过**，且已根据开发者本人的说明修正了上一版对"副本闭环"的误判。
> 工程状态：有一批未提交改动（死代码清理 + 小地图 + 警告修复），详见第 9 节。

---

## 0. 一句话现状

核心动作战斗、UI 框架、副本循环、敌人 AI、打击反馈**都已跑通**；
本轮清了死代码、两个警告，做了**小地图**，修了相机跟随与切场景后按钮失效，并禁止了翻滚中起跳。

### 文档勘误（旧文档写错的，别再照着做）

| 旧说法 | 实际 |
|---|---|
| BACKLOG #6「缺起跳/落地动画，Player 没驱动」 | **整条作废**。`Player.cs` 驱动 `IsJump`/`IsGrounded`；`Test_Animations/` 里有 `Jump`、`Jump_Air`、`Jump_End`、`Jump_End_ZeroHeight`、`Jump_Loop`；`KatanaController` 的 `Jump/JumpAir/JumpLand` 三态过渡完整 |
| BACKLOG #7「攻击/技能状态机未做」 | 已完成，`PlayerCombat` 用 `CrossFadeInFixedTime` 推连招 |
| 上一版「副本闭环缺胜利/结算」 | 那是设计意图，不是缺陷（见第 2 节） |
| 上一版「申鹤 Avatar 报错」 | 模型已删除，该条已从 BACKLOG 移除 |

**教训**：写文档时不要凭"看起来应该有/没有"下结论，去 grep 代码、读 `.controller`、数资源。

---

## 1. 工程概况

| 项 | 值 |
|---|---|
| 路径 | `D:\Unity\UnityLearningProject\yuan` |
| Unity | 2022.3.62f2c1（`D:\Unity\2022.3.62f2c1`） |
| 渲染管线 | Built-in RP |
| 输入 | 旧版 Input Manager |
| 网络 | Mirror v96.11.6 |
| 定位 | 第三人称动作游戏，求职作品集 |

**场景**（Build Settings 里就这三个）

| 场景 | 用途 |
|---|---|
| `LogInScenes` | 登录 + 联机入口（含 NetworkManager） |
| `GameScenes` | 主场景（大地图，UI 常驻） |
| `BossArena` | 副本场景（100×100 棋盘格地面） |

---

## 2. 副本循环 = 已完成的闭环（**别再当成缺陷**）

上一版文档把这里判断错了，实际这就是设计意图：

```
GameScenes 工具栏「副本」
  └─ 加载 BossArena
        └─ 靠近房子按 F 开战
              └─ 一次性刷出 N 只（当前 N=1）
                    └─ 全灭 → 等 3 秒 → 传送门重现
                          └─ 按 F → 回 GameScenes
```

- **物体重现 = 通关的传送门**，不是"未完成的重置"
- **不做失败、不做结算**：还没做背包/物品系统，谈结算没有载体
- 如果以后要加"胜利"，用**事件通知传送门出现**，而不是在 `DungeonPortal` 里堆 if

`DungeonPortal` 现有状态机：`Ready → Fighting → Cleared`，字段 `enemyCount` 是本次总数。

---

## 3. 已验收：跑通了，别重做

- 角色控制（移动/跳跃/闪避/土狼时间/跳跃缓冲）
- 三段连招 + 技能 1/2 + 取消表 + 输入缓冲 + 吸附突进
- 自动锁定（5m / 360°）
- 敌人 FSM（巡逻/追击/战斗/搜索/返回 + 硬直/死亡）
- 扇形判定、顿帧、震屏、飘字
- UI 框架（`UIManager` 注册/互斥/ESC + `UIRoot` 常驻）
- HUD 数据接线、角色面板、装备面板
- 副本循环

---

## 4. 代码地图（按「想改什么」查）

| 想改什么 | 去哪 |
|---|---|
| 移动/跳跃/闪避手感 | `Script/Player.cs` |
| 相机 | `Script/PlayerCamera.cs` |
| 连招/技能/吸附/取消 | `Script/PlayerCombat.cs`、`BufferedInput.cs` |
| 判定范围与伤害 | `Script/Combat/MeleeAttack.cs` |
| 敌人 AI | `Script/Combat/EnemyController.cs`、`EnemyAttack.cs` |
| 血量/死亡 | `Script/Combat/PlayerHealth.cs`、`EnemyHealth.cs` |
| 副本流程 | `Script/Combat/DungeonPortal.cs` |
| 战斗状态（10s 超时） | `Script/Combat/CombatState.cs` |
| HUD 数值映射 | `Script/UI/CombatHudBinder.cs` |
| 面板开关/互斥 | `Script/UI/UIManager.cs` |
| **小地图** | `Script/UI/Minimap.cs` + `Script/Editor/MinimapSetupMenu.cs` |
| 调参窗口 | `Script/Editor/*Window.cs`，入口在 Tools 菜单 |

---

## 4.1 数据层与存档（M0，2026-11-30）

**目的**：数值不再散落在 prefab 里。改平衡只动 `Assets/Data` 下的资产。

| 文件 | 作用 |
|---|---|
| `Script/Data/CharacterData.cs` | 角色表：最大生命、攻击、防御、暴击率、暴击伤害 |
| `Script/Data/EnemyData.cs` | 敌人表：最大生命、防御、硬直、销毁延迟、闪白强度 |
| `Script/Data/PlayerStats.cs` | 放在 Player 上，把表包成运行时读数 |
| `Script/Data/DamageCalculator.cs` | 唯一的伤害公式：`基数 × 攻击力/100 × 暴击 × 100/(100+防御)` |
| `Script/Save/SaveData.cs` | 存档结构（版本、场景、玩家位置/血量、锚点/背包/保底占位） |
| `Script/Save/SaveSystem.cs` | 读写 `persistentDataPath/saves/slot0.json`，原子写入 |
| `Script/Editor/GameDataSetupMenu.cs` | 菜单：生成数据资产并接线 / 检查配表 |

**关键设计：攻击力基准 = 100**
`MeleeAttack` 的伤害基数（10 / 15 / 20）没有变，只是多乘了一个 `攻击力/100`。
攻击力默认就是 100，所以**迁表前后伤害逐点一致**；以后靠装备把攻击力堆上去，伤害才会涨。

**兜底：表为空就用 prefab 旧字段**
`PlayerHealth.maxHealth`、`EnemyHealth.maxHealth/staggerTime/...` 都还在，
只有在资产接上去之后才以表为准。所以「代码更新了但还没跑菜单」的状态下，游戏行为完全不变。

**首次使用**（在 Unity 里，非 Play 模式）：
```
Tools/数据/检查配表          ← 先看当前状态，只打印
Tools/数据/生成默认数据资产   ← 建资产 + 给 prefab 接线，可重复执行
```
生成器只在**资产第一次创建**时用 prefab 现值做初始值；之后再跑只补引用，不会覆盖你在资产里调过的数。

**存档还没接入 UI**：API 齐了（`Capture` / `Save` / `Load` / `Apply`），等 M1 背包做完再挂入口。

---

## 5. 小地图

**架构**：正交俯视相机渲染到 RenderTexture → UI 侧 `RawImage` 塞在 `ui_circle` 的 Mask 里做圆形遮罩。
敌人图标不走渲染，是把世界坐标投影成小地图本地坐标（图标大小恒定、能贴边、不占 draw call）。

**用法**：菜单 `Tools/UI/生成小地图`（在**当前场景**生成，可撤销，会提示保存）。
- 场景层级：`UIRoot/Minimap`（**根空对象**）
  - `MinimapCanvas/MinimapPanel`（220×220，右上角）
  - `MinimapCamera`（正交俯视）
- 所有小地图物体都在 `Minimap` 这个根下，整体开关/移动/删除只认这一个节点
- 首次会生成 `Assets/UI/Minimap/MinimapRT.renderTexture` 和 `arrow.png`（程序化三角形）
- 移除用 `Tools/UI/移除小地图`；重复生成会自动删掉旧的根再重建

**可调参数**（Minimap 组件上）

| 字段 | 默认 | 说明 |
|---|---|---|
| `viewRadius` | 25 | 相机正交半高 = 地图边缘对应的世界距离 |
| `cameraHeight` | 80 | 相机离地高度，**低了会被屋顶挡住** |
| `rotateWithPlayer` | 关 | 关=上北下南，开=地图跟人转、箭头恒朝上 |
| `enemyBlipSize` | 10 | 敌人图标像素 |
| `clampToEdge` | 开 | 视野外的敌人贴圆边显示并变淡 |

**注意**：`Play` 模式下场景改动不保存，生成前先退出 Play。

---

## 5.1 相机跟随（同步改动）

**原来的 bug**：`PlayerCamera` 用 `verticalMaxSpeed = 6` 当 `SmoothDamp` 的整体速度上限，
而玩家 `runSpeed = 7`，所以奔跑时相机**永远追不上**，会越落越远——"跟随有点慢"和"离太远"是同一个根因。

**改动**（死区一行没动，`verticalDeadzone = 0.18` 保持原样）

| 字段 | 旧 | 新 | 说明 |
|---|---|---|---|
| `followMaxSpeed` | `verticalMaxSpeed` = 6 | **40** | 平滑跟随的速度上限，必须高于 `runSpeed` |
| `maxFollowDistance` | 无 | **3** | 枢轴相对玩家的最大水平落后距离，超出就硬拉回并把平滑速度清零 |

- 只限**水平**，垂直仍交给死区，所以挥刀时相机的轻微抑制手感不变
- 如果你的 `runSpeed` 以后调到 40 以上，记得同步调大 `followMaxSpeed`

---

## 6. 清掉的死代码（别再找）

| 对象 | 处理 |
|---|---|
| `Script/SwordTrail.cs` | 已删；`Player.prefab` 上 6 个实例组件已摘除（guid 引用归零） |
| **6 个旧 `TrailRenderer`** | 已从 `BladeTip`(1~5) 六个采样点上**移除**。它们是旧单点拖尾，之前靠 `SwordTrail.Awake` 把 `emitting` 关掉才不显示，脚本一删就变成**六道白色常亮拖尾**。现在 `BladeTip` 只剩 `Transform`，供 `SwordTrailRibbon` 当采样点 |
| `Script/Combat/Hud.cs` | 已删（全工程 0 引用） |
| `Animations/Editor/HudSetup.cs` | 已删。它会给 Player 挂旧 Hud，**还会覆盖你手调的 `skillHits`**，属于危险脚本 |
| `Assets/Perfab/.hud_setup` | 已删（随 HudSetup 一起） |
| `SwordTrailRibbonConfig.cs` | 去掉引用旧 `SwordTrail` 和禁用 `TrailRenderer` 的两行 |
| `Assets/UI/Editor/UIFoundationSetup.cs` | 去掉 `RemoveOldHud()` 及其调用，菜单改名 `Tools/UI/修复交互` |
| `Assets/UI/Editor/HudDataWiringSetup.cs` | 去掉「关掉旧 HUD」那段 |

---

## 7. 警告处理

| 警告 | 处理 |
|---|---|
| `CS0414 skillBufferWindow 未使用` | 删字段（`PlayerCombat.cs` + `Player.prefab` 里的序列化行一起删）。**已验证消失** |
| `Edgegap requires Json.NET` | `Packages/manifest.json` 加了 `com.unity.nuget.newtonsoft-json: 3.2.1`，Unity 已成功下载并解析。**已验证消失**（`Edgegap.dll` 里的桩类 `FallbackDisplayer` 已不存在，说明 `NEWTONSOFT_JSON` 宏生效） |
| `No Transport assigned - Using KCP [7777]` | 未处理。这是 Mirror 的提示，已自动回退到同一物体上的 KCP，功能正常。想消掉就在 LogInScenes 的 NetworkManager 上显式拖 Transport |

---

## 8. 接下来做什么

### 8.1 本轮已完成的（2026-11-28）

| 事项 | 状态 |
|---|---|
| 小地图（相机 + RT + 圆形遮罩 + 敌人图标 + 根节点收纳） | ✅ 已生成并调过 |
| 死代码清理（Hud / HudSetup / SwordTrail / 6 个旧 TrailRenderer） | ✅ |
| 两个编译警告 | ✅ 已消失 |
| 相机跟随（速度上限 40 + 最大落后 3m，死区未动） | ✅ |
| 切场景后按钮失效 | ✅ 已修（Unregister 实例校验 + TryGetPanel 兜底） |
| 翻滚期间禁止跳 | ✅ 输入层丢弃 + 执行层判定 |
| **M0 数据层（G1+A1+G0）** | ✅ 代码完成，**资产待跑菜单生成**（见 4.1 节） |

### 8.2 还挂着的（**都是你自己主动推迟的，不是"文档没写"**）

| 事项 | 你的表态 | 现状 |
|---|---|---|
| 联机同步 | 优先级不高，后面再做 | 能连上、能看到对方；攻击/受击/状态同步全没做 |
| 主菜单入口 | 以后再说 | 现在靠工具栏「副本」 |
| 音频 | 先不管 | **硬阻塞**：`Assets` 下音频文件数 = 0 |
| 背包 / 物品系统 | 没开始 | 它不落地，结算/奖励就没载体 |
| 失败 / 结算 | 暂不需要 | 玩家死了 2 秒原地满血复活 |

### 8.3 下一步（已定：明天先做受击反馈）

**明天第一件事**：调 `MeleeAttack` 的顿帧/震屏（现在是 `hitStopDuration: 0`、`shakeAmount: 0`，
关掉的原因是**觉得卡**，不是难看），然后补玩家受击反馈。细节写在 `BACKLOG.md` 第 23 条。

**AttackVfx 维持关闭**：`Player.prefab` 上那套分段刀光/技能特效配好了但被 `m_Enabled: 0` +
`.slashvfx_off` marker 关着，**是你自己关的（观感不好）**，别顺手打开（BACKLOG 第 24 条）。

再往后：**已定路线见 `Docs/ROADMAP.md`**（原神式广度优先：地基 → 物品装备 → 大世界 → 任务 → 循环收口 → 联机，约 24 人日）。
明确不做：圣遗物、滑翔攀爬、元素反应、无缝大地图、音频。可选加项：A3 元素战技/爆发（+2d）、A2-lite 元素反应（+1.5d）。

---

## 9. 提交与编译状态

**历史**：2026-11-28 的改动已按主题拆成 8 个提交（`git log` 可查：cleanup / packages / camera / minimap / ui-fix / player / docs / gitattributes）。
2026-11-30 新增 M0 数据层提交。

**2026-11-30 的验证方式（Unity 当时没开，所以换了方法）**：
用 dotnet SDK 的 Roslyn（`csc.dll`）+ Unity 自带的引用程序集，把
`Assets/Script` 全量与三个 `Editor` 目录分别编译了一遍：

```
Assembly-CSharp.dll        : 56 个源文件，0 error
Assembly-CSharp-Editor.dll : 54 个源文件，0 error
```

剩余警告全是 `CS0649`（`[SerializeField]` 字段由序列化赋值，本地编译器识别不到），不是问题。
顺手清掉了 `CombatHudVisibility.releaseCursorOnExit`（从未使用，CS0169）。

**仍需在 Unity 里确认的**：
1. 打开工程等编译，Console 应该只剩 Mirror 那条 KCP 提示
2. `Tools/数据/检查配表` → `Tools/数据/生成默认数据资产`
3. 打一场，确认伤害数字与之前一致（应该逐点相同）

---

## 10. 踩坑

1. **不要用 PowerShell 改含中文的 .cs**
   `Set-Content` 按 ANSI 读写 UTF-8，中文注释变乱码、行被合并。用文本工具。

2. **PowerShell 的 `cd` 不改变 .NET 的进程工作目录**
   用 `[System.IO.File]::ReadAllText("相对路径")` 会去 `default-workspace` 找文件而报"找不到路径"。**一律传绝对路径**。

3. **Unity 自动刷新经常不触发**：改完按 Ctrl+R，或看 `Library/ScriptAssemblies/*.dll` 时间戳。

4. **一次性脚本靠 marker，且会抢跑**：优先做成菜单手动跑。危险的一次性脚本（会覆盖手调值）已经删了。

5. **Play 模式下的场景修改不会保存**。

6. **Mirror 会禁用场景里的 NetworkIdentity 对象**：开发期靠 `OfflineSceneBootstrap`。

7. **UI 点击三件套**：EventSystem + StandaloneInputModule、Canvas 上 GraphicRaycaster、按钮 `targetGraphic.raycastTarget = true`。缺一个就点不动且不报错。

8. **Unity 里删组件要连 `m_Component` 列表一起删**：只删 MonoBehaviour 文档会留下悬空引用。本次是用脚本按 guid 定位文档 + 同时清理父物体的组件列表。

9. **删掉一个"控制器脚本"要连它管的组件一起删**
   `SwordTrail` 删掉后，它 `RequireComponent` 来的 6 个 `TrailRenderer` 留在 prefab 上继续发射，表现为"无故多出六道白光"。
   教训：死代码清理要看它**运行时控制了什么**，不只是看引用计数。

10. **切场景后 UI 按钮点了没反应 → 登记表被"自己人"误删**
    `UIPanel.OnDestroy` 会调 `UIManager.Unregister(id)`。切场景时 Unity 是**先加载新场景、再卸载旧场景**：
    新场景的重复面板先 `Register`（随即被判重并 `Destroy`），它的 `OnDestroy` 若无条件 `Remove(id)`，
    就把**常驻面板的登记一起抹掉**，按钮从此静默失效（不改高亮、不报错）。
    修法：`Unregister` 只在「登记表里存的确实是它自己」时才删除；`Open/Close/IsOpen` 再按 id 兜底重找。
    教训：**按 id 删除要带实例校验**，否则常驻 + 每场景副本这种结构一定会中招。

---

## 11. 新对话开场提示（可直接粘贴）

```
项目在 D:\Unity\UnityLearningProject\yuan，Unity 2022.3 + Built-in RP + Mirror。
先读 Docs/HANDOVER.md 了解现状（第 2 节说明副本闭环已完成，别再当缺陷）。
注意：不要用 PowerShell 改含中文的 .cs；优先用文本工具。
Play 模式下改场景不会保存；一次性脚本容易抢跑，优先给菜单。
今天要做：<在这里写目标>
```

### 3D 立绘与飘字位置（2026-12-01）

- 飘字根节点位置由用户调整为 
ew Vector2(150f, -300f)（FloatingToast.Build）。
- 三个面板的立绘：CharacterPanel 播 Intro→Idle，EnhancePanel / EquipmentPanel 直接 Idle。


---

## 2026-12-01 阶段总结

### 已完成系统
- 背包 / 仓库 / 分类页签；装备 6 槽（右键装备、已装备头像）；强化面板；等级系统（升级按钮、每级 +2攻/+10生命/+1防）
- 3D 立绘：CharacterPanel 播 Intro→Idle，Enhance/Equipment 直接 Idle；相机偏移 (0,1.178,-3.386)，欧拉 (8.52,0.257,-1.809)
- 传送锚点：靠近按 F 解锁，F 打开列表；AnchorRoot 自动去重 id
- 交互物：宝箱 / 采集 / 机关，统一只产出金币；飘字 FloatingToast（位置 150,-300）
- 任务：事件总线 QuestEvents（Kill/Gather/OpenChest/UnlockAnchor/Plant/Gacha/Fish/Buy/Talk）+ QuestManager + 两段式交付（回 NPC）
- 对话：DialogueData（id 驱动，结束执行 turnIn/accept）+ DialogueUI（对话中屏蔽玩家输入）
- 存档：GameBootstrap 单一入口（读档 → 套用 → 订阅 → 捕获），PlayerProgress / WorldState 跨场景保持，退出自动保存
- 商店 / 寻访面板：白底，可烘预制体；金币显示统一 WalletLabel（事件驱动）

### 常用菜单
- Tools/一键初始化（立绘/装备/背包/神像）
- Tools/任务/生成示例任务、生成示例对话、放置任务 NPC、任务编辑器、NPC 编辑器
- Tools/UI/生成寻访与商店面板、重新烘焙寻访与商店面板、生成立绘渲染台、生成立绘动画控制器、生成传送列表面板、准备金币图标
- Tools/世界/批量放置神像锚点、放置测试交互物/*
- Tools/存档/开始新档、删除存档、保存当前进度、读取存档
- Tools/场景/整理层级与 UI 顺序、整理场景根物体（分组）、还原根物体（取消分组）
- Tools/调试/打印玩家属性链路

### 已删除的一次性工具
ArtItemImportMenu、SubPanelSetupMenu、AnchorSetupMenu、ToolbarProbe、UIDiagnostics
