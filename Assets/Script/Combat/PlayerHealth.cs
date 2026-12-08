using System;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 玩家血量：受击、无敌帧、死亡与重生。挂在 Player 根节点。
///
/// 联机时服务器权威：
///   - 敌人在服务器上调用 TakeDamage
///   - 血量/死亡用 SyncVar 同步到客户端
///   - 重生位置用 ClientRpc 同步（玩家 NetworkTransform 是 ClientToServer，
///     服务器直接改 transform 不会自动发给客户端）
/// </summary>
public sealed class PlayerHealth : NetworkBehaviour, IDamageable
{
    [SerializeField, Min(1f), Tooltip("兜底最大生命：挂了 CharacterData 时以表为准")]
    private float maxHealth = 100f;

    [SerializeField, Tooltip("角色属性，留空自动取本物体；没配也照常工作")]
    private PlayerStats stats;

    [SerializeField, Min(0f), Tooltip("受击后的无敌时间")]
    private float invulnerableTime = 0.5f;

    [SerializeField, Tooltip("死亡后多久在出生点重生")]
    private float respawnDelay = 2f;

    [SerializeField] private bool debugLogs;

    public event Action<float, float> HealthChanged;   // (current, max)
    public event Action Died;

    [SyncVar(hook = nameof(OnHealthSynced))]
    private float syncedHealth;

    [SyncVar(hook = nameof(OnDeadSynced))]
    private bool syncedDead;

    /// <summary>当前最大生命：优先读数据表，没配表用预制体上的值。</summary>
    public float Max => stats != null && stats.MaxHealth > 0f ? stats.MaxHealth : maxHealth;

    public float Current => _current;
    public bool IsDead { get; private set; }

    /// <summary>只有本地玩家（或单机）才播受击/死亡反馈和刷新 HUD。</summary>
    private bool IsLocalFeedback => isLocalPlayer || (!NetworkClient.active && !NetworkServer.active);

    private float _current;
    private float _invulnerableUntil;
    private Vector3 _spawnPoint;
    private Quaternion _spawnRotation;
    private Player _player;
    private CharacterController _controller;

    private void Awake()
    {
        if (stats == null) stats = GetComponent<PlayerStats>();

        _current = Max;
        _spawnPoint = transform.position;
        _spawnRotation = transform.rotation;
        _player = GetComponent<Player>();
        _controller = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 换场景后玩家会被放到新场景的位置，重生点跟着更新
        if (!isServer) return;

        _spawnPoint = transform.position;
        _spawnRotation = transform.rotation;
    }

    public override void OnStartServer()
    {
        _current = Max;
        IsDead = false;

        syncedHealth = _current;
        syncedDead = false;
    }

    public override void OnStartClient()
    {
        if (isServer) return;

        _current = Mathf.Clamp(syncedHealth, 0f, Max);
        IsDead = syncedDead;

        if (!IsLocalFeedback) return;

        HealthChanged?.Invoke(_current, Max);

        if (IsDead) GameAudio.PlayDeath();
    }

    private void Start()
    {
        if (IsLocalFeedback) HealthChanged?.Invoke(_current, Max);
    }

    public void TakeDamage(int damage, Vector3 point, Vector3 normal)
    {
        // 客户端只做表现，伤害由服务器结算
        if (NetworkClient.active && !isServer) return;

        if (IsDead) return;
        if (Time.time < _invulnerableUntil) return;
        if (_player != null && _player.IsInvulnerable) return;

        // 防御减伤在受击方结算；没配表时防御为 0，数值与改造前一致
        int finalDamage = DamageCalculator.ApplyDefense(damage, stats != null ? stats.Defense : 0f);

        _current = Mathf.Max(0f, _current - finalDamage);
        _invulnerableUntil = Time.time + invulnerableTime;

        // 挨打也算战斗行为，HUD 会重新出现
        CombatState.NotifyAction();

        syncedHealth = _current;

        HealthChanged?.Invoke(_current, Max);

        if (debugLogs) Debug.Log($"[PLAYER] 受到 {finalDamage} 伤害，剩余 {_current:0}/{Max:0}");

        if (_current <= 0f) Die();
        else GameAudio.PlayHurt();
    }

    /// <summary>读档/调试用：直接设置当前血量，不走伤害与无敌帧流程。</summary>
    public void RestoreHealth(float value)
    {
        if (NetworkClient.active && !isServer) return;

        IsDead = false;
        _current = Mathf.Clamp(value, 0f, Max);
        _invulnerableUntil = 0f;

        if (isServer)
        {
            syncedHealth = _current;
            syncedDead = false;
        }

        HealthChanged?.Invoke(_current, Max);
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke();
        GameAudio.PlayDeath();

        if (isServer)
        {
            syncedHealth = 0f;
            syncedDead = true;
        }

        if (debugLogs) Debug.Log("[PLAYER] 死亡");

        Invoke(nameof(Respawn), respawnDelay);
    }

    private void Respawn()
    {
        if (NetworkClient.active && !isServer) return;

        IsDead = false;
        _current = Max;
        _invulnerableUntil = Time.time + 1f;

        bool wasEnabled = _controller != null && _controller.enabled;
        if (_controller != null) _controller.enabled = false;

        transform.SetPositionAndRotation(_spawnPoint, _spawnRotation);

        if (_controller != null) _controller.enabled = wasEnabled;

        if (isServer)
        {
            syncedDead = false;
            syncedHealth = _current;
            RpcRespawn(_spawnPoint, _spawnRotation);
        }

        HealthChanged?.Invoke(_current, Max);

        if (debugLogs) Debug.Log("[PLAYER] 重生");
    }

    [ClientRpc]
    private void RpcRespawn(Vector3 position, Quaternion rotation)
    {
        // 服务器已经在 Respawn 里摆好位置
        if (isServer) return;

        bool wasEnabled = _controller != null && _controller.enabled;
        if (_controller != null) _controller.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        if (_controller != null) _controller.enabled = wasEnabled;

        IsDead = false;
        _current = Max;

        if (IsLocalFeedback) HealthChanged?.Invoke(_current, Max);
    }

    private void OnHealthSynced(float oldValue, float newValue)
    {
        if (isServer) return;

        float previous = _current;
        _current = Mathf.Clamp(newValue, 0f, Max);

        if (!IsLocalFeedback) return;

        if (_current < previous)
        {
            CombatState.NotifyAction();
            if (_current > 0f) GameAudio.PlayHurt();
        }

        HealthChanged?.Invoke(_current, Max);
    }

    private void OnDeadSynced(bool oldValue, bool newValue)
    {
        if (isServer) return;

        IsDead = newValue;

        if (!newValue || !IsLocalFeedback) return;

        Died?.Invoke();
        GameAudio.PlayDeath();
    }
}
