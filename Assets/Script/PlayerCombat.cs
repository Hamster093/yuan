using System;
using UnityEngine;

/// <summary>
/// 战斗输入层：左键出招，攻击中再按立刻接下一段，位移按 AttackMotionProfile 推进。
/// 连招不走 Trigger 过渡，而是直接 CrossFade 到 AttackN——
/// Trigger 会挂在参数上直到被某条过渡消费，行为不可控，实测会出现“按了不接”。
/// </summary>
[RequireComponent(typeof(Player))]
public sealed class PlayerCombat : MonoBehaviour
{
    const string AttackStatePrefix = "Attack";

    [SerializeField, Tooltip("留空自动取本物体上的 Player")]
    private Player player;

    [SerializeField, Tooltip("留空自动取子物体上的 Animator")]
    private Animator animator;

    [SerializeField, Min(1), Tooltip("最多支持几段（控制器里没有的状态会被自动跳过）")]
    private int maxAttackStates = 7;

    /// <summary>运行时按控制器里真实存在的 Attack1..N 决定段数。</summary>
    private int attackStateCount = 1;

    [SerializeField, Tooltip("每段攻击的位移配置（仅在关闭根运动时使用）")]
    private AttackMotionProfile motionProfile;

    [SerializeField] private KeyCode attackKey = KeyCode.Mouse0;

    [SerializeField, Min(0f), Tooltip("进入下一段前至少要播到的进度，防止同帧连点")]
    private float minComboProgress = 0.1f;

    [SerializeField, Min(0.01f)] private float crossFadeDuration = 0.08f;

    [SerializeField, Tooltip("允许在空中出招。没有空中攻击动画时保持关闭")]
    private bool allowAirAttack;

    [Header("Skill")]
    [SerializeField, Tooltip("上挑攻击键")] private KeyCode upperAttackKey = KeyCode.Mouse1;

    [SerializeField, Tooltip("上挑状态名")] private string upperAttackState = "UpperAttack";

    [SerializeField, Tooltip("冲刺攻击状态名")] private string dashAttackState = "DashAttack";

    [SerializeField, Min(0f), Tooltip("混合树 Speed 大于这个值时，起手攻击改为冲刺攻击")]
    private float dashAttackSpeedThreshold = 5f;

    [SerializeField, Tooltip("冲刺攻击是独立动作：播完不接连段，需要重新按键")]
    private bool dashAttackIsStandalone = true;

    [SerializeField, Tooltip("冲刺攻击中按攻击切到 Attack1 用的 Trigger 参数名")]
    private string dashComboTrigger = "DashCombo";

    [SerializeField, Tooltip("技能中按攻击切到 Attack1 用的 Trigger 参数名（两个技能共用）")]
    private string skillComboTrigger = "SkillCombo";

    [SerializeField, Min(0.1f), Tooltip("Trigger 发出后这么久没被动画消费就自动复位，避免残留影响下一次")]
    private float comboTriggerTimeout = 1f;

    [SerializeField, Tooltip("上挑中按攻击切到 Attack1 用的 Trigger 参数名")]
    private string upperComboTrigger = "UpperCombo";

    [SerializeField] private KeyCode skill1Key = KeyCode.Q;

    [SerializeField] private KeyCode skill2Key = KeyCode.E;

    [System.Serializable]
    public sealed class AttackSnapConfig
    {
        public enum SpeedMode
        {
            Fixed = 0,
            Curve = 1,
        }

        [Tooltip("这一段是否启用自定义吸附")]
        public bool enabled = true;

        [Range(0f, 1f), Tooltip("从这一段动画的多少进度开始吸附")]
        public float startAt = 0.25f;

        [Range(0.01f, 1f), Tooltip("吸附持续多少进度（相对片段长度）")]
        public float duration = 0.2f;

        [Min(0f), Tooltip("吸附到离目标多近停下（米）")]
        public float targetDistance = 1.8f;

        [Tooltip("速度模式：固定速度 / 速度曲线")]
        public SpeedMode speedMode = SpeedMode.Fixed;

        [Tooltip("曲线模式：X = 吸附窗口进度 0~1，Y = 速度倍率（乘以下面的基准速度）")]
        public AnimationCurve speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

        [Min(0f), Tooltip("固定速度，或曲线模式的基准速度（米/秒）")]
        public float moveSpeed = 6f;

        [Tooltip("保持间距：根运动把人推得比 targetDistance 更近时反向推开，避免贴脸")]
        public bool keepDistance = true;
    }

    [Header("Attack Snap（逐段吸附）")]
    [SerializeField, Tooltip("按段配置吸附：Attack1..Attack7；留空则用默认值")]
    private AttackSnapConfig[] attackSnap = new AttackSnapConfig[7];

    [Header("特殊动作吸附")]
    [SerializeField] private AttackSnapConfig dashAttackSnap;
    [SerializeField] private AttackSnapConfig skill1Snap;
    [SerializeField] private AttackSnapConfig skill2Snap;
    [SerializeField] private AttackSnapConfig upperAttackSnap;

    [Header("出刀转向")]
    [SerializeField, Min(0f), Tooltip("出刀瞬间最多朝目标修正多少度（超过就只转这么多）")]
    private float attackTurnMaxAngle = 40f;

    [SerializeField, Min(0f), Tooltip("这段时间内平滑转向目标（秒）")]
    private float attackTurnDuration = 0.12f;

    [SerializeField, Min(0f), Tooltip("与目标夹角超过这个值时，起手直接面向目标（顺转）；不超过就走上面的平滑转身")]
    private float attackTurnSnapAngle = 60f;

    [SerializeField, Min(0f), Tooltip("吸附窗口开始时距离 <= 这个值就跳过位移吸附（不再往目标靠）")]
    private float snapSkipDistance = 2.5f;

    [SerializeField, Tooltip("允许在空中放技能")]
    private bool allowAirSkill;

    [SerializeField, Range(0f, 1f), Tooltip("技能播到多少进度后允许接攻击 1（取消技能后摇）")]
    private float attackFromSkillAt = 0.65f;

    [SerializeField, Range(0f, 1f), Tooltip("取消表里查不到时用的默认门槛")]
    private float skillCancelProgress = 0.55f;

    [SerializeField, Range(0f, 1f), Tooltip("技能之间互切的默认门槛")]
    private float skillFromSkillAt = 0.5f;

    [SerializeField, Tooltip("逐段连段切换进度（对应控制器里的退出时间）；0 = 跟随伤害结算点")]
    private float[] comboOpenAt = new float[0];

    [SerializeField, Tooltip("逐段连段混合时长（秒）；0 或越界时用 Cross Fade Duration")]
    private float[] comboFadeAt = new float[0];

    [SerializeField, Tooltip("逐段连段输入截止进度：超过这个进度再按攻击就不再接下一段；0 = 自动用 开始+0.3")]
    private float[] comboCloseAt = new float[0];

    [Header("动画器驱动连段")]
    [SerializeField, Tooltip("勾选后：连段只翻控制器里的 Bool，不再 CrossFade；切段/重开/混合都由控制器过渡完成")]
    private bool animatorDrivenCombo = true;

    [SerializeField, Tooltip("控制器里「已预输入」的 Bool；连段过渡条件 = If ComboQueued + If ComboWindow")]
    private string comboQueueParameter = "ComboQueued";

    [SerializeField, Tooltip("控制器里「连段窗口开着」的 Bool；由代码按最早/最晚连段点开关")]
    private string comboWindowParameter = "ComboWindow";

    [SerializeField, Tooltip("控制器里「过了最晚点要重开」的 Bool；重开过渡条件 = If ComboLate")]
    private string comboLateParameter = "ComboLate";

    [SerializeField, Min(0), Tooltip("控制器里已经接好过渡的连续段数（从 Attack1 起算）：只有前 N 段走动画器，其余仍用 comboOpenAt 进度")]
    private int animatorComboSegmentCount = 1;

    [SerializeField, Tooltip("逐段「最早连段点」（0~1 进度）：到这里时如果已有预输入就立刻切下一段；0/越界时回退 comboOpenAt")]
    private float[] animatorComboOpenAt = new float[0];

    [SerializeField, Tooltip("逐段「最晚连段点」（0~1 进度）：窗口内按立刻切，过了这个点按就重开这一段；0/越界时用 最早+0.3")]
    private float[] animatorComboCloseAt = new float[0];

    [Header("Dodge → Attack")]
    [SerializeField, Range(0f, 1f), Tooltip("翻滚播到多少进度后允许接攻击")]
    private float dodgeToAttackAt = 0.7f;

    [SerializeField, Min(0.01f), Tooltip("翻滚接攻击时的过渡时长")]
    private float dodgeToAttackFade = 0.25f;

    [Header("Skill Cooldown")]
    [SerializeField, Min(0f), Tooltip("技能 1 的冷却时间")]
    private float skill1Cooldown = 5f;

    [SerializeField, Min(0f), Tooltip("技能 2 的冷却时间")]
    private float skill2Cooldown = 7f;

    private float _nextSkill1At;
    private float _nextSkill2At;

    /// <summary>技能 1 剩余冷却。</summary>
    public float Skill1Remaining => Mathf.Max(0f, _nextSkill1At - Time.time);

