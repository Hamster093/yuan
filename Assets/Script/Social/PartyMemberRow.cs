using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>队伍面板里的一行成员。</summary>
public sealed class PartyMemberRow : MonoBehaviour
{
    public Text nameText;
    public Text roleText;
    public Button kickButton;

    private int _playerId;
    private Action<int> _onKick;

    public void Bind(int playerId, string displayName, bool isLeader, bool isSelf, Action<int> onKick)
    {
        _playerId = playerId;
        _onKick = onKick;

        if (nameText != null)
        {
            nameText.text = isSelf ? $"{displayName}（你）" : displayName;
        }

        if (roleText != null)
        {
            roleText.text = isLeader ? "队长" : "队员";
            roleText.color = isLeader
                ? new Color(1f, 0.85f, 0.35f, 1f)
                : new Color(0.65f, 0.68f, 0.75f, 1f);
        }

        if (kickButton == null) return;

        bool canKick = !isSelf && onKick != null;
        kickButton.gameObject.SetActive(canKick);

        if (!canKick) return;

        kickButton.onClick.RemoveAllListeners();
        kickButton.onClick.AddListener(() => _onKick?.Invoke(_playerId));
    }
}
