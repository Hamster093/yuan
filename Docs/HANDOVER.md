# 交接文档

> 用途：换新对话 / 隔天继续开发时快速恢复上下文。
> 最后更新：2026-11-28

---

## 1. 项目概览

| 项 | 值 |
|---|---|
| 路径 | `D:\Unity\UnityLearningProject\yuan` |
| Unity | 2022.3.62f2c1 |
| 渲染管线 | **Built-in RP** |
| 输入 | 旧版 Input Manager |
| 网络 | Mirror v96.11.6（开发期用单机模式绕过） |
| 定位 | 第三人称动作游戏，求职作品集 |

**场景**

| 场景 | 用途 |
|---|---|
| `LogInScenes` | 登录 + 联机入口（含 NetworkManager） |
| `GameScenes` | 主场景（大地图，UI 常驻） |
| `BossArena` | 副本测试场景（100×100 棋盘格地面） |

---

## 2. 当前玩法流程

```
GameScenes（主场景）
  └─ 右上工具栏「副本」→ 加载 BossArena
        └─ 靠近 SM_Bld_House_Base_Corner_02 → 按 F 开始战斗
              └─ 刷 1 只敌人 → 全灭 → 3 秒后物体重现
                    └─ 再按 F → 返回 GameScenes
```

开发期可直接在任意场景 Play：`DevBootstrap` 检测到没有 `NetworkManager` 时会激活 Player 并关掉 Mirror 组件。

---

## 3. 目录结构

```
Assets/
├── Script/
│   ├── Player.cs                移动/跳跃/闪避/根运动代理调用
│   ├── PlayerCamera.cs          环绕相机 + 平滑 + 死区
│   ├── PlayerRootMotion.cs      Animator 在子物体，转发 root motion
│   ├── PlayerCombat.cs          连招/技能/吸附/锁定/输入缓冲
│   ├── BufferedInput.cs         单槽输入缓冲（0.2s，后按覆盖）
│   ├── AttackMotionProfile.cs   代码位移（根运动关闭时用，目前休眠）
│   ├── SwordTrail.cs            单点拖尾（旧，已停用）
│   ├── OfflineSceneBootstrap.cs 开发期：无 NetworkManager 时单机跑
│   ├── Combat/
│   │   ├── MeleeAttack.cs       扇形判定 + 技能命中表 + 反馈
│   │   ├── AttackTargeting.cs   自动锁定（5m / 360°）
│   │   ├── AttackHitbox.cs      可选的手摆伤害盒
│   │   ├── HitStop.cs           顿帧
│   │   ├── CameraShake.cs       震屏（只改位置）
│   │   ├── DamagePopup.cs       飘字数据源
│   │   ├── EnemyRegistry.cs     敌人数登记（避免 FindObjectsOfType）
│   │   ├── PlayerHealth.cs / EnemyHealth.cs
│   │   ├── EnemyController.cs   敌人 FSM
│   │   ├── EnemyAttack.cs       敌人扇形攻击
│   │   ├── DungeonPortal.cs     副本入口
│   │   ├── CombatEvents.cs      敌人死亡广播
│   │   ├── CombatState.cs       战斗状态（10 秒超时）
│   │   └── Hud.cs               旧版代码生成 HUD（已弃用，可删）
│   └── UI/
│       ├── UIManager.cs         面板注册/开关/ESC
│       ├── UIPanel.cs           面板基类
│       ├── UIRoot.cs            UI 根，跨场景常驻
│       ├── CombatHud.cs         HUD 数据接口
│       ├── CombatHudBinder.cs   把游戏数据刷到 HUD
│       ├── CombatHudVisibility.cs 战斗时淡入淡出
│       ├── DamagePopupLayer.cs  飘字渲染
│       ├── CursorManager.cs     Alt 释放光标
│       ├── CharacterPanel.cs / EquipmentPanel.cs / SimplePanel.cs
│       ├── UIToolbarBridge.cs   工具栏按钮 → 面板
│       ├── UIDiagnostics.cs     UI 排查（手动挂载）
│       └── UIRaycastFixer.cs    按钮 raycast 兜底
├── UI/
│   ├── CombatHud.prefab
│   ├── CharacterPanel.prefab / EquipmentPanel.prefab
│   ├── GachaPanel.prefab / ShopPanel.prefab
│   ├── Round/                   圆形化技能图标
│   ├── Sprites/                 ui_white / ui_circle / ui_ring
│   └── Fonts/SimHei.ttf         中文（已 gitignore，本地复制）
├── Animations/Katana/           刀动作 + VFX + 控制器
├── Test_Animations/             手动调过的片段（敌人用）
└── Perfab/                      Player.prefab / Enemy.prefab
```

---

## 4. 核心系统

### 4.1 角色控制

- `CharacterController` 驱动，`Animator` 在子物体 `QianXiao` / 敌人模型上
- 攻击/技能期间 `UseRootMotion = true`，位移交给动画
- 闪避：瞬间转向 + 0.4s + 无敌帧
- 移动/跳跃参数都在 `Player` 组件

### 4.2 战斗

