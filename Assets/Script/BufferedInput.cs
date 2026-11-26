using UnityEngine;

/// <summary>可缓冲的输入意图。</summary>
public enum InputAction
{
    None = 0,
    Attack = 1,
    Skill1 = 2,
    Skill2 = 3,
    Dodge = 4,
    Jump = 5,
}

/// <summary>
/// 统一输入缓冲：只保留一个待执行意图，后按的覆盖先按的。
/// 规则：记录按下时刻 → 每帧由各个系统尝试消费 → 超过窗口没人消费就丢弃。
/// 这样就天然实现了「空中按 1 又按闪避，落地只会闪避」。
/// </summary>
public sealed class BufferedInput : MonoBehaviour
{
    [SerializeField, Min(0.01f), Tooltip("输入缓冲窗口（秒）")]
    private float bufferWindow = 0.2f;

    private InputAction _action = InputAction.None;
    private int _payload;
    private float _pressedAt = float.NegativeInfinity;

    /// <summary>当前待执行的意图（已过期的返回 None）。</summary>
    public InputAction Pending
    {
        get
        {
            if (_action == InputAction.None) return InputAction.None;
            return Time.time - _pressedAt <= bufferWindow ? _action : InputAction.None;
        }
    }

    /// <summary>压入一个意图，覆盖之前未执行的。</summary>
    public void Push(InputAction action, int payload = 0)
    {
        _action = action;
        _payload = payload;
        _pressedAt = Time.time;
    }

    /// <summary>尝试消费指定类型的意图；类型不匹配或已过期都返回 false。</summary>
    public bool TryConsume(InputAction action, out int payload)
    {
        payload = 0;

        if (Pending != action) return false;

        payload = _payload;
        Clear();
        return true;
    }

    public void Clear()
    {
        _action = InputAction.None;
        _payload = 0;
        _pressedAt = float.NegativeInfinity;
    }

    private void Update()
    {
        // 过期自动失效，避免一直挂着
        if (_action != InputAction.None && Time.time - _pressedAt > bufferWindow)
        {
            Clear();
        }
    }
}
