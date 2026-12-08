using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// F3 队伍面板：成员、待处理邀请、邀请好友 ID、离开队伍。
/// 预制体由 Tools/社交/生成队伍界面预制体 生成。
/// </summary>
public sealed class PartyPanel : MonoBehaviour
{
    public GameObject window;
    public Text titleText;

    public Transform memberContent;
    public PartyMemberRow memberRowPrefab;

    public Transform inviteContent;
    public PartyInviteRow inviteRowPrefab;

    public InputField inviteIdInput;
    public Button inviteButton;
    public Button leaveButton;
    public Button closeButton;
    public Text statusText;

    [Tooltip("预览模式：用假数据填面板，方便调预制体")]
    public bool previewMode;

    private static PartyPanel _instance;

    private bool _open;

    public static bool IsOpen => _instance != null && _instance._open;

    private void Awake()
    {
        _instance = this;

        if (window == null) window = gameObject;

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (leaveButton != null) leaveButton.onClick.AddListener(OnLeaveClicked);
        if (inviteButton != null) inviteButton.onClick.AddListener(OnInviteClicked);

        SocialClient.Changed += Refresh;

        window.SetActive(false);

        Debug.Log($"[PARTY] 面板 Awake，window={window != null}");
    }

    private void Start()
    {
        if (previewMode) Open();
    }

    private void OnDestroy()
    {
        SocialClient.Changed -= Refresh;

        if (_instance == this) _instance = null;
        _open = false;
    }

    private void Update()
    {
        if (SocialOverlay.AnyModalOpen) return;

        if (_open && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    /// <summary>HUD 的 BtnTeam 用。</summary>
    public static void ToggleFromHud()
    {
        var panel = FindObjectOfType<PartyPanel>();
        if (panel != null) panel.Toggle();
    }

    public void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    public void Open()
    {
        _open = true;
        if (window != null) window.SetActive(true);
        Refresh();
        Debug.Log("[PARTY] 打开队伍面板");
    }

    public void Close()
    {
        _open = false;
        if (window != null) window.SetActive(false);
    }

    private void Refresh()
    {
        if (!_open || memberContent == null) return;

        ClearChildren(memberContent);
        if (inviteContent != null) ClearChildren(inviteContent);

        var members = previewMode ? PreviewMembers() : SocialClient.PartyMembers;
        var invites = previewMode ? PreviewInvites() : SocialClient.PartyInvites;
        int leaderId = previewMode ? 1 : SocialClient.PartyLeaderId;
        int localId = previewMode ? 1 : SocialClient.LocalPlayerId;

        bool hasParty = previewMode || leaderId != 0;

        if (memberRowPrefab != null)
        {
            System.Action<int> onKick = null;
            if (CanKick()) onKick = Kick;

            foreach (var member in members)
            {
                var row = Instantiate(memberRowPrefab, memberContent, false);
                bool isLeader = member.id == leaderId;
                bool isSelf = member.id == localId;

                row.Bind(member.id, member.name, isLeader, isSelf, onKick);
            }
        }

        if (inviteContent != null && inviteRowPrefab != null)
        {
            foreach (var invite in invites)
            {
                var row = Instantiate(inviteRowPrefab, inviteContent, false);
                row.Bind(invite.id, invite.name, AcceptInvite, RejectInvite);
            }
        }

        if (titleText != null)
        {
            titleText.text = invites.Count > 0
                ? $"队伍  <color=#ff5a5a>●{invites.Count}</color>"
                : "队伍";
        }

        if (leaveButton != null) leaveButton.gameObject.SetActive(hasParty);

        if (inviteButton != null)
        {
            inviteButton.interactable = previewMode || !SocialClient.IsInParty || SocialClient.IsPartyLeader;
        }

        if (statusText != null)
        {
            if (invites.Count > 0) statusText.text = $"收到 {invites.Count} 条组队邀请";
            else if (!hasParty) statusText.text = "当前没有队伍，输入好友 ID 邀请";
            else if (!previewMode && SocialClient.IsPartyLeader) statusText.text = "你是队长，可以带队伍进副本";
            else if (!previewMode) statusText.text = "只有队长可以进副本/开怪";
            else statusText.text = "预览模式";
        }
    }

    private bool CanKick()
    {
        return previewMode || (SocialClient.IsInParty && SocialClient.IsPartyLeader);
    }

    private void OnInviteClicked()
    {
        if (inviteIdInput == null) return;

        if (!previewMode && SocialClient.IsInParty && !SocialClient.IsPartyLeader)
        {
            if (statusText != null) statusText.text = "只有队长可以邀请队友";
            return;
        }

        if (!int.TryParse(inviteIdInput.text.Trim(), out int id))
        {
            if (statusText != null) statusText.text = "请输入好友的数字 ID";
            return;
        }

        if (previewMode)
        {
            if (statusText != null) statusText.text = $"预览：邀请 {id}";
            return;
        }

        SocialClient.InviteToParty(id);
        inviteIdInput.text = string.Empty;
        if (statusText != null) statusText.text = "邀请已发送";
    }

    private void OnLeaveClicked()
    {
        if (!previewMode) SocialClient.LeaveParty();
        Close();
    }

    private void AcceptInvite(int fromId)
    {
        if (previewMode)
        {
            if (statusText != null) statusText.text = $"预览：接受 {fromId}";
            return;
        }

        SocialClient.AcceptPartyInvite(fromId);
        Refresh();
    }

    private void RejectInvite(int fromId)
    {
        if (previewMode)
        {
            if (statusText != null) statusText.text = $"预览：拒绝 {fromId}";
            return;
        }

        SocialClient.RejectPartyInvite(fromId);
        Refresh();
    }

    private void Kick(int playerId)
    {
        if (previewMode)
        {
            if (statusText != null) statusText.text = $"预览：移出 {playerId}";
            return;
        }

        SocialClient.KickPartyMember(playerId);
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
    }

    private static List<SocialPlayerInfo> PreviewMembers()
    {
        return new List<SocialPlayerInfo>
        {
            new SocialPlayerInfo { id = 1, name = "旅行者" },
            new SocialPlayerInfo { id = 2, name = "今汐" },
            new SocialPlayerInfo { id = 3, name = "守岸人" },
        };
    }

    private static List<SocialPlayerInfo> PreviewInvites()
    {
        return new List<SocialPlayerInfo>
        {
            new SocialPlayerInfo { id = 4, name = "漂泊者" },
        };
    }
}
