using UnityEngine;

/// <summary>
/// 攻击动画事件接收器：给 Qianxiao 三段攻击加挥刀风声。
/// 动画事件函数名可用：Swing1 / Swing2 / Swing3，或 Swing(int)。
/// 运行时自动挂到当前模型的 Animator 物体上。
/// </summary>
public sealed class AttackSwingAudio : MonoBehaviour
{
    public void Swing1() => PlaySwing(1);

    public void Swing2() => PlaySwing(2);

    public void Swing3() => PlaySwing(3);

    public void Swing(int segment) => PlaySwing(segment);

    /// <summary>技能挥刀：技能 1/2 用更低的音高，避免和普攻完全一样。</summary>
    public void PlaySkillSwing(int skill)
    {
        PlaySwing(3 + Mathf.Clamp(skill, 1, 2));
    }

    public void PlaySwing(int segment)
    {
        CombatAudio.PlaySwing(transform.position, segment);
    }
}