    /// <summary>技能 2 剩余冷却。</summary>
    public float Skill2Remaining => Mathf.Max(0f, _nextSkill2At - Time.time);

    public float Skill1Cooldown => skill1Cooldown;
    public float Skill2Cooldown => skill2Cooldown;

    [Header("Auto Target")]
    [SerializeField, Tooltip("出刀时自动转向附近敌人")]
    private bool autoTarget = true;

    [SerializeField, Min(0.5f), Tooltip("搜索敌人的半径")]
    private float targetSearchRadius = 5f;

    [SerializeField, Range(10f, 360f), Tooltip("搜索敌人的最大夹角（360 = 背后也会转身）")]
    private float targetMaxAngle = 360f;

    [SerializeField, Range(0f, 1f), Tooltip("攻击前段持续微调朝向的进度上限")]
    private float softTrackUntil = 0.4f;

    [SerializeField, Min(0f), Tooltip("微调时的最大角速度（度/秒）")]
    private float softTrackSpeed = 240f;

    [SerializeField, Min(0f), Tooltip("保持当前目标的优先级：越大越不容易切目标")]
    private float keepTargetBias = 0.5f;

    private EnemyHealth _autoTarget;

    [Header("Distance Compensation")]
    [SerializeField, Tooltip("突进总开关：关掉后所有逐段突进都不生效，靠近完全交给吸附")]
    private bool enableDashCompensation;

    [SerializeField, Min(0f), Tooltip("突进到的目标距离")]
    private float dashStopDistance = 2f;

    [SerializeField, Tooltip("自动按当前段攻击距离决定停距（关闭时用 Dash Stop Distance）")]
    private bool dashStopAuto;

    private float _dashStop;

    [SerializeField, Min(1f), Tooltip("突进速度")]
    private float dashSpeed = 16f;

    public enum DashTriggerMode
    {
        Time,
        Progress,
    }

    [Serializable]
    public sealed class DashSegmentConfig
    {
        [Tooltip("这一段是否启用吸附")]
        public bool enabled = true;

        [Range(0f, 1f), Tooltip("这一段播到多少进度开始吸附")]
        public float startProgress = 0.1f;

        [Tooltip("吸附到离目标多远停下")]
        public float stopDistance = 2f;

        [Tooltip("吸附速度")]
        public float speed = 16f;

        [Tooltip("吸附最长持续时间")]
        public float maxDuration = 0.3f;
    }

    [SerializeField, Tooltip("按段配置吸附；留空或对应项为空则用下面的全局值")]
    private DashSegmentConfig[] dashSegments = new DashSegmentConfig[0];

    [SerializeField, Tooltip("吸附开始方式：按时间 or 按动画进度")]
    private DashTriggerMode dashStartMode = DashTriggerMode.Progress;

    [SerializeField, Min(0f), Tooltip("【按时间】出刀后等待多久才开始吸附（秒）")]
    private float dashStartDelay = 0.06f;

    [SerializeField, Range(0f, 1f), Tooltip("【按进度】当前段播到多少进度才开始吸附")]
    private float dashStartProgress = 0.22f;

    [SerializeField, Min(0.02f), Tooltip("突进最长持续时间，防止被地形卡住时一直冲")]
    private float dashMaxDuration = 0.3f;

    private bool _dashing;
    private bool _dashStarted;
    private float _dashUntil;
    private float _dashBeginAt;
    private float _dashSpeed;
    private float _dashMaxDuration;
    private float _dashStartProgress;
    private EnemyHealth _dashTarget;

    [Serializable]
    public sealed class SkillCancelRow
    {
        [Tooltip("技能编号：1 = Skill1，2 = Skill2")]
        public int skill = 1;

        [Tooltip("对应第 1 / 2 / 3 段攻击的取消门槛，索引 0 = 第一段")]
        public float[] attackThresholds = { 0.5f, 0.5f, 0.5f };

        [Range(0f, 1f), Tooltip("这个技能播到多少进度后，允许接攻击 1")]
        public float attackCancelAt = 0.65f;

        [Range(0f, 1f), Tooltip("这个技能播到多少进度后，允许切到另一个技能")]
        public float skillCancelAt = 0.5f;
    }

    [SerializeField, Tooltip("每个技能 × 每段攻击的取消门槛。没配置的技能用上面的默认值")]
    private SkillCancelRow[] skillCancelTable =
    {
        new SkillCancelRow { skill = 1, attackThresholds = new[] { 0.5f, 0.4f, 0.5f } },
        new SkillCancelRow { skill = 2, attackThresholds = new[] { 0.46f, 0.5f, 0.5f } },
    };

    private static readonly int Skill1Hash = Animator.StringToHash("Skill1");
    private static readonly int Skill2Hash = Animator.StringToHash("Skill2");

    private BufferedInput _input;

    [SerializeField, Tooltip("临时诊断：打印状态切换")]
    private bool debugLogs;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private static readonly int DashAttackStateHash = Animator.StringToHash("DashAttack");

    private float _comboLockedUntil;

    private float _nextSnapLog;

    private float _attackRequestedAt;

    private bool _comboQueued;

    /// <summary>动画器连段段数为 0 时只警告一次，避免每刀刷屏。</summary>
    private bool _warnedZeroComboSegments;

    /// <summary>动画器连段：已预输入，等窗口打开/过渡消费。</summary>
    private bool _animatorComboQueued;

    /// <summary>动画器连段：过了最晚点，等重开过渡消费。</summary>
    private bool _animatorComboLate;

    /// <summary>窗口内按下了，等最晚点再切 Attack1（不再立即接下一段）。</summary>
    private bool _animatorComboLatePending;

    private int _animatorComboQueuedSegment = -1;

    private float _animatorComboQueuedAt;

    private float _animatorComboQueueTimeout = 1f;

    /// <summary>上一帧该段的进度，用来识别 AttackN→AttackN 自过渡的重开。</summary>
    private float _lastAnimatorComboProgress;

    private int _comboQueueHash;

    private bool _comboQueueResolved;

    private int _comboWindowHash;

    private bool _comboWindowResolved;

    private bool _comboWindowOpen;

    private int _comboLateHash;

    private bool _comboLateResolved;

    private bool _comboLateOpen;

    private Quaternion _turnFrom;

    private Quaternion _turnTo;

    private float _turnStart;

    private float _turnDuration;

    /// <summary>吸附窗口判定用的段号（-1 = 还没判定）与是否跳过这一次吸附。</summary>
    private int _snapWindowSegment = -1;

    private bool _snapWindowSkipped;

    /// <summary>上一次做转向判定的段号，用于连段切段时重新对准。</summary>
    private int _lastTurnSegment = -1;

    private int dashComboHash;

    private float _dashComboTriggerAt;

    private float _skillComboTriggerAt;

    private int upperComboHash;

    private bool _upperComboUsed;

    private bool _wasInUpperAttack;

    private float _upperComboTriggerAt;

    private static readonly int UpperAttackStateHash = Animator.StringToHash("UpperAttack");

    private int skillComboHash;

    private bool _dashComboUsed;

    private bool _wasInDashAttack;

    private int _lastSkillIndex = -1;

    private bool _skillComboUsed;

    private int[] _attackStateHashes;

    /// <summary>当前是否处于任意一段攻击中，供特效层读取。</summary>
    public bool IsAttacking { get; private set; }

    /// <summary>调试用：当前动画器 / 动画器连段的开关与段数。</summary>
    public Animator Animator => animator;

    public bool AnimatorDrivenCombo => animatorDrivenCombo;

    public int AnimatorComboSegmentCount => animatorComboSegmentCount;

    public bool AnimatorComboQueued => _animatorComboQueued;

    public bool AnimatorComboLate => _animatorComboLate;

    public bool AnimatorComboLatePending => _animatorComboLatePending;

    /// <summary>当前攻击片段已经播到的进度（0~1），供特效层做时间窗判断。</summary>
    public float AttackProgress =>
        animator != null ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;

    /// <summary>当前是第几段攻击（0 起），不在攻击中为 -1。</summary>
    public int CurrentSegment => _currentAttack;

    /// <summary>当前动画器是否在冲刺攻击状态。</summary>
    public bool IsInDashAttack =>
        animator != null
        && animator.runtimeAnimatorController != null
        && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == DashAttackStateHash;

    /// <summary>当前动画器是否在上挑攻击状态。</summary>
    public bool IsInUpperAttack =>
        animator != null
        && animator.runtimeAnimatorController != null
        && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == UpperAttackStateHash;

    /// <summary>当前技能编号：0 = 没有，1/2 = Skill1/Skill2。</summary>
    public int CurrentSkill { get; private set; }

    /// <summary>当前状态（攻击或技能）播到的进度 0~1。</summary>
    public float CurrentStateProgress =>
        animator != null ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;

    private int _currentAttack = -1;
    private float _attackElapsed;
    private MeleeAttack _meleeAttack;

