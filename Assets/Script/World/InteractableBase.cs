using UnityEngine;

/// <summary>
/// 场景交互物的基类：靠近显示提示、按 F 触发。
/// 用触发器 + OnTriggerStay，没有每帧距离扫描。
///
/// 约定：挂载的物体上必须有 isTrigger = true 的 Collider。
/// </summary>
[RequireComponent(typeof(Collider))]
public abstract class InteractableBase : MonoBehaviour
{
    [SerializeField, Tooltip("提示里显示的名字；留空用物体名")]
    private string displayName = "";

    [SerializeField, Tooltip("交互按键")]
    private KeyCode interactKey = KeyCode.F;

    [SerializeField, Tooltip("提示文案模板，{0} 会被替换成名字")]
    private string promptFormat = "[F] {0}";

    protected Player CurrentPlayer { get; private set; }

    private static readonly System.Collections.Generic.List<InteractableBase> Inside =
        new System.Collections.Generic.List<InteractableBase>();

    private static InteractableBase _focus;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;

    /// <summary>当前能不能交互（宝箱开过了、采集物冷却中都会返回 false）。</summary>
    public virtual bool CanInteract => true;

    private void Reset()
    {
        var collider = GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<Player>();
        if (player == null) return;

        CurrentPlayer = player;

        if (!Inside.Contains(this)) Inside.Add(this);

        OnPlayerEnter(player);
    }

    /// <summary>
    /// 按键检测放在 Update 里：OnTriggerStay 只在物理帧触发，
    /// 用它读 GetKeyDown 会漏按键（表现为"按 F 没反应"）。
    /// 同时只让离玩家最近的交互物响应，避免多个重叠时一起触发。
    ///
    /// 子类要写自己的 Update 时必须 override 并调用 base.Update()，
    /// 否则会把这里的交互逻辑整个顶掉（采集物之前就是这么失效的）。
    /// </summary>
    protected virtual void Update()
    {
        if (CurrentPlayer == null) return;
        if (DialogueUI.IsOpen) return;

        if (Nearest() != this)
        {
            if (_focus == this) _focus = null;
            return;
        }

        _focus = this;

        if (SocialUI.IsOpen || FriendPanel.IsOpen || PartyPanel.IsOpen || SocialOverlay.AnyModalOpen) return;

        if (!CanInteract)
        {
            InteractionPrompt.Hide();
            return;
        }

        InteractionPrompt.Show(BuildPrompt());

        if (Input.GetKeyDown(interactKey)) Interact();
    }

    private static InteractableBase Nearest()
    {
        InteractableBase best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < Inside.Count; i++)
        {
            var item = Inside[i];
            if (item == null || item.CurrentPlayer == null) continue;

            float distance = (item.transform.position - item.CurrentPlayer.transform.position).sqrMagnitude;
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = item;
        }

        return best;
    }

    /// <summary>提示里用的名字；子类可以覆盖成动态文案（例如"播种 / 收获"）。</summary>
    protected virtual string PromptLabel => DisplayName;

    /// <summary>
    /// 拼提示文字。不用 string.Format：格式串里带 { } 或没写 {0} 时它会抛 FormatException。
    /// </summary>
    private string BuildPrompt()
    {
        string format = string.IsNullOrEmpty(promptFormat) ? "[F] {0}" : promptFormat;

        if (format.Contains("{0}")) return format.Replace("{0}", PromptLabel);

        // 没写占位符就把名字接在后面，保证玩家知道自己在跟什么交互
        return $"{format} {PromptLabel}";
    }

    private void OnTriggerExit(Collider other)
    {
        var player = other.GetComponentInParent<Player>();
        if (player == null || player != CurrentPlayer) return;

        Inside.Remove(this);

        if (_focus == this)
        {
            InteractionPrompt.Hide();
            _focus = null;
        }

        CurrentPlayer = null;
        OnPlayerExit(player);
    }

    protected virtual void OnPlayerEnter(Player player) { }

    protected virtual void OnPlayerExit(Player player) { }

    /// <summary>真正执行交互。</summary>
    protected abstract void Interact();

    // ---------------------------------------------------------------- 工具

    /// <summary>找场景里的钱包（含未激活对象）。</summary>
    protected static PlayerWallet FindWallet()
    {
        return FindObjectOfType<PlayerWallet>(true);
    }

    /// <summary>找场景里的背包（按名字），找不到就用第一个 Inventory。</summary>
    protected static Inventory FindBackpack()
    {
        Inventory fallback = null;

        foreach (var inventory in FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == "BackpackInventory") return inventory;
            if (fallback == null) fallback = inventory;
        }

        return fallback;
    }

    /// <summary>切换 Locked / Opened 之类的表现子节点。</summary>
    protected void SetChildActive(string childName, bool active)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name != childName) continue;

            child.gameObject.SetActive(active);
        }
    }
}
