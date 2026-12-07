using System;
using UnityEngine;

/// <summary>玩家血量：受击、无敌帧、死亡与重生。挂在 Player 根节点。</summary>
public sealed class PlayerHealth : MonoBehaviour, IDamageable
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

    /// <summary>当前最大生命：优先读数据表，没配表用预制体上的值。</summary>
    public float Max => stats != null && stats.MaxHealth > 0f ? stats.MaxHealth : maxHealth;

    public float Current => _current;
    public bool IsDead { get; private set; }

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

    private void Start()
    {
        HealthChanged?.Invoke(_current, Max);
    }

    public void TakeDamage(int damage, Vector3 point, Vector3 normal)
    {
        if (IsDead) return;
        if (Time.time < _invulnerableUntil) return;
        if (_player != null && _player.IsInvulnerable) return;

        // 防御减伤在受击方结算；没配表时防御为 0，数值与改造前一致
        int finalDamage = DamageCalculator.ApplyDefense(damage, stats != null ? stats.Defense : 0f);

        _current = Mathf.Max(0f, _current - finalDamage);
        _invulnerableUntil = Time.time + invulnerableTime;

        // 挨打也算战斗行为，HUD 会重新出现
        CombatState.NotifyAction();

        HealthChanged?.Invoke(_current, Max);

        if (debugLogs) Debug.Log($"[PLAYER] 受到 {finalDamage} 伤害，剩余 {_current:0}/{Max:0}");

        if (_current <= 0f) Die();
        else GameAudio.PlayHurt();
    }

    /// <summary>读档/调试用：直接设置当前血量，不走伤害与无敌帧流程。</summary>
    public void RestoreHealth(float value)
    {
        IsDead = false;
        _current = Mathf.Clamp(value, 0f, Max);
        _invulnerableUntil = 0f;

        HealthChanged?.Invoke(_current, Max);
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke();
        GameAudio.PlayDeath();

        if (debugLogs) Debug.Log("[PLAYER] 死亡");

        Invoke(nameof(Respawn), respawnDelay);
    }

    private void Respawn()
    {
        IsDead = false;
        _current = Max;
        _invulnerableUntil = Time.time + 1f;

        bool wasEnabled = _controller != null && _controller.enabled;
        if (_controller != null) _controller.enabled = false;

        transform.SetPositionAndRotation(_spawnPoint, _spawnRotation);

        if (_controller != null) _controller.enabled = wasEnabled;

        HealthChanged?.Invoke(_current, Max);

        if (debugLogs) Debug.Log("[PLAYER] 重生");
    }
}