    /// <summary>切换角色后由 PlayerCharacterView 调用。</summary>
    public void SetAnimator(Animator next)
    {
        if (next == null) return;

        animator = next;

        string controllerName = next.runtimeAnimatorController != null
            ? next.runtimeAnimatorController.name
            : "空";

        if (debugLogs)
        {
            Debug.Log($"[COMBAT] 切换控制器 → {controllerName}（参数 {next.parameterCount}）", this);
        }

        // 参数是按控制器缓存的，换控制器后必须重新解析
        _comboQueueResolved = false;
        _comboQueueHash = 0;
        _comboWindowResolved = false;
        _comboWindowHash = 0;
        _comboWindowOpen = false;
        _comboLateResolved = false;
        _comboLateHash = 0;
        _comboLateOpen = false;

        // 旧控制器上的连段预输入不要带到新控制器
        _animatorComboQueued = false;
        _animatorComboLate = false;
        _animatorComboLatePending = false;
        _animatorComboQueuedSegment = -1;
        _animatorComboQueuedAt = 0f;
        _lastAnimatorComboProgress = 0f;

        ResolveDashComboTrigger();
        ResolveSkillComboTrigger();
        ResolveUpperComboTrigger();
        DetectAttackStateCount();
        RebuildAttackStateHashes();
    }

    private void OnValidate()
    {
        EnsureSnapConfigs();
    }

    /// <summary>保证每段都有吸附配置对象，避免数组里出现 null。</summary>
    private void EnsureSnapConfigs()
    {
        int size = Mathf.Max(1, maxAttackStates);

        if (attackSnap == null || attackSnap.Length < size)
        {
            var old = attackSnap;
            attackSnap = new AttackSnapConfig[size];

            for (int i = 0; i < attackSnap.Length; i++)
            {
                attackSnap[i] = old != null && i < old.Length && old[i] != null
                    ? old[i]
                    : new AttackSnapConfig();
            }
        }

        for (int i = 0; i < attackSnap.Length; i++)
        {
            if (attackSnap[i] == null) attackSnap[i] = new AttackSnapConfig();

            if (attackSnap[i].speedCurve == null || attackSnap[i].speedCurve.length == 0)
            {
                attackSnap[i].speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
            }
        }

        dashAttackSnap = EnsureSpecialSnap(dashAttackSnap);
        skill1Snap = EnsureSpecialSnap(skill1Snap);
        skill2Snap = EnsureSpecialSnap(skill2Snap);
        upperAttackSnap = EnsureSpecialSnap(upperAttackSnap);
    }

    private static AttackSnapConfig EnsureSpecialSnap(AttackSnapConfig config)
    {
        if (config == null) config = new AttackSnapConfig { enabled = false };

        if (config.speedCurve == null || config.speedCurve.length == 0)
        {
            config.speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        }

        return config;
    }

    private void Awake()
    {
        EnsureSnapConfigs();

        if (player == null) player = GetComponent<Player>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        ResolveDashComboTrigger();
        DetectAttackStateCount();

        _meleeAttack = GetComponent<MeleeAttack>();

        RebuildAttackStateHashes();
    }

    /// <summary>按真实段数重建 AttackN 状态哈希（换角色后段数会变）。</summary>
    private void RebuildAttackStateHashes()
    {
        _attackStateHashes = new int[attackStateCount];

        for (int i = 0; i < attackStateCount; i++)
        {
            _attackStateHashes[i] = Animator.StringToHash(AttackStatePrefix + (i + 1));
        }
    }

    private void Update()
    {
        if (player == null || animator == null) return;
        if (!player.IsLocallyControlled) return;

        if (_input == null) _input = GetComponent<BufferedInput>();

        // Trigger 没被动画消费时自动复位，避免残留到下一次动作里
        if (_dashComboTriggerAt > 0f && Time.time - _dashComboTriggerAt > comboTriggerTimeout)
        {
            if (dashComboHash != 0 && animator != null) animator.ResetTrigger(dashComboHash);
            _dashComboTriggerAt = 0f;
        }

        if (_skillComboTriggerAt > 0f && Time.time - _skillComboTriggerAt > comboTriggerTimeout)
        {
            if (skillComboHash != 0 && animator != null) animator.ResetTrigger(skillComboHash);
            _skillComboTriggerAt = 0f;
        }

        if (_upperComboTriggerAt > 0f && Time.time - _upperComboTriggerAt > comboTriggerTimeout)
        {
            if (upperComboHash != 0 && animator != null) animator.ResetTrigger(upperComboHash);
            _upperComboTriggerAt = 0f;
        }

        int skillIndex = FindSkillIndex();
        bool inSkill = skillIndex >= 0;
        CurrentSkill = inSkill ? skillIndex + 1 : 0;

        // 过渡期间 Animator 报的还是旧状态，不能拿来判断连段：
        // 否则会把"正在切 Attack1"误判成"没在攻击"，再点一下就从头重播。
        bool inTransition = animator.IsInTransition(0);

        int attackIndex;

        if (inTransition && _currentAttack >= 0)
        {
            attackIndex = _currentAttack;
        }
        else
        {
            attackIndex = FindAttackIndex();

            if (attackIndex < 0)
            {
                _currentAttack = -1;
            }
            else
            {
                // 同步代码索引：动画器可能被外部触发切到任意段（如 DashAttack → Attack3），
                // 不同步的话下一段会按旧索引接错。
                _currentAttack = attackIndex;
            }
        }

        // 已经切到别的段 / 离开攻击时复位连段状态，下一段必须重新按键
        UpdateAnimatorCombo(attackIndex);

        // 连段切到新的一段（>Attack1）时，按 60° 规则重新对准目标
        if (attackIndex != _lastTurnSegment)
        {
            bool chained = attackIndex > 0 && _lastTurnSegment >= 0;

            _lastTurnSegment = attackIndex;

            if (chained) AcquireTarget(true);
        }

        // 先记录按键，统一进缓冲
        if (_input != null)
        {
            // 鼠标在 UI 上 / 对话 / 聊天中时不响应攻击/技能
            if (!IsPointerBlockedByUI() && !DialogueUI.IsOpen && !GachaCinematic.IsPlaying
                && !SocialUI.IsOpen && !FriendPanel.IsOpen && !PartyPanel.IsOpen && !SocialOverlay.AnyModalOpen)
            {
                if (Input.GetKeyDown(attackKey))
                {
                    _input.Push(InputAction.Attack);
                }
                if (Input.GetKeyDown(skill1Key)) _input.Push(InputAction.Skill1);
                if (Input.GetKeyDown(skill2Key)) _input.Push(InputAction.Skill2);
                if (Input.GetKeyDown(upperAttackKey)) TryUpperAttack();
            }
            else
            {
                // 正在点 UI：把已经缓冲的攻击意图丢掉
                _input.Clear();
            }
        }

        // 技能期间基本独占，但后段允许接攻击 1
        if (inSkill)
        {
            IsAttacking = false;
            player.MovementLocked = true;
            player.UseRootMotion = true;
            player.ActionsBlocked = true;

            // 新技能起手：清掉上次残留的 Trigger，避免一进技能就被旧触发切走
            if (skillIndex != _lastSkillIndex)
            {
                _lastSkillIndex = skillIndex;
                _skillComboUsed = false;

                if (skillComboHash != 0) animator.ResetTrigger(skillComboHash);
            }

            // 动画器驱动：按下攻击只负责发 Trigger，何时切换由控制器里的退出时间决定
            if (_input != null && _input.Pending == InputAction.Attack)
            {
                _input.TryConsume(InputAction.Attack, out _);

                if (!_skillComboUsed && skillComboHash != 0)
                {
                    _skillComboUsed = true;
                    animator.SetTrigger(skillComboHash);
                    _skillComboTriggerAt = Time.time;
                    Debug.Log($"[COMBAT] 技能 → Attack1 已发 Trigger（进度 {CurrentStateProgress:0.00}）", this);
                }
            }

            // 技能之间互切：1 ↔ 2，过门槛才生效，同技能不重复触发
            if (_input != null && CurrentStateProgress >= GetSkillFromSkillThreshold(skillIndex + 1))
            {
                int target = 0;

                if (_input.Pending == InputAction.Skill1) target = 1;
                else if (_input.Pending == InputAction.Skill2) target = 2;

                if (target != 0 && target != skillIndex + 1)
                {
                    _input.TryConsume(_input.Pending, out _);
                    PlaySkill(target);
                }
            }

            ApplyAttackMotion(-1);
            // 技能不做中途软追踪：只在起手转向一次，避免位移中被"拐弯"
            return;
        }

        // 离开技能：清掉"本技能已发过连段"的标记，否则再放同一个技能不响应
        if (!inSkill)
        {
            _lastSkillIndex = -1;
            _skillComboUsed = false;
        }

        player.ActionsBlocked = false;

        bool inDashAttack = animator != null
                            && animator.runtimeAnimatorController != null
                            && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == DashAttackStateHash;

        // 冲刺攻击独立：进入时清一次输入缓冲，播完默认必须重新按键
        if (inDashAttack && dashAttackIsStandalone)
        {
            if (!_wasInDashAttack)
            {
                _currentAttack = -1;
                _comboLockedUntil = Time.time + 0.12f;
                _dashComboUsed = false;

                if (dashComboHash != 0) animator.ResetTrigger(dashComboHash);
                if (_input != null) _input.Clear();
            }
            else
            {
                // Animator 参数在模型刚激活时可能还没准备好，这里延迟解析
                if (dashComboHash == 0 && animator.parameterCount > 0) ResolveDashComboTrigger();

                // 动画器驱动：按下攻击只发 Trigger，切换时机由控制器里的退出时间决定
                if (_input != null && _input.Pending == InputAction.Attack)
                {
                    _input.TryConsume(InputAction.Attack, out _);

                    if (!_dashComboUsed && dashComboHash != 0)
                    {
                        _dashComboUsed = true;
                        _currentAttack = 0;
                        _comboLockedUntil = 0f;

                        animator.SetTrigger(dashComboHash);
                        _dashComboTriggerAt = Time.time;

                        Debug.Log($"[COMBAT] 冲刺攻击 → Attack1 已发 Trigger（进度 {CurrentStateProgress:0.00}）", this);
                    }
                }
            }
        }
        else
        {
            TryUseBufferedSkill(attackIndex);
            TryUseBufferedAttack(attackIndex);
        }

        _wasInDashAttack = inDashAttack;

        // 上挑：按攻击 → 发 UpperCombo，切换时机交给控制器
        bool inUpperAttack = animator.runtimeAnimatorController != null
                             && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == UpperAttackStateHash;

        if (inUpperAttack)
        {
            if (!_wasInUpperAttack)
            {
                _upperComboUsed = false;
                if (upperComboHash != 0) animator.ResetTrigger(upperComboHash);
            }
            else if (!_upperComboUsed
                     && upperComboHash != 0
                     && _input != null
                     && _input.Pending == InputAction.Attack)
            {
                _input.TryConsume(InputAction.Attack, out _);

                _upperComboUsed = true;
                _currentAttack = 0;
                _comboLockedUntil = 0f;

                animator.SetTrigger(upperComboHash);
                _upperComboTriggerAt = Time.time;

                Debug.Log($"[COMBAT] 上挑 → Attack1 已发 Trigger（进度 {CurrentStateProgress:0.00}）", this);
            }
        }

        _wasInUpperAttack = inUpperAttack;

        bool attacking = attackIndex >= 0 || inDashAttack || inUpperAttack;
        IsAttacking = attacking;

        // 出刀转向只在攻击中生效：攻击结束就停，避免收招时"顺转"朝向敌人
        if (attacking)
        {
            UpdateAttackTurn();
        }
        else
        {
            _turnDuration = 0f;
        }

        // 攻击期间锁移动（不做提前解锁，避免脚滑）
        player.MovementLocked = attacking;
        player.UseRootMotion = attacking; // 攻击期间交给根运动，其余时间由代码位移

        ApplyAttackMotion(attackIndex);

        if (attacking || inSkill) UpdateTargetTracking();
        if (attacking) UpdateDash();
    }

