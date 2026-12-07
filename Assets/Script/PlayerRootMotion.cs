using UnityEngine;

/// <summary>
/// 根运动转发代理。
/// Unity 只在「挂 Animator 的那个物体」上调用 OnAnimatorMove，
/// 而 Player 在根节点、Animator 在子物体，所以需要这个脚本贴在 Animator 上，
/// 把每帧的 deltaPosition / deltaRotation 交给 Player 处理。
/// </summary>
[RequireComponent(typeof(Animator))]
public sealed class PlayerRootMotion : MonoBehaviour
{
    [SerializeField] private Player player;

    private Animator _animator;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        if (player == null) player = GetComponentInParent<Player>();
    }

    /// <summary>运行时由 PlayerCharacterView 补挂时调用。</summary>
    public void Initialize(Player owner)
    {
        player = owner;
        _animator = GetComponent<Animator>();
    }

    private void OnAnimatorMove()
    {
        if (player == null) return;
        if ((!player.UseRootMotion && !player.IsDodging) || !player.IsLocallyControlled) return;

        player.ApplyRootMotion(_animator.deltaPosition, _animator.deltaRotation);
    }
}
