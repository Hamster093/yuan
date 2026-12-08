using Mirror;
using UnityEngine;

/// <summary>
/// 最小动画同步：广播“当前 Animator 状态名哈希 + 是否接地”，远端 CrossFade 到同一状态。
///
/// 为什么同步状态而不是给每个技能写 RPC：
///   PlayerCombat 里的动作入口很多（Attack1~7 / Skill1/2 / DashAttack /
///   UpperAttack / Dodge 全是 CrossFade），逐个加 RPC 既散又容易漏；
///   状态哈希一次覆盖全部动作，以后加新招式也不用改同步层。
///
/// 为什么还要同步 IsGrounded：
///   控制器里 Jump/JumpAir/JumpLand/Locomotion 的自动转移都依赖 IsGrounded，
///   远端如果恒为 true，JumpAir 会立刻被切到 JumpLand，表现为“空中抽搐”。
///   这里把 grounded 和状态一起发，远端先写 Bool 再 CrossFade。
///
/// 只在状态或 grounded 变化时发，移动时不产生流量。
/// 纯服务器也要应用一次，否则服务器观察相机看不到客户端角色的攻击。
/// 远端控制器里没有这个状态（换了角色/控制器不同）时静默跳过。
/// </summary>
public sealed partial class Player
{
    private const float RemoteAnimFade = 0.06f;

    private int _lastSentAnimState;
    private int _lastRemoteAnimState;

    private bool _lastSentGrounded;
    private bool _lastRemoteGrounded = true;

    /// <summary>换角色/换控制器后调用：旧状态哈希在新控制器里可能不存在，需要重新同步。</summary>
    internal void ResetAnimSyncState()
    {
        _lastSentAnimState = 0;
        _lastRemoteAnimState = 0;

        // 强制下一次把 grounded 也重发一遍
        _lastSentGrounded = !_isGrounded;
        _lastRemoteGrounded = !_isGrounded;
    }

    private void UpdateAnimatorSync()
    {
        if (animator == null || !IsLocallyControlled) return;

        // 单机 / 直连 GameScenes 调试时没有 NetworkClient/NetworkServer，
        // 发 Command 会报 "called on Player without an active client"。
        if (!NetworkClient.active && !NetworkServer.active) return;

        // 过渡刚开始时当前状态还是旧的，取目标状态才能及时广播
        var info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);

        int stateHash = info.shortNameHash;
        bool grounded = _isGrounded;

        bool stateChanged = stateHash != 0 && stateHash != _lastSentAnimState;
        bool groundedChanged = grounded != _lastSentGrounded;

        if (!stateChanged && !groundedChanged) return;

        if (stateChanged) _lastSentAnimState = stateHash;
        _lastSentGrounded = grounded;

        CmdSyncAnimState(stateHash, grounded);
    }

    [Command(channel = Channels.Reliable)]
    private void CmdSyncAnimState(int stateHash, bool grounded)
    {
        // 纯服务器没有本地客户端，ClientRpc 不会在服务器上执行；
        // 这里先给服务器自己的实例应用一次，观察相机才能看到远端角色出招。
        if (!isLocalPlayer) ApplyRemoteAnimState(stateHash, grounded);

        RpcSyncAnimState(stateHash, grounded);
    }

    [ClientRpc(channel = Channels.Reliable, includeOwner = false)]
    private void RpcSyncAnimState(int stateHash, bool grounded)
    {
        if (isLocalPlayer) return;

        ApplyRemoteAnimState(stateHash, grounded);
    }

    private void ApplyRemoteAnimState(int stateHash, bool grounded)
    {
        if (animator == null) return;

        // 先同步接地，再切状态：否则控制器会用旧的 true 把 JumpAir 立刻切到 JumpLand
        if (grounded != _lastRemoteGrounded)
        {
            _lastRemoteGrounded = grounded;
            _isGrounded = grounded;

            if (_groundedHash != 0) animator.SetBool(_groundedHash, grounded);
        }

        if (stateHash == 0 || stateHash == _lastRemoteAnimState) return;

        // 远端没有这个状态就跳过，避免 Animator 报错
        if (!animator.HasState(0, stateHash)) return;

        _lastRemoteAnimState = stateHash;
        animator.CrossFadeInFixedTime(stateHash, RemoteAnimFade, 0, 0f);
    }
}
