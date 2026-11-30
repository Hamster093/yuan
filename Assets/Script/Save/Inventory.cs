using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 背包：只负责「某种物品有多少」，不碰 UI。
/// 存档里存的是 itemId + 数量，读档时按 id 查 <see cref="ItemDatabase"/> 还原 ItemData。
///
/// 挂在哪都行（建议 Player 根节点或 UIRoot 下），
/// UI 通过 <see cref="Changed"/> 事件刷新，不直接读内部列表。
/// </summary>
public sealed class Inventory : MonoBehaviour
{
    [SerializeField, Min(1), Tooltip("背包格子上限，0 或负数表示不限")]
    private int slotCapacity = 60;

    [SerializeField] private bool debugLogs;

    /// <summary>背包内容变化时触发（增、删、读档都会触发）。</summary>
    public event Action Changed;

    private readonly List<ItemStack> _stacks = new List<ItemStack>();

    public IReadOnlyList<ItemStack> Stacks => _stacks;

    public int SlotCapacity => slotCapacity;

    public int SlotCount => _stacks.Count;

    /// <summary>加物品。返回没能放进去的数量（0 表示全部放进去了）。</summary>
    public int Add(ItemData item, int count)
    {
        if (item == null || count <= 0) return count;

        int remaining = count;

        // 先填已有的同类格子
        if (item.Stackable)
        {
            foreach (var stack in _stacks)
            {
                if (remaining <= 0) break;
                if (stack.itemId != item.ItemId) continue;

                int room = item.MaxStack - stack.count;
                if (room <= 0) continue;

                int moved = Mathf.Min(room, remaining);
                stack.count += moved;
                remaining -= moved;
            }
        }

        // 再开新格子
        while (remaining > 0)
        {
            if (slotCapacity > 0 && _stacks.Count >= slotCapacity) break;

            int moved = Mathf.Min(item.MaxStack, remaining);
            _stacks.Add(new ItemStack { itemId = item.ItemId, count = moved });
            remaining -= moved;
        }

        if (remaining < count) Notify();

        if (debugLogs)
        {
            Debug.Log($"[INVENTORY] +{count - remaining} {item.DisplayName}，剩 {CountOf(item.ItemId)}，放不下 {remaining}");
        }

        return remaining;
    }

    /// <summary>按 id 扣物品。返回实际扣掉的数量（可能小于请求量）。</summary>
    public int Remove(string itemId, int count)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0) return 0;

        int removed = 0;

        for (int i = _stacks.Count - 1; i >= 0 && removed < count; i--)
        {
            var stack = _stacks[i];
            if (stack.itemId != itemId) continue;

            int take = Mathf.Min(stack.count, count - removed);
            stack.count -= take;
            removed += take;

            if (stack.count <= 0) _stacks.RemoveAt(i);
        }

        if (removed > 0) Notify();

        return removed;
    }

    public int CountOf(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;

        int total = 0;
        foreach (var stack in _stacks)
        {
            if (stack.itemId == itemId) total += stack.count;
        }

        return total;
    }

    public bool Has(string itemId, int count = 1)
    {
        return CountOf(itemId) >= count;
    }

    /// <summary>导出给存档用（拷贝，外部改不到内部数据）。</summary>
    public List<ItemStack> Snapshot()
    {
        var copy = new List<ItemStack>(_stacks.Count);
        foreach (var stack in _stacks)
        {
            copy.Add(new ItemStack { itemId = stack.itemId, count = stack.count });
        }

        return copy;
    }

    /// <summary>读档还原。传空列表就是清空背包。</summary>
    public void LoadFrom(List<ItemStack> stacks)
    {
        _stacks.Clear();

        if (stacks != null)
        {
            foreach (var stack in stacks)
            {
                if (stack == null || string.IsNullOrEmpty(stack.itemId) || stack.count <= 0) continue;

                _stacks.Add(new ItemStack { itemId = stack.itemId, count = stack.count });
            }
        }

        Notify();
    }

    private void Notify()
    {
        Changed?.Invoke();
    }
}
