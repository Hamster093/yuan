using System;

/// <summary>
/// 战斗状态服务：攻击、放技能、受伤都会调用 NotifyAction 进入战斗；
/// 之后连续一段时间没有上述行为就自动退出。
/// 只负责状态，不碰任何 UI，UI 通过事件订阅。
/// </summary>
public static class CombatState
{
    /// <summary>多久没有战斗行为就退出战斗状态（秒）。</summary>
    public static float Timeout = 10f;

    /// <summary>是否处于战斗状态。</summary>
    public static bool IsInCombat { get; private set; }

    /// <summary>进入/退出战斗时触发，参数为当前是否在战斗中。</summary>
    public static event Action<bool> Changed;

    private static float _lastActionTime = float.NegativeInfinity;

    /// <summary>记录一次战斗行为（攻击、技能、受伤等）。</summary>
    public static void NotifyAction()
    {
        _lastActionTime = UnityEngine.Time.time;
        EnsureRunner();

        if (IsInCombat) return;

        IsInCombat = true;
        Changed?.Invoke(true);
    }

    /// <summary>强制退出战斗（例如进入对话、加载场景前）。</summary>
    public static void ForceExit()
    {
        _lastActionTime = float.NegativeInfinity;

        if (!IsInCombat) return;

        IsInCombat = false;
        Changed?.Invoke(false);
    }

    private static bool _runnerCreated;

    private static void EnsureRunner()
    {
        if (_runnerCreated) return;

        _runnerCreated = true;

        var go = new UnityEngine.GameObject("[CombatStateRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<CombatStateRunner>();
    }

    /// <summary>内部驱动器：每帧检查超时。</summary>
    private sealed class CombatStateRunner : UnityEngine.MonoBehaviour
    {
        private void Update()
        {
            if (!IsInCombat) return;
            if (UnityEngine.Time.time - _lastActionTime < Timeout) return;

            ForceExit();
        }
    }
}
