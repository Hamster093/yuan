using UnityEngine;

/// <summary>
/// 所有可开关面板的基类。
/// 面板自己负责外观，何时开关交给 UIManager。
/// </summary>
public abstract class UIPanel : MonoBehaviour
{
    [SerializeField, Tooltip("面板唯一 id，UIManager 用它来开关")]
    private string panelId;

    [SerializeField, Tooltip("是否全屏面板：全屏面板互斥，同时只会开一个")]
    private bool fullscreen = true;

    [SerializeField, Tooltip("打开时是否锁住玩家操作")]
    private bool lockPlayerInput;

    [SerializeField, Tooltip("是否在游戏开始时自动关闭")]
    private bool startHidden = true;

    /// <summary>面板 id；没填时按类型/名字推导，避免漏配导致打不开。</summary>
    public string PanelId
    {
        get
        {
            if (!string.IsNullOrEmpty(panelId)) return panelId;

            switch (GetType().Name)
            {
                case nameof(CharacterPanel): return "character";
                case nameof(EquipmentPanel): return "equipment";
            }

            var n = name.ToLowerInvariant().Replace("panel", "");
            return n;
        }
    }

    public bool IsFullscreen => fullscreen;

    public bool LocksPlayerInput => lockPlayerInput;

    public bool StartHidden => startHidden;

    protected virtual void Awake()
    {
        if (UIManager.Instance == null)
        {
            // 场景里还没建 UIManager，就地创建一个
            var go = new GameObject("UIManager");
            go.AddComponent<UIManager>();
        }

        UIManager.Instance.Register(this);

        // 兜底：面板里的按钮也要能接收点击
        UIRaycastFixer.Fix(gameObject);
    }

    protected virtual void OnDestroy()
    {
        if (UIManager.Instance != null) UIManager.Instance.Unregister(this);
    }

    public virtual void Open()
    {
        gameObject.SetActive(true);
        OnOpened();
    }

    public virtual void Close()
    {
        OnClosed();
        gameObject.SetActive(false);

        // 关键：面板自己关闭时也要通知 UIManager 从"打开栈"里移除，
        // 否则 HasFullscreenOpen 一直为 true，光标会永远保持释放状态。
        if (UIManager.Instance != null) UIManager.Instance.NotifyClosed(this);
    }

    protected virtual void OnOpened() { }

    protected virtual void OnClosed() { }
}
