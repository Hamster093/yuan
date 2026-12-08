using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务面板：左侧列表（进行中 / 已完成两个页签），右侧详情（描述、目标进度、奖励、交接 NPC）。
///
/// 按 J 打开（QuestPanelHotkey 自动创建）。
/// 白底样式，与商店/寻访一致。
/// </summary>
public sealed class QuestPanel : UIPanel
{
    private static readonly Color Paper = new Color(0.97f, 0.97f, 0.97f, 0.98f);
    private static readonly Color Ink = new Color(0.12f, 0.12f, 0.14f, 1f);
    private static readonly Color Accent = new Color(0.95f, 0.80f, 0.20f, 1f);
    private static readonly Color Card = new Color(0.90f, 0.91f, 0.93f, 1f);
    private static readonly Color TabIdle = new Color(0.84f, 0.85f, 0.87f, 1f);

    private RectTransform _listContent;
    private Text _detailTitle;
    private Text _detailBody;
    private Text _detailFooter;
    private Text _emptyHint;

    private Button _tabActive;
    private Button _tabDone;

    private readonly List<GameObject> _rows = new List<GameObject>();
    private bool _showCompleted;

    protected override void Awake()
    {
        base.Awake();

        if (FindDeep(transform, "Background") == null) Build();

        QuestSystem.EnsureInitialized();
    }

    protected override void OnOpened()
    {
        Rebuild();
    }

