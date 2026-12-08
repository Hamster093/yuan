using UnityEngine;

/// <summary>
/// 采集物：按 F 采一次，获得物品（并给少量金币），然后隐藏，冷却到了再出现。
///
/// 物品用 ItemData 引用（不再写死 id）；冷却是绝对时间，会进存档，
/// 读档后不会立刻刷新。
/// </summary>
public sealed class GatherNode : InteractableBase
{
    [SerializeField, Min(0), Tooltip("采集一次获得的金币")]
    private int gold = 50;

    [Header("采集产物")]
    [SerializeField, Tooltip("采到的东西（推荐直接拖 ItemData）")]
    private ItemData item;

    [SerializeField, Tooltip("没有拖 ItemData 时用这个 id 兜底")]
    private string fallbackItemId = "mat_011";

    [SerializeField, Min(1)] private int itemCount = 1;

    [Header("刷新")]
    [SerializeField, Min(0), Tooltip("多少秒后重新长出；0 = 不再恢复")]
    private float respawnSeconds = 30f;

    [SerializeField, Tooltip("唯一 id；留空按场景+坐标生成")]
    private string nodeId;

    private bool _gathered;

    public string NodeId
    {
        get
        {
            if (!string.IsNullOrEmpty(nodeId)) return nodeId;

            var p = transform.position;
            nodeId = $"{gameObject.scene.name}_gather_{p.x:0.0}_{p.y:0.0}_{p.z:0.0}";

            return nodeId;
        }
    }

    private string ItemId => item != null ? item.ItemId : fallbackItemId;

    public override bool CanInteract => !_gathered;

    private void Start()
    {
        // 读档后：还在冷却就继续隐藏，并接着倒计时
        float left = WorldFlags.GatherCooldownLeft(NodeId);

        if (left <= 0f) return;

        _gathered = true;
        gameObject.SetActive(false);

        RespawnScheduler.Schedule(left, Respawn);
    }

    protected override void Interact()
    {
        if (_gathered) return;

        var wallet = FindWallet();
        var backpack = FindBackpack();

        wallet?.AddSilent(gold);

        if (backpack != null && item != null) backpack.Add(item, Mathf.Max(1, itemCount));
        else if (backpack != null && !string.IsNullOrEmpty(fallbackItemId)) backpack.AddById(fallbackItemId, Mathf.Max(1, itemCount));

        QuestEvents.Gather(string.IsNullOrEmpty(ItemId) ? DisplayName : ItemId);
        GameAudio.PlayGatherPlant();

        InteractionPrompt.Hide();

        _gathered = true;

        WorldFlags.MarkGathered(NodeId, respawnSeconds);

        FloatingToast.Show($"采集 {DisplayName} ×{itemCount}（+{gold} 金币）");

        Debug.Log($"[GATHER] 采集 {NodeId}，{respawnSeconds} 秒后恢复", this);

        gameObject.SetActive(false);

        if (respawnSeconds > 0f) RespawnScheduler.Schedule(respawnSeconds, Respawn);
    }

    private void Respawn()
    {
        if (this == null) return;

        _gathered = false;

        if (!gameObject.activeSelf) gameObject.SetActive(true);
    }
}
