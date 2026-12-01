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
        OnPlayerEnter(player);
    }

    private void OnTriggerStay(Collider other)
    {
        if (CurrentPlayer == null) return;
        if (!CanInteract) return;

        InteractionPrompt.Show(BuildPrompt());

        if (Input.GetKeyDown(interactKey)) Interact();
    }

    /// <summary>
    /// 拼提示文字。不用 string.Format：格式串里带 { } 或没写 {0} 时它会抛 FormatException。
    /// </summary>
    private string BuildPrompt()
    {
        string format = string.IsNullOrEmpty(promptFormat) ? "[F] {0}" : promptFormat;

        if (format.Contains("{0}")) return format.Replace("{0}", DisplayName);

        // 没写占位符就把名字接在后面，保证玩家知道自己在跟什么交互
        return $"{format} {DisplayName}";
    }

    private void OnTriggerExit(Collider other)
    {
        var player = other.GetComponentInParent<Player>();
        if (player == null || player != CurrentPlayer) return;

        InteractionPrompt.Hide();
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
