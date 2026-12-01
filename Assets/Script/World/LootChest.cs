using UnityEngine;

/// <summary>
/// 宝箱：按 F 打开，直接给金币（掉落统一走金币）。
/// 默认只能开一次。
/// </summary>
public sealed class LootChest : InteractableBase
{
    [SerializeField, Min(0), Tooltip("开箱获得的金币")]
    private int gold = 200;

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

        var wallet = FindWallet();

        if (wallet == null)
        {
            Debug.LogWarning("[CHEST] 场景里没有 PlayerWallet，金币发不出去", this);
            return;
        }

        wallet.Add(gold);
        IsOpened = true;

        QuestEvents.OpenChest(DisplayName);

        SetChildActive(openedVisualName, true);
        SetChildActive(closedVisualName, false);

        InteractionPrompt.Hide();

        Debug.Log($"[CHEST] 打开 {DisplayName}，获得 {gold} 金币", this);
    }
}
