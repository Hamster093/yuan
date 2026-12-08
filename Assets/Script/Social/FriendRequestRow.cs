using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>好友申请的一行：申请人名字 + 接受/拒绝按钮。</summary>
public sealed class FriendRequestRow : MonoBehaviour
{
    public Text nameText;
    public Button acceptButton;
    public Button rejectButton;

    private int _playerId;
    private Action<int> _onAccept;
    private Action<int> _onReject;

    public void Bind(int playerId, string displayName, Action<int> onAccept, Action<int> onReject)
    {
        _playerId = playerId;
        _onAccept = onAccept;
        _onReject = onReject;

        if (nameText != null) nameText.text = displayName;

        if (acceptButton != null)
        {
            acceptButton.onClick.RemoveAllListeners();
            acceptButton.onClick.AddListener(() => _onAccept?.Invoke(_playerId));
        }

        if (rejectButton != null)
        {
            rejectButton.onClick.RemoveAllListeners();
            rejectButton.onClick.AddListener(() => _onReject?.Invoke(_playerId));
        }
    }
}
