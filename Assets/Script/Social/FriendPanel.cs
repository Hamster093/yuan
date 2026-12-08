using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 好友面板：好友列表 / 添加好友两个页签 + 私聊窗口。
/// 预制体由 Tools/社交/生成好友界面预制体 生成，字段在 Inspector 里可继续微调。
///
/// previewMode = true 时用假数据，不依赖联机，方便在 Editor 里调 UI；
/// 真实模式直接读 SocialClient 的好友/申请数据，按钮走现有 Command。
/// </summary>
public sealed class FriendPanel : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    /// <summary>HUD/TopBar 按钮用：找到当前好友面板并开关。</summary>
    public static void ToggleFromHud()
    {
        var panel = FindObjectOfType<FriendPanel>();
        if (panel == null) return;

        if (IsOpen) panel.Close();
        else panel.Open();
    }

    [Header("Window")]
    public GameObject window;
    public Text titleText;
    public Button closeButton;

    [Header("Tabs")]
    public Button friendsTab;
    public Button addTab;
    public GameObject friendsPage;
    public GameObject addPage;

    [Header("Friends Page")]
    public RectTransform friendContent;
    public FriendRow friendRowPrefab;

    [Header("Add Page")]
    public InputField addIdInput;
    public Button addButton;
    public RectTransform requestContent;
    public FriendRequestRow requestRowPrefab;
    public Text statusText;

    [Header("Private Chat")]
    public PrivateChatWindow chatWindow;

    [Header("Behaviour")]
    public KeyCode toggleKey = KeyCode.F2;
    public bool previewMode;

    private readonly List<SocialPlayerInfo> _previewFriends = new List<SocialPlayerInfo>();
    private readonly List<SocialPlayerInfo> _previewPending = new List<SocialPlayerInfo>();

    private void Awake()
    {
        IsOpen = false;

        if (window != null) window.SetActive(false);

        Wire();
        SeedPreview();
        Refresh();

        SocialClient.Changed += OnSocialChanged;
    }

    private void OnDestroy()
    {
        SocialClient.Changed -= OnSocialChanged;
    }

    private void Wire()
    {
        if (friendsTab != null) friendsTab.onClick.AddListener(() => ShowTab(true));
        if (addTab != null) addTab.onClick.AddListener(() => ShowTab(false));
        if (addButton != null) addButton.onClick.AddListener(OnAddClicked);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (chatWindow != null && chatWindow.gameObject.activeSelf) chatWindow.Close();
            else Close();
        }
    }

    private bool CanOpen
    {
        get
        {
            if (DialogueUI.IsOpen || GachaCinematic.IsPlaying) return false;
            if (SocialUI.IsOpen) return false;
            if (SocialOverlay.AnyModalOpen) return false;
            if (UIManager.Instance != null && UIManager.Instance.HasFullscreenOpen) return false;
            if (previewMode) return true;

            // 直接从 GameScenes 启动时没有网络，也允许打开空面板，避免按钮完全没反应
            if (!NetworkClient.active) return true;
            return NetworkClient.localPlayer != null;
        }
    }

    private void Open()
    {
        if (!CanOpen) return;

        if (window != null) window.SetActive(true);

        IsOpen = true;

        ShowTab(true);
        Refresh();
        SetStatus(previewMode
            ? "预览模式：假数据"
            : (!NetworkClient.active ? "未连接：当前为单机/直开场景" : string.Empty));
    }

    private void Close()
    {
        if (chatWindow != null) chatWindow.Close();

        if (window != null) window.SetActive(false);

        IsOpen = false;
    }

    private void ShowTab(bool friends)
    {
        if (friendsPage != null) friendsPage.SetActive(friends);
        if (addPage != null) addPage.SetActive(!friends);

        SetTabColor(friendsTab, friends);
        SetTabColor(addTab, !friends);
    }

    private static void SetTabColor(Button button, bool selected)
    {
        if (button == null || button.targetGraphic == null) return;

        button.targetGraphic.color = selected
            ? new Color(0.2f, 0.45f, 0.8f, 1f)
            : new Color(0.12f, 0.14f, 0.18f, 1f);
    }

    private void OnSocialChanged()
    {
        if (!IsOpen) return;

        if (!previewMode && NetworkClient.localPlayer == null)
        {
            Close();
            return;
        }

        if (!previewMode) Refresh();
    }

    private void Refresh()
    {
        var friends = previewMode ? _previewFriends : SocialClient.Friends;
        var pending = previewMode ? _previewPending : SocialClient.Pending;

        Clear(friendContent);
        Clear(requestContent);

        if (friendContent != null && friendRowPrefab != null)
        {
            foreach (var friend in friends)
            {
                var row = Instantiate(friendRowPrefab, friendContent, false);
                bool online = previewMode || IsOnline(friend.id);
                int unread = previewMode ? 0 : SocialClient.GetUnread(friend.id);
                row.Bind(friend.id, friend.name, online, OpenChat, unread);
            }
        }

        if (requestContent != null && requestRowPrefab != null)
        {
            foreach (var request in pending)
            {
                var row = Instantiate(requestRowPrefab, requestContent, false);
                row.Bind(request.id, request.name, AcceptRequest, RejectRequest);
            }
        }

        if (titleText != null)
        {
            titleText.text = pending.Count > 0
                ? $"好友  <color=#ff5a5a>●{pending.Count}</color>"
                : "好友";
        }
    }

    private static void Clear(RectTransform content)
    {
        if (content == null) return;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Destroy(content.GetChild(i).gameObject);
        }
    }

    private static bool IsOnline(int playerId)
    {
        foreach (var player in SocialClient.Players)
        {
            if (player.id == playerId) return true;
        }

        return false;
    }

    private void OpenChat(int playerId)
    {
        if (chatWindow == null) return;

        string name = FindName(playerId);
        chatWindow.Open(playerId, name, previewMode);
    }

    private string FindName(int playerId)
    {
        var friends = previewMode ? _previewFriends : SocialClient.Friends;

        foreach (var friend in friends)
        {
            if (friend.id == playerId) return friend.name;
        }

        foreach (var player in SocialClient.Players)
        {
            if (player.id == playerId) return player.name;
        }

        return "玩家" + playerId;
    }

    private void OnAddClicked()
    {
        if (addIdInput == null) return;

        if (!int.TryParse(addIdInput.text.Trim(), out int playerId))
        {
            SetStatus("请输入数字 ID");
            return;
        }

        if (previewMode)
        {
            SetStatus($"已发送好友申请（预览）：玩家{playerId}");
        }
        else
        {
            SocialClient.SendFriendRequest(playerId);
            SetStatus($"已发送好友申请：玩家{playerId}");
        }

        addIdInput.text = string.Empty;
        addIdInput.ActivateInputField();
    }

    private void AcceptRequest(int playerId)
    {
        if (previewMode)
        {
            MovePendingToFriend(playerId);
            return;
        }

        SocialClient.AcceptFriend(playerId);
    }

    private void RejectRequest(int playerId)
    {
        if (previewMode)
        {
            _previewPending.RemoveAll(item => item.id == playerId);
            Refresh();
            return;
        }

        SocialClient.RejectFriend(playerId);
    }

    private void MovePendingToFriend(int playerId)
    {
        for (int i = _previewPending.Count - 1; i >= 0; i--)
        {
            if (_previewPending[i].id != playerId) continue;

            _previewFriends.Add(_previewPending[i]);
            _previewPending.RemoveAt(i);
            Refresh();
            return;
        }
    }

    private void SetStatus(string text)
    {
        if (statusText != null) statusText.text = text;
    }

    private void SeedPreview()
    {
        if (!previewMode) return;

        if (_previewFriends.Count == 0)
        {
            _previewFriends.Add(new SocialPlayerInfo { id = 1001, name = "大西洋暗涌#7261" });
            _previewFriends.Add(new SocialPlayerInfo { id = 1002, name = "猫转身坐飞机#1095" });
            _previewFriends.Add(new SocialPlayerInfo { id = 1003, name = "浩#4160" });
            _previewFriends.Add(new SocialPlayerInfo { id = 1004, name = "Logos#1275" });
            _previewFriends.Add(new SocialPlayerInfo { id = 1005, name = "试试#3497" });
            _previewFriends.Add(new SocialPlayerInfo { id = 1006, name = "江湖末年#8280" });
        }

        if (_previewPending.Count == 0)
        {
            _previewPending.Add(new SocialPlayerInfo { id = 2001, name = "派蒙#0001" });
        }
    }
}