    protected override void OnClosed()
    {
        ClearRows();
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy) return;
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        Close();
    }

    // ---------------------------------------------------------------- 数据

    private void Rebuild()
    {
        ClearRows();

        var quests = _showCompleted ? QuestSystem.CompletedQuests() : QuestSystem.AcceptedQuests();

        foreach (var quest in quests) AddRow(quest);

        if (_emptyHint != null)
        {
            _emptyHint.enabled = quests.Count == 0;
            _emptyHint.text = _showCompleted ? "还没有完成的任务" : "没有进行中的任务\n去找 NPC 接任务吧";
        }

        Select(quests.Count > 0 ? quests[0] : null);
    }

    private void AddRow(QuestData quest)
    {
        var go = new GameObject("Row_" + quest.QuestId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(_listContent, false);

        go.GetComponent<LayoutElement>().preferredHeight = 78f;

        var bg = go.GetComponent<Image>();
        bg.color = Card;

        var button = go.GetComponent<Button>();
        button.targetGraphic = bg;

        var title = MakeText("Title", go.transform, quest.Title, 20, Ink, TextAnchor.MiddleLeft);
        Place((RectTransform)title.transform, 14f, -8f, 300f, 30f);

        string state = _showCompleted ? "已完成" : StateText(quest);
        var sub = MakeText("State", go.transform, state, 15, new Color(0.45f, 0.47f, 0.5f), TextAnchor.MiddleLeft);
        Place((RectTransform)sub.transform, 14f, -38f, 300f, 24f);

        var captured = quest;
        button.onClick.AddListener(() => Select(captured));

        _rows.Add(go);
    }

    private static string StateText(QuestData quest)
    {
        var progress = QuestSystem.GetProgress(quest.QuestId);

        if (progress == null) return "未接取";
        if (progress.readyToTurnIn) return "待交付";

        if (quest.Objectives.Count == 0) return "进行中";

        int index = Mathf.Clamp(progress.currentObjective, 0, quest.Objectives.Count - 1);

        return $"任务目标 {index + 1}/{quest.Objectives.Count}";
    }

    private void Select(QuestData quest)
    {
        if (quest == null)
        {
            if (_detailTitle != null) _detailTitle.text = "未选择任务";
            if (_detailBody != null) _detailBody.text = string.Empty;
            if (_detailFooter != null) _detailFooter.text = string.Empty;

            return;
        }

        if (_detailTitle != null) _detailTitle.text = quest.Title;

        if (_detailBody != null)
        {
            var builder = new System.Text.StringBuilder();

            builder.AppendLine(quest.Description);
            builder.AppendLine();

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                builder.AppendLine(QuestSystem.ObjectiveText(quest, i));
            }

            _detailBody.text = builder.ToString();
        }

        if (_detailFooter != null)
        {
            _detailFooter.text = $"奖励：{quest.RewardGold} 金币\n"
                                 + $"发布：{QuestSystem.NpcDisplayName(quest.GiverNpcId)}    "
                                 + $"交付：{QuestSystem.NpcDisplayName(quest.TurnInNpcId)}";
        }
    }

    private void SelectTab(bool completed)
    {
        _showCompleted = completed;

        SetTabColor(_tabActive, !completed);
        SetTabColor(_tabDone, completed);

        Rebuild();
    }

    private static void SetTabColor(Button tab, bool active)
    {
        if (tab == null) return;

        var image = tab.targetGraphic as Image;
        if (image != null) image.color = active ? Accent : TabIdle;
    }

    private void ClearRows()
    {
        foreach (var row in _rows)
        {
            if (row != null) Destroy(row);
        }

        _rows.Clear();
    }

    // ---------------------------------------------------------------- 搭界面

    private void Build()
    {
        var bg = MakeRect("Background", transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = Paper;

        var title = MakeText("Title", transform, "任务", 30, Ink, TextAnchor.MiddleLeft);
        Place((RectTransform)title.transform, 60f, -24f, 220f, 48f);

        // 页签
        _tabActive = MakeButton("TabActive", transform, "进行中", new Vector2(60f, -90f), new Vector2(150f, 46f));
        _tabActive.onClick.AddListener(() => SelectTab(false));

        _tabDone = MakeButton("TabDone", transform, "已完成", new Vector2(220f, -90f), new Vector2(150f, 46f));
        _tabDone.onClick.AddListener(() => SelectTab(true));

        // 左列表
        var listRoot = MakeRect("List", transform);
        Place(listRoot, 60f, -150f, 720f, 860f);

        var viewport = MakeRect("Viewport", listRoot);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = MakeRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlHeight = false;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;

        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = listRoot.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        _listContent = content;

        _emptyHint = MakeText("Empty", listRoot, "没有进行中的任务\n去找 NPC 接任务吧", 20,
            new Color(0.55f, 0.57f, 0.6f), TextAnchor.MiddleCenter);
        Stretch((RectTransform)_emptyHint.transform);

        // 右侧详情
        var detail = MakeRect("Detail", transform);
        Place(detail, 820f, -150f, 1040f, 860f);
        detail.gameObject.AddComponent<Image>().color = Card;

        _detailTitle = MakeText("DetailTitle", detail, "未选择任务", 28, Ink, TextAnchor.MiddleLeft);
        Place((RectTransform)_detailTitle.transform, 28f, -24f, 980f, 44f);

        var bodyRect = MakeRect("DetailBody", detail);
        Place(bodyRect, 28f, -84f, 980f, 600f);

        _detailBody = bodyRect.gameObject.AddComponent<Text>();
        _detailBody.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 20);
        _detailBody.fontSize = 20;
        _detailBody.color = new Color(0.25f, 0.26f, 0.30f);
        _detailBody.alignment = TextAnchor.UpperLeft;
        _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
        _detailBody.raycastTarget = false;

        _detailFooter = MakeText("DetailFooter", detail, string.Empty, 19,
            new Color(0.72f, 0.55f, 0.10f), TextAnchor.UpperLeft);
        Place((RectTransform)_detailFooter.transform, 28f, -700f, 980f, 90f);

        // 关闭
        var close = MakeButton("Close", transform, "×", new Vector2(1860f, -24f), new Vector2(64f, 64f));
        close.onClick.AddListener(Close);

        SelectTab(false);
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Text MakeText(string name, Transform parent, string content, int size, Color color, TextAnchor anchor)
    {
        var rect = MakeRect(name, parent);

        var text = rect.gameObject.AddComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.text = content;
        text.color = color;
        text.alignment = anchor;
        text.raycastTarget = false;

        return text;
    }

    private Button MakeButton(string name, Transform parent, string label, Vector2 position, Vector2 size)
    {
        var rect = MakeRect(name, parent);
        Place(rect, position.x, position.y, size.x, size.y);

        var image = rect.gameObject.AddComponent<Image>();
        image.color = TabIdle;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        var text = MakeText("Label", rect, label, 20, Ink, TextAnchor.MiddleCenter);
        Stretch((RectTransform)text.transform);

        return button;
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

/// <summary>按 J 打开任务面板（自动创建，不需要挂场景）。</summary>
public sealed class QuestPanelHotkey : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<QuestPanelHotkey>() != null) return;

        var go = new GameObject("[QuestPanelHotkey]");
        DontDestroyOnLoad(go);
        go.AddComponent<QuestPanelHotkey>();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.J)) return;
        if (DialogueUI.IsOpen || SocialUI.IsOpen || FriendPanel.IsOpen || PartyPanel.IsOpen || SocialOverlay.AnyModalOpen) return;

        UIManager.Open<QuestPanel>();
    }
}
