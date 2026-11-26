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

    private static readonly int Skill1Hash = Animator.StringToHash("Skill1");
    private static readonly int Skill2Hash = Animator.StringToHash("Skill2");

    private int _pendingSkill;
    private float _skillBufferedAt;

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

        int skillIndex = FindSkillIndex();
        bool inSkill = skillIndex >= 0;

        int attackIndex = FindAttackIndex();

        // 技能期间完全独占：不接攻击、不接技能、不接取消
        if (inSkill)
        {
            IsAttacking = false;
            player.MovementLocked = true;
            player.UseRootMotion = true;
            player.ActionsBlocked = true;
            ApplyAttackMotion(-1);
            return;
        }

        player.ActionsBlocked = false;

        HandleSkillInput();

        // 空中默认不能出招：控制器里没有下落攻击的状态，硬出会卡在攻击态不掉下来
        bool canAttack = allowAirAttack || player.IsGrounded || attackIndex >= 0;

        if (Input.GetKeyDown(attackKey) && canAttack)
        {
            if (attackIndex < 0)
            {
                PlayAttack(0);
            }
            else if (attackIndex < attackStateCount - 1 && CanChain(attackIndex))
            {
                PlayAttack(attackIndex + 1);
            }
        }

        bool attacking = attackIndex >= 0;
        IsAttacking = attacking;

        player.MovementLocked = attacking;
        player.UseRootMotion = attacking; // 攻击期间交给根运动，其余时间由代码位移

        ApplyAttackMotion(attackIndex);
    }

    /// <summary>技能按键 + 预输入：只在能出招的时机生效，过期就丢。</summary>
    private void HandleSkillInput()
    {
        if (Input.GetKeyDown(skill1Key)) BufferSkill(1);
        if (Input.GetKeyDown(skill2Key)) BufferSkill(2);

        if (_pendingSkill == 0) return;

        if (Time.time - _skillBufferedAt > skillBufferWindow)
        {
            _pendingSkill = 0;
            return;
        }

        // 空中不能放；技能优先级低于攻击（攻击中按键会被丢弃，不排队）
        if (!allowAirSkill && !player.IsGrounded) return;
        if (FindAttackIndex() >= 0) return;
        if (player.IsDodging) return;

        PlaySkill(_pendingSkill);
        _pendingSkill = 0;
    }

    private void BufferSkill(int index)
    {
        _pendingSkill = index;
        _skillBufferedAt = Time.time;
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

        if (_meleeAttack != null)
        {
            // 保证"伤害先出来，才允许接下一段"
            required = Mathf.Max(required, _meleeAttack.HitProgress);
        }

        return info.normalizedTime >= required;
    }

    private void PlayAttack(int index)
    {
        animator.CrossFadeInFixedTime(AttackStatePrefix + (index + 1), crossFadeDuration, 0);

        _attackElapsed = 0f;
        _currentAttack = index;

        if (debugLogs) Debug.Log($"[COMBAT] play Attack{index + 1}");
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
