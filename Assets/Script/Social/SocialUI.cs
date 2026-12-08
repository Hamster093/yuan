using System.Collections;
using System.Text;
using Mirror;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 世界聊天 + 在线玩家面板（运行时生成，不依赖预制体）。
///
/// 回车打开 / 聚焦输入框，再次回车发送，Esc 关闭。
/// 打开时 SocialUI.IsOpen = true：玩家移动、攻击、切人热键都会被屏蔽，光标释放。
/// </summary>
public sealed class SocialUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    private GameObject _panel;
    private InputField _input;
    private Text _chatText;
    private Text _onlineText;
    private Text _friendText;
    private Text _hint;

    private Coroutine _refocus;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<SocialUI>() != null) return;

        var go = new GameObject("[SocialUI]");
        DontDestroyOnLoad(go);
        go.AddComponent<SocialUI>();
    }

    private void Awake()
    {
        // 第一次连接前就注册，避免刚 spawn 时的在线表广播没有 handler；
        // 断线重连后 Mirror 会清空 handler，Player.OnStartLocalPlayer 会再注册一次。
        SocialClient.EnsureHandlers();

        Build();

        SocialClient.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        SocialClient.Changed -= Refresh;
    }

    private static bool CanUse
    {
        get
        {
            if (!NetworkClient.active || NetworkClient.localPlayer == null) return false;
            if (DialogueUI.IsOpen || GachaCinematic.IsPlaying) return false;
            if (FriendPanel.IsOpen) return false;
            if (PartyPanel.IsOpen) return false;
            if (SocialOverlay.AnyModalOpen) return false;
            if (UIManager.Instance != null && UIManager.Instance.HasFullscreenOpen) return false;

            return true;
        }
    }

    private void Update()
    {
        if (!CanUse)
        {
            if (IsOpen) Close();
            if (_hint != null && _hint.gameObject.activeSelf) _hint.gameObject.SetActive(false);
            return;
        }

        if (!IsOpen && _hint != null && !_hint.gameObject.activeSelf) _hint.gameObject.SetActive(true);

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (!IsOpen) Open();
            else if (_input != null && !_input.isFocused) _input.ActivateInputField();
        }

        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void Open()
    {
        EnsureEventSystem();

        IsOpen = true;

        if (_panel != null) _panel.SetActive(true);
        if (_hint != null) _hint.gameObject.SetActive(false);

        if (_input != null)
        {
            _input.text = string.Empty;
            _input.ActivateInputField();
        }

        if (_refocus != null) StopCoroutine(_refocus);
        _refocus = StartCoroutine(FocusNextFrame());
    }

    private void Close()
    {
        IsOpen = false;

        if (_panel != null) _panel.SetActive(false);

        if (_input != null)
        {
            _input.DeactivateInputField();
            _input.text = string.Empty;
        }

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        if (_hint != null) _hint.gameObject.SetActive(CanUse);
    }

    private IEnumerator FocusNextFrame()
    {
        yield return null;

        if (IsOpen && _input != null) _input.ActivateInputField();

        _refocus = null;
    }

    private void OnInputEndEdit(string value)
    {
        if (!IsOpen) return;

        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        if (!enter) return;

        string text = (value ?? string.Empty).Trim();

        if (_input != null) _input.text = string.Empty;
        if (text.Length > 0) SocialClient.HandleInput(text);

        if (_refocus != null) StopCoroutine(_refocus);
        _refocus = StartCoroutine(FocusNextFrame());
    }

    private void Refresh()
    {
        if (_onlineText != null)
        {
            var builder = new StringBuilder();
            builder.Append("在线 ").Append(SocialClient.Players.Count).Append('\n');

            int localId = SocialClient.LocalPlayerId;

            foreach (var player in SocialClient.Players)
            {
                builder.Append('[').Append(player.id).Append("] ").Append(player.name);

                if (player.id == localId) builder.Append(" (你)");

                builder.Append('\n');
            }

            _onlineText.text = builder.ToString();
        }

        if (_friendText != null)
        {
            var builder = new StringBuilder();
            builder.Append("好友 ").Append(SocialClient.Friends.Count).Append('\n');

            foreach (var friend in SocialClient.Friends)
            {
                builder.Append('[').Append(friend.id).Append("] ").Append(friend.name)
                    .Append(IsOnline(friend.id) ? " 在线" : " 离线").Append('\n');
            }

            if (SocialClient.Pending.Count > 0)
            {
                builder.Append("请求:\n");

                foreach (var pending in SocialClient.Pending)
                {
                    builder.Append('[').Append(pending.id).Append("] ").Append(pending.name).Append('\n');
                }
            }

            _friendText.text = builder.ToString();
        }

        if (_chatText != null)
        {
            var builder = new StringBuilder();
            int start = Mathf.Max(0, SocialClient.Lines.Count - 9);

            for (int i = start; i < SocialClient.Lines.Count; i++)
            {
                var line = SocialClient.Lines[i];

                if (line.senderId == 0)
                {
                    builder.Append("<color=#9fd3ff>")
                        .Append(Escape(line.senderName)).Append("：")
                        .Append(Escape(line.text))
                        .Append("</color>\n");
                }
                else if (line.isPrivate)
                {
                    builder.Append("<color=#b8ffb8>[私聊] [").Append(line.senderId).Append("] ")
                        .Append(Escape(line.senderName)).Append("</color>：")
                        .Append(Escape(line.text)).Append('\n');
                }
                else
                {
                    builder.Append("<color=#ffd479>[").Append(line.senderId).Append("] ")
                        .Append(Escape(line.senderName)).Append("</color>：")
                        .Append(Escape(line.text)).Append('\n');
                }
            }

            _chatText.text = builder.ToString();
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

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        return value.Replace("<", "＜").Replace(">", "＞");
    }

    // ---------------------------------------------------------------- UI

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        // 聊天面板用固定像素，避免在 800x500 的开发窗口里被 1920 参考分辨率缩得看不清
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(canvasGo.transform, false);

        var panelRect = (RectTransform)panelGo.transform;
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(0f, 0f);
        panelRect.pivot = new Vector2(0f, 0f);
        panelRect.anchoredPosition = new Vector2(24f, 24f);
        panelRect.sizeDelta = new Vector2(640f, 280f);

        var panelImage = panelGo.GetComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.55f);
        panelImage.raycastTarget = true;

        _panel = panelGo;
        _panel.SetActive(false);

        CreateText(panelGo.transform, "Title", "世界频道 / 好友", 18, new Vector2(12f, -8f), new Vector2(300f, 24f),
            TextAnchor.UpperLeft, new Color(1f, 0.95f, 0.75f, 1f));

        _onlineText = CreateText(panelGo.transform, "Online", string.Empty, 15, new Vector2(12f, -38f),
            new Vector2(130f, 190f), TextAnchor.UpperLeft, new Color(0.75f, 0.9f, 1f, 1f), false);

        _friendText = CreateText(panelGo.transform, "Friends", string.Empty, 15, new Vector2(152f, -38f),
            new Vector2(190f, 190f), TextAnchor.UpperLeft, new Color(0.85f, 1f, 0.9f, 1f), false);

        _chatText = CreateText(panelGo.transform, "Chat", string.Empty, 15, new Vector2(352f, -38f),
            new Vector2(276f, 190f), TextAnchor.UpperLeft, Color.white, false);
        _chatText.supportRichText = true;
        _chatText.verticalOverflow = VerticalWrapMode.Truncate;

        var inputGo = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
        inputGo.transform.SetParent(panelGo.transform, false);

        var inputRect = (RectTransform)inputGo.transform;
        inputRect.anchorMin = new Vector2(0f, 0f);
        inputRect.anchorMax = new Vector2(0f, 0f);
        inputRect.pivot = new Vector2(0f, 0f);
        inputRect.anchoredPosition = new Vector2(12f, 12f);
        inputRect.sizeDelta = new Vector2(616f, 30f);

        var inputImage = inputGo.GetComponent<Image>();
        inputImage.color = new Color(0f, 0f, 0f, 0.6f);

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(inputGo.transform, false);
        Stretch(textGo.GetComponent<RectTransform>(), 10f, 4f);

        var inputText = textGo.GetComponent<Text>();
        inputText.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 15);
        inputText.fontSize = 15;
        inputText.alignment = TextAnchor.MiddleLeft;
        inputText.color = Color.white;
        inputText.supportRichText = false;
        inputText.raycastTarget = false;

        var placeholderGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
        placeholderGo.transform.SetParent(inputGo.transform, false);
        Stretch(placeholderGo.GetComponent<RectTransform>(), 10f, 4f);

        var placeholder = placeholderGo.GetComponent<Text>();
        placeholder.font = inputText.font;
        placeholder.fontSize = 15;
        placeholder.alignment = TextAnchor.MiddleLeft;
        placeholder.color = new Color(1f, 1f, 1f, 0.35f);
        placeholder.raycastTarget = false;
        placeholder.text = "回车发送 · /add 2 · /accept 2 · /w 2 内容";

        _input = inputGo.GetComponent<InputField>();
        _input.textComponent = inputText;
        _input.placeholder = placeholder;
        _input.targetGraphic = inputImage;
        _input.lineType = InputField.LineType.SingleLine;
        _input.characterLimit = 120;
        _input.caretColor = Color.white;
        _input.selectionColor = new Color(0.3f, 0.6f, 1f, 0.5f);
        _input.onEndEdit.AddListener(OnInputEndEdit);

        _hint = CreateText(canvasGo.transform, "Hint", "回车 聊天", 14, new Vector2(24f, 6f),
            new Vector2(240f, 22f), TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.45f));
        _hint.raycastTarget = false;
        _hint.gameObject.SetActive(false);
    }

    private static Text CreateText(Transform parent, string name, string content, int size, Vector2 position,
        Vector2 sizeDelta, TextAnchor alignment, Color color, bool raycastTarget = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = sizeDelta;

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = raycastTarget;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.text = content;

        return text;
    }

    private static void Stretch(RectTransform rect, float horizontalPadding, float verticalPadding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(horizontalPadding, verticalPadding);
        rect.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        var existing = FindObjectsOfType<EventSystem>(true);

        if (existing.Length > 0)
        {
            if (existing[0] != null) existing[0].gameObject.SetActive(true);
            return;
        }

        var go = new GameObject("[SocialEventSystem]", typeof(EventSystem), typeof(StandaloneInputModule));
        DontDestroyOnLoad(go);
    }
}
