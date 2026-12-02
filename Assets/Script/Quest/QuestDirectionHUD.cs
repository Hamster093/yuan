using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 任务方向指示：
///   1. 目标头顶有一个「!」标记（世界空间，始终朝向相机）
///   2. 屏幕上有指向目标的方向箭头：目标在视野内就浮在目标上方，
///      不在视野内则贴在屏幕边缘并旋转指向目标
///   3. 附带任务名和目标距离
///
/// 目标解析顺序（保证"总有方向"）：
///   待交付 → 交付 NPC
///   有世界目标（采集/种植/收获/开箱/锚点/对话）→ 场景里的对应物体
///   其它（击杀/购买/抽卡）→ 该任务的 NPC
///   没有进行中任务 → 下一条可接任务的 NPC
/// </summary>
public sealed class QuestDirectionHUD : MonoBehaviour
{
    private const float RefreshInterval = 0.15f;
    private const float EdgeMargin = 70f;

    private QuestData _quest;
    private Transform _target;
    private string _cachedKey;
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
        if (Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            RefreshTarget();
        }

        UpdateScreen();
    }

    // ---------------------------------------------------------------- 目标解析

    private void RefreshTarget()
    {
        QuestSystem.EnsureInitialized();

        if (_camera == null) _camera = Camera.main;

        var objective = QuestSystem.TrackedObjective(out _quest);

        // 没有进行中任务 → 指向下一条可接任务的 NPC
        if (_quest == null)
        {
            var next = QuestSystem.NextAcceptableQuest();
            SetTarget(next != null ? FindNpc(next.GiverNpcId) : null);
            return;
        }

        if (QuestSystem.IsReadyToTurnIn(_quest.QuestId))
        {
            SetTarget(FindNpc(_quest.TurnInNpcId));
            return;
        }

        if (objective == null || string.IsNullOrEmpty(objective.targetId))
        {
            SetTarget(FindNpc(_quest.GiverNpcId));
            return;
        }

        switch (objective.type)
        {
            case QuestEventType.Talk:
                SetTarget(FindNpc(objective.targetId));
                return;

            case QuestEventType.Gather:
            case QuestEventType.Plant:
            case QuestEventType.Harvest:
            case QuestEventType.OpenChest:
            case QuestEventType.UnlockAnchor:
                SetTarget(FindByName(objective.targetId));
                return;

            default:
                // 击杀/购买/抽卡：没有场景目标，就指向任务的 NPC
                SetTarget(FindNpc(_quest.GiverNpcId));
                return;
        }
    }

    private void SetTarget(Transform target)
    {
        _target = target;
        _cachedKey = target != null ? target.name : null;
    }

    private static Transform FindNpc(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return null;

        foreach (var npc in FindObjectsOfType<NpcInteractable>(true))
        {
            if (npc != null && npc.NpcId == npcId) return npc.transform;
        }

        return null;
    }

    private static Transform FindByName(string keyword)
    {
        if (string.IsNullOrEmpty(keyword)) return null;

        string key = keyword.ToLowerInvariant();

        foreach (var candidate in FindObjectsOfType<Transform>(true))
        {
            if (candidate == null) continue;
            if (candidate.GetComponentInParent<Canvas>() != null) continue;
            if (!candidate.name.ToLowerInvariant().Contains(key)) continue;

            return candidate;
        }

        return null;
    }

    // ---------------------------------------------------------------- 屏幕显示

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

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);

        bool onScreen = !behind
                        && screen.x > EdgeMargin && screen.x < Screen.width - EdgeMargin
                        && screen.y > EdgeMargin && screen.y < Screen.height - EdgeMargin;

        if (onScreen)
        {
            _arrow.rectTransform.anchoredPosition = local;
            _arrow.rectTransform.localEulerAngles = Vector3.zero;
        }
        else
        {
            Vector2 dir = new Vector2(local.x, local.y);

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
            _arrow.rectTransform.localEulerAngles =
                new Vector3(0f, 0f, Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg - 90f);
        }

        _arrow.color = new Color(1f, 0.85f, 0.25f, 1f);

        if (_label != null)
        {
            _label.enabled = true;
            _label.text = $"{_quest?.Title ?? "任务"}  {_target.name}  {distance:0}m";
            _label.rectTransform.anchoredPosition = _arrow.rectTransform.anchoredPosition + new Vector2(34f, -26f);
        }

        UpdateWorldMarker();
    }

    private void UpdateWorldMarker()
    {
        if (_worldMarker == null) return;

        if (_worldMarker.transform.parent != _target)
        {
            _worldMarker.transform.SetParent(_target, false);
            _worldMarker.transform.localPosition = new Vector3(0f, 2.4f, 0f);
        }

        _worldMarker.transform.rotation = _camera.transform.rotation;
        _worldMarker.text = "!";
    }

    private void Hide()
    {
        if (_arrow != null) _arrow.color = new Color(1f, 0.85f, 0.25f, 0f);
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
        canvas.sortingOrder = 620;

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

        _arrow = MakeText("Arrow", _canvasRect, "▲", 42, new Vector2(64f, 64f));
        _arrow.alignment = TextAnchor.MiddleCenter;

        _label = MakeText("Label", _canvasRect, string.Empty, 18, new Vector2(320f, 48f));
        _label.alignment = TextAnchor.UpperLeft;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;

        var markerGo = new GameObject("QuestMarker");
        markerGo.transform.SetParent(transform, false);

        _worldMarker = markerGo.AddComponent<TextMesh>();
        _worldMarker.text = "!";
        _worldMarker.fontSize = 120;
        _worldMarker.characterSize = 0.12f;
        _worldMarker.anchor = TextAnchor.MiddleCenter;
        _worldMarker.alignment = TextAlignment.Center;
        _worldMarker.color = new Color(1f, 0.84f, 0.2f);
    }

    private static Text MakeText(string name, Transform parent, string content, int size, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = sizeDelta;

        var text = go.GetComponent<Text>();
        text.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", size);
        text.fontSize = size;
        text.text = content;
        text.color = new Color(1f, 0.85f, 0.25f, 1f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        return text;
    }
}
