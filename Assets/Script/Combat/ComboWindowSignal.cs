using UnityEngine;

/// <summary>
/// 连段窗口信号：挂在"有 Animator 的物体"上，用动画事件开关控制器的 Bool 参数（默认 OnAttack）。
///
/// 在攻击片段里打两个事件：
///   到"可以接下一段"的那一帧 → 方法名 ComboOpen
///   离开窗口的那一帧           → 方法名 ComboClose
///
/// PlayerCombat 会读这个 Bool：为真时，缓冲里的攻击立刻接下一段。
/// </summary>
public sealed class ComboWindowSignal : MonoBehaviour
{
    [SerializeField, Tooltip("要控制的 Bool 参数名，必须和 PlayerCombat 上的 Combo Window Parameter 一致")]
    private string parameterName = "OnAttack";

    private Animator _animator;
    private int _hash;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _hash = Animator.StringToHash(parameterName);
    }

    /// <summary>动画事件：连段窗口打开。</summary>
    public void ComboOpen()
    {
        Set(true);
    }

    /// <summary>动画事件：连段窗口关闭。</summary>
    public void ComboClose()
    {
        Set(false);
    }

    private void Set(bool value)
    {
        if (_animator == null) return;
        if (_hash == 0) _hash = Animator.StringToHash(parameterName);

        _animator.SetBool(_hash, value);
    }
}
