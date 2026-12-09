# 架构说明（当前版本）

> 对应提交：`191a680`  
> Unity 2022.3.62f2c1 · Built-in Render Pipeline · Mirror v96.11.6

这份文档只描述**当前代码实际运行的架构**，不描述未来计划。
重点是把“哪些在客户端、哪些在服务器、哪些是本地状态”讲清楚。

---

## 1. 总体运行架构

```mermaid
flowchart LR
    subgraph Client["Unity Client（每个玩家一个进程）"]
        Input["输入 / Player 控制"]
        Pred["表现层<br/>Animator · VFX · 音频 · 相机"]
        UI["UGUI<br/>HUD · 任务 · 背包 · 社交 · 结算"]
        Local["客户端本地状态<br/>QuestSystem · 背包 · 钱包 · 装备 · 角色名册 · 存档"]
        SC["SocialClient<br/>NetworkClient 消息处理"]
    end

    subgraph Server["Mirror Server（Host 时与 Client 同进程）"]
        NM["NetworkManager<br/>场景切换 / 玩家生成"]
        SS["SocialServer<br/>好友 · 私聊 · 世界聊天"]
        PS["SocialPartyServer<br/>组队 · 准备 · 开本"]
        NE["NetworkEnemy / DungeonPortal<br/>刷怪 · 敌人状态 · 副本进度"]
        DS["DungeonSettlementServer<br/>结算确认"]
        SP["SocialPersistence<br/>JSON 账号 / 好友 / 聊天"]
    end

    Input --> Pred
    Input --> Local
    Input -->|"Command"| NE
    NE -->|"SyncVar / Rpc"| Pred

    Local --> UI
    Pred --> UI
    SC --> UI

    SC <-->|"Social / Party / Chat 消息"| SS
    SC <-->|"组队 / 准备 / 邀请"| PS
    SS --> SP

    NM -->|"ServerChangeScene"| UI
    DS -->|"DungeonClearMessage"| SC
    NE --> DS
```

### 运行模式

| 模式 | 说明 |
|---|---|
| `Host` | 服务器 + 本地玩家，同一个进程，适合调试 |
| `Client` | 只跑客户端，连接 `localhost:7777` |
| `ServerOnly` | 只跑服务器，不生成本地玩家，使用观察相机 |

当前没有独立 dedicated server 构建；ServerOnly 仍由 Unity 进程运行。

---

## 2. 代码模块依赖

```mermaid
flowchart TD
    Player["Player（partial）<br/>移动 / 输入 / 网络身份"]
    Combat["PlayerCombat<br/>连招 · 技能 · 输入缓冲"]
    Melee["MeleeAttack<br/>扇形判定"]
    Health["PlayerHealth / EnemyHealth"]
    Events["CombatEvents / QuestEvents<br/>全局事件总线"]
    Quest["QuestSystem<br/>任务进度 · 接取 · 交付"]
    Catalog["QuestCatalog / QuestData<br/>11 条任务配置"]
    QHud["QuestTracker / QuestDirectionHUD"]
    Social["Player.Social / Player.Party<br/>Player.Settlement"]
    SClient["SocialClient"]
    SServer["SocialServer / SocialPartyServer"]
    Persist["SocialPersistence"]
    Save["GameBootstrap / SaveSystem<br/>背包 · 钱包 · 装备 · 角色名册"]
    HUD["CombatHudBinder / UIManager<br/>HUD · 面板 · Toast"]

    Player --> Combat
    Combat --> Melee
    Melee --> Health
    Health --> Events
    Events --> Quest
    Quest --> Catalog
    Quest --> QHud
    Player --> Social
    Social --> SClient
    SClient --> SServer
    SServer --> Persist
    Save --> Quest
    Save --> Player
    Player --> HUD
    Quest --> HUD
    Social --> HUD
```

### 关键边界

- **Player 是 partial 类**，按职责拆在多个文件里：
  - `Player.cs`：移动、跳跃、翻滚、根运动
  - `Player.CharacterSync.cs`：本地角色切换 → 服务器 `Command`
  - `Player.CombatNet.cs`：战斗网络同步
  - `Player.AnimSync.cs`：动画状态同步
  - `Player.Social.cs`：社交身份
  - `Player.Party.cs`：队伍状态
  - `Player.Settlement.cs`：副本结算确认
