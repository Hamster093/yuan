using UnityEngine;

/// <summary>
/// 攻击自动锁定：起手选目标并做有限角度的平滑转向，攻击前段做有限角速度的软追踪。
/// 纯静态工具，由 PlayerCombat 调用。
/// </summary>
public static class AttackTargeting
{
    /// <summary>
    /// 选一个目标：优先保持当前目标，否则选距离最近且在正前方夹角内的敌人。
    /// </summary>
    public static EnemyHealth PickTarget(Vector3 origin, Vector3 forward, float radius, float maxAngle,
        EnemyHealth current, float keepBias)
    {
        // 当前目标仍然有效就优先留着，避免连招时左右乱甩
        if (current != null && IsValid(current, origin, forward, radius * 1.15f, maxAngle * 1.2f))
        {
            return current;
        }

        EnemyHealth best = null;
        float bestScore = float.MaxValue;

        foreach (var enemy in Object.FindObjectsOfType<EnemyHealth>())
        {
            if (!IsValid(enemy, origin, forward, radius, maxAngle)) continue;

            float distance = Vector3.Distance(origin, enemy.transform.position);

            // 稍微偏向"正前方更近"的目标：距离 + 一点点角度惩罚
            Vector3 to = enemy.transform.position - origin;
            to.y = 0f;
            float angle = Vector3.Angle(forward, to);
            float score = distance + angle * 0.02f * keepBias;

            if (score >= bestScore) continue;

            bestScore = score;
            best = enemy;
        }

        return best;
    }

    private static bool IsValid(EnemyHealth enemy, Vector3 origin, Vector3 forward, float radius, float maxAngle)
    {
        if (enemy == null || enemy.IsDead) return false;

        Vector3 to = enemy.transform.position - origin;
        to.y = 0f;

        float distance = to.magnitude;
        if (distance > radius) return false;
        if (distance < 0.01f) return true;

        return Vector3.Angle(forward, to) <= maxAngle;
    }

    /// <summary>瞬间转向目标（只转 Y 轴）。</summary>
    public static void FaceInstant(Transform self, Transform target)
    {
        Vector3 to = target.position - self.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return;

        self.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
    }

    /// <summary>以有限角速度朝目标转（只转 Y 轴）。</summary>
    public static void FaceSoft(Transform self, Transform target, float degreesPerSecond, float deltaTime)
    {
        Vector3 to = target.position - self.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
        self.rotation = Quaternion.RotateTowards(self.rotation, look, degreesPerSecond * deltaTime);
    }
}
