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

    [SerializeField, Tooltip("切换时是否走黑屏过渡")]
    private bool useFade = true;

    private readonly Dictionary<string, GameObject> _instances = new Dictionary<string, GameObject>();

    private void Awake()
    {
        if (modelRoot == null) modelRoot = transform;
        if (stats == null) stats = GetComponent<PlayerStats>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
    }

    private void OnEnable()
    {
        CharacterRoster.Changed += OnRosterChanged;

        var current = CharacterRoster.Current;
        if (current != null) Apply(current, useFade: false);
    }

    private void OnDisable()
    {
        CharacterRoster.Changed -= OnRosterChanged;
    }

    private void OnRosterChanged(PlayableCharacter character)
    {
        if (character == null) return;

        if (useFade && ScreenFader.Ensure() != null)
        {
            ScreenFader.Ensure().PlaySwitch(() => Apply(character, useFade: false));
            return;
        }

        Apply(character, useFade: false);
    }

    /// <summary>套用角色：属性 + 控制器 + 模型。</summary>
    public void Apply(PlayableCharacter character, bool useFade)
    {
        if (character == null) return;

        if (stats != null && character.Stats != null) stats.SetData(character.Stats);

        if (character.ModelPrefab == null)
        {
            // 同一个模型换武器：只换控制器
            if (animator != null && character.Controller != null)
            {
                animator.runtimeAnimatorController = character.Controller;
            }

            return;
        }

        // 多模型：显示该角色的实例，隐藏其它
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

        if (instanceAnimator != null)
        {
            animator = instanceAnimator;

            if (character.Controller != null) instanceAnimator.runtimeAnimatorController = character.Controller;
        }
        else if (animator != null && character.Controller != null)
        {
            animator.runtimeAnimatorController = character.Controller;
        }
    }
}