- **QuestSystem 是静态本地服务**，不是 NetworkBehaviour。
- **SocialServer / SocialPartyServer 是服务器静态服务**，由主机进程持有状态。
- **UIManager / 社交面板 / HUD** 主要是客户端表现层，不参与权威判定。

---

## 3. 任务线运行流程

当前任务链为 11 环：

```text
初访 → 拾荒 → 寻宝 → 整备 → 强化 → 成长
→ 寻访 → 结交 → 私语 → 副本 → 种植
```

```mermaid
sequenceDiagram
    actor U as 玩家
    participant N as NpcInteractable
    participant Q as QuestSystem
    participant E as QuestEvents
    participant H as QuestTracker / DirectionHUD

    Note over Q: 开局自动接取 quest_01<br/>第一个目标是 Talk
    U->>N: 按 F 对话
    N->>Q: InteractWithNpc(npcId)
    Q->>H: 推进 Talk 目标
    N->>E: QuestEvents.Talk(npcId)
    E->>Q: OnQuestEvent
    Q->>H: 显示下一目标

    U->>U: 完成锚点 / 采集 / 宝箱等目标
    U->>Q: 目标事件上报
    Q->>H: 更新进度

    alt 目标全部完成
        Q->>H: 指向交付 NPC
        U->>N: 回 NPC 交付
        N->>Q: TurnIn(questId)
        Q->>Q: Accept(nextQuestId)
        Q->>H: 自动显示下一环 Talk 指引
    end
```

### 任务事件

任务系统只订阅全局事件，不直接依赖具体玩法：

```text
Kill / Gather / OpenChest / UnlockAnchor / Talk
Teleport / Equip / Upgrade / LevelUp / Gacha
Buy / Plant / Harvest / AddFriend / PrivateChat / DungeonClear
```

上报示例：

```csharp
QuestEvents.Report(QuestEventType.Gather, itemId, amount);
```

### 任务数据

- 配置：`Assets/Data/Quests/Quest_quest_01 ... 11`
- 目录：`Assets/Resources/QuestCatalog.asset`
- 编辑器生成：`Tools/任务/生成演示任务线`
- NPC：`NpcInteractable` 只保存 `npcId`，任务单向引用 NPC
- 任务进度：`QuestSystem` 静态内存 + `SaveSystem` 本地存档

> 当前任务进度是**每个客户端独立**的，没有做服务器权威同步。

---

## 4. 场景与副本流程

```mermaid
stateDiagram-v2
    [*] --> LogInScenes
    LogInScenes --> GameScenes: Host / Client 登录完成
    GameScenes --> BossArena: 组队准备完成，队长开本
    BossArena --> BossArena: 刷怪 / 战斗
    BossArena --> GameScenes: 清场 + 所有在线玩家确认结算
```

### 场景职责

| 场景 | 职责 |
|---|---|
| `LogInScenes` | 登录 UI、NetworkManager、ServerOnly 观察相机 |
| `GameScenes` | 主城、NPC、任务、采集、宝箱、农田、装备/商店等 |
| `BossArena` | 副本战斗、敌人、结算 |

### 进入副本

1. 服务器校验队伍/准备状态
2. `DungeonPortal` 在服务器切换场景
3. Mirror 销毁并重建 `Player`
4. `Player.Party` / 社交状态在切场景时保留
5. 客户端 HUD 在 `sceneLoaded` 后重新绑定本地玩家

### 结算

```mermaid
sequenceDiagram
    participant S as Server
    participant C1 as Client A
    participant C2 as Client B
    participant UI as DungeonSettlementUI

    S->>C1: DungeonClearMessage(gold)
    S->>C2: DungeonClearMessage(gold)
    C1->>UI: 显示“副本完成”
    C2->>UI: 显示“副本完成”

    C1->>S: CmdConfirmDungeonSettlement
    C2->>S: CmdConfirmDungeonSettlement
    S->>S: 等所有在线玩家确认
    S->>C1: ServerChangeScene("GameScenes")
    S->>C2: ServerChangeScene("GameScenes")
```

