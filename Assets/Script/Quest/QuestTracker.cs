using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务追踪条（左上角文字）。
///
/// 优先使用 HUD 里名为 QuestPanel 的节点；找不到（或该节点未激活）时
/// 才自建一条，保证任何场景都有显示。
/// </summary>
public sealed class QuestTracker : MonoBehaviour
{
    private const float RefreshInterval = 0.5f;

    [SerializeField] private string panelNodeName = "QuestPanel";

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

        var panel = FindDeep(transform, panelNodeName);

        if (panel != null && panel.gameObject.activeInHierarchy)
        {
            BuildOnPanel(panel);
            Debug.Log("[QUEST] 追踪条已绑定 HUD 的 QuestPanel");
        }
        else
        {
            BuildFallback();
            Debug.Log("[QUEST] HUD 里没有可用的 QuestPanel，已自建追踪条");
        }

        QuestSystem.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        QuestSystem.Changed -= Refresh;
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextRefresh) return;

        _nextRefresh = Time.unscaledTime + RefreshInterval;
        Refresh();
    }

    private void BuildOnPanel(Transform panel)
    {
        foreach (var placeholder in panel.GetComponentsInChildren<Text>(true))
        {
            if (placeholder.name == "QuestTitle" || placeholder.name == "QuestLine") continue;

            placeholder.enabled = false;
        }

        _title = CreateText(panel, "QuestTitle", 20, new Vector2(12f, -10f), 32f);
        _line = CreateText(panel, "QuestLine", 17, new Vector2(12f, -46f), 50f);
        _line.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    private void BuildFallback()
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

        var panel = new GameObject(panelNodeName, typeof(RectTransform), typeof(Image));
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
        rect.sizeDelta = new Vector2(-24f, height);

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.alignment = TextAnchor.UpperLeft;
        text.color = new Color(1f, 0.96f, 0.85f, 1f);
        text.raycastTarget = false;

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

    private static Transform FindDeep(Transform root, string nodeName)
    {
        if (root.name == nodeName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), nodeName);
            if (found != null) return found;
        }

        return null;
    }
}