    /// <summary>光标停在 UI 上（或面板打开）时为真，此时忽略攻击/技能输入。</summary>
    private static bool IsPointerBlockedByUI()
    {
        if (UIManager.Instance != null && UIManager.Instance.HasFullscreenOpen) return true;

        // 光标锁定时不可能是点在 UI 上
        if (Cursor.lockState == CursorLockMode.Locked) return false;

        var eventSystem = UnityEngine.EventSystems.EventSystem.current;
        return eventSystem != null && eventSystem.IsPointerOverGameObject();
    }

    /// <summary>缓冲里的技能能不能放：地面 / 不在闪避 / 攻击中需过取消门槛。</summary>
    private void TryUseBufferedSkill(int attackIndex)
    {
        if (_input == null) return;

        int skill;
        if (_input.Pending == InputAction.Skill1) skill = 1;
        else if (_input.Pending == InputAction.Skill2) skill = 2;
        else return;

        if (!allowAirSkill && !player.IsGrounded) return;
        if (player.IsDodging) return;
        if (IsSkillOnCooldown(skill)) return;

        if (attackIndex >= 0)
        {
            float required = GetSkillCancelThreshold(skill, attackIndex);
            if (CurrentStateProgress < required) return;
        }

        _input.TryConsume(_input.Pending, out _);
        PlaySkill(skill);
    }

    /// <summary>缓冲里的攻击能不能放：起手需要地面，连招只需要过门槛。</summary>
    private void TryUseBufferedAttack(int attackIndex)
    {
        if (_input == null || _input.Pending != InputAction.Attack) return;

        // 过渡中只拦"起手"：连段的输入必须在过渡中也能记下来，
        // 否则第 4 段这种截止只有 0.09 的段会永远接不上（整段都在混合里）。
        if (attackIndex < 0 && animator != null && animator.IsInTransition(0))
        {
            _input.Clear();
            return;
        }

        // 冲刺攻击刚结束的一小段时间内不接连段，必须重新按键
        if (Time.time < _comboLockedUntil)
        {
            _input.Clear();
            return;
        }

        if (attackIndex < 0)
        {
            if (!allowAirAttack && !player.IsGrounded) return;

            // 闪避取消：要等翻滚播到指定进度，过渡也更长，避免动作被生硬截断
            float fade = crossFadeDuration;

            if (player.IsDodging)
            {
                if (player.DodgeProgress < dodgeToAttackAt)
                {
                    // 翻滚中按早了：直接丢弃，否则会在翻滚结束那一刻补出一刀
                    _input.Clear();
                    return;
                }

                fade = dodgeToAttackFade;
            }

            _input.TryConsume(InputAction.Attack, out _);

            // 高速冲刺中起手 → 冲刺攻击（控制器里没有该状态时退回普通攻击）
            if (animator != null && animator.runtimeAnimatorController != null
                && animator.GetFloat(SpeedHash) > dashAttackSpeedThreshold
                && animator.HasState(0, DashAttackStateHash))
            {
                GameAudio.PlayExertion();
                animator.CrossFadeInFixedTime(dashAttackState, fade, 0);
                return;
            }

            PlayAttack(0, fade);
            return;
        }

        // 动画器驱动：只记预输入 + 翻 Bool，切段交给控制器过渡
        // 最后一段也要走这里：过最晚点回 Attack1
        if (TryQueueAnimatorCombo(attackIndex)) return;

        if (attackIndex >= attackStateCount - 1) return;

        float closeAt = GetComboCloseAt(attackIndex);
        float progress = CurrentStateProgress;

        // 没有排队的输入：按下时进度在截止点之前就排队，之后到达切换时间再切
        if (!_comboQueued)
        {
            if (progress > closeAt)
            {
                // 已经过了截止点，这次输入作废
                _input.Clear();
                return;
            }

            _comboQueued = true;
        }

        if (progress < GetComboRequired(attackIndex)) return;   // 还没到切换时间，继续等

        _comboQueued = false;
        _input.TryConsume(InputAction.Attack, out _);
        PlayAttack(attackIndex + 1);
    }

    /// <summary>
    /// 动画器驱动连段：按下攻击只翻 Bool，切不切、什么时候切由控制器过渡完成：
    ///   窗口内（最早~最晚）：ComboQueued + ComboWindow → AttackN→AttackN+1
    ///   过了最晚点：ComboLate → AttackN→AttackN（重开）
    /// 两条过渡都不带 Exit Time（Unity 的 Exit Time 只在那一帧判断，过了再满足条件不会触发）。
    /// </summary>
    private bool TryQueueAnimatorCombo(int attackIndex)
    {
        if (!animatorDrivenCombo) return false;
        if (attackIndex < 0) return false;

        bool isTail = attackIndex >= attackStateCount - 1;

        // 最后一段只接过最晚点回 Attack1；要求前面的连段段都接好
        bool wired = attackIndex < animatorComboSegmentCount
                     || (isTail && animatorComboSegmentCount >= attackStateCount - 1);

        if (!wired)
        {
            if (animatorComboSegmentCount <= 0 && !_warnedZeroComboSegments)
            {
                _warnedZeroComboSegments = true;

                Debug.LogWarning("[COMBAT] 动画器连段已开，但 Animator Combo Segment Count = 0："
                                 + "攻击仍走代码进度切段，ComboQueued 永远不会置真。"
                                 + "把它改成 1（或跑 Tools/战斗/动画器连段 重新同步）", this);
            }

            return false;
        }

        if (!ResolveComboQueueParameter() || !ResolveComboWindowParameter() || !ResolveComboLateParameter()) return false;

        float progress = GetAttackStateProgress(attackIndex);
        float openAt = GetAnimatorComboOpenAt(attackIndex);
        float closeAt = GetAnimatorComboCloseAt(attackIndex);

        // 过了最晚点：立刻回 Attack1（最后一段也走这里）
        if (progress >= closeAt)
        {
            _input.TryConsume(InputAction.Attack, out _);
            BeginLateSwitch(attackIndex, progress, closeAt);
            return true;
        }

        // 最早点之前：预输入，到最早点切下一段
        if (!isTail && progress < openAt)
        {
            _input.TryConsume(InputAction.Attack, out _);

            if (_animatorComboQueued) return true;

            _animatorComboQueued = true;
            _animatorComboQueuedSegment = attackIndex;
            _animatorComboQueuedAt = Time.time;
            _animatorComboQueueTimeout = ComputeComboQueueTimeout(attackIndex, progress);

            SetComboQueued(true);
            CombatState.NotifyAction();

            if (debugLogs)
            {
                Debug.Log($"[COMBAT] Attack{attackIndex + 1} 预输入（{progress:0.00}），到 {openAt:0.00} 切下一段", this);
            }

            return true;
        }

        // 最早 ~ 最晚之间（最后一段则是窗口内）：不接下一段，记下来到最晚点回 Attack1
        _input.TryConsume(InputAction.Attack, out _);

        if (!_animatorComboLate && !_animatorComboLatePending)
        {
            _animatorComboLatePending = true;
            _animatorComboQueuedSegment = attackIndex;
            _animatorComboQueuedAt = Time.time;
            _animatorComboQueueTimeout = ComputeComboQueueTimeout(attackIndex, progress);

            if (debugLogs)
            {
                Debug.Log($"[COMBAT] Attack{attackIndex + 1} 在窗口内按下（{progress:0.00}），到最晚点 {closeAt:0.00} 回 Attack1", this);
            }
        }

        return true;
    }

