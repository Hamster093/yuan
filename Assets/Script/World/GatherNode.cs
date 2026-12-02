using UnityEngine;

/// <summary>
/// 采集物：按 F 采一次获得金币，然后把整个物体隐藏（SetActive(false)），
/// 冷却时间到了再显示出来。
///
/// 计时放在 RespawnScheduler 上：对象隐藏后自身协程会停，不能自己等。
/// </summary>
public sealed class GatherNode : InteractableBase
{
    [SerializeField, Min(0), Tooltip("采集一次获得的金币")]
    private int gold = 50;

    [SerializeField, Min(0), Tooltip("多少秒后重新长出；0 = 不再恢复")]
    private float respawnSeconds = 30f;

    private bool _gathered;

    public override bool CanInteract => !_gathered;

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

        InteractionPrompt.Hide();

        _gathered = true;

        Debug.Log($"[GATHER] 采集 {DisplayName}，获得 {gold} 金币，{respawnSeconds} 秒后恢复", this);

        gameObject.SetActive(false);

        // 对象隐藏后计时器仍要活着，所以交给常驻调度器
        if (respawnSeconds > 0f) RespawnScheduler.Schedule(respawnSeconds, Respawn);
    }

    private void Respawn()
    {
        if (this == null) return;   // 场景切换被销毁了

        _gathered = false;

        if (!gameObject.activeSelf) gameObject.SetActive(true);
    }
}
