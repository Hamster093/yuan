using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 交互提示的显示端：底部居中一行文字，订阅 InteractionPrompt.Changed。
/// 自动创建（RuntimeInitializeOnLoadMethod），不需要在场景里挂。
/// </summary>
public sealed class InteractionPromptView : MonoBehaviour
{
    private const float Width = 640f;
    private const float Height = 56f;

    private Text _text;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<InteractionPromptView>() != null) return;

        var go = new GameObject("[InteractionPromptView]");
        DontDestroyOnLoad(go);
        go.AddComponent<InteractionPromptView>();
    }

    private void Awake()
    {
        Build();

        InteractionPrompt.Changed += OnChanged;
        OnChanged(InteractionPrompt.Current);
    }

    private void OnDestroy()
    {
        InteractionPrompt.Changed -= OnChanged;
    }

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var textGo = new GameObject("Hint", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);

        var rect = (RectTransform)textGo.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 140f);
        rect.sizeDelta = new Vector2(Width, Height);

        _text = textGo.GetComponent<Text>();
        _text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 26);
        _text.fontSize = 26;
        _text.alignment = TextAnchor.MiddleCenter;
        _text.color = new Color(1f, 0.95f, 0.75f, 1f);
        _text.raycastTarget = false;
        _text.horizontalOverflow = HorizontalWrapMode.Overflow;
        _text.text = string.Empty;
    }

    private void OnChanged(string content)
    {
        if (_text == null) return;

        _text.text = content ?? string.Empty;
    }
}