    /// <summary>立刻发过最晚点信号（进度已经过了最晚点）。</summary>
    private void BeginLateSwitch(int attackIndex, float progress, float closeAt)
    {
        if (_animatorComboLate) return;

        _animatorComboLate = true;
        _animatorComboLatePending = false;
        _animatorComboQueuedSegment = attackIndex;
        _animatorComboQueuedAt = Time.time;
        _animatorComboQueueTimeout = ComputeComboQueueTimeout(attackIndex, progress);

        SetComboLate(true);
        CombatState.NotifyAction();

        if (debugLogs)
        {
            Debug.Log($"[COMBAT] Attack{attackIndex + 1} 过了最晚点（{progress:0.00} >= {closeAt:0.00}），回 Attack1", this);
        }
    }

    /// <summary>
    /// 每帧维护：
    ///   1. 按当前段进度开关 ComboWindow（最早 ~ 最晚之间为真）
    ///   2. 切段 / 离开攻击 → 清预输入和重开信号
    ///   3. 自过渡重开（进度跳回开头）→ 清重开信号；窗口关了还没被消费 → 清预输入并警告
    /// </summary>
    private void UpdateAnimatorCombo(int attackIndex)
    {
        bool isTail = attackIndex >= 0 && attackIndex >= attackStateCount - 1
                      && animatorComboSegmentCount >= attackStateCount - 1;

        bool inWiredSegment = animatorDrivenCombo
                              && attackIndex >= 0
                              && (attackIndex < animatorComboSegmentCount || isTail);

        bool windowOpen = false;

        if (inWiredSegment && ResolveComboWindowParameter())
        {
            float p = GetAttackStateProgress(attackIndex);

            windowOpen = p >= GetAnimatorComboOpenAt(attackIndex)
                         && p < GetAnimatorComboCloseAt(attackIndex);
        }

        SetComboWindow(windowOpen);

        // 窗口内按下了：等最晚点再回 Attack1
        if (_animatorComboLatePending)
        {
            if (attackIndex != _animatorComboQueuedSegment)
            {
                ClearAnimatorComboSignals();
                _lastAnimatorComboProgress = attackIndex >= 0 ? GetAttackStateProgress(attackIndex) : 0f;
                return;
            }

            float pendingProgress = GetAttackStateProgress(attackIndex);

            if (pendingProgress >= GetAnimatorComboCloseAt(attackIndex))
            {
                _animatorComboLatePending = false;
                _animatorComboLate = true;
                _animatorComboQueuedAt = Time.time;
                _animatorComboQueueTimeout = ComputeComboQueueTimeout(attackIndex, pendingProgress);

                SetComboLate(true);

                if (debugLogs)
                {
                    Debug.Log($"[COMBAT] Attack{attackIndex + 1} 到最晚点，回 Attack1", this);
                }
            }
            else if (Time.time - _animatorComboQueuedAt > _animatorComboQueueTimeout)
            {
                ClearAnimatorComboSignals();
            }

            _lastAnimatorComboProgress = pendingProgress;
            return;
        }

        if (!_animatorComboQueued && !_animatorComboLate)
        {
            _lastAnimatorComboProgress = attackIndex >= 0 ? GetAttackStateProgress(attackIndex) : 0f;
            return;
        }

        if (attackIndex != _animatorComboQueuedSegment)
        {
            ClearAnimatorComboSignals();
            _lastAnimatorComboProgress = attackIndex >= 0 ? GetAttackStateProgress(attackIndex) : 0f;
            return;
        }

        float progress = GetAttackStateProgress(attackIndex);

        // 自过渡重开：进度从后段跳回开头
        bool restarted = progress + 0.2f < _lastAnimatorComboProgress;
        bool timeout = Time.time - _animatorComboQueuedAt > _animatorComboQueueTimeout;

        if (_animatorComboLate)
        {
            if (restarted || timeout) ClearAnimatorComboSignals();
        }
        else if (_animatorComboQueued)
        {
            if (restarted)
            {
                ClearAnimatorComboSignals();
            }
            else if (!windowOpen && progress >= GetAnimatorComboCloseAt(attackIndex))
            {
                if (debugLogs)
                {
                    Debug.LogWarning($"[COMBAT] Attack{attackIndex + 1} 连段窗口已过，预输入没被过渡消费，已清除。"
                                     + $"检查 Attack{attackIndex + 1}→Attack{attackIndex + 2} 的条件是否为 If {comboQueueParameter} + If {comboWindowParameter}", this);
                }

                ClearAnimatorComboSignals();
            }
            else if (timeout)
            {
                ClearAnimatorComboSignals();
            }
        }

        _lastAnimatorComboProgress = progress;
    }

    private void SetComboQueued(bool value)
    {
        if (_comboQueueHash != 0 && animator != null) animator.SetBool(_comboQueueHash, value);
    }

    private void SetComboLate(bool value)
    {
        if (_comboLateOpen == value) return;

        _comboLateOpen = value;

        if (_comboLateHash != 0 && animator != null) animator.SetBool(_comboLateHash, value);
    }

    private void SetComboWindow(bool value)
    {
        if (_comboWindowOpen == value) return;

        _comboWindowOpen = value;

        if (_comboWindowHash != 0 && animator != null) animator.SetBool(_comboWindowHash, value);
    }

    /// <summary>清掉动画器连段的预输入/重开信号与对应 Bool。</summary>
    private void ClearAnimatorComboSignals()
    {
        SetComboQueued(false);
        SetComboLate(false);

        _animatorComboQueued = false;
        _animatorComboLate = false;
        _animatorComboLatePending = false;
        _animatorComboQueuedSegment = -1;
        _animatorComboQueuedAt = 0f;
    }

    /// <summary>预输入最多等多久：这一段剩余时长 + 余量，至少 comboTriggerTimeout。</summary>
    private float ComputeComboQueueTimeout(int attackIndex, float progress)
    {
        float remain = 1f;

        if (TryGetAttackStateInfo(attackIndex, out var info) && info.length > 0.01f)
        {
            float speed = info.speed > 0.01f ? info.speed : 1f;
            remain = (1f - progress) * info.length / speed;
        }

        return Mathf.Max(comboTriggerTimeout, remain + 0.5f);
    }

    /// <summary>没配窗口时的逐段默认值（最后一项给 Attack7 的过最晚点）。</summary>
    private static readonly float[] FallbackComboOpenAt = { 0.49f, 0.45f, 0.52f, 0.13f, 0.25f, 0.70f, 0.70f };

    private static readonly float[] FallbackComboCloseAt = { 0.65f, 0.72f, 0.78f, 0.40f, 0.52f, 0.95f, 0.95f };

    /// <summary>逐段最早连段点：0/越界时回退 comboOpenAt。</summary>
    private float GetAnimatorComboOpenAt(int attackIndex)
    {
        if (animatorComboOpenAt != null
            && attackIndex >= 0
            && attackIndex < animatorComboOpenAt.Length
            && animatorComboOpenAt[attackIndex] > 0f)
        {
            return Mathf.Clamp01(animatorComboOpenAt[attackIndex]);
        }

        if (comboOpenAt != null
            && attackIndex >= 0
            && attackIndex < comboOpenAt.Length
            && comboOpenAt[attackIndex] > 0f)
        {
            return Mathf.Clamp01(comboOpenAt[attackIndex]);
        }

        if (attackIndex >= 0 && attackIndex < FallbackComboOpenAt.Length) return FallbackComboOpenAt[attackIndex];

        return 0.49f;
    }

    /// <summary>逐段最晚连段点：0/越界或小于最早点时，用 最早+0.16。</summary>
    private float GetAnimatorComboCloseAt(int attackIndex)
    {
        float openAt = GetAnimatorComboOpenAt(attackIndex);

        if (animatorComboCloseAt != null
            && attackIndex >= 0
            && attackIndex < animatorComboCloseAt.Length
            && animatorComboCloseAt[attackIndex] > openAt)
        {
            return Mathf.Clamp01(animatorComboCloseAt[attackIndex]);
        }

        if (comboCloseAt != null
            && attackIndex >= 0
            && attackIndex < comboCloseAt.Length
            && comboCloseAt[attackIndex] > openAt)
        {
            return Mathf.Clamp01(comboCloseAt[attackIndex]);
        }

        if (attackIndex >= 0
            && attackIndex < FallbackComboCloseAt.Length
            && FallbackComboCloseAt[attackIndex] > openAt)
        {
            return Mathf.Clamp01(FallbackComboCloseAt[attackIndex]);
        }

        return Mathf.Clamp01(openAt + 0.16f);
    }

