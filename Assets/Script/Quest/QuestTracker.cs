using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务追踪条：屏幕左上角两行（任务名 + 当前目标进度）。
///
/// 设计上不再依赖 HUD 里的 QuestPanel——那玩意可能被隐藏/被别的布局挡住，
/// 之前"从来没见过追踪条"就是这个原因。现在固定自建 Canvas，一定可见。
/// </summary>
public sealed class QuestTracker : MonoBehaviour
{
    private const float RefreshInterval = 0.5f;

    private Text _title;
    private Text _line;
    private float _nextRefresh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<QuestTracker>(true) != null) return;

        var go = new GameObject("[QuestTracker]");
        DontDestroyOnLoad(go);
        go.AddComponent<QuestTracker>();
    }

    private void Start()
    {
        QuestSystem.EnsureInitialized();
        Build();

        QuestSystem.Changed += Refresh;
        Refresh();

        Debug.Log($"[QUEST] 追踪条已创建（位置：屏幕左上角）");
    }

    private void OnDestroy()
    {
        QuestSystem.Changed -= Refresh;
    }

    private void Update()
    {
        // 兜底：即使漏了事件，也保证半秒内更新一次
        if (Time.unscaledTime < _nextRefresh) return;

        _nextRefresh = Time.unscaledTime + RefreshInterval;
        Refresh();
    }

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = new GameObject("QuestPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGo.transform, false);

        var rect = (RectTransform)panel.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -24f);
        rect.sizeDelta = new Vector2(430f, 104f);

        var image = panel.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.5f);
        image.raycastTarget = false;

        _title = CreateText(panel.transform, "QuestTitle", 22, new Vector2(14f, -10f), 34f);
        _line = CreateText(panel.transform, "QuestLine", 18, new Vector2(14f, -48f), 46f);
        _line.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    private static Text CreateText(Transform parent, string name, int size, Vector2 position, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(-28f, height);

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.alignment = TextAnchor.UpperLeft;
        text.color = new Color(1f, 0.96f, 0.85f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        return text;
    }

    private void Refresh()
    {
        if (_title == null || _line == null) return;

        var line = QuestSystem.TrackedText(out var title, out var brief);
        bool hasQuest = !string.IsNullOrEmpty(line);

        _title.text = hasQuest ? title : "暂无任务";
        _title.color = hasQuest
            ? new Color(1f, 0.96f, 0.85f, 1f)
            : new Color(0.72f, 0.74f, 0.78f, 0.95f);

        _line.text = hasQuest ? brief : QuestSystem.HintText();
    }
}
