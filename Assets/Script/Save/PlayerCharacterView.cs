using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家表现层：按角色名册切换模型与动画控制器，并套用属性。
///
/// 挂在 Player 根上。modelRoot 是"模型挂点"（留空则用自身）。
/// 模型会按角色缓存实例，切回时直接复用，不重复实例化。
/// </summary>
public sealed class PlayerCharacterView : MonoBehaviour
{
    [SerializeField, Tooltip("模型挂点；留空用自身")]
    private Transform modelRoot;

    [SerializeField, Tooltip("属性目标；留空自动取")]
    private PlayerStats stats;

    [SerializeField, Tooltip("默认动画器；留空自动取")]
    private Animator animator;

    [SerializeField, Tooltip("Player 里原本的模型（如 QianXiao），切到其它角色时会被隐藏")]
    private Transform defaultModel;

    [SerializeField, Tooltip("上面那个模型对应的角色 id，切回它时直接复用，不再实例化副本")]
    private string defaultCharacterId = "character_qianxiao";

    [SerializeField, Tooltip("这些角色用武器碰撞体（动画事件）结算伤害，关掉扇形 MeleeAttack")]
    private string[] weaponHitboxCharacterIds = { "character_shorekeeper" };

    private readonly Dictionary<string, GameObject> _instances = new Dictionary<string, GameObject>();

    private Player _player;
    private bool _isLocalView;
    private bool _localBound;

    private void Awake()
    {
        if (modelRoot == null) modelRoot = transform;
        if (stats == null) stats = GetComponent<PlayerStats>();

        _player = GetComponent<Player>();

        ResolveAnimator();
        EnsureAnimatorController();
    }

    /// <summary>
    /// 取"带控制器的"Animator。模型在子物体上，根节点可能残留空 Animator，
    /// 直接 GetComponentInChildren 会拿到空的，动画就驱动不到模型。
    /// </summary>
    private void ResolveAnimator()
    {
        if (animator != null && animator.runtimeAnimatorController != null) return;

        Animator fallback = null;

        foreach (var candidate in GetComponentsInChildren<Animator>(true))
        {
            if (candidate == null) continue;

            if (candidate.runtimeAnimatorController != null)
            {
                animator = candidate;
                return;
            }

            if (fallback == null) fallback = candidate;
        }

        if (fallback != null) animator = fallback;
    }

    /// <summary>
    /// 换模型/挪节点后 Animator 容易丢控制器，这里兜一层：
    /// 没有控制器就用当前角色的；还没有就报警（否则攻击/技能会一直报错）。
    /// </summary>
    private void EnsureAnimatorController()
    {
        if (animator == null) ResolveAnimator();
        if (animator == null) return;
        if (animator.runtimeAnimatorController != null) return;

        var current = CharacterRoster.Current;

        if (current != null && current.Controller != null)
        {
            animator.runtimeAnimatorController = current.Controller;
            Debug.Log($"[CHARACTER] Animator 缺失控制器，已补上 {current.DisplayName} 的控制器");
            return;
        }

        Debug.LogWarning("[CHARACTER] Animator 没有控制器，攻击/技能状态会失效。"
                         + "请在 PlayableCharacter 里指定 Controller。", this);
    }

    private void Start()
    {
        // 网络里只有本地玩家的表现层跟本地名册；
        // 远端玩家的外观由 Player 上的角色 SyncVar 决定，不能跟着本地切人变。
        if (_player == null || _player.IsLocallyControlled)
        {
            BindLocalRoster();
        }
    }

    private void OnEnable()
    {
        if (_isLocalView) BindLocalRoster();
    }

    private void OnDisable()
    {
        CharacterRoster.Changed -= OnRosterChanged;
        _localBound = false;
    }

    /// <summary>
    /// 本地玩家绑定名册：只有本地切换角色才影响这个表现层。
    /// 由 Player.OnStartLocalPlayer 兜底调用，覆盖 Start 时 isLocalPlayer 还没就绪的情况。
    /// </summary>
    public void BindLocalRoster()
    {
        _isLocalView = true;

        if (_localBound) return;
        _localBound = true;

        CharacterRoster.Changed -= OnRosterChanged;
        CharacterRoster.Changed += OnRosterChanged;

        var current = CharacterRoster.Current;
        if (current != null) Apply(current);
    }

