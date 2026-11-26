/// <summary>待机：清掉攻击标记，按下攻击键就进攻击状态。</summary>
public sealed class IdleState : IState
{
    private readonly ChangLiController _owner;

    public IdleState(ChangLiController owner)
    {
        _owner = owner;
    }

    public void Enter()
    {
        _owner.SetAttacking(false);
        _owner.ResetTriggers();
    }

    public void Update()
    {
        if (_owner.AttackPressed)
        {
            _owner.TriggerAttackEnter();     // 进入用独立 Trigger
            _owner.Machine.Change(_owner.Attack);
        }
    }

    public void Exit()
    {
    }
}
