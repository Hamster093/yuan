using UnityEngine;

/// <summary>
/// 采集物：按 F 采一份进背包，采完隐藏，过一段时间自行恢复。
/// 视觉用两个子节点切换：AvailableVisual / GatheredVisual。
/// </summary>
public sealed class GatherNode : InteractableBase
{
    [SerializeField, Tooltip("采到的东西")]
    private ItemData item;

    [SerializeField, Min(1)] private int amount = 1;

    [SerializeField, Min(0), Tooltip("多久后重新长出；0 = 不再恢复")]
    private float respawnSeconds = 30f;

    private bool _gathered;
    private float _readyAt;

    public override bool CanInteract => !_gathered;

    private void Start()
    {
        RefreshVisual();
    }

    private void Update()
    {
        if (!_gathered) return;
        if (respawnSeconds <= 0f) return;
        if (Time.time < _readyAt) return;

        _gathered = false;
        RefreshVisual();
    }

    protected override void Interact()
    {
        if (_gathered || item == null) return;

        var backpack = FindBackpack();
        if (backpack == null)
        {
            Debug.LogWarning("[GATHER] 找不到背包", this);
            return;
        }

        backpack.Add(item, Mathf.Max(1, amount));

        _gathered = true;
        _readyAt = Time.time + respawnSeconds;

        RefreshVisual();
        InteractionPrompt.Hide();

        Debug.Log($"[GATHER] 采集 {DisplayName} ×{amount}（{item.DisplayName}）", this);
    }

    private void RefreshVisual()
    {
        SetChildActive("AvailableVisual", !_gathered);
        SetChildActive("GatheredVisual", _gathered);
    }
}
