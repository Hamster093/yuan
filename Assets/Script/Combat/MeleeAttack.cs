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

    [Header("Hit Feedback")]
    [SerializeField, Tooltip("命中火花预制体")]
    private GameObject sparkPrefab;

    [SerializeField, Min(0.1f), Tooltip("火花的存活时间")]
    private float sparkLifetime = 0.8f;

    [SerializeField, Min(0f), Tooltip("顿帧持续的真实时间")]
    private float hitStopDuration = 0.05f;

    [SerializeField, Range(0.01f, 1f), Tooltip("顿帧时的时间倍率")]
    private float hitStopScale = 0.05f;

    [SerializeField, Min(0f), Tooltip("屏幕震动强度 0~1")]
    private float shakeAmount = 0.25f;

    [SerializeField, Min(0f), Tooltip("击退距离（米）")]
    private float knockback = 0.35f;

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

    [SerializeField, Tooltip("关掉后用 AttackHitbox 的伤害盒子结算，扇形只负责显示和连招门槛")]
    private bool sectorDamage = true;

    [Header("Skill Hits")]
    [SerializeField, Tooltip("技能的命中配置：技能 1 = Skill1，2 = Skill2")]
    private SkillHit[] skillHits = new SkillHit[0];

    [System.Serializable]
    public sealed class SkillHit
    {
        [Tooltip("技能编号：1 = Skill1，2 = Skill2")]
        public int skill = 1;

        [Range(0f, 1f), Tooltip("技能播到这个进度时结算")]
        public float time = 0.4f;

        public float radius = 2.4f;
        public float angle = 140f;
        public float height = 1f;
        public float forwardOffset;
        public int damage = 15;
    }

    [SerializeField] private bool debugLogs = true;

    /// <summary>伤害结算的进度，供连招判定"至少要等到出伤害之后才能接下一段"。</summary>
    public float HitProgress => hitAt;

    /// <summary>某一段攻击的实际够得着的距离（半径 + 前移）。</summary>
    public float GetReach(int segment)
    {
        var shape = ResolveShape(segment);
        return shape.radius + shape.forwardOffset;
    }

    private int _lastSegment = -1;
    private int _lastSkill;
    private bool _arcFired;
    private bool _hitFired;
    private bool _skillHitFired;

    private void Awake()
    {
        if (combat == null) combat = GetComponentInParent<PlayerCombat>();
        if (slashArc == null) slashArc = GetComponentInChildren<SlashArc>(true);
    }

    private void Update()
    {
        if (combat == null) return;

        // 技能命中：技能没有"段"，按技能编号查表
        if (combat.CurrentSkill > 0)
        {
            UpdateSkillHit(combat.CurrentSkill);
            return;
        }

        if (!combat.IsAttacking)
        {
            _lastSegment = -1;
            _lastSkill = 0;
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
            if (sectorDamage) Strike();
        }
    }

    /// <summary>技能命中：每个技能只结算一次，按表里的进度触发。</summary>
    private void UpdateSkillHit(int skill)
    {
        if (skill != _lastSkill)
        {
            _lastSkill = skill;
            _skillHitFired = false;
        }

        if (_skillHitFired) return;

        SkillHit config = null;
        foreach (var entry in skillHits)
        {
            if (entry != null && entry.skill == skill)
            {
                config = entry;
                break;
            }
        }

        if (config == null) return;
        if (combat.CurrentStateProgress < config.time) return;

        _skillHitFired = true;

        if (!sectorDamage) return;

        DoStrike(
            new HitShape(config.radius, config.angle, config.height, config.forwardOffset),
            config.damage);

        if (debugLogs)
        {
            Debug.Log($"[MELEE] 技能 {skill} 结算 半径 {config.radius:0.0} 角度 {config.angle:0}° 伤害 {config.damage}");
        }
    }

    /// <summary>立刻结算一次扇形判定（用当前段的形状与伤害）。</summary>
    public void Strike()
    {
        DoStrike(ResolveShape(_lastSegment), damage);
    }

    private void DoStrike(HitShape hit, int hitDamage)
    {
        // 判定原点固定在角色身上，forwardOffset 用来延长"够得着"的距离，
        // 而不是把整个扇形推到前面——否则贴脸的敌人会落在扇形背后打不到。
        Vector3 origin = transform.position + Vector3.up * hit.height;
        Vector3 forward = transform.forward;
        float maxReach = hit.radius + hit.forwardOffset;

        var hits = Physics.OverlapSphere(origin, maxReach, targetMask, QueryTriggerInteraction.Collide);

        // 每个受击者只保留"最像身体"的碰撞体：
        // 敌人身上还有半径 10 米之类的索敌 Trigger，用它算包围盒会把 6 米外的人也算成贴脸。
        var representatives = new Dictionary<IDamageable, Collider>();

        foreach (var other in hits)
        {
            if (other.transform.IsChildOf(transform)) continue;

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable == null) continue;

            if (!representatives.TryGetValue(damageable, out var current) ||
                other.bounds.extents.sqrMagnitude < current.bounds.extents.sqrMagnitude)
            {
                representatives[damageable] = other;
            }
        }

        int count = 0;
        bool feedbackPlayed = false;

        // 180° 时 tan(90°) 会是 NaN/巨大负值，直接当"无横向限制"处理
        float halfAngleTan = hit.angle >= 179f
            ? float.PositiveInfinity
            : Mathf.Tan(hit.angle * 0.5f * Mathf.Deg2Rad);

        foreach (var pair in representatives)
        {
            var damageable = pair.Key;
            var other = pair.Value;

            Vector3 to = other.bounds.center - origin;
            to.y = 0f;

            // 容差必须夹紧：大体积 Trigger 的 extents 会大到把判定变成全屏
            float extents = Mathf.Min(other.bounds.extents.magnitude, 0.6f);
            float along = Vector3.Dot(to, forward);
            float lateral = (to - forward * along).magnitude;

            // 背后不判定（留一点容差，避免正好侧身时漏掉）
            if (along < -0.3f) continue;

            // 太远
            if (along - extents > maxReach) continue;

            // 扇形宽度随距离展开；加 extents 让贴脸和贴边的目标也能命中
            if (!float.IsPositiveInfinity(halfAngleTan))
            {
                float allowedLateral = halfAngleTan * Mathf.Max(along, 0f) + extents;
                if (lateral > allowedLateral) continue;
            }

            count++;

            Vector3 point = other.bounds.ClosestPoint(origin);
            damageable.TakeDamage(hitDamage, point, forward);

            if (damageable is EnemyHealth enemy)
            {
                enemy.ApplyKnockback(forward, knockback);
                DamagePopup.Spawn(point + Vector3.up * 0.2f, hitDamage);
            }

            SpawnSpark(point, forward);

            // 一次挥砍只顿一次帧、震一次屏
            if (!feedbackPlayed)
            {
                feedbackPlayed = true;
                HitStop.Play(hitStopDuration, hitStopScale);
                CameraShake.ShakeMain(shakeAmount);
            }
        }

        if (debugLogs)
        {
            Debug.Log($"[MELEE] 第 {_lastSegment + 1} 段  半径 {hit.radius:0.0}  角度 {hit.angle:0}°  " +
                      $"前移 {hit.forwardOffset:0.0}  命中 {count}  范围内碰撞体 {hits.Length}");

            LogNearestEnemy(origin, forward);
            LogGeometry(hits, origin, forward, maxReach, halfAngleTan);
        }
    }

    /// <summary>诊断：最近的敌人有多远、在什么角度。</summary>
    private void LogNearestEnemy(Vector3 origin, Vector3 forward)
    {
        EnemyHealth nearest = null;
        float best = float.MaxValue;

        foreach (var enemy in FindObjectsOfType<EnemyHealth>())
        {
            if (enemy == null || enemy.IsDead) continue;

            float distance = Vector3.Distance(origin, enemy.transform.position);
            if (distance >= best) continue;

            best = distance;
            nearest = enemy;
        }

        if (nearest == null)
        {
            Debug.Log("[MELEE] 场景里没有存活的敌人");
            return;
        }

        Vector3 to = nearest.transform.position - origin;
        to.y = 0f;

        Debug.Log($"[MELEE] 最近敌人 {nearest.name} 距离 {best:0.00}m 夹角 {Vector3.Angle(forward, to):0}°");
    }

    /// <summary>诊断：把范围内的碰撞体逐个打印出来，说明为什么命中/没命中。</summary>
    private void LogGeometry(Collider[] hits, Vector3 origin, Vector3 forward, float maxReach, float halfAngleTan)
    {
        int shown = 0;

        foreach (var other in hits)
        {
            if (shown >= 6) break;
            if (other.transform.IsChildOf(transform)) continue;

            shown++;

            var damageable = other.GetComponentInParent<IDamageable>();

            Vector3 to = other.bounds.center - origin;
            to.y = 0f;

            float extents = other.bounds.extents.magnitude;
            float along = Vector3.Dot(to, forward);
            float lateral = (to - forward * along).magnitude;
            float allowed = float.IsPositiveInfinity(halfAngleTan)
                ? float.PositiveInfinity
                : halfAngleTan * Mathf.Max(along, 0f) + extents;

            string reason = "命中";
            if (damageable == null) reason = "不是可受击对象";
            else if (along < -0.3f) reason = "在背后";
            else if (along - extents > maxReach) reason = "太远";
            else if (lateral > allowed) reason = "超出扇形";

            Debug.Log($"[MELEE-GEO] {other.name} 受击={damageable != null} 沿前={along:0.00} " +
                      $"横向={lateral:0.00} 允许={allowed:0.00} 包围盒={extents:0.00} → {reason}");
        }
    }

    /// <summary>在命中点生成火花，朝向随机化避免每次一模一样。</summary>
    private void SpawnSpark(Vector3 point, Vector3 forward)
    {
        if (sparkPrefab == null) return;

        Vector3 normal = -forward;
        var rotation = Quaternion.LookRotation(normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        var spark = Instantiate(sparkPrefab, point, rotation);
        Destroy(spark, sparkLifetime);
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

    // ---------------------------------------------------------------- Gizmos

    /// <summary>在 Scene 视图画出所有判定扇形（三套技能 + 普攻），方便对照站位。</summary>
    private void OnDrawGizmosSelected()
    {
        // 普攻（默认形状）
        DrawFan(height, radius + 0f, angle, 0f, new Color(1f, 0.6f, 0.1f, 0.9f));

        // 每段的覆盖形状（如果配了）
        if (segmentHits != null)
        {
            Color[] segmentColors =
            {
                new Color(1f, 0.85f, 0.2f, 0.55f),
                new Color(1f, 0.5f, 0.2f, 0.55f),
                new Color(1f, 0.2f, 0.2f, 0.55f),
            };

            for (int i = 0; i < segmentHits.Length; i++)
            {
                var segment = segmentHits[i];
                if (segment == null || !segment.useCustom) continue;

                DrawFan(segment.height, segment.radius, segment.angle, segment.forwardOffset,
                    segmentColors[i % segmentColors.Length]);
            }
        }

        // 技能
        if (skillHits == null) return;

        Color[] colors =
        {
            new Color(0.3f, 0.9f, 1f, 0.9f),
            new Color(1f, 0.35f, 0.75f, 0.9f),
            new Color(0.6f, 1f, 0.4f, 0.9f),
        };

        for (int i = 0; i < skillHits.Length; i++)
        {
            var skillHit = skillHits[i];
            if (skillHit == null) continue;

            DrawFan(skillHit.height, skillHit.radius, skillHit.angle, skillHit.forwardOffset,
                colors[i % colors.Length]);
        }
    }

    private void DrawFan(float fanHeight, float fanRadius, float fanAngle, float fanForwardOffset, Color color)
    {
        Vector3 origin = transform.position + Vector3.up * fanHeight;
        Vector3 forward = transform.forward;
        float reach = fanRadius + fanForwardOffset;

        Gizmos.color = color;

        int steps = 24;
        float half = fanAngle * 0.5f;
        Vector3 prev = Vector3.zero;

        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-half, half, i / (float)steps);
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * forward;
            Vector3 point = origin + dir * reach;

            if (i > 0)
            {
                Gizmos.DrawLine(prev, point);
                Gizmos.DrawLine(origin, point);   // 同时画半径线，扇形更立体
            }

            prev = point;
        }

        // 内圈：表示 forwardOffset 那一段
        if (fanForwardOffset > 0.01f)
        {
            Gizmos.color = new Color(color.r, color.g, color.b, 0.35f);
            Gizmos.DrawWireSphere(origin, fanForwardOffset);
        }
    }
}
