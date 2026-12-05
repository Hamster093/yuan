using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器碰撞体伤害：挂在"大剑"物体上（该物体需要 Rigidbody + 一个 isTrigger 的 Collider）。
///
/// 由动画事件通过 WeaponHitboxProxy 调用 EnableHitbox / DisableHitbox 开关命中窗口：
///   挥砍到命中帧 → 开 → 碰到敌人扣血（每次挥砍每个目标只算一次）→ 收招帧关
///
/// 相比扇形 Overlap 检测，优点：命中位置就是武器真实位置，能打到高低差、背后的目标。
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class WeaponHitbox : MonoBehaviour
{
    [SerializeField, Tooltip("每次命中造成的基础伤害；动画事件里传参会覆盖它")]
    private int damage = 20;

    [SerializeField, Tooltip("可命中层")]
    private LayerMask targetMask = ~0;

    [SerializeField, Tooltip("命中时按这个倍率乘玩家攻击力（0 = 只用基础伤害）")]
    private float attackScale = 1f;

    [SerializeField, Tooltip("这些名字的碰撞体不算命中（敌人的感知圈等）")]
    private string[] ignoredNameKeywords = { "Detection", "Sensor", "Aggro", "Sight" };

    [SerializeField, Min(0.02f), Tooltip("命中窗口最长开启时间：漏了 HitboxOff 也会自动关（5 帧约 0.08~0.17 秒，留余量取 0.2）")]
    private float maxOpenTime = 0.2f;

    [Header("Hit Feedback")]
    [SerializeField, Min(0f), Tooltip("顿帧真实时长（秒）：只冻结攻击者与受击者的 Animator，不冻相机/粒子/UI")]
    private float hitStopDuration = 0.07f;

    [SerializeField, Min(0f), Tooltip("屏幕震动强度 0~1")]
    private float shakeAmount = 0.3f;

    [SerializeField, Min(0f), Tooltip("击退距离（米）")]
    private float knockbackDistance = 0.4f;

    [SerializeField, Min(0.02f), Tooltip("击退衰减时长（秒）")]
    private float knockbackDuration = 0.2f;

    [SerializeField, Tooltip("命中飘字")]
    private bool showDamagePopup = true;

    [SerializeField, Tooltip("调试日志：每次命中打印")]
    private bool debugLogs;

    [SerializeField, Tooltip("调试：强制暴击（100% 暴击率，用来试暴击反馈）")]
    private bool forceCrit;

    [Header("Crit / Weakpoint")]
    [SerializeField, Min(0f), Tooltip("暴击额外顿帧（秒）")]
    private float critHitStopBonus = 0.03f;

    [SerializeField, Min(0f), Tooltip("暴击额外震屏")]
    private float critShakeBonus = 0.15f;

    [SerializeField, Min(1f), Tooltip("暴击击退倍率")]
    private float critKnockbackMultiplier = 1.4f;

    [SerializeField, Tooltip("暴击时闪金色（否则白色）")]
    private bool critFlash = true;

    [SerializeField, Tooltip("弱点关键字：碰撞体名包含这些词时按弱点处理（暴击表现）")]
    private string[] weakPointKeywords = { "Weak", "Head" };

    [SerializeField, Tooltip("金属音关键字：碰撞体名包含这些词时用金属命中音")]
    private string[] metalKeywords = { "Metal", "Armor", "Shield", "Helmet", "Sword", "Iron" };

    [Header("Per-Segment Feedback")]
    [SerializeField, Tooltip("逐段覆盖总设置的顿帧/震屏/击退；useCustom = false 时用上面的全局值")]
    private SegmentFeedback[] segmentFeedback = new SegmentFeedback[7];

    [Serializable]
    public sealed class SegmentFeedback
    {
        public bool useCustom;

        [Min(0f)] public float hitStopDuration = 0.07f;

        [Min(0f)] public float shakeAmount = 0.3f;

        [Min(0f)] public float knockbackDistance = 0.4f;

        [Min(0.02f)] public float knockbackDuration = 0.2f;
    }

    private float _openedAt;

    private bool _feedbackPlayed;

    private Animator _ownerAnimator;

    private SegmentFeedback _defaultFeedback;

    private Collider _collider;
    private Rigidbody _rigidbody;
    private readonly HashSet<Collider> _hitThisSwing = new HashSet<Collider>();

    private Transform _owner;
    private Vector3 _lastPosition;
    private Vector3 _swingDirection;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _collider.isTrigger = true;

        _rigidbody = GetComponent<Rigidbody>();

        if (_rigidbody == null)
        {
            _rigidbody = gameObject.AddComponent<Rigidbody>();
        }

        _rigidbody.isKinematic = true;
        _rigidbody.useGravity = false;

        // 没开窗口时不参与检测
        _collider.enabled = false;

        _owner = transform.root;
        _ownerAnimator = ResolveOwnerAnimator();
        _lastPosition = transform.position;

        // 守岸人的剑没有手摆 TrailPoint：按武器碰撞盒自动生成一版刀光拖尾
        if (GetComponent<ShorekeeperSwordTrail>() == null)
        {
            gameObject.AddComponent<ShorekeeperSwordTrail>();
        }
    }

    /// <summary>动画事件调用：开命中窗口。clearTargets 为 true 时清空本次已命中列表。</summary>
    public void EnableHitbox(float eventDamage = -1f)
    {
        if (eventDamage >= 0f) damage = Mathf.RoundToInt(eventDamage);

        IsOpen = true;
        _openedAt = Time.time;
        _hitThisSwing.Clear();
        _feedbackPlayed = false;
        _collider.enabled = true;
        _lastPosition = transform.position;

        // 挥砍风声跟命中窗口一起开：动画事件的 HitboxOn → 这里
        CombatAudio.PlaySwing(transform.position, ResolveSegment());
    }

    public void DisableHitbox()
    {
        IsOpen = false;
        _collider.enabled = false;
    }

    private void Update()
    {
        // 兜底：动画事件漏了 HitboxOff（或被别的动作打断）时自动关闭
        if (IsOpen && Time.time - _openedAt > maxOpenTime)
        {
            DisableHitbox();
        }
    }

    private void FixedUpdate()
    {
        if (!IsOpen) return;

        // 用武器位移方向作为击退方向，比角色朝向更真实
        Vector3 delta = transform.position - _lastPosition;
        _lastPosition = transform.position;

        if (delta.sqrMagnitude > 0.000001f) _swingDirection = delta.normalized;
    }

    /// <summary>
    /// 排除不该算命中的碰撞体：敌人的 DetectionZone 半径 10 米，
    /// 剑一挥就进圈，会被误判成"隔空打中"。
    /// </summary>
    private bool IsIgnoredCollider(Collider other)
    {
        if (ignoredNameKeywords == null || ignoredNameKeywords.Length == 0) return false;

        string name = other.name;

        foreach (var keyword in ignoredNameKeywords)
        {
            if (string.IsNullOrEmpty(keyword)) continue;
            if (name.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        return false;
    }
    private void OnTriggerEnter(Collider other)
    {
        if (!IsOpen) return;
        if (other == null) return;
        if (((1 << other.gameObject.layer) & targetMask) == 0) return;

        // 不打自己：玩家的 HurtBox 也可能在可命中层里
        if (_owner != null && other.transform.IsChildOf(_owner)) return;
        if (_owner != null && _owner.GetComponent<Player>() != null && other.CompareTag("Player")) return;

        if (_hitThisSwing.Contains(other)) return;
        if (IsIgnoredCollider(other)) return;

        var target = other.GetComponentInParent<IDamageable>();

        if (target == null) return;

        _hitThisSwing.Add(other);

        Vector3 direction = _swingDirection.sqrMagnitude > 0.0001f
            ? _swingDirection
            : (_owner != null ? _owner.forward : transform.forward);

        int segment = ResolveSegment();
        var feedback = ResolveFeedback(segment);

        int amount = damage;
        bool crit = false;

        if (attackScale > 0f)
        {
            var stats = _owner != null ? _owner.GetComponentInChildren<PlayerStats>() : null;

            if (stats != null)
            {
                amount = DamageCalculator.ComputeOutgoing(
                    amount, stats.Attack, stats.CritRate, stats.CritDamage, out crit);

                if (forceCrit)
                {
                    if (!crit) amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f + Mathf.Max(0f, stats.CritDamage))));
                    crit = true;
                }
            }
            else if (forceCrit)
            {
                crit = true;
            }
        }
        else if (forceCrit)
        {
            crit = true;
        }

        bool weakPoint = IsWeakPoint(other);
        bool special = crit || weakPoint;

        float hitStop = feedback.hitStopDuration + (special ? critHitStopBonus : 0f);
        float shake = feedback.shakeAmount + (special ? critShakeBonus : 0f);
        float knockback = feedback.knockbackDistance * (special ? critKnockbackMultiplier : 1f);

        Vector3 hitPoint = other.bounds.ClosestPoint(transform.position) + Vector3.up * 0.2f;

        target.TakeDamage(amount, transform.position, direction);

        if (target is EnemyHealth enemy)
        {
            enemy.ApplyKnockback(direction, knockback, feedback.knockbackDuration);

            if (special && critFlash)
            {
                enemy.PlayFlash(new Color(1f, 0.72f, 0.25f), 0.18f);
            }

            if (showDamagePopup)
            {
                DamagePopup.Spawn(hitPoint, amount, special);
            }
        }

        CombatAudio.PlayHit(hitPoint, special, IsMetal(other), segment);

        // 一次挥砍只顿一次帧、震一次屏
        if (!_feedbackPlayed)
        {
            _feedbackPlayed = true;

            if (_ownerAnimator == null) _ownerAnimator = ResolveOwnerAnimator();

            var victimAnimator = ResolveVictimAnimator(other);

            HitStop.Freeze(hitStop, _ownerAnimator, victimAnimator);
            CameraShake.ShakeMain(shake);
        }

        if (debugLogs)
        {
            var victimAnimator = ResolveVictimAnimator(other);
            string ownerName = _ownerAnimator != null ? _ownerAnimator.name : "NULL";
            string victimName = victimAnimator != null ? victimAnimator.name : "NULL";
            string flavor = crit ? " 暴击" : weakPoint ? " 弱点" : string.Empty;

            Debug.Log($"[WEAPON] 命中 {other.name} 段 {segment + 1} 伤害 {amount}{flavor}；"
                      + $"顿帧 {hitStop:0.00}s（{ownerName} / {victimName}），"
                      + $"击退 {knockback:0.00}m / {feedback.knockbackDuration:0.00}s", other);
        }
    }

    private int ResolveSegment()
    {
        var combat = _owner != null ? _owner.GetComponent<PlayerCombat>() : null;

        return combat != null ? combat.CurrentSegment : -1;
    }

    /// <summary>取该段的反馈配置；没配自定义就用全局值。</summary>
    private SegmentFeedback ResolveFeedback(int segment)
    {
        if (segmentFeedback != null
            && segment >= 0
            && segment < segmentFeedback.Length
            && segmentFeedback[segment] != null
            && segmentFeedback[segment].useCustom)
        {
            return segmentFeedback[segment];
        }

        if (_defaultFeedback == null) _defaultFeedback = new SegmentFeedback();

        _defaultFeedback.hitStopDuration = hitStopDuration;
        _defaultFeedback.shakeAmount = shakeAmount;
        _defaultFeedback.knockbackDistance = knockbackDistance;
        _defaultFeedback.knockbackDuration = knockbackDuration;

        return _defaultFeedback;
    }

    private bool IsWeakPoint(Collider other)
    {
        if (other == null || weakPointKeywords == null) return false;

        string targetName = other.name;

        foreach (var keyword in weakPointKeywords)
        {
            if (string.IsNullOrEmpty(keyword)) continue;
            if (targetName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        return false;
    }

    private bool IsMetal(Collider other)
    {
        if (other == null || metalKeywords == null) return false;

        string targetName = other.name;

        foreach (var keyword in metalKeywords)
        {
            if (string.IsNullOrEmpty(keyword)) continue;
            if (targetName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }

        return false;
    }

    /// <summary>优先用 PlayerCombat 记录的当前 Animator（换角色后仍指向活动的模型）。</summary>
    private Animator ResolveOwnerAnimator()
    {
        if (_owner == null) return null;

        var combat = _owner.GetComponent<PlayerCombat>();

        if (combat != null && combat.Animator != null) return combat.Animator;

        foreach (var animator in _owner.GetComponentsInChildren<Animator>(true))
        {
            if (animator != null && animator.isActiveAndEnabled) return animator;
        }

        return _owner.GetComponentInChildren<Animator>(true);
    }

    /// <summary>受击者 Animator 可能在模型子物体上，GetComponentInParent 找不到，需要往下找。</summary>
    private static Animator ResolveVictimAnimator(Collider other)
    {
        if (other == null) return null;

        var health = other.GetComponentInParent<EnemyHealth>();

        if (health != null)
        {
            var animator = health.GetComponentInChildren<Animator>(true);
            if (animator != null) return animator;
        }

        var parent = other.GetComponentInParent<Animator>();
        if (parent != null) return parent;

        return other.transform.root.GetComponentInChildren<Animator>(true);
    }
}