    /// <summary>取指定段动画的真实进度（过渡中也认得出来，不会读到别的状态）。</summary>
    private float GetAttackStateProgress(int attackIndex)
    {
        if (!TryGetAttackStateInfo(attackIndex, out var info)) return CurrentStateProgress;

        return Mathf.Repeat(info.normalizedTime, 1f);
    }

    /// <summary>按段号找当前/目标状态信息；过渡期间先后查 current 与 next。</summary>
    private bool TryGetAttackStateInfo(int attackIndex, out AnimatorStateInfo info)
    {
        info = default;

        if (animator == null || attackIndex < 0 || attackIndex >= attackStateCount) return false;

        int hash = attackIndex < _attackStateHashes.Length
            ? _attackStateHashes[attackIndex]
            : Animator.StringToHash(AttackStatePrefix + (attackIndex + 1));

        var current = animator.GetCurrentAnimatorStateInfo(0);

        if (current.shortNameHash == hash)
        {
            info = current;
            return true;
        }

        var next = animator.GetNextAnimatorStateInfo(0);

        if (next.shortNameHash == hash)
        {
            info = next;
            return true;
        }

        return false;
    }

    /// <summary>解析「预输入」Bool 参数；没有就回退进度判断（千晓属于这种情况）。</summary>
    private bool ResolveComboQueueParameter()
    {
        if (_comboQueueResolved) return _comboQueueHash != 0;

        _comboQueueResolved = true;
        _comboQueueHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return false;
        if (string.IsNullOrEmpty(comboQueueParameter)) return false;

        int hash = Animator.StringToHash(comboQueueParameter);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Bool) break;

