using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务目标方位指示：
///   1. 目标头顶生成一个标记（世界空间，面向相机）
///   2. 屏幕边缘画箭头指向目标；目标在画面内时显示就近的小标记 + 距离
///
/// 目标物体靠名字匹配任务目标的 targetId（包含匹配，不区分大小写）。
/// 自动创建，不进场景也能用。
/// </summary>
public sealed class QuestDirectionHUD : MonoBehaviour
{
    private const float RefreshInterval = 0.15f;
    private const float EdgeMargin = 60f;

    private QuestManager _manager;
    private QuestData _quest;
    private string _cachedTargetId;
    private Transform _target;
    private float _nextRefresh;

    private RectTransform _canvasRect;
    private Text _arrow;
    private Text _label;
    private TextMesh _worldMarker;
    private Camera _camera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<QuestDirectionHUD>() != null) return;

        var go = new GameObject("[QuestDirectionHUD]");
        DontDestroyOnLoad(go);
        go.AddComponent<QuestDirectionHUD>();
    }

    private void Awake()
    {
        Build();
        Hide();
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextRefresh)
        {
            UpdateScreen();
            return;
        }

        _nextRefresh = Time.unscaledTime + RefreshInterval;
        RefreshTarget();
        UpdateScreen();
    }

    // ---------------------------------------------------------------- 目标解析

    private void RefreshTarget()
    {
        if (_manager == null) _manager = FindObjectOfType<QuestManager>(true);
        if (_manager == null)
        {
            _target = null;
            return;
        }

        var objective = _manager.TrackedObjective(out _quest);

        // 目标没填 targetId，或已经处于"待交付"：指向提供该任务的任务 NPC
        if (objective == null || string.IsNullOrEmpty(objective.targetId) || _manager.IsReadyToTurnIn(_quest.QuestId))
        {
            _target = FindGiverFor(_quest);

            return;
        }

        if (_cachedTargetId == objective.targetId && _target != null) return;

        _cachedTargetId = objective.targetId;
        _target = FindTarget(objective.targetId);

        if (_target == null) Debug.LogWarning($"[QUEST-HUD] 场景里没找到名字含「{objective.targetId}」的物体");
    }

    /// <summary>
    /// 交付阶段找该找谁：优先找"任务列表里含这条"的 NPC；
    /// 没有就往回退——任何带交付对话的 NPC → 场景里最近的 NPC。
    /// 全都找不到才返回 null 并打日志提示怎么配。
    /// </summary>
    private static Transform FindGiverFor(QuestData quest)
    {
        if (quest == null) return null;

        var givers = FindObjectsOfType<QuestGiver>(true);

        foreach (var giver in givers)
        {
            if (giver != null && giver.Offers(quest.QuestId)) return giver.transform;
        }

        foreach (var giver in givers)
        {
            if (giver != null && giver.HasDialogueFor(quest.QuestId)) return giver.transform;
        }

        // 兜底：找一个最近的 NPC，至少让玩家知道往哪走
        Transform nearest = null;
        float best = float.MaxValue;
        var camera = Camera.main;
        Vector3 origin = camera != null ? camera.transform.position : Vector3.zero;

        foreach (var giver in givers)
        {
            if (giver == null) continue;

            float distance = Vector3.Distance(origin, giver.transform.position);
            if (distance >= best) continue;

            best = distance;
            nearest = giver.transform;
        }

        if (nearest == null)
        {
            Debug.LogWarning($"[QUEST-HUD] 任务 {quest.QuestId} 待交付，但场景里没有 QuestGiver。"
                             + "请在 NPC 的 QuestGiver.questIds 里加上这条任务 id。");
        }

        return nearest;
    }

    private static Transform FindTarget(string targetId)
    {
        string key = targetId.ToLowerInvariant();

        foreach (var behaviour in FindObjectsOfType<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;

            if (behaviour is QuestGiver giver && giver.DisplayName.ToLowerInvariant().Contains(key))
            {
                return giver.transform;
            }
        }

        foreach (var transform in FindObjectsOfType<Transform>(true))
        {
            if (transform == null) continue;
            if (!transform.name.ToLowerInvariant().Contains(key)) continue;

            // 跳过 UI
            if (transform.GetComponentInParent<Canvas>() != null) continue;

            return transform;
        }

        return null;
    }

    // ---------------------------------------------------------------- 显示

    private void UpdateScreen()
    {
        if (_arrow == null || _camera == null) return;

        if (_target == null)
        {
            Hide();
            return;
        }

        Vector3 world = _target.position + Vector3.up * 2.4f;
        Vector3 screen = _camera.WorldToScreenPoint(world);

        bool behind = screen.z < 0f;

        if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 1f);

        float distance = Vector3.Distance(_camera.transform.position, _target.position);

        bool onScreen = !behind && screen.x > EdgeMargin && screen.x < Screen.width - EdgeMargin
                        && screen.y > EdgeMargin && screen.y < Screen.height - EdgeMargin;

        // 屏幕坐标 → Canvas 本地坐标（Overlay 时相机传 null）
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _canvasRect, screen, null, out var local);

        if (onScreen)
        {
            _arrow.rectTransform.anchoredPosition = local;
            _arrow.rectTransform.localEulerAngles = Vector3.zero;
            _arrow.color = new Color(1f, 0.86f, 0.3f, 0.95f);
        }
        else
        {
            // 贴到屏幕边缘并旋转朝外
            Vector2 dir = local - Vector2.zero;

            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;

            Vector2 half = new Vector2(
                _canvasRect.rect.width * 0.5f - EdgeMargin,
                _canvasRect.rect.height * 0.5f - EdgeMargin);

            float scale = Mathf.Min(
                half.x / Mathf.Max(Mathf.Abs(dir.x), 0.001f),
                half.y / Mathf.Max(Mathf.Abs(dir.y), 0.001f));

            Vector2 edge = dir * Mathf.Min(scale, 1f);

            _arrow.rectTransform.anchoredPosition = edge;
            _arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg - 90f);
            _arrow.color = new Color(1f, 0.86f, 0.3f, 0.95f);
        }

        if (_label != null)
        {
            _label.enabled = true;
            _label.rectTransform.anchoredPosition = _arrow.rectTransform.anchoredPosition + new Vector2(46f, -10f);
            _label.text = $"{_target.name}  {distance:0}m";

            if (_quest != null) _label.text = $"{_quest.Title}\n{_label.text}";
        }

        UpdateWorldMarker(world);
    }

    private void UpdateWorldMarker(Vector3 world)
    {
        if (_worldMarker == null || _target == null) return;

        if (_worldMarker.transform.parent != _target)
        {
            _worldMarker.transform.SetParent(_target, false);
            _worldMarker.transform.localPosition = new Vector3(0f, 2.4f, 0f);
        }

        _worldMarker.transform.rotation = _camera.transform.rotation;
        _worldMarker.text = "！";
    }

    private void Hide()
    {
        if (_arrow != null) _arrow.color = new Color(1f, 0.86f, 0.3f, 0f);
        if (_label != null) _label.enabled = false;
        if (_worldMarker != null) _worldMarker.text = string.Empty;
    }

    // ---------------------------------------------------------------- 搭建

    private void Build()
    {
        _camera = Camera.main;

        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 480;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        _canvasRect = (RectTransform)root.transform;
        _canvasRect.anchorMin = Vector2.zero;
        _canvasRect.anchorMax = Vector2.one;
        _canvasRect.offsetMin = Vector2.zero;
        _canvasRect.offsetMax = Vector2.zero;

        // 箭头：直接用文字三角，不再复用金币图标（之前会误显示成金币）
        var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(Text));
        arrowGo.transform.SetParent(_canvasRect, false);

        var arrowRect = (RectTransform)arrowGo.transform;
        arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
        arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
        arrowRect.pivot = new Vector2(0.5f, 0.5f);
        arrowRect.sizeDelta = new Vector2(56f, 56f);

        _arrow = arrowGo.GetComponent<Text>();
        _arrow.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 40);
        _arrow.fontSize = 40;
        _arrow.alignment = TextAnchor.MiddleCenter;
        _arrow.text = "▲";
        _arrow.color = new Color(1f, 0.86f, 0.3f, 0.95f);
        _arrow.raycastTarget = false;

        // 文字
        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(_canvasRect, false);

        var labelRect = (RectTransform)labelGo.transform;
        labelRect.anchorMin = new Vector2(0.5f, 0.5f);
        labelRect.anchorMax = new Vector2(0.5f, 0.5f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.sizeDelta = new Vector2(280f, 48f);

        _label = labelGo.GetComponent<Text>();
        _label.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 20);
        _label.fontSize = 20;
        _label.alignment = TextAnchor.MiddleLeft;
        _label.color = new Color(1f, 0.95f, 0.8f);
        _label.raycastTarget = false;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;

        // 头顶标记（世界空间文字）
        var markerGo = new GameObject("QuestMarker");
        markerGo.transform.SetParent(transform, false);

        _worldMarker = markerGo.AddComponent<TextMesh>();
        _worldMarker.text = "！";
        _worldMarker.fontSize = 96;
        _worldMarker.characterSize = 0.08f;
        _worldMarker.anchor = TextAnchor.MiddleCenter;
        _worldMarker.alignment = TextAlignment.Center;
        _worldMarker.color = new Color(1f, 0.84f, 0.25f);
    }
}
