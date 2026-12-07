# 待优化清单

> **2026-12-07：当前状态/下一步以 [Docs/HANDOVER_2026-12-07.md](Docs/HANDOVER_2026-12-07.md) 和 [Docs/MASTER_PLAN.md](Docs/MASTER_PLAN.md) 为准。**
> 下面部分条目是历史记录，可能已完成或优先级已变化；不要只按本文件排期。
>
> 这里记录**已经识别、但决定先不做**的问题。做完一条就删一条，或者在后面标记 ✅。
> 新条目按出现顺序追加，带日期，方便回看当时的判断依据。
>
> 优先级：**P0** = 影响当前演示 / **P1** = 明显收益，成本可控 / **P2** = 锦上添花

---

## 网络

### 1. 状态同步频率 60 Hz 偏高 · P1
`NetworkManager.sendRate` 默认 60，`NetworkTransform` 的 `syncInterval = 0` 会跟随它，等于每秒 60 个位置包。

- **事实**：这个 Mirror 版本 `sendRate` 默认值是 60（见 `NetworkManager.cs:44`）
- **建议**：调到 30，观察远端移动是否仍平滑
- **预期收益**：单个移动玩家的带宽从约 2 KB/s 降到 1 KB/s，10 人互相可见时服务器出口约 90 KB/s → 45 KB/s
- **验证方式**：Profiler 的 Network 面板实测，不要拍脑袋

### 2. 缺服务端速度校验 · P1
当前是客户端权威，服务器无条件接受客户端上报的位置，改内存就能瞬移/加速。

- **低成本方案**：服务器记录每个玩家上次合法位置与时间戳，`距离 / 时间 > runSpeed × 1.2` 则拒绝本次更新并拉回上次合法位置
- **代码量**：二十行左右，放在 `NetworkTransform` 的子类或独立的 `NetworkBehaviour` 里
- **价值**：面试时能讲"我做了服务端校验"，比单纯"用了 Mirror"强

### 3. 服务器权威 + 客户端预测（独立分支）· P2
完整形态：客户端只上传输入 → 服务器模拟 → 广播权威状态 → 客户端回滚重放未确认输入。

- **成本**：高。预测、回滚、校正插值三件套，至少要一周
- **建议**：单独开分支，只做移动一个功能，然后对比两版的延迟与带宽
- **价值**：这是作品集里真正稀缺的部分。但现在不做，避免贪多嚼不烂

### 4. 断线重连 / 中途加入未处理 · P2
Mirror 有 `NetworkRoomManager` 和重连相关 API，当前完全没接。

### 5. 网络层没有遥测 · P2
想量化"优化了多少"，需要 RTT、带宽、丢包率的实时面板。可以先抄 `Assets/Mirror/Examples/CCU` 的思路（该示例已删，需要从 Mirror 仓库重新拉）。

---

## 角色与控制

### 6. 缺落地 / 起跳动画 · ✅ 已完成（2026-11-28 复核，本条作废）
> 原说法「Animator 没有参数、Player 没驱动、没有跳跃片段」**三条全错**。实际：
> - `Player.cs` 驱动 `IsJump`(Trigger) + `IsGrounded`(Bool)，缺参数会打 warning
> - `Assets/Test_Animations/` 里有 `Jump` / `Jump_Air` / `Jump_End` / `Jump_End_ZeroHeight` / `Jump_Loop`
> - `KatanaController` 里有 `Jump` / `JumpAir` / `JumpLand` 三态，过渡链完整：
>   `Locomotion --IsJump--> Jump --exitTime--> JumpAir --IsGrounded==false--> JumpLand --> Locomotion`
>   另有 `Attack1/2/3 --> Jump`、`JumpLand --> Jump`（落地缓冲跳）

### 7. 攻击 / 技能状态机未做 · ✅ 已完成（2026-11-28 复核）
> `PlayerCombat` 已用 `CrossFadeInFixedTime` 驱动连招与技能，取消表、输入缓冲、吸附都已接。本条作废，保留仅为历史记录。

14 个片段里 11 个是攻击、施法、死亡，目前一个都没接。

