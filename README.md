# Yuan — 第三人称动作 RPG 原型

> Unity 2022.3.62f2c1 · Built-in Render Pipeline · C# · Mirror Networking

一个以「动作战斗 + 任务线 + 轻量联机」为核心的第三人称动作 RPG 原型。
目标不是堆内容，而是把**角色控制、连招手感、任务推进、联机副本**这条完整链路跑通。

> 当前状态：可玩原型。任务线 11 环、守岸人解锁、组队副本与结算已接入；正在做作品集整理与性能优化。

---

## 演示

> 待补：60 秒演示视频 / GIF。录制后放到 `Docs/Portfolio/demo.gif`，替换这一段。

演示路线：

1. 登录服务器，创建/登录账号
2. 主城移动、战斗连招、角色切换
3. 村长任务线：锚点 → 采集 → 宝箱 → 装备 → 强化 → 升级 → 寻访
4. 寻访获得守岸人，解锁第二名可玩角色
5. 加好友、私聊、组队
6. 组队进入副本，击杀 Boss，结算返回主城
7. 农田种植链收尾

---

## 核心内容

### 动作战斗

- 千咲 / 守岸人两名可玩角色
- 普攻三段连招、上挑、Q/E 技能
- 短按 Shift 翻滚、长按奔跑、Space 跳跃
- 根运动驱动移动，保留 CharacterController 碰撞
- 0.2 秒输入缓冲，减少“按了没接上”
- 命中停顿、震屏、伤害飘字、刀光、挥刀音效
- 敌人巡逻、追击、攻击、受击硬直与死亡

### 任务线

11 环演示任务，每环都以「去找 NPC 谈谈」开头，交付后自动接下一环：

```text
初访 → 拾荒 → 寻宝 → 整备 → 强化 → 成长
→ 寻访 → 结交 → 私语 → 副本 → 种植
```

- 任务目录 `Resources/QuestCatalog`
- 任务事件总线：击杀 / 采集 / 宝箱 / 锚点 / 传送 / 装备 / 强化 / 升级 / 寻访 / 好友 / 私聊 / 副本
- 任务追踪、方向 HUD、任务面板
- 任务目标按顺序推进，交付后自动接任
- 村长 / 农民 NPC，对话与交付分离

### 联机与社交

- Mirror Host / Client / ServerOnly
- 服务器权威敌人：血量、死亡、动画状态、移动同步
- 好友申请、好友列表、私聊、世界聊天
- 组队邀请、准备确认、队长开本
- 组队副本、Boss 清场、结算界面
- 主机 JSON 持久化：账号、好友、聊天记录
- HUD 红点、右下角系统提示

### 养成与开放世界

- 装备 5 个部位 + 武器
- 装备强化、角色升级、武器成长
- 寻访抽卡，获得守岸人
- 背包、商店、仓库、角色面板
- 采集、宝箱、传送锚点、农田播种/收获
- 本地存档 / 读档 / 新游戏

---

## 技术亮点

### 1. 根运动代理

Animator 挂在模型子物体上，而 Unity 只在挂 Animator 的物体调用 `OnAnimatorMove`。
`PlayerRootMotion` 把根运动转发给角色根节点，再由 `Player.ApplyRootMotion` 通过 `CharacterController.Move` 应用，兼顾动画位移与碰撞。

### 2. 连招不依赖 Animator 过渡

`PlayerCombat` 使用 `CrossFadeInFixedTime` 直接切 `Attack1..N`，避免 Trigger 残留导致的“按了不接”。
连招门槛由 `CanChain()` 和 `MeleeAttack.HitProgress` 控制，保证伤害判定先于下一段输入窗口。

### 3. 服务器权威敌人

`NetworkEnemy` 同步血量、死亡、动画状态和移动参数；客户端关闭 AI/CharacterController，只保留表现与碰撞体。
服务器负责刷怪、伤害、死亡和副本进度。

### 4. 任务事件总线

玩法系统只上报事件：

```csharp
QuestEvents.Report(QuestEventType.Gather, itemId, amount);
```

任务系统统一匹配目标、推进进度、自动接取下一环。
新增玩法不需要改任务逻辑，只需要增加事件类型和上报点。

