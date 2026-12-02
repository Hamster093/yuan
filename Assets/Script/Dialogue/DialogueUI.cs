using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 极简对话界面：屏幕下方一个文本框，显示"说话人 + 台词"。
/// 点击任意位置 / 按空格 / 按 F 继续；最后一句结束后回调。
///
/// 自动创建，不依赖预制体。IsOpen 会被 CursorManager 读取，打开时释放光标。
/// </summary>
public sealed class DialogueUI : MonoBehaviour
{
    private static DialogueUI _instance;

    public static bool IsOpen { get; private set; }

    private CanvasGroup _group;
    private Text _speaker;
    private Text _body;
    private Text _hint;

    private DialogueData _data;
    private int _index;
    private Action _onComplete;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<DialogueUI>() != null) return;

        var go = new GameObject("[DialogueUI]");
        DontDestroyOnLoad(go);
        go.AddComponent<DialogueUI>();
    }

    private static DialogueUI Ensure()
    {
        if (_instance != null) return _instance;

        var existing = FindObjectOfType<DialogueUI>();
        if (existing != null)
        {
            _instance = existing;
            return _instance;
        }

        var go = new GameObject("[DialogueUI]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<DialogueUI>();

        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        Build();
        Hide();
    }

    /// <summary>播放一段对话，结束（或关闭）后回调。</summary>
    public static void Play(DialogueData data, Action onComplete = null)
    {
        if (data == null || !data.IsValid)
        {
            onComplete?.Invoke();
            return;
        }

        var ui = Ensure();
        ui.Begin(data, onComplete);
    }

    /// <summary>直接播一组台词（不用资产）；任务里的对话就走这里。</summary>
    public static void PlayLines(string speaker, System.Collections.Generic.IReadOnlyList<string> lines, Action onComplete = null)
    {
        if (lines == null || lines.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        var ui = Ensure();
        ui.BeginLines(speaker, lines, onComplete);
    }

    private System.Collections.Generic.IReadOnlyList<string> _plainLines;

    private void BeginLines(string speaker, System.Collections.Generic.IReadOnlyList<string> lines, Action onComplete)
    {
        _data = null;
        _plainLines = lines;
        _index = 0;
        _onComplete = onComplete;

        _speaker.text = string.IsNullOrEmpty(speaker) ? "NPC" : speaker;
        ShowCurrent();

        IsOpen = true;
        _openedFrame = Time.frameCount;
        _group.alpha = 1f;
        _group.blocksRaycasts = true;
    }

    private void Begin(DialogueData data, Action onComplete)
    {
        _data = data;
        _plainLines = null;
        _index = 0;
        _onComplete = onComplete;

        _speaker.text = data.SpeakerName;
        ShowCurrent();

        IsOpen = true;
        _openedFrame = Time.frameCount;
        _group.alpha = 1f;
        _group.blocksRaycasts = true;
    }

    private void ShowCurrent()
    {
        int count = _plainLines != null ? _plainLines.Count : (_data != null ? _data.Lines.Count : 0);

        if (_index >= count)
        {
            Finish();
            return;
        }

        _body.text = _plainLines != null ? _plainLines[_index] : _data.Lines[_index].text;
        _hint.text = _index == count - 1 ? "点击结束" : "点击继续";
    }

    private int _openedFrame = -1;

    private void Update()
    {
        if (!IsOpen) return;

        // 打开对话的那一帧可能正好还在读同一个 F 键（触发交互的那一下），
        // 不忽略的话一句话的对话会瞬间翻完并关闭（表现是光标闪一下）。
        if (Time.frameCount <= _openedFrame) return;

        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F))
        {
            _index++;
            ShowCurrent();
        }
    }

    private void Finish()
    {
        var data = _data;
        var callback = _onComplete;

        _data = null;
        _onComplete = null;

        Hide();

        callback?.Invoke();
    }

    private void Hide()
    {
        IsOpen = false;
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
    }

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 560;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 全屏点击区（挡住并接收点击）
        var groupGo = new GameObject("Root", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        groupGo.transform.SetParent(canvasGo.transform, false);

        var rect = (RectTransform)groupGo.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var block = groupGo.GetComponent<Image>();
        block.color = new Color(0f, 0f, 0f, 0.15f);

        _group = groupGo.GetComponent<CanvasGroup>();

        // 文本框
        var box = new GameObject("Box", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(groupGo.transform, false);

        var boxRect = (RectTransform)box.transform;
        boxRect.anchorMin = new Vector2(0.5f, 0f);
        boxRect.anchorMax = new Vector2(0.5f, 0f);
        boxRect.pivot = new Vector2(0.5f, 0f);
        boxRect.anchoredPosition = new Vector2(0f, 60f);
        boxRect.sizeDelta = new Vector2(1200f, 220f);

        var boxImage = box.GetComponent<Image>();
        boxImage.color = new Color(0.08f, 0.09f, 0.11f, 0.92f);

        _speaker = CreateText(box.transform, "Speaker", 24, new Color(1f, 0.85f, 0.4f),
            new Vector2(28f, -14f), new Vector2(600f, 34f), TextAnchor.UpperLeft);

        _body = CreateText(box.transform, "Body", 22, new Color(0.96f, 0.96f, 0.96f),
            new Vector2(28f, -56f), new Vector2(1144f, 120f), TextAnchor.UpperLeft);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;

        _hint = CreateText(box.transform, "Hint", 16, new Color(0.7f, 0.72f, 0.75f),
            new Vector2(28f, -186f), new Vector2(1144f, 24f), TextAnchor.LowerRight);
    }

    private static Text CreateText(Transform parent, string name, int size, Color color,
        Vector2 position, Vector2 size2, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size2;

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.raycastTarget = false;

        return text;
    }
}
