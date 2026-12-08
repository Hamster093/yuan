using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友列表的一行：头像占位、名字、在线状态、右侧“私聊”按钮。</summary>
public sealed class FriendRow : MonoBehaviour
{
    public Image avatar;
    public Text avatarLabel;
    public Text nameText;
    public Text statusText;
    public Button chatButton;

    private int _playerId;
    private Action<int> _onChat;

    public void Bind(int playerId, string displayName, bool online, Action<int> onChat, int unread = 0)
    {
        _playerId = playerId;
        _onChat = onChat;

        if (nameText != null) nameText.text = $"{displayName}  <color=#7fb0ff>#{playerId}</color>";

        if (statusText != null)
        {
            string state = online ? "在线" : "离线";

            if (unread > 0) state += $"  <color=#ff5a5a>●{unread}</color>";

            statusText.text = state;
            statusText.color = online
                ? new Color(0.35f, 0.95f, 0.6f, 1f)
                : new Color(0.55f, 0.57f, 0.62f, 1f);
        }

        if (avatarLabel != null)
        {
            avatarLabel.text = string.IsNullOrEmpty(displayName) ? "?" : displayName.Substring(0, 1);
        }

        if (chatButton != null)
        {
            chatButton.onClick.RemoveAllListeners();
            chatButton.onClick.AddListener(() => _onChat?.Invoke(_playerId));
        }
    }
}