- **建议**：只挑 `Great Sword` 那一套（Slash / Skill2 / Casting），风格统一
- **需要**：Trigger 参数 + `Has Exit Time = false` + 0.1~0.15 过渡时长
- **注意**：攻击时要不要锁移动、要不要 root motion 前冲，需要单独设计

### 8. 动画分层（上半身遮罩）未做 · P2
想让角色"边跑边挥剑"，需要 Base Layer 放 locomotion、Action Layer 用 Avatar Mask 只控制上半身。

### 9. 无 Z 轴旋转 / 翻滚 · P2
当前只有 yaw（身体朝向）和相机 pitch，没有侧倾、没有翻滚闪避。

### 10. 相机细节 · P2
- 已做：`SphereCastNonAlloc` 防穿墙
- 未做：相机被地形挤压时的最小距离限制、镜头抖动（受击/奔跑）、第一/第三人称切换

### 11. 输入写死旧 Input Manager · P2
`Input.GetAxisRaw` / `Input.GetKey`，没有走新 Input System。将来要做手柄/改键得整体迁移。

### 12. 缺角色表现细节 · P2
脚步声、动画事件、受击反馈、落地烟尘都没有。这些是"手感"的一部分，但不是当前重点。

---

## 动画与资源

### 14. MMD 模型（.pmx）没有通用导入管线 · P2
目前是手工用 Blender + mmd_tools 转，没有脚本化。如果后面还要导模之屋的模型，值得写个批处理。

### 15. 动作资源只用了 1/4 · P2
> 2026-11-28 复核：实际是 **35 个** `.anim`（Test_Animations 28 + Animations/ChangLi 6 + Animations 1），不是 14 个。「只用了一部分」的结论不变。

`Assets/Res` 里 14 个片段来自四个不同角色（Clown / Great Sword / King / Thief），混用会风格割裂。当前只该用 Great Sword 那套，其余 11 个闲置。

### 16. 材质是 Standard 而非卡通着色 · P2
千咲、长离都是 PBR Standard 材质，观感偏写实。二次元角色换 Toon / UTS 会好很多，但要处理描边、MatCap、光照衰减。

### 17. 贴图未压缩 / 未打图集 · P2
`Assets/Models` 79 MB，贴图都是原始 PNG（2K/4K）。真要做包体优化，需要按平台压缩（ASTC/DXT）并控制 maxSize。

---

## 工程与仓库

### 19. `Assets/Anim.meta` 是空目录的孤立 meta · P2
git 不跟踪空目录，克隆下来只有一个孤立的 `.meta`，Unity 会报一句 "meta data file exists but asset can't be found" 然后删掉。

- **修法**：删掉该 meta 并从仓库移除，等目录里有文件时 Unity 会重建

### 20. `Assets/PolygonFantasyKingdom` 未入库 · 已知
273 MB、13335 个文件，通过 `.gitignore` 排除。重新拉项目时需要从 Asset Store 重新下载，README 里已写明。

### 21. 没有自动化测试 / CI · P2
移动、跳跃、坡面这些逻辑其实可以写 EditMode 测试（给定输入序列，断言位移结果）。当前全靠手测。

### 22. 提交历史仍混有资源配置 · P3
`chore(settings)` 类提交里夹着 Unity 自动生成的字段变化，理想状态应该更细。当前可接受。

---

## 下次开工第一件事（2026-11-28 记）

### 23. 顿帧 / 震屏手感待调 + 玩家受击反馈缺失 · P0
**当前状态**（`Player.prefab` 上 `MeleeAttack` 的实际值）：

| 字段 | 值 | 说明 |
|---|---|---|
| `hitStopDuration` | **0** | 顿帧被关掉了 |
| `shakeAmount` | **0** | 震屏被关掉了 |
| `sparkPrefab` | 有引用 | 命中火花还在播 |

关掉的原因是**用起来觉得卡**，不是不好看。所以明天要调的是「时长/幅度」而不是「加不加」。

- **怀疑点**：`HitStop` 是改 `Time.timeScale`，如果它和动画、输入缓冲、相机平滑共用同一时间轴，
  哪怕 0.05s 也会让连招衔接"黏"一下。先看 `HitStop.cs` 的恢复方式（是否用 unscaled 计时、是否叠加）。
