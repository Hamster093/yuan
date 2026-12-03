using UnityEngine;

/// <summary>
/// 动画事件的接收器：挂在"有 Animator 的那个物体"上（角色模型根）。
///
/// Unity 的 Animation Event 只会派发给 Animator 所在 GameObject 上的组件，
/// 而武器碰撞体在剑上，所以需要这层转发：
///
///   Clip 里的动画事件：HitboxOn  → 本组件 → WeaponHitbox.EnableHitbox
///                    : HitboxOff → 本组件 → WeaponHitbox.DisableHitbox
///
/// 事件可以带一个 float 参数作为本次伤害（不填就用 WeaponHitbox 上的默认值）。
/// </summary>
public sealed class WeaponHitboxProxy : MonoBehaviour
{
    [SerializeField, Tooltip("剑上的 WeaponHitbox；留空自动在子物体里找")]
    private WeaponHitbox hitbox;

    private void Awake()
    {
        if (hitbox == null) hitbox = GetComponentInChildren<WeaponHitbox>(true);
    }

    /// <summary>动画事件：开命中窗口。</summary>
    public void HitboxOn()
    {
        Resolve();
        if (hitbox != null) hitbox.EnableHitbox();
    }

    /// <summary>动画事件：开命中窗口并指定伤害（事件里填了 float 参数时走这个）。</summary>
    public void HitboxOn(float damage)
    {
        Resolve();
        if (hitbox != null) hitbox.EnableHitbox(damage);
    }

    /// <summary>动画事件：关命中窗口。</summary>
    public void HitboxOff()
    {
        Resolve();
        if (hitbox != null) hitbox.DisableHitbox();
    }

    private void Resolve()
    {
        if (hitbox == null) hitbox = GetComponentInChildren<WeaponHitbox>(true);

        if (hitbox == null)
        {
            Debug.LogWarning("[WEAPON] 没有找到 WeaponHitbox，动画事件无效", this);
        }
    }
}
