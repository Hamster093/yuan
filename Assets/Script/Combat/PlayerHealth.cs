using System;
using UnityEngine;

/// <summary>玩家血量：受击、无敌帧、死亡与重生。挂在 Player 根节点。</summary>
public sealed class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    [SerializeField, Min(0f), Tooltip("受击后的无敌时间")]
    private float invulnerableTime = 0.5f;

    [SerializeField, Tooltip("死亡后多久在出生点重生")]
    private float respawnDelay = 2f;

    [SerializeField] private bool debugLogs;

    public event Action<float, float> HealthChanged;   // (current, max)
    public event Action Died;

    public float Current => _current;
    public float Max => maxHealth;
    public bool IsDead { get; private set; }

    private float _current;
    private float _invulnerableUntil;
    private Vector3 _spawnPoint;
    private Quaternion _spawnRotation;
    private Player _player;
    private CharacterController _controller;

    private void Awake()
    {
        _current = maxHealth;
        _spawnPoint = transform.position;
        _spawnRotation = transform.rotation;
        _player = GetComponent<Player>();
        _controller = GetComponent<CharacterController>();
    }

    private void Start()
    {
        HealthChanged?.Invoke(_current, maxHealth);
    }

    public void TakeDamage(int damage, Vector3 point, Vector3 normal)
    {
        if (IsDead) return;
        if (Time.time < _invulnerableUntil) return;
        if (_player != null && _player.IsInvulnerable) return;

        _current = Mathf.Max(0f, _current - damage);
        _invulnerableUntil = Time.time + invulnerableTime;

        // 挨打也算战斗行为，HUD 会重新出现
        CombatState.NotifyAction();

        HealthChanged?.Invoke(_current, maxHealth);

        if (debugLogs) Debug.Log($"[PLAYER] 受到 {damage} 伤害，剩余 {_current:0}/{maxHealth:0}");

        if (_current <= 0f) Die();
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke();

        if (debugLogs) Debug.Log("[PLAYER] 死亡");

        Invoke(nameof(Respawn), respawnDelay);
    }

    private void Respawn()
    {
        IsDead = false;
        _current = maxHealth;
        _invulnerableUntil = Time.time + 1f;

        bool wasEnabled = _controller != null && _controller.enabled;
        if (_controller != null) _controller.enabled = false;

        transform.SetPositionAndRotation(_spawnPoint, _spawnRotation);

        if (_controller != null) _controller.enabled = wasEnabled;

        HealthChanged?.Invoke(_current, maxHealth);

        if (debugLogs) Debug.Log("[PLAYER] 重生");
    }
}
