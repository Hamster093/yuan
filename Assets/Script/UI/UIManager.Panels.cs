using UnityEngine;

/// <summary>
/// UIManager 的"按类型打开"扩展。
///
/// 目的：面板之间不再靠序列化引用互相接线（那种引用一断就静默失效），
/// 改成「按钮 → Open&lt;T&gt;() → 按类型找面板」。
///
/// 解析顺序：
///   1. 已注册的面板
///   2. 场景里的实例（含未激活）
///   3. 预制体注册表（<see cref="panelPrefabs"/>）里兜底实例化一个
/// 三步都失败才报错，不再静默。
/// </summary>
public sealed partial class UIManager
{
    [SerializeField, Tooltip("面板预制体注册表：场景里找不到某个面板时，用它兜底创建")]
    private UIPanel[] panelPrefabs = new UIPanel[0];

    /// <summary>按类型打开面板；找不到会尝试创建。返回打开的面板（失败为 null）。</summary>
    public static T Open<T>() where T : UIPanel
    {
        var manager = Instance;
        if (manager == null)
        {
            Debug.LogWarning($"[UI] 场景里没有 UIManager，打不开 {typeof(T).Name}");
            return null;
        }

        var panel = manager.Resolve<T>(true);
        if (panel == null) return null;

        manager.Open(panel.PanelId);

        return panel;
    }

    /// <summary>按类型取面板（不打开）。<paramref name="createIfMissing"/> 为真时会兜底创建。</summary>
    public T Resolve<T>(bool createIfMissing) where T : UIPanel
    {
        // 1) 已注册
        foreach (var registered in _panels.Values)
        {
            if (registered is T typed && typed != null) return typed;
        }

        // 2) 场景里（包括未激活的）
        var found = FindObjectOfType<T>(true);
        if (found != null)
        {
            Register(found);
            return found;
        }

        if (!createIfMissing) return null;

        // 3) 预制体兜底
        foreach (var prefab in panelPrefabs)
        {
            if (prefab == null || !(prefab is T template)) continue;

            var instance = Instantiate(template);
            instance.name = template.name;

            Debug.LogWarning($"[UI] 场景里没有 {typeof(T).Name}，已用预制体兜底创建");

            return instance as T;
        }

        Debug.LogError($"[UI] 找不到面板 {typeof(T).Name}：场景里没有，预制体注册表里也没有配。"
                       + "把它的预制体拖进 UIManager 的 Panel Prefabs 列表即可。");

        return null;
    }
}
