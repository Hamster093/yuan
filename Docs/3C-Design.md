# 3C 系统设计（Character / Camera / Control）

> 基于 `Assets/Grruzam Powerful Sword Animation` 的资源盘点结果设计。
> 目标：第三人称动作游戏手感，单机可玩闭环优先，网络同步次之。

---

## 0. 资源盘点

**总量：964 个 FBX，1.7 GB**（含 root motion 关键帧，所以体积大）。

| 分类 | Great Sword | Katana | 说明 |
| --- | --- | --- | --- |
| Idle | 3 | 8 | A/B 两套站姿 |
| Walk（8 向） | 48 | 48 | 每个方向 8 个变体 |
| Jogging（8 向） | 40 | 40 | |
| Run / Run_Fast | 8 | 8+4 | |
| Run_Injured | 8 | 6 | 可做残血移动 |
| Crouch（潜行） | 22 | 48 | 含 Idle/Crouch 过渡与 8 向 |
| Jump | 9 | 13 | Start / Loop / End 三段 |
| Double_Jump | 8 | 12 | |
| Dodge | 4 | 6 | 前/后/左/右 |
| Idle→Move | 12 | 20 | 起步过渡 |
| Move→Idle | 10 | 12 | 急停过渡 |
| Turn_in_place | 112 | 136 | 90° 转身，含原地/根运动 |
| 连招 | 3/4/7 连 | 3/4/5 连 | |
| Dash_Attack | 2 | 2 | |
| Jump_Attack | 8 | 26 | 含 `_ZeroHeight` / `_Attach` |
| Upper_Attack | 2 | 3 | 挑空 |
| Skills | 15 | 11 | A~L |
| Damages | 43 | 46 | 前/后/左/右 × 小/大/击飞 |
| KnockDown | 18 | 18 | 倒地/起身/翻滚/砸地 |
| Die | 3 | 3 | |
| Guard / Revenge | 7 | 7 | 格挡反击（弹反） |

**后缀语义（非常重要）**：

| 后缀 | 含义 | 用法 |
| --- | --- | --- |
| 无后缀 | 自带位移曲线 | 开 root motion，角色跟着动画走 |
| `_Inplace` | 位移被抹掉 | 关 root motion，由代码驱动位移 |
| `_Root` | 专门给 root motion 提取的版本 | 需要精确位移时用 |
| `_ZeroHeight` | Y 轴归零 | **跳跃攻击**用：水平位移给动画，垂直交给物理 |
| `_Z0` | 同上，另一种归零方式 | 同 `_ZeroHeight`，按需二选一 |
| `_Attach` | 挂接点版本 | 空中连段衔接用 |

**性能警告**：964 个 FBX 全导入会让 Library 膨胀到几个 GB、首次导入十几分钟。
**只导入需要的 60~80 个**，其余留在项目外。

---

## 1. 总体架构

```
Input (设备层)
   ↓ 原始按键/摇杆
InputBuffer (缓冲层)
   ↓ 带时间戳的意图队列
Control (决策层)
   ↓ 意图 → 状态迁移 / 连招推进 / 消耗资源
CharacterStateMachine (状态层)
   ↓ 当前状态 + 归一化进度
Motion (位移层)
   ↓ 速度/朝向/重力  →  CharacterController.Move
Animation (表现层)
   ↓ Animator 参数 / Layer / 镜像
Camera (观察层)
   ← 读角色状态做反馈（FOV/抖动/锁定）
```

**分层原则**：

- 决策层不碰 Transform，位移层不读 Input
- 动画是**被动表现**，由状态层驱动，不反向决定逻辑
- 相机只读状态，不写状态（除了锁定目标的选择）

---

## 2. C1 · 角色（Character）

### 2.1 状态机总览

