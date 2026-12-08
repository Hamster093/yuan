using UnityEngine;

/// <summary>
/// 农场地块：按 F 播种 → 花朵隐藏生长 → 成熟后可收 → 收完回到空地（可再种）。
///
/// 事件：
///   播种 → QuestEvents.Plant(PlantTargetId)
///   收获 → QuestEvents.Harvest(HarvestTargetId)
///
/// 生长计时交给 RespawnScheduler（地块本身一直激活，不依赖隐藏）。
/// </summary>
public sealed class FarmPlot : InteractableBase
{
    [Header("生长")]
    [SerializeField, Tooltip("成熟需要多少秒")]
    private float growSeconds = 20f;

    [SerializeField, Tooltip("种出来的花模型（甜甜花）")]
    private GameObject flowerPrefab;

    [SerializeField, Tooltip("花朵高度偏移")]
    private float flowerOffsetY = 0.05f;

    [SerializeField, Tooltip("花朵缩放（相对预制体），默认 3 倍")]
    private float flowerScale = 3f;

    [Header("任务事件")]
    [SerializeField, Tooltip("播种事件的目标 id，和任务目标的 targetId 对上")]
    private string plantTargetId = "farm";

    [SerializeField, Tooltip("收获事件的目标 id")]
    private string harvestTargetId = "sweet_flower";

    [Header("收获奖励")]
    [SerializeField, Min(0)] private int harvestGold = 20;

    [SerializeField, Tooltip("收获时进背包的物品（推荐拖 ItemData）")]
    private ItemData harvestItem;

    [SerializeField, Tooltip("没拖 ItemData 时用这个 id 兜底")]
    private string harvestItemId = "mat_011";

    [Header("种子消耗")]
    [SerializeField, Tooltip("种子物品（推荐拖 ItemData）")]
    private ItemData seedItem;

    [SerializeField, Tooltip("没拖 ItemData 时用这个 id 兜底")]
    private string seedItemId = "mat_012";

    [SerializeField, Min(1), Tooltip("每次播种消耗几个")]
    private int seedCost = 1;

    private GameObject _flower;
    private bool _planted;
    private bool _ready;
    private float _readyAt;

    public override bool CanInteract => true;

    protected override string PromptLabel
    {
        get
        {
            if (!_planted) return "播种";

            return _ready ? "收获" : $"生长中（{Mathf.Max(0, Mathf.CeilToInt(_readyAt - Time.time))} 秒）";
        }
    }

    private void Start()
    {
        // 场景里可能预先摆了一朵花（作为模板），默认隐藏
        var existing = transform.Find("Flower");
        if (existing != null)
        {
            _flower = existing.gameObject;
            _flower.SetActive(false);
        }
    }

    protected override void Interact()
    {
        if (!_planted)
        {
            Plant();
            return;
        }

        if (_ready)
        {
            Harvest();
            return;
        }

        FloatingToast.Show($"还没长好（{Mathf.Max(0, Mathf.CeilToInt(_readyAt - Time.time))} 秒）");
    }

    private string SeedId => seedItem != null ? seedItem.ItemId : seedItemId;

    private string HarvestId => harvestItem != null ? harvestItem.ItemId : harvestItemId;

    private void Plant()
    {
        var backpack = FindBackpack();
        string seedId = SeedId;

        if (backpack != null && !string.IsNullOrEmpty(seedId))
        {
            if (!backpack.Has(seedId, Mathf.Max(1, seedCost)))
            {
                FloatingToast.Show($"没有种子（需要 {seedCost} 个）");
                return;
            }

            backpack.Remove(seedId, Mathf.Max(1, seedCost));
        }

        _planted = true;
        _ready = false;
        _readyAt = Time.time + growSeconds;

        EnsureFlower();
        if (_flower != null) _flower.SetActive(false);

        QuestEvents.Plant(plantTargetId);
        GameAudio.PlayGatherPlant();

        InteractionPrompt.Hide();
        FloatingToast.Show($"播种（{growSeconds} 秒后成熟）");

        Debug.Log($"[FARM] 播种：{DisplayName}，{growSeconds} 秒后可收获", this);

        RespawnScheduler.Schedule(growSeconds, Grow);
    }

    private void Grow()
    {
        if (this == null || !_planted) return;

        _ready = true;

        if (_flower != null) _flower.SetActive(true);

        Debug.Log($"[FARM] 成熟：{DisplayName}", this);
    }

    private void Harvest()
    {
        _planted = false;
        _ready = false;

        if (_flower != null) _flower.SetActive(false);

        QuestEvents.Harvest(string.IsNullOrEmpty(HarvestId) ? harvestTargetId : HarvestId);
        GameAudio.PlayGatherPlant();

        var wallet = FindWallet();
        if (wallet != null && harvestGold > 0) wallet.AddSilent(harvestGold);

        var backpack = FindBackpack();
        if (backpack != null && harvestItem != null) backpack.Add(harvestItem, 1);
        else if (backpack != null && !string.IsNullOrEmpty(harvestItemId)) backpack.AddById(harvestItemId, 1);

        InteractionPrompt.Hide();
        FloatingToast.Show($"收获甜甜花（+{harvestGold} 金币）");

        Debug.Log($"[FARM] 收获：{DisplayName}", this);
    }

    private void EnsureFlower()
    {
        if (_flower != null || flowerPrefab == null) return;

        _flower = Instantiate(flowerPrefab, transform);
        _flower.name = "Flower";
        _flower.transform.localPosition = new Vector3(0f, flowerOffsetY, 0f);
        _flower.transform.localRotation = Quaternion.identity;
        _flower.transform.localScale = Vector3.one * Mathf.Max(0.01f, flowerScale);

        foreach (var collider in _flower.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
    }
}