| 机制 | 位置 | 说明 |
|---|---|---|
| 三段连招 | `PlayerCombat` | `CrossFadeInFixedTime`，门槛 = max(连招节奏表, Hit At) |
| 技能 1/2 | `PlayerCombat` | 冷却 5s / 7s，独占不可打断 |
| 技能 → 闪避 | `Player` | 任意时刻可取消 |
| 攻击/技能 → 技能 | 取消表 | Tools/3C/技能取消表 |
| 自动锁定 | `AttackTargeting` | 5m / 360°，起手瞬间转向 |
| 吸附突进 | `PlayerCombat` | 每段可配开始进度/停距/速度/时长 |
| 判定 | `MeleeAttack` | 扇形（从角色出发），只查 **HitBox** 层 |
| 反馈 | `HitStop` / `CameraShake` / `DamagePopup` | 顿帧 + 震屏 + 飘字 |

### 4.3 敌人

- FSM：巡逻 → 追击 → 战斗 → 搜索 → 返回（+ 硬直/死亡）
- 战斗内两段：冷却就绪走向玩家出刀；冷却中四方向加权游走（左右权重最高，贴脸禁止前进）
- 攻击期间霸体，不被打断
- 动画来自 `Assets/Test_Animations`

### 4.4 UI

- `UIRoot`（空物体）常驻，HUD + 面板都挂它下面
- `UIManager` 管注册/开关/互斥/ESC，面板用 id：`character` / `equipment` / `gacha` / `shop`
- 光标：`CursorManager` 唯一负责人，按住 **Alt** 释放
- 战斗时 HUD 区域淡入，`QuestPanel` / `TopBar` 常驻

---

## 5. 编辑器工具（Tools 菜单）

| 菜单 | 作用 |
|---|---|
| `3C/攻击位移` | AttackMotionProfile 调参（当前休眠） |
| `3C/技能取消表` | 技能 × 攻击段取消门槛 |
| `3C/连招节奏` | 每段接下一段的进度门槛 |
| `3C/单帧调试` | 暂停/单帧/慢放 |
| `3C/敌人调试` | 暂停 AI、强制状态、逐段播动作 |
| `3C/吸附配置` | 每段吸附参数表 |
| `3D/重建战斗 HUD` | 重建 CombatHud 预制体（会覆盖手调） |
| `3D/重建角色与装备面板` | 重建两个面板预制体 |
| `UI/完整接入（面板 + 工具栏）` | 全流程接线，结束时切回原场景 |
| `UI/修复当前场景 UI` | **只处理当前场景**（推荐日常用） |
| `UI/清理残留 HUD` | 删掉吃掉点击的旧全屏 HUD |
| `UI/修复按钮点击` | 打开 targetGraphic.raycastTarget |
| `UI/整理 UI 根节点` | 建空 UI 根、挂 HUD/面板、激活 Player |

---

## 6. 调试开关

| 组件 | 字段 | 默认 |
|---|---|---|
| `MeleeAttack` | Debug Logs | **关** |
| `EnemyController` | 状态日志 / 动画日志 | 关 |
| `CombatHudBinder` | debugLogs | 关 |
| `UIDiagnostics` | 手动挂到 HUD 才生效 | 不自动挂 |

排查 UI 点击时：把 `UIDiagnostics` 拖到 HUD 上，Play 后看 Console 的 `[UIDIAG]`。

---

## 7. 已知问题 / 待办

### 待修
- `SwordTrail`（旧单点拖尾）与 `SwordTrailRibbon` 并存，旧组件仍挂在武器上（已禁用）
- `Hud.cs`（旧代码生成 HUD）文件仍在，未引用，可删
- 敌人只有一种，且没有波次逻辑（`Enemy Count` 表示总数）
- 技能没有特效（只有拖尾 + 扇形已关）

### 待做
1. **联机**：攻击/受击同步、服务端校验
2. **主菜单**：GameScenes 进副本的按钮（现在靠工具栏「副本」）
3. **小地图**：建议第二相机 + RenderTexture + 圆形遮罩
4. **战斗闭环**：敌人刷新波次、胜负结算
5. **音频**：脚步、挥刀、命中、BGM

---

## 8. 开发注意事项（踩过的坑）

1. **不要用 PowerShell 改含中文的 .cs**
   `Set-Content` 会把 UTF-8 当 ANSI 读写，中文注释变乱码、行被合并，直接编译错。
   用编辑器的文本工具改，或先 `git checkout` 再重写。

2. **Unity 自动刷新经常不触发**
   改完代码如果没编译：回 Unity 按 **Ctrl+R**，或看 `Library/ScriptAssemblies/*.dll` 时间戳。

3. **一次性脚本靠 marker 文件**
   `Assets/**/.xxx_done` 之类，删除对应 marker 才会重跑。
   抢跑问题是常态：脚本可能在资源导入前执行，导致 `LoadAssetAtPath` 返回 null。
   **优先用菜单手动跑。**

4. **Play 模式下的场景修改不会保存**
   改场景层级/激活状态前先退出 Play。

5. **Mirror 会禁用场景里的 NetworkIdentity 对象**
   所以开发期用 `DevBootstrap`；正式联机从 LogInScenes 启动。

6. **UI 点击三件套**
   EventSystem + StandaloneInputModule、Canvas GraphicRaycaster、按钮 targetGraphic.raycastTarget = true。
   缺一个就点不动，且没有任何报错。

---

## 9. 新对话开场提示（可直接粘贴）

```
项目在 D:\Unity\UnityLearningProject\yuan，Unity 2022.3 + Built-in RP + Mirror。
先读 Docs/HANDOVER.md 了解现状，再动手。
注意：不要用 PowerShell 改含中文的 .cs；优先用文本工具。
今天要做：<在这里写目标>
```
