using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务追踪条（左上角文字）。
///
/// 只绑定 HUD 里已有的 QuestPanel 节点；找不到时什么都不创建。
/// 任务 HUD 的预制体由各场景自己提供，这里不再运行时生成 UI。
/// </summary>
public sealed class QuestTracker : MonoBehaviour
{
    private const float RefreshInterval = 0.5f;

    [SerializeField] private string panelNodeName = "QuestPanel";

    private Text _title;
    private Text _line;
    private float _nextRefresh;

    private void Start()
    {
        QuestSystem.EnsureInitialized();

        var panel = FindDeep(transform, panelNodeName);

        if (panel == null || !panel.gameObject.activeInHierarchy)
        {
            // 没有现成的任务追踪节点就不再生成 UI，直接停用自己
            enabled = false;
            return;
        }

        BuildOnPanel(panel);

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
