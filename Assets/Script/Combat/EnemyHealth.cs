using System;
using UnityEngine;

/// <summary>敌人血量与受击表现：闪白、硬直、死亡。</summary>
public sealed class EnemyHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1f)] private float maxHealth = 80f;

    [SerializeField, Min(0f), Tooltip("受击后的硬直时间")]
    private float staggerTime = 0.35f;

    [SerializeField, Tooltip("死亡后多久销毁")]
    private float deathLinger = 2.5f;

    [SerializeField, Tooltip("受击时闪白的强度")]
    private float flashIntensity = 6f;

    [SerializeField] private bool debugLogs;

    public event Action<float, float> HealthChanged;
    public event Action Died;

    public float Current => _current;
    public float Max => maxHealth;
    public bool IsDead { get; private set; }
    public bool IsStaggered => Time.time < _staggerUntil;

    /// <summary>霸体：为真时受击不进入硬直（攻击动作会完整播完）。</summary>
    public bool SuperArmor { get; set; }

    private float _current;
    private float _staggerUntil;
    private float _flashUntil;

    private Renderer[] _renderers;
    private MaterialPropertyBlock _block;
    private Color[] _baseColors;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _current = maxHealth;
        _renderers = GetComponentsInChildren<Renderer>(true);
        _block = new MaterialPropertyBlock();
        _baseColors = new Color[_renderers.Length];
    }

    private void OnEnable()
    {
        EnemyRegistry.Register(this);
    }

    private void OnDisable()
    {
        EnemyRegistry.Unregister(this);
    }

    private void Start()
    {
        HealthChanged?.Invoke(_current, maxHealth);
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (IsDead) return;

        _current = Mathf.Max(0f, _current - amount);
        if (!SuperArmor) _staggerUntil = Time.time + staggerTime;
        _flashUntil = Time.time + 0.12f;

        HealthChanged?.Invoke(_current, maxHealth);

        // 轻微击退
        var controller = GetComponent<CharacterController>();
        if (controller != null && controller.enabled)
        {
            controller.Move(hitDirection.normalized * 0.25f);
        }

        if (debugLogs) Debug.Log($"[ENEMY] 受到 {amount} 伤害，剩余 {_current:0}/{maxHealth:0}");

        if (_current <= 0f) Die();
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke();

        // 对外广播，副本/UI 通过计数判断是否清场
        CombatEvents.RaiseEnemyDied(this);

        if (debugLogs) Debug.Log("[ENEMY] 死亡");

        Destroy(gameObject, deathLinger);
    }

    /// <summary>受击击退：沿方向推一段距离（走 CharacterController，不会穿墙）。</summary>
    public void ApplyKnockback(Vector3 direction, float distance)
    {
        if (IsDead || distance <= 0f) return;

        var controller = GetComponent<CharacterController>();
        if (controller == null || !controller.enabled) return;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        controller.Move(direction.normalized * distance);
    }

    private void LateUpdate()
    {
        bool flashing = Time.time < _flashUntil;

        if (!flashing && !WasFlashing) return;
        WasFlashing = flashing;

        foreach (var renderer in _renderers)
        {
            if (renderer == null) continue;

            renderer.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, flashing ? Color.white * flashIntensity : Color.black);
            renderer.SetPropertyBlock(_block);
        }
    }

    private bool WasFlashing { get; set; }
}
