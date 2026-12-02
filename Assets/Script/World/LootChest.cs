using UnityEngine;

/// <summary>
/// 宝箱：按 F 打开，直接给金币，然后把整个物体销毁（宝箱没有开箱动画）。
/// 需要"开过还能再开"的测试场景，把 Repeatable 勾上就只给钱不销毁。
/// </summary>
public sealed class LootChest : InteractableBase
{
    [SerializeField, Min(0), Tooltip("开箱获得的金币")]
    private int gold = 200;

    [SerializeField, Tooltip("开过之后不销毁（仅测试用）")]
    private bool repeatable;

    protected override void Interact()
    {
        var wallet = FindWallet();

        if (wallet == null)
        {
            Debug.LogWarning("[CHEST] 场景里没有 PlayerWallet，金币发不出去", this);
            return;
        }

        wallet.Add(gold);
        QuestEvents.OpenChest(DisplayName);

        InteractionPrompt.Hide();

        Debug.Log($"[CHEST] 打开 {DisplayName}，获得 {gold} 金币", this);

        if (!repeatable) Destroy(gameObject);
    }
}
