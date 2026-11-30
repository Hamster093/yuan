using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 物品总表：把所有 ItemData 收在一个资产里，按 id 查。
/// 存档只存 id，读档/UI 显示时用它还原成 ItemData。
///
/// 用法：建一个 ItemDatabase 资产，把物品资产拖进列表。
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Game/物品总表", order = 3)]
public sealed class ItemDatabase : ScriptableObject
{
    [SerializeField] private List<ItemData> items = new List<ItemData>();

    private Dictionary<string, ItemData> _lookup;

    public IReadOnlyList<ItemData> All => items;

    /// <summary>按 id 查物品；查不到返回 null（例如存档里的物品已被删除）。</summary>
    public ItemData Find(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;

        EnsureLookup();

        return _lookup.TryGetValue(itemId, out var item) ? item : null;
    }

    private void EnsureLookup()
    {
        if (_lookup != null) return;

        _lookup = new Dictionary<string, ItemData>(items.Count);

        foreach (var item in items)
        {
            if (item == null || string.IsNullOrEmpty(item.ItemId)) continue;

            // 同一个 id 配了两个资产时保留第一个并报错，避免存档指向不确定
            if (_lookup.ContainsKey(item.ItemId))
            {
                Debug.LogError($"[ITEM] 物品总表里有重复 id：{item.ItemId}（{item.name}）", this);
                continue;
            }

            _lookup[item.ItemId] = item;
        }
    }

    private void OnValidate()
    {
        // 编辑列表后让缓存失效
        _lookup = null;
    }
}
