using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI 管理器：统一注册/开关面板，处理全屏面板互斥与 ESC 关闭。
/// 面板之间不互相引用，只通过 id 开关，方便后续加背包、角色、商店等界面。
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed partial class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [SerializeField, Tooltip("按 ESC 时关闭最上层全屏面板")]
    private bool closeTopOnEscape = true;

    [SerializeField] private KeyCode escapeKey = KeyCode.Escape;

    [SerializeField] private bool debugLogs;

    private readonly Dictionary<string, UIPanel> _panels = new Dictionary<string, UIPanel>();
    private readonly List<UIPanel> _openStack = new List<UIPanel>();

    /// <summary>已登记的面板 id（排查用）。</summary>
    public IEnumerable<string> RegisteredIds => _panels.Keys;

    /// <summary>当前是否有全屏面板打开（可用来暂停玩家输入）。</summary>
    public bool HasFullscreenOpen
    {
        get
        {
            foreach (var panel in _openStack)
            {
                if (panel != null && panel.IsFullscreen) return true;
            }

            return false;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // 只销毁这个重复组件，别把整个 HUD 根节点干掉
            Destroy(this);
            return;
        }

        Instance = this;

        EnsureInteraction();
    }

    /// <summary>确保场景里有且只有一个 EventSystem，并挂上光标管理器。</summary>
    private void EnsureInteraction()
    {
        var systems = FindObjectsOfType<UnityEngine.EventSystems.EventSystem>();

        // 场景里可能已经有一份（HUD 预制体里自带），只保留一个
        for (int i = 1; i < systems.Length; i++)
        {
            if (systems[i] != null) Destroy(systems[i].gameObject);
        }

        if (systems.Length == 0)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            DontDestroyOnLoad(eventSystem);
        }
        else
        {
            // 已有 EventSystem 但没有输入模块时补一个，否则 UI 永远收不到点击
            var target = systems[0];
            if (target.GetComponent<UnityEngine.EventSystems.BaseInputModule>() == null)
            {
                target.gameObject.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
        }

        if (GetComponent<CursorManager>() == null)
        {
            gameObject.AddComponent<CursorManager>();
        }
    }

    private void Update()
    {
        if (!closeTopOnEscape) return;
        if (SocialUI.IsOpen) return;
        if (FriendPanel.IsOpen) return;
        if (PartyPanel.IsOpen) return;
        if (SocialOverlay.AnyModalOpen) return;
        if (!Input.GetKeyDown(escapeKey)) return;

        CloseTop();
    }

    private void Start()
    {
        // 场景里可能存在未激活的面板（Awake 不会跑），这里统一登记
        foreach (var panel in FindObjectsOfType<UIPanel>(true))
        {
            Register(panel);
        }

        foreach (var panel in _panels.Values)
        {
            if (panel != null && panel.StartHidden && panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(false);
            }
        }

        if (debugLogs) Debug.Log($"[UI] 启动登记完成，共 {_panels.Count} 个面板");
    }

    // ---------------------------------------------------------------- 注册

    public void Register(UIPanel panel)
    {
        if (panel == null) return;

        if (_panels.TryGetValue(panel.PanelId, out var existing))
        {
            if (existing == panel) return;

            // 已有同 id 的常驻面板：销毁新来的那份，避免场景切换后叠两层
            if (existing != null)
            {
                if (debugLogs) Debug.Log($"[UI] {panel.PanelId} 已存在，销毁重复实例");

                _openStack.Remove(panel);
                Destroy(panel.gameObject);
                return;
            }
        }

        _panels[panel.PanelId] = panel;

        if (debugLogs) Debug.Log($"[UI] 注册面板 {panel.PanelId}");
    }

    public void Unregister(UIPanel panel)
    {
        if (panel == null) return;

        // 只有登记表里存的确实是它自己，才允许摘除。
        // 场景切换时新场景的面板会先 Register（随即被判为重复并 Destroy），
        // 它的 OnDestroy 若无条件 Remove(id)，会把常驻面板的登记一起抹掉，
        // 表现就是"切场景后点角色/商店没反应"，而且不报任何错。
        if (_panels.TryGetValue(panel.PanelId, out var existing) && existing == panel)
        {
            _panels.Remove(panel.PanelId);
        }

        _openStack.Remove(panel);
    }

    /// <summary>
    /// 取面板：登记表里的引用失效（被销毁/被误摘）时，按 id 去场景里重新找一遍。
    /// 这一层兜底是为了让"切场景后按钮失灵"这类问题不至于再静默失败。
    /// </summary>
    private bool TryGetPanel(string panelId, out UIPanel panel)
    {
        if (_panels.TryGetValue(panelId, out panel) && panel != null) return true;

        foreach (var candidate in FindObjectsOfType<UIPanel>(true))
        {
            if (candidate == null || candidate.PanelId != panelId) continue;

            _panels[panelId] = candidate;
            panel = candidate;

            if (debugLogs) Debug.Log($"[UI] 面板 {panelId} 的登记已失效，按 id 重新找回");

            return true;
        }

        panel = null;
        return false;
    }

    // ---------------------------------------------------------------- 开关

    public void Open(string panelId)
    {
        if (!TryGetPanel(panelId, out var panel)) return;

        // 全屏面板互斥：先关掉其他全屏的
        if (panel.IsFullscreen)
        {
            CloseAllFullscreen(except: panel);
        }

        panel.Open();

        _openStack.Remove(panel);
        _openStack.Add(panel);

        if (debugLogs) Debug.Log($"[UI] 打开 {panelId}");
    }

    public void Close(string panelId)
    {
        if (!TryGetPanel(panelId, out var panel)) return;

        panel.Close();
        _openStack.Remove(panel);

        if (debugLogs) Debug.Log($"[UI] 关闭 {panelId}");
    }

    /// <summary>面板自己调用 Close() 时回调这里，保证打开栈同步（否则光标不会锁回去）。</summary>
    public void NotifyClosed(UIPanel panel)
    {
        if (panel == null) return;

        _openStack.Remove(panel);
    }

    public void Toggle(string panelId)
    {
        if (IsOpen(panelId)) Close(panelId);
        else Open(panelId);
    }

    public bool IsOpen(string panelId)
    {
        return TryGetPanel(panelId, out var panel) && panel.gameObject.activeSelf;
    }

    /// <summary>关闭最上层打开的面板（ESC 用）。</summary>
    public void CloseTop()
    {
        for (int i = _openStack.Count - 1; i >= 0; i--)
        {
            var panel = _openStack[i];
            if (panel == null)
            {
                _openStack.RemoveAt(i);
                continue;
            }

            panel.Close();
            return;
        }
    }

    public void CloseAll()
    {
        // 面板的 Close() 会自己从 _openStack 里摘除，所以必须遍历副本
        var snapshot = new List<UIPanel>(_openStack);

        foreach (var panel in snapshot)
        {
            if (panel != null) panel.Close();
        }

        _openStack.Clear();
    }

    private void CloseAllFullscreen(UIPanel except)
    {
        // 同上：遍历副本，避免 Close() 移除元素时索引错位
        var snapshot = new List<UIPanel>(_openStack);

        foreach (var panel in snapshot)
        {
            if (panel == null || panel == except || !panel.IsFullscreen) continue;

            panel.Close();
        }
    }
}