```
                    ┌─────────────┐
        ┌──────────►│  Locomotion │◄──────────┐
        │           └──────┬──────┘           │
        │                  │                  │
   ┌────┴────┐      ┌──────┴──────┐    ┌──────┴─────┐
   │  Dodge  │      │   Attack    │    │    Jump    │
   └────┬────┘      └──────┬──────┘    └──────┬─────┘
        │                  │                  │
        │           ┌──────┴──────┐           │
        └──────────►│   Recovery  │◄──────────┘
                    └──────┬──────┘
                           │
                    ┌──────┴──────┐
                    │   Damage    │──► KnockDown ──► StandUp
                    └─────────────┘       │
                                          └──► Die
```

### 2.2 Locomotion

**双层结构：速度档 × 方向**

- 档位：Idle → Walk → Jogging → Run → Run_Fast
- 方向：8 向（F/FL45/FR45/L90/R90/BL45/BR45/B）

方案 A（推荐，先做）：**2D Blend Tree**
- 参数 `VelocityX`、`VelocityZ`（角色本地空间速度，归一化）
- 8 个方向 × 3 档 = 24 个 motion 塞进 2D 笛卡尔树，Unity 自动权重

方案 B（更精细）：**分档 1D Blend + 8 向选择**
- 每档一个 1D 树（Idle/Walk/Jog/Run），方向用 `Turn_in_place` 与镜像补
- 优点：过渡更可控；缺点：状态爆炸

先 A 跑通，卡顿时再考虑 B。

**动画速度匹配（防滑步）**：

```
animator.speed = 当前速度 / clip 的基准速度
```

每个 clip 记一个 `baseSpeed`（动画本身对应的位移速度），跑起来时按实际速度缩放播放速率。这是"不滑步"的核心，比调参数靠谱。

### 2.3 Jump

用 **Start → Loop → End** 三段，而不是单段：

| 阶段 | 触发 | 动画 |
| --- | --- | --- |
| Start | 起跳瞬间 | `Jump_Start` |
| Loop | 滞空 | `Jump_Loop`（循环） |
| End | 落地 | `Jump_End` |

- 垂直位移由**物理**（当前 `CharacterController` 的竖直速度）负责
- 水平位移由输入 + 惯性负责
- **不要用 `_ZeroHeight` 的普通 Jump**，那是给"完全由动画驱动高度"的场景用的；我们用物理

**Double_Jump**：同样三段，加一个 `jumpsUsed` 计数，落地清零。

### 2.4 Dodge

- 4 向 + 斜向（8 向取最近）
- 位移：优先 `_Inplace` + 代码给一个速度曲线（可控、可打断）
- **无敌帧**：动画前 30%~60% 设 `invulnerable = true`
- **取消窗口**：动画后 40% 允许接攻击/再闪避（连闪）

数值建议：距离 4 m，时长 0.35 s，冷却 0.15 s，无敌 0.2 s。

### 2.5 Attack（核心）

**连招图**（以 Katana 5 连为例）：

```
Light ×1 → 5Combo_1 ──(窗口内再按)→ 5Combo_2 → 3 → 4 → 5
                    └──(窗口外)→ 回 Locomotion
```

**每个攻击定义需要的数据**（ScriptableObject）：

```csharp
[CreateAssetMenu]
class AttackDefinition : ScriptableObject
{
    AnimationClip clip;
    string       stateName;
    float        staminaCost;
    float        damage;
    Vector2      hitboxStartEnd;    // 归一化时间区间
    Vector2      comboWindow;       // 可接下一段的区间
    Vector2      cancelWindow;      // 可被闪避/技能取消的区间
    float        forwardDistance;   // Inplace 版本需要自己给位移
    AttackDefinition nextLight;     // 连招链
}
```

**取消规则**（决定手感上限）：

| 从 | 可取消到 | 条件 |
| --- | --- | --- |
| Attack | Dodge | 在 cancelWindow 内 |
| Attack | Skill | 在 cancelWindow 内 |
| Attack | Attack（连招） | 在 comboWindow 内且有输入缓冲 |
| Dodge | Attack | 动画 70% 后 |
| Jump | Jump_Attack | 空中任意时刻 |

