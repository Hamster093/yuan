/// <summary>状态机的最小接口：进入、每帧运行、退出。</summary>
public interface IState
{
    void Enter();

    void Update();

    void Exit();
}
