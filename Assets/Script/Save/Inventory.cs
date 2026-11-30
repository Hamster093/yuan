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
    [SerializeField, Min(1), Tooltip("格子上限，0 或负数表示不限")]
    private int slotCapacity = 60;

    [SerializeField, Tooltip("物品总表，用来按 id 还原 ItemData；留空时按通用可堆叠物品处理")]
    private ItemDatabase database;

    [SerializeField] private bool debugLogs;

    /// <summary>背包内容变化时触发（增、删、移动、读档都会触发）。</summary>
    public event Action Changed;

    private readonly List<ItemStack> _stacks = new List<ItemStack>();

    public IReadOnlyList<ItemStack> Stacks => _stacks;

    public int SlotCapacity => slotCapacity;

    public int SlotCount => _stacks.Count;

    /// <summary>剩余空格数（不限容量时返回 int.MaxValue）。</summary>
    public int FreeSlots => slotCapacity <= 0 ? int.MaxValue : Mathf.Max(0, slotCapacity - _stacks.Count);

    public ItemDatabase Database => database;

    /// <summary>加物品。返回没能放进去的数量（0 表示全部放进去了）。</summary>
    public int Add(ItemData item, int count)
    {
        if (item == null || count <= 0) return count;

        return AddRaw(item.ItemId, count, item.MaxStack);
    }

    /// <summary>按 id 加物品（拖拽/读档用）。查不到表时按通用可堆叠物品处理。</summary>
    public int AddById(string itemId, int count)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0) return count;

        var item = database != null ? database.Find(itemId) : null;

        return item != null
            ? AddRaw(item.ItemId, count, item.MaxStack)
            : AddRaw(itemId, count, 999);
    }

    /// <summary>实际入包逻辑：先合并同类格子，再开新格。</summary>
    private int AddRaw(string itemId, int count, int maxStack)
    {
        if (string.IsNullOrEmpty(itemId) || count <= 0) return count;

        maxStack = Mathf.Max(1, maxStack);

        int remaining = count;

        // 先填已有的同类格子
        if (maxStack > 1)
        {
            foreach (var stack in _stacks)
            {
                if (remaining <= 0) break;
                if (stack.itemId != itemId) continue;

                int room = maxStack - stack.count;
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

            int moved = Mathf.Min(maxStack, remaining);
            _stacks.Add(new ItemStack { itemId = itemId, count = moved });
            remaining -= moved;
        }

        if (remaining < count) Notify();

        if (debugLogs)
        {
            Debug.Log($"[INVENTORY] +{count - remaining} {itemId}，剩 {CountOf(itemId)}，放不下 {remaining}");
        }

        return remaining;
    }

    /// <summary>第 index 个格子的数据；越界返回 null。返回的是内部引用，只读不要改。</summary>
    public ItemStack GetStack(int index)
    {
        return index >= 0 && index < _stacks.Count ? _stacks[index] : null;
    }

    /// <summary>第 index 个格子的物品表；查不到返回 null。</summary>
    public ItemData GetItemData(int index)
    {
        var stack = GetStack(index);
        if (stack == null || database == null) return null;

        return database.Find(stack.itemId);
    }

    /// <summary>删掉第 index 格里的 count 个（count ≤ 0 表示整格删掉）。删空后自动补位。</summary>
    public bool RemoveAt(int index, int count = 0)
    {
        if (index < 0 || index >= _stacks.Count) return false;

        var stack = _stacks[index];
        int take = count <= 0 ? stack.count : Mathf.Min(count, stack.count);
        if (take <= 0) return false;

        stack.count -= take;
        if (stack.count <= 0) _stacks.RemoveAt(index);

        Notify();
        return true;
    }

    /// <summary>
    /// 把第 index 格搬到另一个容器（拖拽用）。count ≤ 0 表示整格搬走。
    /// 对方装不下时只搬能装下的部分；一个都没搬成返回 false。
    /// </summary>
    public bool MoveTo(Inventory target, int index, int count = 0)
    {
        if (target == null || target == this) return false;
        if (index < 0 || index >= _stacks.Count) return false;

        var stack = _stacks[index];
        int moveCount = count <= 0 ? stack.count : Mathf.Min(count, stack.count);
        if (moveCount <= 0) return false;

        int rejected = target.AddById(stack.itemId, moveCount);
        int moved = moveCount - rejected;
        if (moved <= 0) return false;

        stack.count -= moved;
        if (stack.count <= 0) _stacks.RemoveAt(index);

        Notify();
        return true;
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
