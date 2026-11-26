using UnityEngine;

/// <summary>
/// 刀光控制器：把 TrailRenderer 的开关挂到攻击状态上。
/// 挂在「有 TrailRenderer 的那个物体」或它的父级都能用。
/// 只在攻击片段的指定进度区间内发射，收招立刻停，靠 Trail 自身的时间淡出。
/// </summary>
public sealed class SwordTrail : MonoBehaviour
{
    [SerializeField, Tooltip("留空则从自己和子物体里找 TrailRenderer")]
    private TrailRenderer trail;

    [SerializeField, Tooltip("留空则从父级里找 PlayerCombat")]
    private PlayerCombat combat;

    [SerializeField, Range(0f, 1f), Tooltip("攻击片段播到这里开始拖尾")]
    private float emitStart = 0.12f;

    [SerializeField, Range(0f, 1f), Tooltip("攻击片段播到这里停止拖尾")]
    private float emitEnd = 0.75f;

    [SerializeField, Tooltip("勾上后连招切换时会断开拖尾，避免两段连成一条")]
    private bool breakOnSegmentChange;

    private bool _wasEmitting;

    private void Awake()
    {
        if (trail == null) trail = GetComponentInChildren<TrailRenderer>(true);
        if (combat == null) combat = GetComponentInParent<PlayerCombat>();

        if (trail == null)
        {
            Debug.LogWarning("[SwordTrail] 没找到 TrailRenderer，组件已禁用", this);
            enabled = false;
            return;
        }

        trail.emitting = false;
    }

    private void Update()
    {
        if (trail == null || combat == null) return;

        bool shouldEmit = ShouldEmit();

        if (shouldEmit != _wasEmitting)
        {
            if (shouldEmit && breakOnSegmentChange)
            {
                trail.Clear();
            }

            trail.emitting = shouldEmit;
            _wasEmitting = shouldEmit;
        }
    }

    private bool ShouldEmit()
    {
        if (!combat.IsAttacking) return false;

        float progress = combat.AttackProgress;
        return progress >= emitStart && progress <= emitEnd;
    }
}