> 这是当前版本的折中方案：**每个客户端独立弹结算，但服务器等所有人确认后统一回主城**。
> 不支持队长先回城、队员留副本的独立离场。

---

## 5. 数据归属

| 数据 | 当前归属 | 持久化 |
|---|---|---|
| 敌人血量 / 死亡 / AI / 副本进度 | 服务器 | 否，进程内 |
| 好友 / 私聊 / 世界聊天 / 队伍 | 服务器 | 好友/聊天写主机 JSON；队伍仅进程内 |
| 账号 ID / 昵称映射 | 服务器 | `SocialPersistence` |
| 玩家血量 / 角色切换 / 战斗状态 | 网络同步 | 否 |
| 任务进度 | 客户端本地 | `SaveSystem` |
| 背包 / 仓库 | 客户端本地 | `SaveSystem` |
| 钱包 / 装备 / 等级 / 角色名册 | 客户端本地 | `SaveSystem` |
| HUD / 面板 / 提示 | 客户端 | 否 |

这是当前架构最重要的限制：

- **战斗和副本偏服务器权威**
- **任务、养成、背包偏客户端本地**
- 因此两名玩家的任务进度、装备、角色解锁是各自独立的

---

## 6. 关键数据流

### 角色切换

```text
CharacterRoster.Switch
  → PlayerCharacterView 本地换模型
  → Player.CharacterSync.CmdSetCharacter
  → 服务器 SyncVar characterId
  → 远端客户端换表现
```

### 敌人受击

```text
玩家输入
  → PlayerCombat 攻击动作
  → MeleeAttack 判定
  → CmdDealDamage / 服务器伤害
  → EnemyHealth SyncVar + RpcHit
  → 客户端血条 / 受击闪白 / 死亡表现
```

### 任务完成

```text
GatherNode / LootChest / EnemyHealth / 装备 / 强化 ...
  → QuestEvents.Report(...)
  → QuestSystem.OnQuestEvent
  → 目标进度推进
  → QuestTracker / QuestDirectionHUD 刷新
  → NPC 交付
  → TurnIn → 自动接下一环
```

### 社交消息

```text
玩家 UI
  → Player.Social / Player.Party Command
  → SocialServer / SocialPartyServer 校验
  → 自定义 NetworkMessage
  → SocialClient 分发
  → 好友/队伍/聊天 UI + 红点
```

---

## 7. 目录与职责

```text
Assets/Script/
├── Player*.cs                 角色控制、网络身份、社交/队伍/结算 partial
├── PlayerCombat.cs            连招 / 技能 / 输入缓冲
├── Combat/
│   ├── MeleeAttack.cs         扇形判定
│   ├── EnemyHealth.cs         敌人血量 / 死亡
│   ├── NetworkEnemy.cs        网络敌人同步
│   ├── NetworkEnemyPrefabBootstrap.cs
│   ├── DungeonPortal.cs       副本入口 / 刷怪 / 场景切换
│   ├── DungeonSettlementServer.cs
│   └── DungeonSettlementUI.cs
├── Quest/                     任务数据、事件、进度、追踪、方向 HUD
├── Social/                    账号、好友、私聊、组队、持久化
├── Save/                      存档、背包、钱包、装备、角色名册、锚点
├── UI/                        HUD、背包、商店、寻访、任务面板、Toast
├── World/                     采集、宝箱、农田、交互基类
└── Editor/                    场景/资源/任务/UI 生成工具
```

---

## 8. 已知架构债务

1. 任务进度、养成数据仍是客户端本地，联机时不做同步
2. 队伍状态只在本次主机进程内有效，重连/重启不恢复
3. 副本是单场景切换，所有玩家必须同时留在同一场景
4. 结算必须所有人确认，不能独立离场
5. `SocialServer` / `QuestSystem` / `SaveSystem` 都是静态单例式服务，测试隔离性一般
6. 性能上主要开销在相机渲染、SimpleBloom 和小地图第二相机，尚未优化
