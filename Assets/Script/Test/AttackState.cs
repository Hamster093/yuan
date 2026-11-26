using UnityEngine;

public sealed class AttackState : IState
{
    const float EnterGrace = 0.15f;
    const float MaxAttackDuration = 8f;

    // 推荐：给 Animator 里的攻击状态加 Tag = "Attack"，检测最稳。
    // 没加也不影响，下面用 !loop 做兜底。
    const string AttackTag = "Attack";

    private readonly ChangLiController _owner;
    private float _enteredAt;
    private bool _seenAttackClip;
    private int _segmentIndex;

    public AttackState(ChangLiController owner)
    {
        _owner = owner;
    }

    public void Enter()
    {
        _enteredAt = Time.time;
        _seenAttackClip = false;
        _segmentIndex = 0;

        // 清掉可能残留的 OnAttack，防止进入后被立刻消费
        _owner.ResetTriggers();

        _owner.BeginAttack();
        _owner.SetAttacking(true);

    }

    public void Update()
    {
        // 关键修复：每帧检测是否真正进过攻击片段，
        // 不能只在宽限期后的 IsAttackFinished 里检测。
        TrackAttackClip();

        if (_owner.AttackPressed)
        {
            _segmentIndex++;
            _owner.PrepareSegment(_segmentIndex);
            _owner.TriggerAttack();
        }

        if (IsAttackFinished())
        {
            _owner.Machine.Change(_owner.Idle);
        }
    }

    public void Exit()
    {
        // 先关 IsAttack，再清 Trigger，最后解锁朝向。
        // ResetTrigger 放在这里，而不是 Idle.Enter：
        // Exit 是攻击结束的确定时刻，语义更准确。
        _owner.SetAttacking(false);
        _owner.ResetTriggers();
        _owner.EndAttack();
    }

    /// <summary>每帧检测当前是否已经进入过攻击片段（攻击片段不循环）。</summary>
    private void TrackAttackClip()
    {
        if (_seenAttackClip) return;

        var animator = _owner.Animator;
        if (animator.IsInTransition(0)) return;

        var info = animator.GetCurrentAnimatorStateInfo(0);

        // 优先用 Tag，最稳
        if (info.IsTag(AttackTag))
        {
            _seenAttackClip = true;
            return;
        }

        // 兜底：非循环状态视为攻击片段
        if (!info.loop)
        {
            _seenAttackClip = true;
        }
    }

    private bool IsAttackFinished()
    {
        if (Time.time - _enteredAt < EnterGrace) return false;

        var animator = _owner.Animator;
        if (animator.IsInTransition(0)) return false;

        var info = animator.GetCurrentAnimatorStateInfo(0);

        // 1) 仍在攻击片段：非循环 + 当前 Tag
        bool inAttackClip = info.IsTag(AttackTag) || !info.loop;
        if (inAttackClip)
        {
            _seenAttackClip = true;
            return info.normalizedTime >= 1f;   // 攻击片段播完才算结束
        }

        // 2) 已回到非攻击片段（Idle 等循环状态）
        //    只有当确实见过攻击片段、且已经离开攻击片段，才算结束
        if (_seenAttackClip) return true;

        // 3) 从未见过攻击片段：配置问题，超时兜底
        return Time.time - _enteredAt > MaxAttackDuration;
    }
}