    private void OnRosterChanged(PlayableCharacter character)
    {
        if (character == null) return;

        // 直接换模型：不走黑屏过渡，换人当帧完成（原神式快速切换）
        Apply(character);
    }

    /// <summary>
    /// 伤害模式：守岸人用武器碰撞体（动画事件开窗），关掉扇形 MeleeAttack；
    /// 其它角色保持原来的扇形判定。
    /// </summary>
    private void ApplyDamageMode(PlayableCharacter character)
    {
        var melee = GetComponent<MeleeAttack>();

        if (melee == null) return;

        bool useWeaponHitbox = false;

        if (weaponHitboxCharacterIds != null)
        {
            foreach (var id in weaponHitboxCharacterIds)
            {
                if (id == character.CharacterId)
                {
                    useWeaponHitbox = true;
                    break;
                }
            }
        }

        melee.enabled = !useWeaponHitbox;
    }
    /// <summary>套用角色：属性 + 控制器 + 模型。</summary>
    public void Apply(PlayableCharacter character)
    {
        if (character == null) return;

        if (stats != null && character.Stats != null) stats.SetData(character.Stats);

        ApplyDamageMode(character);

        // 默认角色直接用 Player 里现成的模型，不实例化副本，
        // 否则原模型的 Animator 会被隐藏，Player 拿到禁用状态的 Animator（参数为 0）。
        if (defaultModel != null && character.CharacterId == defaultCharacterId)
        {
            defaultModel.gameObject.SetActive(true);

            foreach (var pair in _instances)
            {
                if (pair.Value != null) pair.Value.SetActive(false);
            }

            var defaultAnimator = defaultModel.GetComponentInChildren<Animator>(true);

            if (defaultAnimator != null)
            {
                animator = defaultAnimator;

                if (character.Controller != null)
                {
                    defaultAnimator.runtimeAnimatorController = character.Controller;
                }
            }

            NotifyAnimatorChanged(defaultAnimator);
            return;
        }

        if (character.ModelPrefab == null)
        {
            // 同一个模型换武器：只换控制器
            if (animator != null && character.Controller != null)
            {
                animator.runtimeAnimatorController = character.Controller;
            }

            return;
        }

        // 多模型：隐藏 Player 自带模型和其它角色实例
        if (defaultModel != null) defaultModel.gameObject.SetActive(false);

        foreach (var pair in _instances)
        {
            if (pair.Value != null) pair.Value.SetActive(false);
        }

        if (!_instances.TryGetValue(character.CharacterId, out var instance) || instance == null)
        {
            instance = Instantiate(character.ModelPrefab, modelRoot);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            _instances[character.CharacterId] = instance;
        }

        instance.SetActive(true);

        var instanceAnimator = instance.GetComponentInChildren<Animator>(true);

        if (instanceAnimator == null)
        {
            instanceAnimator = instance.AddComponent<Animator>();
            Debug.LogWarning("[CHARACTER] 模型上没有 Animator，已临时添加", instance);
        }

        animator = instanceAnimator;

        if (character.Controller != null) instanceAnimator.runtimeAnimatorController = character.Controller;

        NotifyAnimatorChanged(instanceAnimator);
    }

    /// <summary>
    /// 切完模型后必须通知 Player / PlayerCombat 换 Animator，
    /// 否则它们还在驱动上一个（已被隐藏）的 Animator：报 inactive、参数为 0。
    /// </summary>
    private void NotifyAnimatorChanged(Animator target)
    {
        if (target == null) return;

        // 根运动脚本必须和 Animator 同物体，缺了就补
        if (target.GetComponent<PlayerRootMotion>() == null)
        {
            target.gameObject.AddComponent<PlayerRootMotion>();
            Debug.Log($"[CHARACTER] 已给 {target.name} 补上 PlayerRootMotion");

            var player = GetComponent<Player>();
            var motion = target.GetComponent<PlayerRootMotion>();

            if (player != null && motion != null) motion.Initialize(player);
        }

        var owner = GetComponent<Player>();
        if (owner != null) owner.SetAnimator(target);

        var combat = GetComponent<PlayerCombat>();
        if (combat != null) combat.SetAnimator(target);

        // 动画事件 Swing1/2/3 的接收器，必须和 Animator 在同一个 GameObject 上
        if (target.GetComponent<AttackSwingAudio>() == null)
        {
            target.gameObject.AddComponent<AttackSwingAudio>();
        }
    }
}
