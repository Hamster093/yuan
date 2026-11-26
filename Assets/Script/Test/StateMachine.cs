/// <summary>极简状态机：只负责切换和转发 Tick，不关心具体状态是什么。</summary>
public sealed class StateMachine
{
    public IState Current { get; private set; }

    public void Change(IState next)
    {
        if (next == null || ReferenceEquals(next, Current)) return;

        Current?.Exit();
        Current = next;
        Current?.Enter();
    }

    public void Tick()
    {
        Current?.Update();
    }
}
