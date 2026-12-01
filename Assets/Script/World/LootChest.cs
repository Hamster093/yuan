using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 宝箱：按 F 打开，把配置好的物品塞进背包。
/// 默认只能开一次（Repeatable 勾上可重复开，用于测试）。
/// </summary>
public sealed class LootChest : InteractableBase
{
    [Serializable]
    public sealed class LootEntry
    {
        public ItemData item;
        [Min(1)] public int count = 1;
    }

    [SerializeField, Tooltip("开箱掉落")]
    private List<LootEntry> loot = new List<LootEntry>();

    [SerializeField, Tooltip("开过之后还能再开（仅测试用）")]
    private bool repeatable;

    [SerializeField, Tooltip("开箱后切换成这个子节点（留空则不改）")]
    private string openedVisualName = "OpenedVisual";

    [SerializeField, Tooltip("未开时显示的子节点（留空则不改）")]
    private string closedVisualName = "ClosedVisual";

    public bool IsOpened { get; private set; }

    public override bool CanInteract => repeatable || !IsOpened;

    private void Start()
    {
        SetChildActive(openedVisualName, false);
        SetChildActive(closedVisualName, true);
    }

    protected override void Interact()
    {
        if (!CanInteract) return;

        var backpack = FindBackpack();
        if (backpack == null)
        {
            Debug.LogWarning("[CHEST] 场景里找不到背包，掉落的物品会丢失", this);
            return;
        }

        int given = 0;

        foreach (var entry in loot)
        {
            if (entry == null || entry.item == null) continue;

            backpack.Add(entry.item, Mathf.Max(1, entry.count));
            given++;
        }

        IsOpened = true;

        SetChildActive(openedVisualName, true);
        SetChildActive(closedVisualName, false);

        InteractionPrompt.Hide();

        Debug.Log($"[CHEST] 打开 {DisplayName}，放入 {given} 种物品", this);
    }
}
