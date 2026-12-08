using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>私聊会话窗口：标题、聊天记录、输入框、发送/关闭。</summary>
public sealed class PrivateChatWindow : MonoBehaviour
{
    public Text titleText;
    public ScrollRect scrollRect;
    public Text logText;
    public InputField inputField;
    public Button sendButton;
    public Button closeButton;

    private readonly System.Collections.Generic.List<string> _previewLines =
        new System.Collections.Generic.List<string>();

    private int _peerId;
    private string _peerName;
    private bool _preview;
    private bool _opened;
    private Coroutine _refocus;

    private void Awake()
    {
        if (sendButton != null) sendButton.onClick.AddListener(Send);
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        if (inputField != null)
        {
            inputField.lineType = InputField.LineType.SingleLine;
            inputField.onEndEdit.AddListener(OnInputEndEdit);
        }
    }

    private void OnEnable()
    {
        SocialClient.Changed += OnSocialChanged;
    }

    private void OnDisable()
    {
        SocialClient.Changed -= OnSocialChanged;
    }

    public void Open(int peerId, string peerName, bool preview)
    {
        _peerId = peerId;
        _peerName = peerName;
        _preview = preview;
        _opened = true;

        SocialClient.ActiveChatPeer = peerId;
        SocialClient.MarkRead(peerId);

        if (titleText != null) titleText.text = peerName;

        gameObject.SetActive(true);

        if (_preview && _previewLines.Count == 0)
        {
            _previewLines.Add($"[系统] 这是 {peerName} 的预览会话");
        }

        if (inputField != null) inputField.text = string.Empty;

        Refresh();
        FocusNextFrame();
    }

    public void Close()
    {
        _opened = false;

        if (SocialClient.ActiveChatPeer == _peerId) SocialClient.ActiveChatPeer = 0;

        if (inputField != null)
        {
            inputField.DeactivateInputField();
            inputField.text = string.Empty;
        }

        gameObject.SetActive(false);
    }

    private void OnSocialChanged()
    {
        if (!_opened || _preview) return;

        Refresh();
    }

    private void OnInputEndEdit(string value)
    {
        if (!_opened) return;

        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        if (!enter) return;

        Send();

        if (inputField != null)
        {
            inputField.text = string.Empty;
            FocusNextFrame();
        }
    }

    private void Send()
    {
        if (inputField == null) return;

        string text = inputField.text.Trim();
        if (text.Length == 0) return;

        if (_preview)
        {
            _previewLines.Add("[我] " + text);
            inputField.text = string.Empty;
            Refresh();
            return;
        }

        SocialClient.SendPrivateChat(_peerId, text);
        inputField.text = string.Empty;
    }

    private void Refresh()
    {
        if (logText == null) return;

        var builder = new StringBuilder();

        if (_preview)
        {
            foreach (string line in _previewLines) builder.Append(line).Append('\n');
        }
        else
        {
            var thread = SocialClient.GetThread(_peerId);
            int localId = SocialClient.LocalPlayerId;

            foreach (var line in thread)
            {
                string who = line.senderId == localId
                    ? "我"
                    : (string.IsNullOrEmpty(line.senderName) ? _peerName : line.senderName);

                builder.Append('[').Append(who).Append("] ").Append(line.text).Append('\n');
            }
        }

        logText.text = builder.ToString();

        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private void FocusNextFrame()
    {
        if (_refocus != null) StopCoroutine(_refocus);
        _refocus = StartCoroutine(FocusRoutine());
    }

    private IEnumerator FocusRoutine()
    {
        yield return null;

        if (_opened && inputField != null) inputField.ActivateInputField();

        _refocus = null;
    }
}
