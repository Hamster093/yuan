using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD 上的任务追踪条（QuestPanel，430×104）。
/// 两行显示：任务名 + 简报（多目标用「，」拼）。
/// 没有任务时显示"暂无任务"占位，避免布局跳动。
///
/// 挂在 HUD 根上（菜单 Tools/任务/生成示例任务 会一并挂上）。
/// </summary>
public sealed class QuestTracker : MonoBehaviour
{
    [SerializeField, Tooltip("追踪条父节点名")]
    private string panelNodeName = "QuestPanel";

    [SerializeField, Tooltip("任务系统；留空自动找")]
    private QuestManager manager;

    private Text _title;
    private Text _line;

    /// <summary>
    /// 自动创建：即使 HUD 上没有挂这个组件，也能显示任务追踪。
    /// </summary>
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
        if (manager == null) manager = FindObjectOfType<QuestManager>(true);

        if (manager == null)
        {
            Debug.LogWarning("[QUEST] 场景里没有 QuestManager，任务追踪不会更新", this);
            return;
        }

        if (!Build())
        {
            CreateFallbackPanel();
        }

        manager.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (manager != null) manager.Changed -= Refresh;
    }

    private bool Build()
    {
        var panel = FindDeep(transform, panelNodeName);

        if (panel == null && transform.name != "[QuestTracker]")
        {
            Debug.LogWarning($"[QUEST] HUD 里没有 {panelNodeName} 节点", this);
            return false;
        }

        if (panel == null) return false;

        // 预制体里的占位文字不再使用，避免和两行布局打架
        foreach (var placeholder in panel.GetComponentsInChildren<Text>(true))
        {
            if (placeholder.name == "QuestTitle" || placeholder.name == "QuestLine") continue;

            placeholder.enabled = false;
        }

        _title = CreateText(panel, "QuestTitle", 20, new Vector2(12f, -10f), 32f);
        _line = CreateText(panel, "QuestLine", 17, new Vector2(12f, -46f), 50f);

        _line.horizontalOverflow = HorizontalWrapMode.Wrap;
        _line.verticalOverflow = VerticalWrapMode.Truncate;

        return true;
    }

    /// <summary>没有 HUD 面板时自建一个左上角小条，保证追踪一定可见。</summary>
    private void CreateFallbackPanel()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 470;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panelGo = new GameObject("QuestPanel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(canvasGo.transform, false);

        var rect = (RectTransform)panelGo.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -120f);
        rect.sizeDelta = new Vector2(430f, 104f);

        var image = panelGo.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.45f);
        image.raycastTarget = false;

        _title = CreateText(panelGo.transform, "QuestTitle", 20, new Vector2(12f, -10f), 32f);
        _line = CreateText(panelGo.transform, "QuestLine", 17, new Vector2(12f, -46f), 50f);

        _line.horizontalOverflow = HorizontalWrapMode.Wrap;
        _line.verticalOverflow = VerticalWrapMode.Truncate;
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
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        return text;
    }

    private void Refresh()
    {
        if (manager == null) return;

        var line = manager.TrackedProgressText(out var title, out var brief);
        bool hasQuest = !string.IsNullOrEmpty(line);

        if (_title != null)
        {
            _title.text = hasQuest ? title : "暂无任务";
            _title.color = hasQuest
                ? new Color(1f, 0.96f, 0.85f, 1f)
                : new Color(0.75f, 0.75f, 0.78f, 0.8f);
        }

        if (_line != null) _line.text = hasQuest ? brief : "找一个 NPC 接任务";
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
