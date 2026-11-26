using UnityEngine;

/// <summary>
/// 武器拖尾开关：把 TrailRenderer 的发射挂到攻击 / 技能状态上。
/// 用当前动作的进度开窗，避免起手和收招时拖出一坨。
/// </summary>
public sealed class SwordTrail : MonoBehaviour
{
    [SerializeField, Tooltip("留空则从自己和子物体里找 TrailRenderer")]
    private TrailRenderer trail;

    [SerializeField, Tooltip("留空则从父级里找 PlayerCombat")]
    private PlayerCombat combat;

    [Header("Emit")]
    [SerializeField] private bool emitDuringAttacks = true;

    [SerializeField] private bool emitDuringSkills = true;

    [SerializeField, Tooltip("0 = 所有技能，1 = 只 Skill1，2 = 只 Skill2")]
    private int skillFilter;

    [SerializeField, Range(0f, 1f), Tooltip("动作播到这里开始拖尾")]
    private float emitStart = 0.12f;

    [SerializeField, Range(0f, 1f), Tooltip("动作播到这里停止拖尾")]
    private float emitEnd = 0.75f;

    [SerializeField, Tooltip("勾上后切换段数时会断开拖尾，避免两段连成一条")]
    private bool breakOnSegmentChange;

    [Header("Look")]
    [SerializeField, Tooltip("攻击时的拖尾颜色（写入材质 _TintColor）")]
    private Color attackColor = new Color(1f, 1f, 1f, 1f);

    [SerializeField, Tooltip("技能时的拖尾颜色")]
    private Color skillColor = new Color(1f, 0.15f, 0.1f, 1f);

    [SerializeField, Min(0.01f), Tooltip("拖尾存在时间（秒）")]
    private float trailTime = 0.18f;

    private bool _wasEmitting;

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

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
        trail.time = trailTime;

        ApplyColor(attackColor);
    }

    private void ApplyColor(Color c)
    {
        if (trail == null || trail.material == null) return;
        if (!trail.material.HasProperty(TintColorId)) return;

        trail.material.SetColor(TintColorId, c);
    }

    private void Update()
    {
        if (trail == null || combat == null) return;

        bool shouldEmit = ShouldEmit();

        if (shouldEmit != _wasEmitting)
        {
            if (shouldEmit && breakOnSegmentChange) trail.Clear();
            if (shouldEmit) ApplyColor(combat.CurrentSkill > 0 ? skillColor : attackColor);

            trail.emitting = shouldEmit;
            _wasEmitting = shouldEmit;
        }
    }

    private bool ShouldEmit()
    {
        if (combat.CurrentSkill > 0)
        {
            if (!emitDuringSkills) return false;
            if (skillFilter != 0 && skillFilter != combat.CurrentSkill) return false;
            return InWindow(combat.CurrentStateProgress);
        }

        if (combat.IsAttacking)
        {
            if (!emitDuringAttacks) return false;
            return InWindow(combat.AttackProgress);
        }

        return false;
    }

    private bool InWindow(float progress)
    {
        return progress >= emitStart && progress <= emitEnd;
    }
}