- **调参区间建议**：`hitStopDuration` 0.02~0.04s、`hitStopScale` 0.05~0.15（别用 0，时间会真停）、`shakeAmount` 0.1~0.2
- **只给重击/技能抖**：轻击不顿帧，避免三段连招每段都卡

**另一半是空的**：玩家受击完全没有反馈。
`PlayerHealth.TakeDamage()` 只做「扣血 + NotifyAction」；`DamagePopup` / `HitStop` / `CameraShake` 的调用点
全在 `MeleeAttack` / `AttackHitbox` 里，只对敌人生效。建议补：

- 受击震屏（弱于出刀）+ 极短顿帧
- 角色闪红（可复用 `EnemyHealth` 的 MaterialPropertyBlock 写法）
- 轻微击退 + 玩家伤害飘字
- 可选：屏幕边缘红闪

### 24. AttackVfx（分段刀光 / 技能特效）维持关闭 · 不做
`Player.prefab` 上 `AttackVfx` 已配好 3 段 + 1 个技能，但 `m_Enabled: 0`，
配合 `Assets/Perfab/.slashvfx_off` 这个 marker —— **是开发者主动关的，理由是观感不好**。
不要再"顺手打开"它。如果以后要重做技能特效，应该是新做法，而不是把旧配置启用。

---

## 已决定"不做"的

（暂无）

---

## 2026-12-02 待办（用户确认）

演示主流程（按此顺序验收）：
进游戏 → 找村长接任务（对话）→ 探索（解锁锚点/开宝箱/采材料，有方向指引）
→ 战斗（进副本打 Boss，有手感反馈）→ 结算（金币）→ 养成（强化武器/升级角色）
→ 抽卡抽到新角色（有抽卡动画）→ 切换角色（立绘/属性变化）→ 种田（找农民接种植任务）
→ 交付任务，任务面板看到进度

### 25. 角色切换
- 需支持多角色：切换后立绘、属性、武器动作都变
- 抽卡产出租角（不再是材料）；角色立绘由用户提供
- 已有第二把武器的动作资源可复用

### 26. 动作与跳跃手感
- 动作略显僵硬；跳跃部分处理不够好（起跳/滞空/落地衔接）

### 27. 宝箱解谜（两种形式）
- 设计两种解谜：踩踏机关触发、其它形式（待定）
- 完成后才出现宝箱

### 28. 抽卡动画
- 抽卡要有动画演出（十连展示）

### 29. 田块 UI
- 浮动在田块上方，显示"还有多久成熟"的倒计时

### 30. 战斗手感打磨
- 顿帧、受击反馈、镜头震动等

### 31. 音乐音效
- 接入 BGM 与交互/战斗音效

### 32. 联机
- 可以一起打怪、互相发消息、同步怪物血量

### 养成货币
- 统一用金币（不做多货币）

### 已确认不做
- 每日委托
- 树脂/体力
- 副本结算只给金币
- 元素反应、圣遗物、命途、攀爬/滑翔/游泳、钓鱼、料理

### 大剑素材（已导入，未提交 git）
- 来源：C:\Users\15815\Desktop\网络游戏资料\Powerful Sword Pack(Great Sword Katana) v2.1.3.unitypackage
- 导入位置：Assets/Grruzam Powerful Sword Animation(Great Sword, Katana)/
  - Animation/M_Big_Sword/：451 个 FBX 动画（Humanoid，animationType=3）+ Controller_M_Big_Sword.controller
  - Modeling/：基础模型、T-Pose、大剑/太刀武器 FBX、Avatar Mask
  - Prefebs/：大剑/无武器/太刀预制体
- 体积约 889 MB，**已加入 .gitignore，不进仓库**
- 已跳过：M_Katana_Blade 的 557 个条目（与项目现有太刀素材重复）

### 角色切换（下一步实现，待用户提供素材）
- 新角色：新模型 + 新武器（大剑）+ 新动作模组
- 切换时保留位置/朝向，只替换视觉与属性
- CharacterRoster：已拥有角色列表；未拥有不能切
- CharacterData 是否复用待定（用户会确认）
- 抽卡产出改为角色；立绘由用户提供
- HUD 数字键 1/2/3 切换 + 屏幕提示