            _comboQueueHash = hash;
            break;
        }

        if (_comboQueueHash == 0 && debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Bool「{comboQueueParameter}」，"
                      + "动画器驱动连段不生效，继续用 comboOpenAt 进度判断", this);
        }

        return _comboQueueHash != 0;
    }

    /// <summary>解析「连段窗口」Bool 参数；没有就回退进度判断。</summary>
    private bool ResolveComboWindowParameter()
    {
        if (_comboWindowResolved) return _comboWindowHash != 0;

        _comboWindowResolved = true;
        _comboWindowHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return false;
        if (string.IsNullOrEmpty(comboWindowParameter)) return false;

        int hash = Animator.StringToHash(comboWindowParameter);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Bool) break;

            _comboWindowHash = hash;
            break;
        }

        if (_comboWindowHash == 0 && debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Bool「{comboWindowParameter}」，"
                      + "动画器驱动连段不生效，继续用 comboOpenAt 进度判断", this);
        }

        return _comboWindowHash != 0;
    }

    /// <summary>解析「最晚点后重开」Bool 参数；没有就回退进度判断。</summary>
    private bool ResolveComboLateParameter()
    {
        if (_comboLateResolved) return _comboLateHash != 0;

        _comboLateResolved = true;
        _comboLateHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return false;
        if (string.IsNullOrEmpty(comboLateParameter)) return false;

        int hash = Animator.StringToHash(comboLateParameter);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Bool) break;

            _comboLateHash = hash;
            break;
        }

        if (_comboLateHash == 0 && debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Bool「{comboLateParameter}」，"
                      + "过最晚点回 Attack1 不生效（连段本身仍可用）", this);
        }

        return _comboLateHash != 0;
    }

    /// <summary>取某一段的连段切换时间（进度占比）。</summary>
    private float GetComboRequired(int attackIndex)
    {
        float required = minComboProgress;

        if (comboOpenAt != null && attackIndex >= 0 && attackIndex < comboOpenAt.Length && comboOpenAt[attackIndex] > 0f)
        {
            return Mathf.Max(required, comboOpenAt[attackIndex]);
        }

        if (_meleeAttack != null) required = Mathf.Max(required, _meleeAttack.HitProgress);

        return required;
    }

    /// <summary>取某一段的连段输入截止进度（0 或越界时用 开始+0.3）。</summary>
    private float GetComboCloseAt(int attackIndex)
    {
        if (comboCloseAt != null && attackIndex >= 0 && attackIndex < comboCloseAt.Length && comboCloseAt[attackIndex] > 0f)
        {
            return comboCloseAt[attackIndex];
        }

        float openAt = minComboProgress;

        if (comboOpenAt != null && attackIndex >= 0 && attackIndex < comboOpenAt.Length && comboOpenAt[attackIndex] > 0f)
        {
            openAt = comboOpenAt[attackIndex];
        }
        else if (_meleeAttack != null)
        {
            openAt = Mathf.Max(openAt, _meleeAttack.HitProgress);
        }

        // 默认截止就是切换时间本身：过了这个点再按不算连段
        return Mathf.Clamp01(openAt);
    }

    /// <summary>鼠标右键：上挑。</summary>
    private void TryUpperAttack()
    {
        if (animator == null) return;
        if (animator.runtimeAnimatorController == null) return;
        if (!player.IsGrounded) return;
        if (player.IsDodging) return;

        // 控制器没有上挑状态（如千晓）：退回普通攻击，别让右键变成没反应
        if (!animator.HasState(0, UpperAttackStateHash))
        {
            PlayAttack(0);
            return;
        }

        animator.CrossFadeInFixedTime(upperAttackState, crossFadeDuration, 0);
        GameAudio.PlayExertion();
    }

    /// <summary>查表：技能 × 攻击段的取消门槛，查不到就用默认值。</summary>
    private float GetSkillCancelThreshold(int skill, int attackIndex)
    {
        if (skillCancelTable != null)
        {
            foreach (var row in skillCancelTable)
            {
                if (row == null || row.skill != skill) continue;
                if (row.attackThresholds == null) break;
                if (attackIndex < 0 || attackIndex >= row.attackThresholds.Length) break;

                return row.attackThresholds[attackIndex];
            }
        }

        return skillCancelProgress;
    }

    /// <summary>查表：这个技能播到多少进度后允许接攻击 1。</summary>
    private float GetAttackFromSkillThreshold(int skill)
    {
        if (skillCancelTable != null)
        {
            foreach (var row in skillCancelTable)
            {
                if (row == null || row.skill != skill) continue;
                return Mathf.Clamp01(row.attackCancelAt);
            }
        }

        return attackFromSkillAt;
    }

    /// <summary>查表：这个技能播到多少进度后允许切到另一个技能。</summary>
    private float GetSkillFromSkillThreshold(int skill)
    {
        if (skillCancelTable != null)
        {
            foreach (var row in skillCancelTable)
            {
                if (row == null || row.skill != skill) continue;
                return Mathf.Clamp01(row.skillCancelAt);
            }
        }

        return skillFromSkillAt;
    }

    private void PlaySkill(int index)
    {
        CombatState.NotifyAction();

        animator.CrossFadeInFixedTime("Skill" + index, crossFadeDuration, 0);

        if (index == 1) GameAudio.PlaySkill1();
        else GameAudio.PlayExertion();

        var swing = GetComponentInChildren<AttackSwingAudio>();
        if (swing != null) swing.PlaySkillSwing(index);

        // 技能同样锁定目标并转向
        AcquireTarget();
        _dashing = false;

        // 起手即进入冷却
        if (index == 1) _nextSkill1At = Time.time + skill1Cooldown;
        else if (index == 2) _nextSkill2At = Time.time + skill2Cooldown;

        if (debugLogs) Debug.Log($"[COMBAT] play Skill{index}");
    }

    private bool IsSkillOnCooldown(int skill)
    {
        return skill == 1 ? Skill1Remaining > 0f : Skill2Remaining > 0f;
    }

    private int FindSkillIndex()
    {
        // 没有控制器（换角色后模型/动画器丢了）时不能读状态，否则每帧报错
        if (animator == null || animator.runtimeAnimatorController == null) return -1;

        int current = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        if (current == Skill1Hash) return 0;
        if (current == Skill2Hash) return 1;
        return -1;
    }

    /// <summary>
    /// 当前段播过一小截才允许接下一段。
    /// 注意：连招是 CrossFade 直接切状态，Animator 里的 Exit Time 完全不参与，
    /// 所以这里的门槛才是真正生效的那个。默认会等 MeleeAttack 的伤害结算之后再放开。
    /// </summary>
    private bool CanChain(int attackIndex)
    {
        var info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.normalizedTime >= 1f) return true;

        float required = minComboProgress;

        bool hasCustom = comboOpenAt != null &&
                         attackIndex >= 0 && attackIndex < comboOpenAt.Length &&
                         comboOpenAt[attackIndex] > 0f;

        if (hasCustom)
        {
            required = Mathf.Max(required, comboOpenAt[attackIndex]);
        }
        else if (_meleeAttack != null)
        {
            // 没配就用伤害结算时机：保证"伤害先出来，才允许接下一段"
            required = Mathf.Max(required, _meleeAttack.HitProgress);
        }

        return info.normalizedTime >= required;
    }

    private void PlayAttack(int index)
    {
        PlayAttack(index, GetComboFade(index));
    }

    /// <summary>取某一段的连段混合时长（越界或为 0 时回退全局值）。</summary>
    private float GetComboFade(int index)
    {
        if (comboFadeAt != null && index >= 0 && index < comboFadeAt.Length && comboFadeAt[index] > 0f)
        {
            return comboFadeAt[index];
        }

        return crossFadeDuration;
    }

    private void PlayAttack(int index, float fade)
    {
        CombatState.NotifyAction();

        // 新的起手不能带着上一段没被消费的连段预输入
        ClearAnimatorComboSignals();

        animator.CrossFadeInFixedTime(AttackStatePrefix + (index + 1), fade, 0);

        _attackElapsed = 0f;
        _currentAttack = index;
        _comboQueued = false;

        AcquireTarget(true);
        StartDashIfNeeded(index);

        if (debugLogs) Debug.Log($"[COMBAT] play Attack{index + 1} (fade {fade:0.00})");
    }

    /// <summary>每段攻击起手时，如果离目标超过停距，就吸附突进过去。</summary>
    private void StartDashIfNeeded(int attackIndex)
    {
        _dashing = false;

        if (_autoTarget == null) return;

        // 优先用该段的独立配置，没有就回退到全局值
        var segment = ResolveDashConfig(attackIndex);

        // 总开关优先：关掉后逐段配置也不生效，靠近只由吸附负责
        bool enabled = enableDashCompensation && (segment == null || segment.enabled);
        if (!enabled) return;

        _dashSpeed = segment != null ? segment.speed : dashSpeed;
        _dashMaxDuration = segment != null ? segment.maxDuration : dashMaxDuration;
        _dashStartProgress = segment != null ? segment.startProgress : dashStartProgress;

        _dashStop = segment != null
            ? segment.stopDistance
            : dashStopAuto && _meleeAttack != null
                ? Mathf.Max(0.8f, _meleeAttack.GetReach(attackIndex) - 0.4f)
                : dashStopDistance;

        Vector3 to = _autoTarget.transform.position - transform.position;
        to.y = 0f;
        if (to.magnitude <= _dashStop) return;

        _dashing = true;
        _dashStarted = false;
        _dashTarget = _autoTarget;
        _dashBeginAt = Time.time + dashStartDelay;
        _dashUntil = _dashBeginAt + _dashMaxDuration;

        if (debugLogs)
        {
            string when = dashStartMode == DashTriggerMode.Time
                ? $"延迟 {dashStartDelay:0.00}s"
                : $"进度 {_dashStartProgress:0.00}";

            string source = segment != null ? "段配置" : "全局";
            Debug.Log($"[COMBAT] 第 {attackIndex + 1} 段突进 {to.magnitude:0.00} → {_dashStop:0.00}" +
                      $"（{source}，{when} 后开始，速度 {_dashSpeed:0.0}）");
        }
    }

    private DashSegmentConfig ResolveDashConfig(int attackIndex)
    {
        if (dashSegments == null) return null;
        if (attackIndex < 0 || attackIndex >= dashSegments.Length) return null;

        return dashSegments[attackIndex];
    }

    /// <summary>用代码推移角色靠近目标，视觉上像冲刺进攻击距离。</summary>
    private void UpdateDash()
    {
        if (!_dashing) return;

        // 还没到起冲时机：按时间或按动画进度等待
        if (!_dashStarted)
        {
            bool ready = dashStartMode == DashTriggerMode.Time
                ? Time.time >= _dashBeginAt
                : CurrentStateProgress >= _dashStartProgress;

            if (!ready) return;

            _dashStarted = true;
            _dashUntil = Time.time + _dashMaxDuration;
        }

        if (Time.time > _dashUntil || _dashTarget == null || _dashTarget.IsDead)
        {
            _dashing = false;
            return;
        }

        Vector3 to = _dashTarget.transform.position - transform.position;
        to.y = 0f;

        float distance = to.magnitude;
        if (distance <= _dashStop || distance < 0.001f)
        {
            _dashing = false;
            return;
        }

        float step = Mathf.Min(_dashSpeed * Time.deltaTime, distance - _dashStop);
        if (step <= 0f)
        {
            _dashing = false;
            return;
        }

        player.MoveExternal(to.normalized * step);
    }

    /// <summary>出刀瞬间选目标并开始平滑转向。</summary>
    private void AcquireTarget(bool allowFastTurn = false)
    {
        if (!autoTarget)
        {
            _autoTarget = null;
            return;
        }

        _autoTarget = AttackTargeting.PickTarget(
            transform.position, transform.forward,
            targetSearchRadius, targetMaxAngle, _autoTarget, keepTargetBias);

        if (_autoTarget != null)
        {
            Vector3 flat = _autoTarget.transform.position - transform.position;
            flat.y = 0f;

            float angle = flat.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(transform.forward, flat);

            // 目标在身后/侧后方（> 60°）：起手直接顺转到目标方向，之后仍走平滑追踪
            if (allowFastTurn && angle > attackTurnSnapAngle)
            {
                AttackTargeting.FaceInstant(transform, _autoTarget.transform);
                _turnDuration = 0f;
            }
            else
            {
                // 出刀瞬间开始平滑转身：限角 + attackTurnDuration 内插值，不再瞬转
                BeginAttackTurn(_autoTarget.transform);
            }

            if (debugLogs) Debug.Log($"[COMBAT] 锁定目标 {_autoTarget.name}（夹角 {angle:0}°）");
        }
    }

    /// <summary>朝目标转向，但最多修正 attackTurnMaxAngle 度，并在 attackTurnDuration 内插值。</summary>
    private void BeginAttackTurn(Transform target)
    {
        Vector3 flat = target.position - transform.position;
        flat.y = 0f;

        if (flat.sqrMagnitude < 0.0001f) return;

        Quaternion desired = Quaternion.LookRotation(flat.normalized, Vector3.up);

        float delta = Quaternion.Angle(transform.rotation, desired);
        float clamped = Mathf.Min(delta, attackTurnMaxAngle);

        _turnFrom = transform.rotation;
        _turnTo = Quaternion.RotateTowards(transform.rotation, desired, clamped);
        _turnStart = Time.time;
        _turnDuration = Mathf.Max(0.01f, attackTurnDuration);
    }

    /// <summary>每帧把出刀转向插值应用到角色。</summary>
    private void UpdateAttackTurn()
    {
        if (_turnDuration <= 0f) return;

        float t = (Time.time - _turnStart) / _turnDuration;

        if (t >= 1f)
        {
            transform.rotation = _turnTo;
            _turnDuration = 0f;
            return;
        }

        float k = Mathf.SmoothStep(0f, 1f, t);
        transform.rotation = Quaternion.Slerp(_turnFrom, _turnTo, k);
    }
    /// <summary>当前动作对应的吸附配置；key 用来区分特殊动作，避免窗口状态串段。</summary>
    private AttackSnapConfig ResolveCurrentSnap(out int key)
    {
        if (IsInDashAttack)
        {
            key = 100;
            return dashAttackSnap;
        }

        if (IsInUpperAttack)
        {
            key = 101;
            return upperAttackSnap;
        }

        if (CurrentSkill == 1)
        {
            key = 201;
            return skill1Snap;
        }

        if (CurrentSkill == 2)
        {
            key = 202;
            return skill2Snap;
        }

        key = _currentAttack;
        return GetSnapConfig(_currentAttack);
    }

    /// <summary>攻击前段朝目标微调，超过门槛就锁死朝向。</summary>
    private void UpdateTargetTracking()
    {
        var snap = ResolveCurrentSnap(out int snapKey);

        if (debugLogs && Time.time >= _nextSnapLog)
        {
            _nextSnapLog = Time.time + 0.25f;

            Debug.Log($"[SNAP] key={snapKey} progress={CurrentStateProgress:0.00} "
                      + $"enabled={(snap != null && snap.enabled)} start={(snap != null ? snap.startAt : -1f):0.00} "
                      + $"dur={(snap != null ? snap.duration : -1f):0.00} "
                      + $"target={(_autoTarget != null ? _autoTarget.name : "NULL")} "
                      + $"dist={(_autoTarget != null ? Vector3.Distance(transform.position, _autoTarget.transform.position) : -1f):0.0}",
                      this);
        }

        // 吸附开启但没锁到目标时补一次选敌，避免"因为一开始没选到人，整段都不吸附"
        if (_autoTarget == null && snap != null && snap.enabled) AcquireTarget();
        if (_autoTarget == null) return;

        if (_autoTarget.IsDead)
        {
            _autoTarget = null;
            return;
        }

        if (snap != null && snap.enabled)
        {
            float progress = CurrentStateProgress;

            // 每段（或自过渡重开）第一次进窗口时重新结算
            if (progress < snap.startAt) _snapWindowSegment = -1;

            Vector3 toTarget = _autoTarget.transform.position - transform.position;
            toTarget.y = 0f;

            float snapDistance = toTarget.magnitude;

            if (progress >= snap.startAt && progress <= snap.startAt + snap.duration)
            {
                if (_snapWindowSegment != snapKey)
                {
                    _snapWindowSegment = snapKey;

                    // 窗口开始时已经在 2.5m 内：这一刀跳过位移吸附
                    _snapWindowSkipped = snapDistance <= snapSkipDistance;
                }

                // 朝向平滑贴住目标；出刀转身还没结束时交给 UpdateAttackTurn，别在这里抢
                if (_turnDuration <= 0f)
                {
                    AttackTargeting.FaceSoft(transform, _autoTarget.transform, softTrackSpeed, Time.deltaTime);
                }

                // 速度：固定值，或按窗口进度采样曲线（基准速度 × 倍率）
                float snapSpeed = snap.moveSpeed;

                if (snap.speedMode == AttackSnapConfig.SpeedMode.Curve)
                {
                    float windowEnd = snap.startAt + snap.duration;
                    float t = windowEnd > snap.startAt
                        ? Mathf.InverseLerp(snap.startAt, windowEnd, progress)
                        : 1f;

                    float multiplier = snap.speedCurve != null ? snap.speedCurve.Evaluate(t) : 1f;
                    snapSpeed *= Mathf.Max(0f, multiplier);
                }

                // 位移吸附：离得比 targetDistance 远就往目标方向靠，到了就停
                if (!_snapWindowSkipped && snapDistance > snap.targetDistance && snapDistance > 0.001f)
                {
                    float step = Mathf.Min(snapSpeed * Time.deltaTime, snapDistance - snap.targetDistance);
                    player.MoveExternal(toTarget.normalized * step);
                }
                else if (!_snapWindowSkipped
                         && snap.keepDistance
                         && snapDistance < snap.targetDistance - 0.05f
                         && snapDistance > 0.001f)
                {
                    // 根运动/惯性把人推得比目标距离更近时反向推开，保持间距
                    float push = Mathf.Min(snapSpeed * Time.deltaTime, snap.targetDistance - snapDistance);
                    player.MoveExternal(-toTarget.normalized * push);
                }
            }

            return;
        }

        if (CurrentStateProgress > softTrackUntil) return;

        float distance = Vector3.Distance(transform.position, _autoTarget.transform.position);
        if (distance > targetSearchRadius * 1.5f)
        {
            _autoTarget = null;
            return;
        }

        AttackTargeting.FaceSoft(transform, _autoTarget.transform, softTrackSpeed, Time.deltaTime);
    }

    /// <summary>取某一段的吸附配置（越界返回 null）。</summary>
    public AttackSnapConfig GetSnapConfig(int segment)
    {
        if (attackSnap == null || segment < 0 || segment >= attackSnap.Length) return null;

        return attackSnap[segment];
    }

    /// <summary>编辑器调试用：直接播放指定段（1 开始）。</summary>
    public void DebugPlayAttack(int segment)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        int index = Mathf.Clamp(segment - 1, 0, Mathf.Max(0, attackStateCount - 1));

        PlayAttack(index);

        Debug.Log($"[COMBAT][DEBUG] 手动播放 Attack{index + 1}", this);
    }

    /// <summary>编辑器调试用：直接播放冲刺攻击。</summary>
    public void DebugPlayDashAttack()
    {
        if (animator == null || !animator.HasState(0, DashAttackStateHash)) return;

        animator.CrossFadeInFixedTime(dashAttackState, crossFadeDuration, 0);
        GameAudio.PlayExertion();
        CombatState.NotifyAction();

        Debug.Log("[COMBAT][DEBUG] 手动播放 DashAttack", this);
    }

    /// <summary>编辑器调试用：直接播放技能（1/2）。</summary>
    public void DebugPlaySkill(int skill)
    {
        if (animator == null) return;

        _nextSkill1At = 0f;
        _nextSkill2At = 0f;

        PlaySkill(skill);

        Debug.Log($"[COMBAT][DEBUG] 手动播放 Skill{skill}", this);
    }

    /// <summary>编辑器调试用：直接播放上挑，不检查落地/闪避条件。</summary>
    public void DebugPlayUpperAttack()
    {
        if (animator == null || !animator.HasState(0, UpperAttackStateHash)) return;

        animator.CrossFadeInFixedTime(upperAttackState, crossFadeDuration, 0);
        GameAudio.PlayExertion();
        CombatState.NotifyAction();

        Debug.Log("[COMBAT][DEBUG] 手动播放 UpperAttack", this);
    }
    /// <summary>按配置把这一段攻击的位移喂给 Player。多段位移按顺序接力。</summary>
    private void ApplyAttackMotion(int attackIndex)
    {
        // 用根运动时不写代码位移，否则两者叠加会变成双倍距离
        if (player.UseRootMotion)
        {
            player.ExtraVelocity = Vector3.zero;
            _currentAttack = attackIndex;
            return;
        }

        if (attackIndex < 0)
        {
            _currentAttack = -1;
            player.ExtraVelocity = Vector3.zero;
            return;
        }

        if (attackIndex != _currentAttack)
        {
            _currentAttack = attackIndex;
            _attackElapsed = 0f;
        }

        _attackElapsed += Time.deltaTime;

        var segment = motionProfile != null ? motionProfile.Get(attackIndex) : null;
        if (segment?.phases == null || segment.phases.Count == 0)
        {
            player.ExtraVelocity = Vector3.zero;
            return;
        }

        float remaining = _attackElapsed;
        foreach (var phase in segment.phases)
        {
            if (phase == null) continue;

            float delay = Mathf.Max(0f, phase.startDelay);

            // 还在等待阶段开始：这一帧不产生位移
            if (remaining < delay)
            {
                player.ExtraVelocity = Vector3.zero;
                return;
            }
            remaining -= delay;

            if (phase.duration <= 0.0001f) continue;

            if (remaining < phase.duration)
            {
                player.ExtraVelocity = EvaluatePhaseVelocity(phase, remaining / phase.duration);
                return;
            }

            remaining -= phase.duration;
        }

        // 所有阶段都播完了
        player.ExtraVelocity = Vector3.zero;
    }

    private Vector3 EvaluatePhaseVelocity(AttackMotionProfile.Phase phase, float progress)
    {
        // 本地空间：+Z 前、+X 右。横向为正往右、为负往左。
        Vector3 localOffset = new Vector3(phase.lateralDistance, 0f, phase.distance);
        float totalDistance = localOffset.magnitude;
        if (totalDistance < 0.0001f) return Vector3.zero;

        float speed = totalDistance / phase.duration * phase.speedCurve.Evaluate(progress);
        Vector3 direction = player.transform.TransformDirection(localOffset / totalDistance);

        return direction * speed;
    }

    /// <summary>
    /// 先按正在播放的 clip 名判断（名字里带 Attack 就拿最后一位数字当段数），
    /// 再退回状态哈希；都对不上时按“不在 Locomotion / 翻滚 / 跳跃”兜底为第 1 段。
    /// </summary>
    /// <summary>解析上挑接 Attack1 用的 Trigger；没有就置 0（上挑不接连段）。</summary>
    private void ResolveUpperComboTrigger()
    {
        upperComboHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (animator.parameterCount == 0) return;

        int hash = Animator.StringToHash(upperComboTrigger);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Trigger) break;

            upperComboHash = hash;
            return;
        }

        if (debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Trigger「{upperComboTrigger}」，"
                      + "上挑不接连段。", this);
        }
    }

    /// <summary>解析技能接 Attack1 用的 Trigger；没有就置 0（回退到 CrossFade 路径）。</summary>
    private void ResolveSkillComboTrigger()
    {
        skillComboHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (animator.parameterCount == 0) return;

        int hash = Animator.StringToHash(skillComboTrigger);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Trigger) break;

            skillComboHash = hash;
            return;
        }

        if (debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Trigger「{skillComboTrigger}」，"
                      + "技能接攻击走 CrossFade 回退（千晓属于这种情况，正常）。", this);
        }
    }

    /// <summary>
    /// 解析冲刺攻击接 Attack1 用的 Trigger；控制器里没有就置 0（功能关闭，不刷屏）。
    /// </summary>
    private void ResolveDashComboTrigger()
    {
        dashComboHash = 0;

        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (animator.parameterCount == 0) return;

        int hash = Animator.StringToHash(dashComboTrigger);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Trigger) break;

            dashComboHash = hash;
            return;
        }

        if (debugLogs)
        {
            Debug.Log($"[COMBAT] 控制器「{animator.runtimeAnimatorController.name}」没有 Trigger「{dashComboTrigger}」，"
                      + "冲刺攻击不接连段（千晓属于这种情况，正常）。", this);
        }
    }

    /// <summary>
    /// 按控制器里实际存在的 Attack1..N 决定连击段数：
    /// 千晓是 3 段、守岸人可以做 7 段，同一份代码都能跑。
    /// </summary>
    private void DetectAttackStateCount()
    {
        attackStateCount = 1;

        if (animator == null || animator.runtimeAnimatorController == null) return;

        int limit = Mathf.Max(1, maxAttackStates);

        for (int i = 1; i <= limit; i++)
        {
            if (!animator.HasState(0, Animator.StringToHash(AttackStatePrefix + i))) break;

            attackStateCount = i;
        }

        if (debugLogs)
        {
            Debug.Log($"[COMBO] 控制器「{animator.runtimeAnimatorController.name}」可用连击段数：{attackStateCount}/{limit}", this);
        }
    }
    private int FindAttackIndex()
    {
        foreach (var info in animator.GetCurrentAnimatorClipInfo(0))
        {
            if (info.clip == null) continue;

            string name = info.clip.name;
            if (name.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) < 0) continue;

            for (int i = name.Length - 1; i >= 0; i--)
            {
                if (!char.IsDigit(name[i])) continue;

                int index = name[i] - '1';
                return index >= 0 && index < attackStateCount ? index : 0;
            }

            return 0;
        }

        int current = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        for (int i = 0; i < _attackStateHashes.Length; i++)
        {
            if (current == _attackStateHashes[i]) return i;
        }

        return -1;
    }
}
