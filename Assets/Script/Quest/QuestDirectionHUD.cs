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

        // 没有进行中任务 → 指向下一条可接任务的 NPC（"去找谁接"的提示）
        if (_quest == null)
        {
            var next = QuestSystem.NextAcceptableQuest();
            SetTarget(next != null ? FindNpc(next.GiverNpcId) : null);
            return;
        }

        // 待交付 → 指向交付 NPC
        if (QuestSystem.IsReadyToTurnIn(_quest.QuestId))
        {
            SetTarget(FindNpc(_quest.TurnInNpcId));
            return;
        }

        if (objective == null)
        {
            SetTarget(null);
            return;
        }

        // 第一个目标是"去找某 NPC 谈谈"：直接指向对应 NPC
        if (objective.type == QuestEventType.Talk)
        {
            SetTarget(FindNpc(objective.targetId));
            return;
        }

        // 配置了追踪目标名 → 按名字在场景里找（可以是 NPC、锚点、田块、宝箱……）
        if (!string.IsNullOrEmpty(objective.trackTargetName))
        {
            SetTarget(FindByName(objective.trackTargetName));
            return;
        }

        // 没配置 → 不显示箭头（不做"提前指向交任务的人"这类猜测）
        SetTarget(null);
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

        // 用相机本地坐标判断"在不在身后"：WorldToScreenPoint 在身后会给出镜像坐标，
        // 直接用它算方向会出现"背对时箭头跑到屏幕正中"的误导效果。
        Vector3 cameraLocal = _camera.transform.InverseTransformPoint(world);
        bool behind = cameraLocal.z <= 0f;

        float distance = Vector3.Distance(_camera.transform.position, _target.position);

        Vector3 screen = _camera.WorldToScreenPoint(world);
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
            // 按方位角算屏幕方向：0° = 正前，+90° = 右，±180° = 正后。
            // 之前"身后取反 XY"会把左后方算成右边，导致箭头永远指不准。
            float angle = Mathf.Atan2(cameraLocal.x, cameraLocal.z);

            Vector2 dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle) * 0.6f);

            // 正前/正后时水平分量为 0，用一个竖直方向兜底
            if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(0f, behind ? -1f : 1f);

            dir.Normalize();

            Vector2 half = new Vector2(
                _canvasRect.rect.width * 0.5f - EdgeMargin,
                _canvasRect.rect.height * 0.5f - EdgeMargin);

            float scale = Mathf.Min(
                half.x / Mathf.Max(Mathf.Abs(dir.x), 0.001f),
                half.y / Mathf.Max(Mathf.Abs(dir.y), 0.001f));

            Vector2 edge = dir * scale;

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
