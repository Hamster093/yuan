using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD 上的任务追踪条：找到名为 QuestPanel 的节点，在里面显示
/// 「任务标题 / 目标（进度）」一行文字。
///
/// 挂在 HUD 根上（菜单 Tools/任务/生成示例任务 会一并挂上）。
/// </summary>
public sealed class QuestTracker : MonoBehaviour
{
    [SerializeField, Tooltip("追踪条父节点名")]
    private string panelNodeName = "QuestPanel";

    [SerializeField, Tooltip("文字节点名；留空则自动用 QuestPanel 下的第一个 Text，没有就新建")]
    private string labelNodeName = "";

    [SerializeField, Tooltip("任务系统；留空自动找")]
    private QuestManager manager;

    private Text _title;
    private Text _line;

    private void Start()
    {
        if (manager == null) manager = FindObjectOfType<QuestManager>(true);

        if (manager == null)
        {
            Debug.LogWarning("[QUEST] 场景里没有 QuestManager，任务追踪不会更新", this);
            return;
        }

        Build();

        manager.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (manager != null) manager.Changed -= Refresh;
    }

    private void Build()
    {
        var panel = FindDeep(transform, panelNodeName);
        if (panel == null)
        {
            Debug.LogWarning($"[QUEST] HUD 里没有 {panelNodeName} 节点", this);
            return;
        }

        var existing = panel.GetComponentInChildren<Text>(true);

        if (existing != null && string.IsNullOrEmpty(labelNodeName))
        {
            // 复用现有文字，标题行另建
            _line = existing;
            _title = CreateText(panel, "QuestTitle", 20, new Vector2(8f, -6f));
        }
        else
        {
            _title = CreateText(panel, "QuestTitle", 20, new Vector2(8f, -6f));
            _line = CreateText(panel, "QuestLine", 18, new Vector2(8f, -34f));
        }
    }

    private static Text CreateText(Transform parent, string name, int size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(-16f, 30f);

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = new Color(1f, 0.96f, 0.85f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        return text;
    }

    private void Refresh()
    {
        if (manager == null) return;

        var text = manager.TrackedProgressText(out var title, out var line);

        bool hasQuest = !string.IsNullOrEmpty(text);

        if (_title != null)
        {
            _title.text = hasQuest ? title : "暂无任务";

            // 任务栏常驻：没有任务时也显示，别让布局跳
            _title.color = hasQuest
                ? new Color(1f, 0.96f, 0.85f, 1f)
                : new Color(0.75f, 0.75f, 0.78f, 0.8f);
        }

        if (_line != null) _line.text = hasQuest ? line : string.Empty;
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
