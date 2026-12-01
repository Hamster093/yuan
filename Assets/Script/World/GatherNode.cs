using UnityEngine;

/// <summary>
/// 采集物：按 F 采一次获得金币，采完隐藏，过一段时间自行恢复。
/// 视觉用两个子节点切换：AvailableVisual / GatheredVisual。
/// </summary>
public sealed class GatherNode : InteractableBase
{
    [SerializeField, Min(0), Tooltip("采集一次获得的金币")]
    private int gold = 50;

    [SerializeField, Min(0), Tooltip("多久后重新长出；0 = 不再恢复")]
    private float respawnSeconds = 30f;

    private bool _gathered;
    private float _readyAt;

    public override bool CanInteract => !_gathered;

    private void Start()
    {
        RefreshVisual();
    }

    protected override void Update()
    {
        base.Update();

        if (!_gathered) return;
        if (respawnSeconds <= 0f) return;
        if (Time.time < _readyAt) return;

        _gathered = false;
        RefreshVisual();
    }

    protected override void Interact()
    {
        if (_gathered) return;

        var wallet = FindWallet();
        if (wallet == null)
        {
            Debug.LogWarning("[GATHER] 场景里没有 PlayerWallet", this);
            return;
        }

        wallet.Add(gold);

        QuestEvents.Gather(DisplayName);

        _gathered = true;
        _readyAt = Time.time + respawnSeconds;

        RefreshVisual();
        InteractionPrompt.Hide();

        Debug.Log($"[GATHER] 采集 {DisplayName}，获得 {gold} 金币", this);
    }

    private void RefreshVisual()
    {
        SetChildActive("AvailableVisual", !_gathered);
        SetChildActive("GatheredVisual", _gathered);
    }
}
