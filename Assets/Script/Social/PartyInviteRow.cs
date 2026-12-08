using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>队伍面板里的一条待处理邀请。</summary>
public sealed class PartyInviteRow : MonoBehaviour
{
    public Text nameText;
    public Button acceptButton;
    public Button rejectButton;

    private int _fromId;
    private Action<int> _onAccept;
    private Action<int> _onReject;

    public void Bind(int fromId, string displayName, Action<int> onAccept, Action<int> onReject)
    {
        _fromId = fromId;
        _onAccept = onAccept;
        _onReject = onReject;

        if (nameText != null) nameText.text = displayName;

        if (acceptButton != null)
        {
            acceptButton.onClick.RemoveAllListeners();
            acceptButton.onClick.AddListener(() => _onAccept?.Invoke(_fromId));
        }

        if (rejectButton != null)
        {
            rejectButton.onClick.RemoveAllListeners();
            rejectButton.onClick.AddListener(() => _onReject?.Invoke(_fromId));
        }
    }
}
