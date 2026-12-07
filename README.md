# yuan — 第三人称动作游戏原型

Unity **2022.3.62f2c1** / Built-in Render Pipeline，单机动作原型，网络层用 Mirror。

目标是把「角色控制 + 连招战斗 + 刀光表现」这条链路做扎实，再往上接联机。

> **2026-12-07 状态**：战斗/音频冻结；正在做联机/社交（B 单大厅）。
> 当前断点与三开步骤见 [Docs/HANDOVER_2026-12-07.md](Docs/HANDOVER_2026-12-07.md)。
> 联机/社交方案与任务链见 [Docs/MULTIPLAYER_PLAN.md](Docs/MULTIPLAYER_PLAN.md)。
> 旧交接 `Docs/HANDOVER.md`、`Docs/HANDOVER_2026-12-04.md` 仅作历史参考。

---

## 运行

- **单机**：直接 Play `Assets/Scenes/GameScenes.unity`
- **联机服务器**：Play `Assets/Scenes/LogInScenes.unity`，点 Mirror HUD 的 **Server Only**（无本地玩家，自动创建上帝相机）
- **联机客户端**：点 **Client**，同机地址 `localhost`，端口 `7777`
- **Host**：服务器 + 本地玩家，适合快速调试，但不是无玩家服务器

---

## 操作

| 按键 | 功能 |
|---|---|
| `WASD` | 移动（相对相机，角色朝移动方向转身） |
| `Shift` | 短按翻滚，按住奔跑 |
| `Space` | 跳跃（含土狼时间与跳跃缓冲） |
| 鼠标 | 第三人称环绕视角 |
| `左键` | 攻击（三段连招） |
| `Ctrl` | 备用翻滚（带无敌帧） |
| `1` / `2` | 技能 A / B（独占动作，不可打断） |

---

## 模块划分

```
Assets/
├── Script/
│   ├── Player.cs                 角色控制：移动 / 跳跃 / 闪避 / 根运动
│   ├── PlayerCamera.cs           第三人称环绕相机
│   ├── PlayerRootMotion.cs       根运动代理（Animator 在子物体上，靠它转发）
│   ├── PlayerCombat.cs           战斗输入：连招推进 / 技能 / 输入缓冲
│   ├── AttackMotionProfile.cs    代码位移配置（根运动关闭时使用）
│   ├── SwordTrail.cs             武器拖尾开关
│   ├── Combat/
│   │   ├── MeleeAttack.cs        扇形判定 + 分段形状覆盖
│   │   ├── SlashArc.cs           程序化扇形刀光网格
│   │   ├── AttackVfx.cs          按段播放刀光（锚点 / 预制体两种模式）
│   │   ├── VfxFade.cs            特效生命周期与淡出
│   │   └── IDamageable.cs        受击接口（含测试用 DamageDummy）
│   ├── Editor/AttackMotionWindow 攻击位移调参窗口
│   └── Test/                     IState 状态机测试用例（ChangLi）
├── Animations/
│   ├── Katana/                   刀动作：走跑 / 跳跃 / 闪避 / 连招 / 技能 / 刀光资源
│   └── Editor/                   导入与配置脚本（Humanoid、循环、根运动、控制器生成）
├── Models/                       千咲、长离（鸣潮）模型与材质
├── Shenhe/                       申鹤（原神 / MMD 转换）
├── Mirror/                       Mirror Networking v96.11.6
└── Scenes/                       LogInScenes（含 NetworkManager）/ GameScenes
```

---

## 几个关键实现

**根运动：Animator 不在根节点上**

`Animator` 挂在模型子物体 `QianXiao` 上，而 Unity 只在**挂 Animator 的物体**上调用 `OnAnimatorMove`。所以由 `PlayerRootMotion`（与 Animator 同物体）转发给根节点的 `Player.ApplyRootMotion`，再用 `CharacterController.Move` 应用，保留碰撞。

**连招不用 Animator 过渡**

`PlayerCombat` 用 `CrossFadeInFixedTime` 直接切 `Attack1..N`。原因：Trigger 会挂在参数上直到被某条过渡消费，实测会出现「按了不接」。代价是 Animator 里的 Exit Time 不参与连招判定，门槛改由 `CanChain()` 控制，并自动取 `MeleeAttack.HitProgress`，保证「伤害先出、才允许接下一段」。

**判定与视觉共用参数**

`MeleeAttack` 的 `Radius / Angle / Height / Forward Offset` 决定扇形判定，Scene 视图有 Gizmo 可视化，可按段覆盖（`Segment Hits`）。`AttackVfx` 负责摆放视觉刀光，两者需要手动对齐。

**输入缓冲**

攻击与技能都走 0.2 秒缓冲窗口：按下时若状态不允许，0.2 秒内变可用则执行，否则丢弃——避免「跳跃中按攻击、落地后突然出刀」。

---

## 运行

1. Unity Hub 用 **2022.3.62f2c1** 打开本目录
2. 直接 Play `Assets/Scenes/GameScenes.unity`（单机调试，`isLocalPlayer` 有单机回退）
3. 联机：Play `LogInScenes.unity` → `Host`，配合 ParrelSync 或另一个构建包做客户端

---

## 资源与版权

| 资源 | 来源 | 限制 |
|---|---|---|
| 申鹤模型 | MMD / miHoYo，经 Blender + mmd_tools 转换 | **禁止二次配布、禁止商用** |
| 千咲 / 长离模型 | 鸣潮拆包 | **版权归库洛游戏，禁止商用** |
| 刀动作（Grruzam） | 购买的动画资源包 | 按授权使用，不可再分发 |
| Mirror | MIT | 可自由使用 |

**本项目仅作个人学习与技术演示，不用于商业发布。** 若要公开演示，请先替换为自有或已授权素材。

---

## 待办

- 总计划 / 当前优先级：[Docs/MASTER_PLAN.md](./Docs/MASTER_PLAN.md)
- 具体待优化条目：[BACKLOG.md](./BACKLOG.md)
