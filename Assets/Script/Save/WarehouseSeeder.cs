using UnityEngine;

/// <summary>
/// 仓库播种器：进 Play 时把物品总表里的每种物品往目标容器里放一份。
///
/// 为什么需要它：编辑器里直接调用 Inventory.Add 加的东西**不会序列化**（内部列表不是 SerializeField），
/// 一按 Play 就空了。所以测试数据必须在运行时生成。
///
/// 用法：挂在 WarehouseInventory 上，Assign 物品总表；Only If Empty 勾上时只在空仓库时播种。
/// </summary>
[DisallowMultipleComponent]
public sealed class WarehouseSeeder : MonoBehaviour
{
    [SerializeField, Tooltip("物品总表")]
    private ItemDatabase database;

    [SerializeField, Tooltip("要塞的容器；留空就取本物体上的 Inventory")]
    private Inventory target;

    [SerializeField, Tooltip("只在容器为空时播种，避免每次进游戏都叠加")]
    private bool onlyIfEmpty = true;

    [SerializeField, Tooltip("只播种配了图标的物品，跳过早期没有图标的测试物品")]
    private bool onlyWithIcon = true;

    [SerializeField, Tooltip("材料类的初始数量（循环使用，且不会超过堆叠上限）")]
    private int[] amounts = { 348, 578, 633, 1485, 999, 66, 486, 482, 258, 180, 140, 185 };

    [SerializeField] private bool debugLogs = true;

    private void Start()
    {
        if (database == null)
        {
            if (debugLogs) Debug.LogWarning("[SEED] 没有指定物品总表", this);
            return;
        }

        if (target == null) target = GetComponent<Inventory>();
        if (target == null) return;

        if (onlyIfEmpty && target.SlotCount > 0)
        {
            if (debugLogs) Debug.Log($"[SEED] {target.name} 已有 {target.SlotCount} 格，跳过播种", this);
            return;
        }

        int added = 0;
        int skipped = 0;

        foreach (var item in database.All)
        {
            if (item == null) continue;
            if (onlyWithIcon && item.Icon == null) { skipped++; continue; }
            if (target.CountOf(item.ItemId) > 0) continue;

            // 不能超过堆叠上限，否则会被切成好几格（之前 27700 就是这么来的）
            int amount = item.MaxStack > 1
                ? Mathf.Min(item.MaxStack, amounts[added % amounts.Length])
                : 1;

            target.Add(item, amount);
            added++;
        }

        if (debugLogs)
        {
            Debug.Log($"[SEED] {target.name} 播种 {added} 种，跳过无图标 {skipped} 种，当前 {target.SlotCount}/{target.SlotCapacity}", this);
        }
    }
}
