using UnityEngine;

/// <summary>
/// 宝箱：按 F 打开，直接给金币并销毁。
///
/// 开过的宝箱会记进存档（WorldFlags），读档后不再出现。
/// chestId 留空时用"场景名 + 位置"生成稳定 id，随场景重新摆放会变。
/// </summary>
public sealed class LootChest : InteractableBase
{
    [SerializeField, Min(0), Tooltip("开箱获得的金币")]
    private int gold = 200;

    [SerializeField, Tooltip("唯一 id；留空则按场景+坐标自动生成")]
    private string chestId;

    [SerializeField, Tooltip("开过之后不销毁（仅测试用）")]
    private bool repeatable;

    public string ChestId
    {
        get
        {
            if (!string.IsNullOrEmpty(chestId)) return chestId;

            var position = transform.position;

            chestId = $"{gameObject.scene.name}_chest_{position.x:0.0}_{position.y:0.0}_{position.z:0.0}";

            return chestId;
        }
    }

    private void Start()
    {
        // 读档后：开过的箱子直接消失
        if (!repeatable && WorldFlags.IsChestOpened(ChestId))
        {
            Destroy(gameObject);
        }
    }

    protected override void Interact()
    {
        var wallet = FindWallet();

        if (wallet == null)
        {
            Debug.LogWarning("[CHEST] 场景里没有 PlayerWallet，金币发不出去", this);
            return;
        }

        wallet.Add(gold);
        QuestEvents.OpenChest(ChestId);
        GameAudio.PlayChest();

        WorldFlags.MarkChestOpened(ChestId);

        InteractionPrompt.Hide();

        Debug.Log($"[CHEST] 打开 {ChestId}，获得 {gold} 金币", this);

        if (!repeatable) Destroy(gameObject);
    }
}
