using UnityEngine;

/// <summary>敌人出刀判定：扇形范围内的玩家受到伤害。</summary>
public sealed class EnemyAttack : MonoBehaviour
{
    [SerializeField, Min(0.2f)] private float radius = 1.5f;

    [SerializeField, Range(1f, 360f)] private float angle = 120f;

    [SerializeField, Min(0f), Tooltip("判定中心相对敌人的高度")]
    private float height = 1f;

    [SerializeField, Min(1)] private int damage = 8;

    [SerializeField, Tooltip("只打这一层，默认全部")]
    private LayerMask targetMask = ~0;

    [SerializeField] private bool debugLogs = true;

    /// <summary>由 EnemyController 在攻击动画的指定进度调用。</summary>
    public void Strike()
    {
        Vector3 center = transform.position + Vector3.up * height;
        Vector3 forward = transform.forward;

        var hits = Physics.OverlapSphere(center, radius, targetMask, QueryTriggerInteraction.Collide);
        int count = 0;

        // 按受击者去重：玩家可能同时有 CharacterController 和模型碰撞体
        var processed = new System.Collections.Generic.HashSet<PlayerHealth>();

        foreach (var hit in hits)
        {
            if (hit.transform.IsChildOf(transform)) continue;

            var target = hit.GetComponentInParent<PlayerHealth>();
            if (target == null) continue;
            if (!processed.Add(target)) continue;

            Vector3 to = hit.bounds.center - center;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f && Vector3.Angle(forward, to) > angle * 0.5f) continue;

            target.TakeDamage(damage, hit.bounds.ClosestPoint(center), forward);
            count++;
        }

        if (debugLogs) Debug.Log($"[ENEMY-ATK] 命中 {count}");
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = transform.position + Vector3.up * height;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(center, radius);

        Vector3 left = Quaternion.Euler(0f, -angle * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, angle * 0.5f, 0f) * transform.forward;

        Gizmos.DrawLine(center, center + left * radius);
        Gizmos.DrawLine(center, center + right * radius);
    }
}
