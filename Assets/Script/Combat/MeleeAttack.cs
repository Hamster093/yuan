using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 近战判定：在每段攻击的指定进度时刻，做一次扇形重叠检测，
/// 同时让 SlashArc 闪一下。判定形状和刀光形状用的是同一组参数，所见即所得。
/// 想改成动画事件驱动？把这个 Strike() 改成 public 并在事件里调用即可。
/// </summary>
public sealed class MeleeAttack : MonoBehaviour
{
    [Header("References")]
    [SerializeField, Tooltip("留空自动从父级查找")]
    private PlayerCombat combat;

    [SerializeField, Tooltip("扇形刀光，留空则不播放特效")]
    private SlashArc slashArc;

    [Header("Shape")]
    [SerializeField, Min(0.1f)] private float radius = 2.2f;

    [SerializeField, Range(1f, 360f)] private float angle = 120f;

    [SerializeField, Min(0f), Tooltip("检测中心相对角色的高度")]
    private float height = 1f;

    [SerializeField] private LayerMask targetMask = ~0;

    [Header("Per-Segment Override")]
    [SerializeField, Tooltip("按段覆盖上面的形状。留空 = 全部用上面的默认值")]
    private SegmentHit[] segmentHits = new SegmentHit[0];

    [System.Serializable]
    public sealed class SegmentHit
    {
        public bool useCustom;
        public float radius = 2.2f;
        public float angle = 120f;
        public float height = 1f;

        [Tooltip("扇形中心沿角色正前方偏移，用来对齐视觉上更靠前的刀光")]
        public float forwardOffset;
    }

    [Header("Timing（都按攻击片段的进度 0~1）")]
    [SerializeField, Range(0f, 1f), Tooltip("刀光出现的进度")]
    private float arcAt = 0.22f;

    [SerializeField, Min(0.02f), Tooltip("刀光持续多少秒（不受动画速度影响）")]
    private float arcDuration = 0.25f;

    [SerializeField, Range(0f, 1f), Tooltip("伤害结算的进度")]
    private float hitAt = 0.3f;

    [SerializeField, Min(1)] private int damage = 10;

    [SerializeField] private bool debugLogs = true;

    /// <summary>伤害结算的进度，供连招判定"至少要等到出伤害之后才能接下一段"。</summary>
    public float HitProgress => hitAt;

    private int _lastSegment = -1;
    private bool _arcFired;
    private bool _hitFired;

    private void Awake()
    {
        if (combat == null) combat = GetComponentInParent<PlayerCombat>();
        if (slashArc == null) slashArc = GetComponentInChildren<SlashArc>(true);
    }

    private void Update()
    {
        if (combat == null) return;

        if (!combat.IsAttacking)
        {
            _lastSegment = -1;
            return;
        }

        int segment = combat.CurrentSegment;
        if (segment != _lastSegment)
        {
            _lastSegment = segment;
            _arcFired = false;
            _hitFired = false;
        }

        float progress = combat.AttackProgress;

        if (!_arcFired && progress >= arcAt)
        {
            _arcFired = true;
            if (slashArc != null) slashArc.Play(radius, angle, arcDuration);
        }

        if (!_hitFired && progress >= hitAt)
        {
            _hitFired = true;
            Strike();
        }
    }

    /// <summary>立刻结算一次扇形判定。</summary>
    public void Strike()
    {
        var hit = ResolveShape(_lastSegment);

        Vector3 center = transform.position + transform.forward * hit.forwardOffset + Vector3.up * hit.height;
        Vector3 forward = transform.forward;

        var hits = Physics.OverlapSphere(center, hit.radius, targetMask, QueryTriggerInteraction.Collide);
        var processed = new HashSet<Collider>();
        int count = 0;

        foreach (var other in hits)
        {
            if (other.transform.IsChildOf(transform)) continue;
            if (!processed.Add(other)) continue;

            Vector3 to = other.bounds.center - center;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) continue;

            // 用包围盒半径做容差，避免贴边的目标被漏判
            if (to.magnitude - other.bounds.extents.magnitude > hit.radius) continue;
            if (Vector3.Angle(forward, to) > hit.angle * 0.5f) continue;

            count++;

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(damage, other.bounds.ClosestPoint(center), forward);
            }
        }

        if (debugLogs)
        {
            Debug.Log($"[MELEE] 第 {_lastSegment + 1} 段  半径 {hit.radius:0.0}  角度 {hit.angle:0}°  " +
                      $"前移 {hit.forwardOffset:0.0}  命中 {count}");
        }
    }

    private HitShape ResolveShape(int segment)
    {
        if (segmentHits != null && segment >= 0 && segment < segmentHits.Length)
        {
            var custom = segmentHits[segment];
            if (custom != null && custom.useCustom)
            {
                return new HitShape(custom.radius, custom.angle, custom.height, custom.forwardOffset);
            }
        }

        return new HitShape(radius, angle, height, 0f);
    }

    private readonly struct HitShape
    {
        public readonly float radius;
        public readonly float angle;
        public readonly float height;
        public readonly float forwardOffset;

        public HitShape(float radius, float angle, float height, float forwardOffset)
        {
            this.radius = radius;
            this.angle = angle;
            this.height = height;
            this.forwardOffset = forwardOffset;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + Vector3.up * height;
        Vector3 forward = transform.forward;

        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(origin, radius);

        int steps = 24;
        float half = angle * 0.5f;
        Vector3 prev = origin;

        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-half, half, i / (float)steps);
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * forward;
            Vector3 point = origin + dir * radius;

            if (i > 0) Gizmos.DrawLine(prev, point);
            prev = point;
        }
    }
}
