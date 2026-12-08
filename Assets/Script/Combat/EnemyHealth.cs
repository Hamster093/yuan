using System;
using UnityEngine;

/// <summary>敌人血量与受击表现：闪白、硬直、死亡。</summary>
public sealed class EnemyHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Tooltip("稳定 id，供任务匹配；留空用物体名（去掉 Clone）")]
    private string enemyId;

    /// <summary>任务事件用：优先配置的 id，否则用去掉 (Clone) 的物体名。</summary>
    public string EnemyId
    {
        get
        {
            if (!string.IsNullOrEmpty(enemyId)) return enemyId;

            return name.Replace("(Clone)", string.Empty).Trim();
        }
    }
    [SerializeField, Tooltip("敌人数据表；留空则用下面这些兜底字段")]
    private EnemyData data;

    [SerializeField, Min(1f), Tooltip("兜底最大生命：挂了 EnemyData 时以表为准")]
    private float maxHealth = 80f;

    [SerializeField, Min(0f), Tooltip("兜底防御：挂了 EnemyData 时以表为准")]
    private float defense;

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

    /// <summary>最大生命：优先读数据表。</summary>
    public float Max => data != null ? data.MaxHealth : maxHealth;

    public bool IsDead { get; private set; }
    public bool IsStaggered => Time.time < _staggerUntil;

    /// <summary>受击硬直时长：优先读数据表。</summary>
    private float StaggerTime => data != null ? data.StaggerTime : staggerTime;

    /// <summary>死亡后销毁延迟：优先读数据表。</summary>
    private float DeathLinger => data != null ? data.DeathLinger : deathLinger;

    /// <summary>网络同步时服务器要用同一个销毁延迟。</summary>
    public float DeathLingerSeconds => DeathLinger;

    /// <summary>闪白强度：优先读数据表。</summary>
    private float FlashIntensity => data != null ? data.FlashIntensity : flashIntensity;

    /// <summary>防御减伤：优先读数据表。</summary>
    public float Defense => data != null ? data.Defense : defense;

    /// <summary>霸体：为真时受击不进入硬直（攻击动作会完整播完）。</summary>
    public bool SuperArmor { get; set; }

    private float _current;
    private float _staggerUntil;
    private float _flashUntil;
    private Color _flashColor = Color.white;

    private Vector3 _knockbackVelocity;
    private float _knockbackDecay = 16f;

    private Renderer[] _renderers;
    private MaterialPropertyBlock _block;
    private Color[] _baseColors;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        _current = Max;
        _renderers = GetComponentsInChildren<Renderer>(true);
        _block = new MaterialPropertyBlock();
        _baseColors = new Color[_renderers.Length];

        // 角色的材质是 Standard，默认没开 _EMISSION；不开的话 SetColor(_EmissionColor) 不会发光。
        foreach (var renderer in _renderers)
        {
            if (renderer == null) continue;

            var materials = renderer.materials;

            if (materials == null) continue;

            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];

                if (material == null || !material.HasProperty(EmissionId)) continue;

                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }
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
        HealthChanged?.Invoke(_current, Max);
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        // 联机敌人：客户端只做表现，伤害由服务器结算
        var networked = GetComponent<NetworkEnemy>();
        if (networked != null && !networked.isServer) return;

        if (IsDead) return;

        // 防御减伤在受击方结算；表里没配防御时为 0，数值与改造前一致
        int finalDamage = DamageCalculator.ApplyDefense(amount, Defense);

        _current = Mathf.Max(0f, _current - finalDamage);
        if (!SuperArmor) _staggerUntil = Time.time + StaggerTime;
        PlayFlash(Color.white, 0.12f);

        HealthChanged?.Invoke(_current, Max);

        if (debugLogs) Debug.Log($"[ENEMY] 受到 {finalDamage} 伤害，剩余 {_current:0}/{Max:0}");

        if (_current <= 0f) Die();
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke();
        GameAudio.PlayDeath();

        // 对外广播，副本/UI 通过计数判断是否清场
        Debug.Log($"[COMBAT] 敌人死亡：{name}", this);
        CombatEvents.RaiseEnemyDied(this);

        if (debugLogs) Debug.Log("[ENEMY] 死亡");

        var networked = GetComponent<NetworkEnemy>();

        if (networked != null)
        {
            // 服务器延迟销毁网络对象；客户端靠 SyncVar 播放死亡表现，不自己 Destroy
            networked.ServerOnDeath();
            return;
        }

        Destroy(gameObject, DeathLinger);
    }

    /// <summary>客户端收到服务器血量/死亡后应用表现。</summary>
    public void ApplySyncedHealth(float current, bool dead)
    {
        float previous = _current;

        _current = Mathf.Clamp(current, 0f, Max);
        if (_current < previous) PlayFlash(Color.white, 0.12f);

        HealthChanged?.Invoke(_current, Max);

        if (!dead || IsDead) return;

        IsDead = true;
        Died?.Invoke();
        GameAudio.PlayDeath();
        CombatEvents.RaiseEnemyDied(this);

        Debug.Log($"[COMBAT] 敌人死亡：{name}", this);
    }

    /// <summary>受击击退：沿方向推一段距离（走 CharacterController，不会穿墙）。</summary>
    public void ApplyKnockback(Vector3 direction, float distance)
    {
        ApplyKnockback(direction, distance, 0.18f);
    }

    /// <summary>
    /// 受击击退：速度按指数衰减，总位移约等于 distance，duration 内基本走完。
    /// 比一次性 Move(distance) 更像"被击退"，也不会瞬移。
    /// </summary>
    public void ApplyKnockback(Vector3 direction, float distance, float duration)
    {
        if (IsDead || distance <= 0f) return;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;

        // v0 / decay = 总位移；decay = 3 / duration 时约 95% 在 duration 内走完
        _knockbackDecay = 3f / Mathf.Max(0.05f, duration);
        _knockbackVelocity = direction.normalized * (distance * _knockbackDecay);
    }

    private void Update()
    {
        if (_knockbackVelocity.sqrMagnitude <= 0.0004f)
        {
            _knockbackVelocity = Vector3.zero;
            return;
        }

        var controller = GetComponent<CharacterController>();

        if (controller == null || !controller.enabled)
        {
            _knockbackVelocity = Vector3.zero;
            return;
        }

        controller.Move(_knockbackVelocity * Time.deltaTime);
        _knockbackVelocity *= Mathf.Exp(-_knockbackDecay * Time.deltaTime);
    }

    /// <summary>受击闪白/暴击闪光。颜色和时长可由命中方覆盖。</summary>
    public void PlayFlash(Color color, float duration)
    {
        _flashColor = color;
        _flashUntil = Time.time + Mathf.Max(0.01f, duration);
        WasFlashing = false;
    }

    private void LateUpdate()
    {
        bool flashing = Time.time < _flashUntil;

        if (!flashing && !WasFlashing) return;
        WasFlashing = flashing;

        Color emission = flashing ? _flashColor * FlashIntensity : Color.black;

        foreach (var renderer in _renderers)
        {
            if (renderer == null) continue;

            renderer.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, emission);
            renderer.SetPropertyBlock(_block);
        }
    }

    private bool WasFlashing { get; set; }
}