### 5. 社交持久化

主机端 `SocialPersistence` 维护账号 ID、好友关系、私聊/世界聊天记录。
客户端账号文件使用 `FileShare.None` 锁串行化注册/登录，避免并发写坏 JSON。

---

## 操作

| 按键 | 功能 |
|---|---|
| `WASD` | 移动 |
| 鼠标 | 第三人称视角 |
| `Shift` | 短按翻滚 / 按住奔跑 |
| `Space` | 跳跃 |
| 鼠标左键 | 普攻三段连招 |
| 鼠标右键 | 上挑攻击 |
| `Q` / `E` | 技能 1 / 技能 2 |
| `Ctrl` | 备用翻滚 |
| `1` / `2` | 切换已拥有角色 |
| `F` | 交互（NPC / 采集 / 宝箱 / 锚点 / 农田） |
| `F10` | 设置面板 |

---

## 如何运行

### 环境

- Unity **2022.3.62f2c1**
- Windows
- 项目使用 Built-in Render Pipeline

### 单机

1. 用 Unity Hub 打开项目目录
2. 打开 `Assets/Scenes/GameScenes.unity`
3. 直接 Play

### 联机

1. 打开 `Assets/Scenes/LogInScenes.unity`
2. 服务器端选择 **Server Only**
3. 客户端选择 **Client**，地址 `localhost`，端口 `7777`
4. 需要本地双开时，可用第二个构建包或 ParrelSync

> 当前副本结算采用“所有在线玩家确认后统一返回主城”的折中方案，尚未实现每个玩家独立离场。

---

## 工程结构

```text
Assets/
├── Script/
│   ├── Player.cs                角色控制：移动 / 跳跃 / 翻滚 / 根运动
│   ├── PlayerCombat.cs          连招、技能、输入缓冲
│   ├── Combat/                  判定、伤害、敌人 AI、网络敌人、副本
│   ├── Quest/                   任务数据、事件、追踪、方向 HUD
│   ├── Social/                  账号、好友、私聊、组队、持久化
│   ├── Save/                    存档、角色名册、装备、钱包、锚点
│   ├── UI/                      HUD、背包、商店、寻访、任务面板
│   ├── World/                   采集、宝箱、农田、交互基类
│   └── Editor/                  场景/资源/任务/UI 生成工具
├── Animations/                  角色动画与 Animator Controller
├── Models/                      千咲 / 守岸人模型
├── Prefab/                      敌人、NPC 等预制体
├── Resources/                   任务目录、UI 预制体、音频配置
├── Scenes/                      LogInScenes / GameScenes / BossArena
└── Mirror/                      Mirror Networking v96.11.6
```

---

## 当前范围与限制

- 原型内容量：2 名角色、1 种敌人、11 条任务、3 个场景
- 任务进度目前是客户端本地状态，未做主机权威同步
- 组队状态只在本次主机进程内有效，重连/重启后不恢复
- 副本为单场景切换；暂不支持队长离场后队员继续留在副本
- 性能优化尚未系统进行；Profiler 显示主要开销在相机渲染与全屏后处理
- 项目为个人学习/技术演示，未做商业级内容与平衡

---

## 素材与授权

本项目为**私有仓库**，仅用于个人学习、作品集与技术演示，不用于商业发布。

| 资源 | 来源 | 说明 |
|---|---|---|
| 千咲 / 守岸人 / 长离模型 | 《鸣潮》相关素材，仅本地学习使用 | 版权归库洛游戏，禁止商用与再分发 |
| 刀剑动作（Grruzam） | 购买的动画资源包 | 按授权使用，不随项目再分发 |
| 场景资产（AK Studio 等） | 购买的 Asset Store 资源 | 按 Asset Store 授权使用 |
| Mirror | MIT | 可自由使用 |

> 公开演示前必须替换为自有或已授权素材；当前仓库保持私有以避免版权问题。

---

## 开发文档

- [当前交接文档](Docs/HANDOVER_2026-12-08.md)
- [联机与社交方案](Docs/MULTIPLAYER_PLAN.md)
- [主计划](Docs/MASTER_PLAN.md)
- [待优化清单](BACKLOG.md)
