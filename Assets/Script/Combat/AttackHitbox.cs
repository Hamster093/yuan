using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 攻击伤害盒子：挂在你自己摆好的 BoxCollider 子物体上。
/// 到指定进度时自动开启一小段时间，期间检测重叠并结算伤害，每个目标只打一次。
/// 位置完全由你在编辑器里摆（可以挂到手骨骼上跟着刀走）。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public sealed class AttackHitbox : MonoBehaviour
{
    public enum Source
    {
        AttackSegment,
        Skill,
    }

    [Header("归属")]
    [SerializeField, Tooltip("这段伤害属于普通攻击还是技能")]
    private Source source = Source.AttackSegment;

    [SerializeField, Min(0), Tooltip("普攻：第几段（0 = 第一段）；技能：编号（1 = Skill1）")]
    private int index;

    [Header("时机")]
    [SerializeField, Range(0f, 1f), Tooltip("动作播到这个进度时开启")]
    private float time = 0.3f;

    [SerializeField, Min(0.01f), Tooltip("持续多少秒（按真实时间）")]
    private float activeDuration = 0.12f;

    [Header("伤害")]
    [SerializeField, Min(1)] private int damage = 10;

    [Tooltip("只打这些层，建议单独建一个 HitBox 层")]
    [SerializeField] private LayerMask targetMask = ~0;

    [SerializeField, Min(0f)] private float knockback = 0.35f;

    [SerializeField, Tooltip("命中火花，留空则不生成")]
    private GameObject sparkPrefab;

    [SerializeField] private bool debugLogs;

    private BoxCollider _box;
    private PlayerCombat _combat;
    private readonly HashSet<IDamageable> _hitThisActivation = new HashSet<IDamageable>();

    private bool _active;
    private float _deactivateAt;
    private bool _feedbackPlayed;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _box.isTrigger = true;
        _combat = GetComponentInParent<PlayerCombat>();
    }

    private void Update()
    {
        if (_combat == null) return;

        float progress = CurrentProgress(out bool matches);

        if (!_active)
        {
            if (matches && progress >= time) Activate();
            return;
        }

        if (Time.time >= _deactivateAt)
        {
            Deactivate();
            return;
        }

        ProcessOverlaps();
    }

    private float CurrentProgress(out bool matches)
    {
        matches = false;

        if (source == Source.AttackSegment)
        {
            if (!_combat.IsAttacking || _combat.CurrentSegment != index) return 0f;

            matches = true;
            return _combat.AttackProgress;
        }

        if (_combat.CurrentSkill != index) return 0f;

        matches = true;
        return _combat.CurrentStateProgress;
    }

    private void Activate()
    {
        _active = true;
        _deactivateAt = Time.time + activeDuration;
        _feedbackPlayed = false;
        _hitThisActivation.Clear();

        if (debugLogs)
        {
            Debug.Log($"[HITBOX] 开启 {name}（{source} {index}）");
        }

        // 开启当帧就检测一次，避免错过太快的一帧
        ProcessOverlaps();
    }

    private void Deactivate()
    {
        _active = false;

        if (debugLogs) Debug.Log($"[HITBOX] 关闭 {name} 本次命中 {_hitThisActivation.Count}");
    }

    private void ProcessOverlaps()
    {
        Vector3 center = _box.transform.TransformPoint(_box.center);
        Vector3 halfExtents = Vector3.Scale(_box.size * 0.5f, Abs(_box.transform.lossyScale));
        Quaternion rotation = _box.transform.rotation;

        var hits = Physics.OverlapBox(center, halfExtents, rotation, targetMask, QueryTriggerInteraction.Collide);

        foreach (var other in hits)
        {
            if (other.transform.IsChildOf(_combat.transform)) continue;

            var damageable = other.GetComponentInParent<IDamageable>();
            if (damageable == null) continue;
            if (!_hitThisActivation.Add(damageable)) continue;

            Vector3 point = other.bounds.ClosestPoint(center);
            Vector3 direction = (other.bounds.center - center);
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            direction.Normalize();

            CombatNetwork.ApplyDamage(damageable, damage, point, direction, this);

            if (damageable is EnemyHealth enemy)
            {
                enemy.ApplyKnockback(direction, knockback);
                DamagePopup.Spawn(point + Vector3.up * 0.2f, damage);
            }

            if (sparkPrefab != null)
            {
                var spark = Instantiate(sparkPrefab, point, Quaternion.LookRotation(-direction));
                Destroy(spark, 0.8f);
            }

            if (!_feedbackPlayed)
            {
                _feedbackPlayed = true;
                HitStop.Play();
                CameraShake.ShakeMain(0.25f);
            }

            if (debugLogs) Debug.Log($"[HITBOX] 命中 {other.name} 造成 {damage}");
        }
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
