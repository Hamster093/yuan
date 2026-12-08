using System.Collections;
using Mirror;
using UnityEngine;

/// <summary>
/// 联机敌人状态：血量/死亡 SyncVar + 动画状态同步 + 客户端 AI 关闭。
/// 挂在“网络化敌人预制体”上（由 Tools/联机/生成联机敌人预制体 生成），
/// 原始 Enemy.prefab 仍用于单机，不受影响。
/// </summary>
public sealed class NetworkEnemy : NetworkBehaviour
{
    [SyncVar(hook = nameof(OnHealthSynced))]
    private float syncedHealth;

    [SyncVar(hook = nameof(OnDeadSynced))]
    private bool syncedDead;

    // 走路是 Blend Tree，状态一直是 Locomotion；必须同步 MoveX/MoveZ 才有迈步
    [SyncVar(hook = nameof(OnMoveSynced))]
    private Vector2 syncedMove;

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveZHash = Animator.StringToHash("MoveZ");

    private EnemyHealth _health;
    private Animator _animator;

    private int _lastAnimState;
    private float _nextAnimCheck;

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();

        // 和 EnemyController 一样：优先用模型子物体上的 Animator，根节点上的关掉避免抢骨骼
        var rootAnimator = GetComponent<Animator>();

        _animator = null;
        foreach (var candidate in GetComponentsInChildren<Animator>(true))
        {
            if (candidate.gameObject == gameObject) continue;
            _animator = candidate;
            break;
        }

        if (_animator != null)
        {
            if (rootAnimator != null) rootAnimator.enabled = false;
        }
        else
        {
            _animator = rootAnimator;
        }
    }

    public override void OnStartServer()
    {
        if (_health != null)
        {
            syncedHealth = _health.Current;
            syncedDead = _health.IsDead;
        }

        if (_animator != null) syncedMove = ReadMove();
    }

    public override void OnStartClient()
    {
        if (isServer) return;

        // 客户端只做表现：AI、攻击、CharacterController 全关，位置交给 NetworkTransform
        foreach (var controller in GetComponentsInChildren<EnemyController>(true)) controller.enabled = false;
        foreach (var attack in GetComponentsInChildren<EnemyAttack>(true)) attack.enabled = false;
        foreach (var character in GetComponentsInChildren<CharacterController>(true)) character.enabled = false;

        // CharacterController 关掉后敌人就没有碰撞了，客户端补一个普通胶囊碰撞体
        EnsureClientCollider();

        if (_health != null) _health.ApplySyncedHealth(syncedHealth, syncedDead);

        ApplyMove(syncedMove);
    }

    private void EnsureClientCollider()
    {
        foreach (var collider in GetComponentsInChildren<Collider>(true))
        {
            if (collider is CharacterController) continue;
            if (collider.enabled && !collider.isTrigger) return;
        }

        var character = GetComponent<CharacterController>();
        if (character == null) return;

        var capsule = gameObject.AddComponent<CapsuleCollider>();
        capsule.isTrigger = false;
        capsule.direction = 1;
        capsule.radius = Mathf.Max(0.1f, character.radius);
        capsule.height = Mathf.Max(capsule.radius * 2f, character.height);
        capsule.center = character.center;

        Debug.Log($"[NETENEMY] 客户端补碰撞体：{name}");
    }

    private void Update()
    {
        if (!isServer || _health == null) return;

        if (!Mathf.Approximately(syncedHealth, _health.Current)) syncedHealth = _health.Current;
        if (syncedDead != _health.IsDead) syncedDead = _health.IsDead;

        if (_animator == null || Time.time < _nextAnimCheck) return;

        _nextAnimCheck = Time.time + 0.05f;

        // 移动参数每 0.05s 同步一次，走路 Blend Tree 才会动
        Vector2 move = ReadMove();
        if ((syncedMove - move).sqrMagnitude > 0.0025f) syncedMove = move;

        var info = _animator.IsInTransition(0)
            ? _animator.GetNextAnimatorStateInfo(0)
            : _animator.GetCurrentAnimatorStateInfo(0);

        int hash = info.shortNameHash;
        if (hash == 0 || hash == _lastAnimState) return;

        _lastAnimState = hash;
        RpcAnimState(hash);
    }

    private Vector2 ReadMove()
    {
        if (_animator == null) return Vector2.zero;

        return new Vector2(_animator.GetFloat(MoveXHash), _animator.GetFloat(MoveZHash));
    }

    private void ApplyMove(Vector2 move)
    {
        if (_animator == null) return;

        _animator.SetFloat(MoveXHash, move.x);
        _animator.SetFloat(MoveZHash, move.y);
    }

    private void OnMoveSynced(Vector2 oldValue, Vector2 newValue)
    {
        if (isServer) return;

        ApplyMove(newValue);
    }

    [ClientRpc]
    private void RpcAnimState(int stateHash)
    {
        if (isServer || _animator == null) return;
        if (!_animator.HasState(0, stateHash)) return;

        _animator.CrossFadeInFixedTime(stateHash, 0.08f, 0, 0f);
    }

    /// <summary>受击瞬间的客户端反馈，不依赖血量 SyncVar 的到达时机。</summary>
    [ClientRpc]
    private void RpcHit()
    {
        if (isServer || _health == null) return;

        _health.PlayFlash(Color.white, 0.12f);
    }

    /// <summary>服务器应用玩家上报的伤害。</summary>
    public void ServerApplyDamage(int amount, Vector3 point, Vector3 direction)
    {
        if (!isServer || _health == null || _health.IsDead) return;

        _health.TakeDamage(amount, point, direction);

        syncedHealth = _health.Current;
        if (_health.IsDead) syncedDead = true;
        else RpcHit();
    }

    /// <summary>EnemyHealth.Die 调用：服务器延迟销毁网络对象。</summary>
    public void ServerOnDeath()
    {
        if (!isServer) return;

        syncedDead = true;

        float delay = _health != null ? _health.DeathLingerSeconds : 2.5f;
        StartCoroutine(DestroyAfterDelay(delay));
    }

    private IEnumerator DestroyAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (isServer && gameObject != null) NetworkServer.Destroy(gameObject);
    }

    private void OnHealthSynced(float oldValue, float newValue)
    {
        if (isServer || _health == null) return;

        _health.ApplySyncedHealth(newValue, syncedDead);
    }

    private void OnDeadSynced(bool oldValue, bool newValue)
    {
        if (isServer || _health == null) return;

        _health.ApplySyncedHealth(syncedHealth, newValue);
    }
}