**前摇可取消、后摇必须吃满** —— 反过来的话会变成"无脑连点"。

### 2.6 Damage / KnockDown / Guard

- **受击分级**：Small（不打断）/ Big（打断）/ Flying（击飞）/ KnockDown（倒地）
- 方向 4 个，按攻击来源与角色朝向的夹角选 clip
- **硬直保护**：连续受击时递减硬直时长（防无限连）
- **Guard**：`Revenge_Guard_Start → Loop → Attack/End`，成功格挡进 `Accept` 再反击
- **StandUp_Revenge**：倒地起身时按攻击键触发，是"受身反击"

### 2.7 公共机制

**输入缓冲**：`InputBuffer` 存最近 0.2 s 的意图（最多 2 个），状态机每帧尝试消费。
没有缓冲的话，连招窗口只有 3 帧，玩家按不出来会觉得"手感差"。

**Hitstop（顿帧）**：命中时双方 `Time.timeScale` 短暂 0.05 → 0.0 再恢复，或直接冻结 animator 3~5 帧。**这是打击感的第一来源**，比任何特效都有效。

**Root Motion 策略**：

| 场景 | 用哪种 | 原因 |
| --- | --- | --- |
| 走跑 | Inplace + 代码 | 速度可控、网络友好 |
| 常规攻击 | Root（自带前冲） | 省事，且前冲距离是设计好的 |
| 跳跃攻击 | `_ZeroHeight` | 水平给动画，垂直给物理 |
| 闪避 | Inplace + 曲线 | 需要能被打断和重置 |

---

## 3. C2 · 相机（Camera）

### 3.1 三种模式

| 模式 | 触发 | 行为 |
| --- | --- | --- |
| Explore | 默认 | 自由环绕，鼠标控制 |
| Combat | 有敌人锁定 | 环绕目标与角色中点，锁定目标 |
| Aim | 按住右键 | 过肩视角，FOV 收窄，灵敏度降低 |

### 3.2 结构

```
CameraRig (跟随角色，带阻尼)
 └─ Pivot (pitch)
     └─ SpringArm (距离 + 碰撞收缩)
         └─ Camera
```

- **阻尼分层**：位置阻尼快（0.05），旋转阻尼慢（0.12），避免转头时画面晃
- **碰撞**：`SphereCast`，半径 0.2，被挡时收缩并在 0.15 s 内恢复
- **锁定**：选目标用「屏幕距离 × 视角夹角」加权，切换用方向键或滚轮

### 3.3 反馈（高级感主要来自这里）

| 事件 | 相机反应 |
| --- | --- |
| 冲刺 | FOV 55 → 62，0.25 s 过渡 |
| 重击命中 | 位移抖动 0.08 m，衰减 0.15 s |
| 受击 | 反向抖动 + FOV 微缩 |
| 处决/技能 | 短暂拉近 + 慢动作 |
| 落地 | 垂直下沉 0.05 m 再回弹 |

**不要用 Camera Shake 插件的大幅度抖动**，动作游戏要的是"克制的反馈"。

---

## 4. C3 · 控制（Control）

### 4.1 输入抽象

```
原始输入 → InputAction（语义化）→ Intent（意图）→ 状态机消费
```

| Intent | 键鼠 | 手柄 |
| --- | --- | --- |
| Move | WASD | 左摇杆 |
| Look | 鼠标 | 右摇杆 |
| LightAttack | 左键 | X |
| HeavyAttack | 右键 | Y |
| Dodge | Shift | B |
| Jump | Space | A |
| Skill | 1~4 / QERF | LB/RB |
| LockOn | Tab / 中键 | 按下右摇杆 |
| Guard | 按住右键 | 按住 LT |

### 4.2 输入缓冲细节

```csharp
struct BufferedIntent
{
    public IntentType type;
    public float      time;      // 按下时刻
    public Vector2    direction; // 按下时的方向快照
}
```

