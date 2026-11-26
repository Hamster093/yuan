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

    [SerializeField, Min(1), Tooltip("控制器里实际有几段攻击状态（Attack1..AttackN）")]
    private int attackStateCount = 3;

    [SerializeField, Tooltip("每段攻击的位移配置（仅在关闭根运动时使用）")]
    private AttackMotionProfile motionProfile;

    [SerializeField] private KeyCode attackKey = KeyCode.Mouse0;

    [SerializeField, Min(0f), Tooltip("进入下一段前至少要播到的进度，防止同帧连点")]
    private float minComboProgress = 0.1f;

    [SerializeField, Min(0.01f)] private float crossFadeDuration = 0.08f;

    [SerializeField, Tooltip("允许在空中出招。没有空中攻击动画时保持关闭")]
    private bool allowAirAttack;

    [Header("Skill")]
    [SerializeField] private KeyCode skill1Key = KeyCode.Alpha1;

    [SerializeField] private KeyCode skill2Key = KeyCode.Alpha2;

    [SerializeField, Tooltip("允许在空中放技能")]
    private bool allowAirSkill;

    [SerializeField, Min(0.01f), Tooltip("技能预输入窗口")]
    private float skillBufferWindow = 0.2f;

    [SerializeField, Range(0f, 1f), Tooltip("技能播到多少进度后允许接攻击 1（取消技能后摇）")]
    private float attackFromSkillAt = 0.65f;

    [SerializeField, Range(0f, 1f), Tooltip("取消表里查不到时用的默认门槛")]
    private float skillCancelProgress = 0.55f;

    [SerializeField, Range(0f, 1f), Tooltip("技能之间互切的默认门槛")]
    private float skillFromSkillAt = 0.5f;

    [SerializeField, Tooltip("每段攻击接下一段所需进度；填 0 或留空 = 自动用伤害结算时机")]
    private float[] comboOpenAt = new float[0];

    [Header("Dodge → Attack")]
    [SerializeField, Range(0f, 1f), Tooltip("翻滚播到多少进度后允许接攻击")]
    private float dodgeToAttackAt = 0.7f;

    [SerializeField, Min(0.01f), Tooltip("翻滚接攻击时的过渡时长")]
    private float dodgeToAttackFade = 0.25f;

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

    private int[] _attackStateHashes;

    /// <summary>当前是否处于任意一段攻击中，供特效层读取。</summary>
    public bool IsAttacking { get; private set; }

    /// <summary>当前攻击片段已经播到的进度（0~1），供特效层做时间窗判断。</summary>
    public float AttackProgress =>
        animator != null ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;

    /// <summary>当前是第几段攻击（0 起），不在攻击中为 -1。</summary>
    public int CurrentSegment => _currentAttack;

    /// <summary>当前技能编号：0 = 没有，1/2 = Skill1/Skill2。</summary>
    public int CurrentSkill { get; private set; }

    /// <summary>当前状态（攻击或技能）播到的进度 0~1。</summary>
    public float CurrentStateProgress =>
        animator != null ? Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;

    private int _currentAttack = -1;
    private float _attackElapsed;
    private MeleeAttack _meleeAttack;

    private void Awake()
    {
        if (player == null) player = GetComponent<Player>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        _meleeAttack = GetComponent<MeleeAttack>();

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

        int skillIndex = FindSkillIndex();
        bool inSkill = skillIndex >= 0;
        CurrentSkill = inSkill ? skillIndex + 1 : 0;

        int attackIndex = FindAttackIndex();

        // 先记录按键，统一进缓冲
        if (_input != null)
        {
            if (Input.GetKeyDown(attackKey)) _input.Push(InputAction.Attack);
            if (Input.GetKeyDown(skill1Key)) _input.Push(InputAction.Skill1);
            if (Input.GetKeyDown(skill2Key)) _input.Push(InputAction.Skill2);
        }

        // 技能期间基本独占，但后段允许接攻击 1
        if (inSkill)
        {
            IsAttacking = false;
            player.MovementLocked = true;
            player.UseRootMotion = true;
            player.ActionsBlocked = true;

            if (_input != null &&
                _input.Pending == InputAction.Attack &&
                CurrentStateProgress >= GetAttackFromSkillThreshold(skillIndex + 1))
            {
                _input.TryConsume(InputAction.Attack, out _);
                PlayAttack(0);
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
            return;
        }

        player.ActionsBlocked = false;

        TryUseBufferedSkill(attackIndex);
        TryUseBufferedAttack(attackIndex);

        bool attacking = attackIndex >= 0;
        IsAttacking = attacking;

        player.MovementLocked = attacking;
        player.UseRootMotion = attacking; // 攻击期间交给根运动，其余时间由代码位移

        ApplyAttackMotion(attackIndex);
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
            PlayAttack(0, fade);
            return;
        }

        if (attackIndex < attackStateCount - 1 && CanChain(attackIndex))
        {
            _input.TryConsume(InputAction.Attack, out _);
            PlayAttack(attackIndex + 1);
        }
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
        animator.CrossFadeInFixedTime("Skill" + index, crossFadeDuration, 0);

        if (debugLogs) Debug.Log($"[COMBAT] play Skill{index}");
    }

    private int FindSkillIndex()
    {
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
        PlayAttack(index, crossFadeDuration);
    }

    private void PlayAttack(int index, float fade)
    {
        animator.CrossFadeInFixedTime(AttackStatePrefix + (index + 1), fade, 0);

        _attackElapsed = 0f;
        _currentAttack = index;

        if (debugLogs) Debug.Log($"[COMBAT] play Attack{index + 1} (fade {fade:0.00})");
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