- 缓冲窗口 0.2 s
- 队列长度 2（够连招，不会因为乱按而乱放技能）
- **方向要快照**：起跳/闪避用按下瞬间的方向，而不是执行瞬间的方向，否则转身会有延迟感

### 4.3 灵敏度曲线

鼠标用原始 delta 累积，摇杆用 `pow(x, 1.6)` 做非线性，中心区加大死区（0.15）。

---

## 5. 动画层结构

| Layer | 内容 | Mask | 混合 |
| --- | --- | --- | --- |
| 0 Base | Locomotion / Jump / Dodge | 无 | Override |
| 1 Action | Attack / Skill / Damage | 无 | Override |
| 2 UpperBody | 上半身附加（呼吸、瞄准） | 上半身 | Override |
| 3 Additive | 受击抖动、疲劳 | 全身 | Additive |
| 4 Face | 表情 | 头部 | Override |

参数控制在 **15 个以内**（Trigger 会让状态机变脆，尽量用 Bool + 时间窗口）。

---

## 6. 网络同步（接现有 Mirror）

受限于客户端权威（当前方案）：

| 数据 | 同步方式 |
| --- | --- |
| 位置/旋转 | NetworkTransform（已接） |
| 移动动画参数 | 远端用位置差反推（已接） |
| 攻击/技能 | `[Command]` 上报 + `[ClientRpc]` 广播，**不要用 Trigger**，用「动作 ID + 起始时间」 |
| 受击/血量 | 服务端权威（这部分不能客户端说了算） |

**关键**：动作用 `(actionId, startTimeServer)` 描述，客户端按本地时间轴播放。
直接广播 Trigger 会在丢包时永久错位。

---

## 7. 分阶段实施

| 阶段 | 内容 | 预估 | 产出 |
| --- | --- | --- | --- |
| P0 | 精选 30 个 FBX 导入 + Humanoid 校验 + 2D 混合树 locomotion | 2 天 | 能跑能停不滑步 |
| P1 | Jump 三段 + Dodge + 输入缓冲 | 2 天 | 移动手感闭环 |
| P2 | 攻击状态机 + 5 连 + 取消窗口 + Hitstop | 3 天 | 能打一套连招 |
| P3 | 相机三模式 + 锁定 + 反馈 | 2 天 | 战斗镜头 |
| P4 | Damage / KnockDown / Die | 1 天 | 完整战斗循环 |
| P5 | 网络同步动作 | 2 天 | 双人可见出招 |

先 P0~P2，这三段做完就已经是"能演示"的水平。

---

## 8. 调试工具

一个 `DebugHUD` 显示：

- 当前状态 + 已持续帧数
- 输入缓冲队列内容（可视化"我按了但没吃到"的问题）
- 连招索引 / 当前窗口类型（combo / cancel / none）
- 速度、是否接地、无敌帧剩余

**没有这个 HUD，调动作系统会痛苦十倍。**

---

## 9. 取舍与风险

1. **不要一次导入 964 个 FBX** —— 1.7 GB 会让编辑器卡死，也会让 git 爆炸
2. **Turn_in_place 的 248 个 clip 先跳过** —— 收益在"急转身不滑步"，但实现复杂（需要角度判定 + 镜像），属于打磨阶段
3. **Crouch 潜行系统**先不做，虽然资源齐全
4. **双武器（大剑/刀）只选一个** —— 两套动作意味着两套数值和两套连招，工作量翻倍
5. **攻击判定先做简单胶囊重叠**，不要一开始上骨骼碰撞

---

## 10. 建议的下一步

1. 选定武器（推荐 Katana：连招 5 段、跳跃攻击 26 个变体，资源最全）
2. 从 964 个里挑 30~40 个核心 clip 导入
3. 先做 2D 混合树 + 动画速度匹配，确认不滑步
4. 再做输入缓冲 + 攻击状态机

不要按顺序全做，每完成一步就应能"跑起来看到东西"。
