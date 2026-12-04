using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器连段调参窗口：一屏调好一段的
///   最早连段点 / 最晚连段点（决定 ComboWindow 的开关区间）
///   连段混合时长 / 回 Attack1 混合时长
///
/// Attack1 的「过最晚点」就是 Attack1 → Attack1 自过渡；
/// Attack7 没有下一段，只保留「过最晚点 → Attack1」。
///
/// 过渡本身不设 Exit Time：连段 = If ComboQueued + If ComboWindow，过最晚点回 Attack1 = If ComboLate。
/// 菜单：Tools/战斗/动画器连段调参
/// </summary>
public sealed class ComboTransitionWindow : EditorWindow
{
    private AnimatorController _controller;
    private int _segment;
    private float _openAt = 0.49f;
    private float _closeAt = 0.65f;
    private float _chainDuration = AnimatorComboSetupMenu.DefaultComboDuration;
    private float _lateDuration = AnimatorComboSetupMenu.DefaultRestartDuration;
    private Vector2 _scroll;

    [MenuItem("Tools/战斗/动画器连段调参", false, 164)]
    public static void Open()
    {
        var window = GetWindow<ComboTransitionWindow>("连段调参");

        window.minSize = new Vector2(470f, 540f);
        window.Reload();
        window.Show();
    }

    private void OnEnable()
    {
        if (_controller == null) _controller = AnimatorComboSetupMenu.LoadController();

        Reload();
    }

    private void Reload()
    {
        _segment = Mathf.Clamp(_segment, 0, AnimatorComboSetupMenu.MaxAttackStates - 1);

        var machine = _controller != null ? _controller.layers[0].stateMachine : null;
        var from = machine != null
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment))
            : null;
        var next = machine != null && _segment < AnimatorComboSetupMenu.MaxSegments
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1))
            : null;
        var start = machine != null
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0))
            : null;

        var chain = AnimatorComboSetupMenu.FindTransitionTo(from, next);
        var late = AnimatorComboSetupMenu.FindTransitionTo(from, start);

        var opens = new float[AnimatorComboSetupMenu.MaxAttackStates];
        var closes = new float[AnimatorComboSetupMenu.MaxAttackStates];

        AnimatorComboSetupMenu.ReadPrefabValues(opens, closes);

        _openAt = opens[_segment] > 0f ? opens[_segment] : AnimatorComboSetupMenu.DefaultOpenAt[_segment];
        _closeAt = closes[_segment] > _openAt
            ? closes[_segment]
            : AnimatorComboSetupMenu.DefaultCloseAt[_segment];

        _chainDuration = chain != null ? chain.duration : AnimatorComboSetupMenu.DefaultComboDuration;
        _lateDuration = late != null ? late.duration : AnimatorComboSetupMenu.DefaultRestartDuration;

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4);

        EditorGUI.BeginChangeCheck();
        _controller = (AnimatorController)EditorGUILayout.ObjectField(
            "控制器", _controller, typeof(AnimatorController), false);

        if (EditorGUI.EndChangeCheck()) Reload();

        if (_controller == null)
        {
            EditorGUILayout.HelpBox($"没找到控制器：{AnimatorComboSetupMenu.ControllerPath}", MessageType.Error);
            return;
        }

        var machine = _controller.layers[0].stateMachine;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("重新读取资产", GUILayout.Width(100f))) Reload();

            GUILayout.FlexibleSpace();

            EditorGUILayout.LabelField(
                $"连段 {AnimatorComboSetupMenu.ComputeWiredSegmentCount(_controller)} / "
                + $"{AnimatorComboSetupMenu.MaxSegments} 段"
                + (HasTail(machine) ? "，Attack7→1 已接" : "，Attack7→1 未接"),
                GUILayout.Width(260f));
        }

        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 模式下只读。先退出运行再改，改完点「应用」。", MessageType.Warning);
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("选择段", EditorStyles.boldLabel);

        using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll, GUILayout.Height(160f)))
        {
            _scroll = scroll.scrollPosition;

            for (int i = 0; i < AnimatorComboSetupMenu.MaxAttackStates; i++)
            {
                var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i));
                var next = i < AnimatorComboSetupMenu.MaxSegments
                    ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i + 1))
                    : null;
                var start = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));

                bool chainWired = next == null || AnimatorComboSetupMenu.FindTransitionTo(from, next) != null;
                bool wired = chainWired && AnimatorComboSetupMenu.FindTransitionTo(from, start) != null;
                bool selected = _segment == i;

                string label = next == null
                    ? $"Attack{i + 1} → Attack1（过最晚点）      {(wired ? "已接线" : "未接线")}"
                    : $"Attack{i + 1} → Attack{i + 2}      {(wired ? "已接线" : "未接线")}";

                if (GUILayout.Toggle(selected, label, EditorStyles.miniButton) != selected)
                {
                    _segment = i;
                    Reload();
                }
            }
        }

        EditorGUILayout.Space(6);

        bool isTail = _segment >= AnimatorComboSetupMenu.MaxSegments;

        var fromState = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var nextState = isTail
            ? null
            : AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));
        var startState = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));

        if (fromState == null || (!isTail && nextState == null))
        {
            EditorGUILayout.HelpBox(
                $"控制器里没有 Attack{_segment + 1} 状态，先跑「七连与冲刺攻击上挑接线」。",
                MessageType.Info);
            return;
        }

        var chain = AnimatorComboSetupMenu.FindTransitionTo(fromState, nextState);
        var late = AnimatorComboSetupMenu.FindTransitionTo(fromState, startState);
        bool wiredNow = (isTail || chain != null) && late != null;
        float totalSeconds = GetTotalSeconds(machine, _segment);

        EditorGUILayout.LabelField(
            isTail ? $"Attack{_segment + 1} → Attack1（过最晚点）" : $"Attack{_segment + 1} → Attack{_segment + 2}"
                    + (wiredNow ? "（已接线）" : "（未接线）"),
            EditorStyles.boldLabel);
        EditorGUILayout.LabelField("源", DescribeState(fromState));
        EditorGUILayout.LabelField("目标", DescribeState(isTail ? startState : nextState));

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            EditorGUILayout.Space(4);
            _openAt = EditorGUILayout.Slider("最早连段点", _openAt, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_openAt * totalSeconds:0.00}s"
                                             + (isTail ? "（最后一段没有下一段，只用于过最晚点判定）" : "（到这里已有预输入就立刻切）"));

            _closeAt = EditorGUILayout.Slider("最晚连段点", _closeAt, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_closeAt * totalSeconds:0.00}s（区间内按不接段，到最晚点回 Attack1；过了立刻回）");

            if (_closeAt <= _openAt)
            {
                EditorGUILayout.HelpBox("最晚点必须大于最早点，否则窗口是空的。", MessageType.Error);
            }

            EditorGUILayout.Space(6);

            if (!isTail)
            {
                _chainDuration = EditorGUILayout.Slider("连段混合（秒）", _chainDuration, 0f, 0.5f);
            }

            _lateDuration = EditorGUILayout.Slider(
                _segment == 0 ? "Attack1 → Attack1 混合（秒）" : "回 Attack1 混合（秒）",
                _lateDuration,
                0f,
                0.5f);
        }

        DrawTimeline(totalSeconds, isTail);

        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(Application.isPlaying || _closeAt <= _openAt))
        {
            string applyLabel = wiredNow ? "应用（写控制器 + prefab）" : "接线并应用（写控制器 + prefab）";

            if (GUILayout.Button(applyLabel, GUILayout.Height(30f))) Apply();

            if (wiredNow && GUILayout.Button("移除这一段过渡", GUILayout.Height(22f))) RemoveThis();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "Unity 的 Exit Time 只在到达那一帧判断一次，过了再满足条件不会触发，"
            + "所以这里不用 Exit Time：最早/最晚点变成 ComboWindow 开关。\n"
            + "· 最早点前按 → 到最早点切下一段\n"
            + "· 最早~最晚之间按 → 不接段，到最晚点回 Attack1\n"
            + "· 过了最晚点按 → 立刻回 Attack1\n"
            + "· Attack1 的过最晚点 = Attack1 → Attack1 自过渡；Attack7 只有过最晚点 → Attack1",
            MessageType.None);
    }

    /// <summary>时间轴：灰 = 预输入缓冲，绿 = 连段窗口，橙 = 回 Attack1。</summary>
    private void DrawTimeline(float totalSeconds, bool isTail)
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f, 1f));

        float openAt = Mathf.Clamp01(_openAt);
        float closeAt = Mathf.Clamp01(Mathf.Max(_closeAt, openAt));

        float openX = rect.x + rect.width * openAt;
        float closeX = rect.x + rect.width * closeAt;

        EditorGUI.DrawRect(
            new Rect(rect.x, rect.y, Mathf.Max(0f, openX - rect.x), rect.height),
            new Color(0.35f, 0.38f, 0.48f, 0.9f));

        EditorGUI.DrawRect(
            new Rect(openX, rect.y, Mathf.Max(0f, closeX - openX), rect.height),
            isTail ? new Color(0.30f, 0.30f, 0.30f, 0.9f) : new Color(0.20f, 0.60f, 0.30f, 0.9f));

        EditorGUI.DrawRect(
            new Rect(closeX, rect.y, Mathf.Max(0f, rect.xMax - closeX), rect.height),
            new Color(0.80f, 0.48f, 0.18f, 0.9f));

        EditorGUI.DrawRect(new Rect(openX - 1f, rect.y, 2f, rect.height), Color.white);
        EditorGUI.DrawRect(new Rect(closeX - 1f, rect.y, 2f, rect.height), Color.white);

        var style = new GUIStyle(EditorStyles.miniLabel);
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 18f),
            $"最早 {openAt:0.00}（{openAt * totalSeconds:0.00}s）    "
            + $"最晚 {closeAt:0.00}（{closeAt * totalSeconds:0.00}s）    "
            + (isTail ? $"回1 {_lateDuration:0.00}s" : $"连段 {_chainDuration:0.00}s / 回1 {_lateDuration:0.00}s"),
            style);
    }

    private void Apply()
    {
        if (!AnimatorComboSetupMenu.EnsureWiring(_controller, _segment, out string report))
        {
            Debug.LogError($"[COMBO] {report}");
            return;
        }

        bool isTail = _segment >= AnimatorComboSetupMenu.MaxSegments;
        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var next = isTail
            ? null
            : AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));
        var start = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));

        var chain = AnimatorComboSetupMenu.FindTransitionTo(from, next);
        var late = AnimatorComboSetupMenu.FindTransitionTo(from, start);

        if (late == null || (!isTail && chain == null))
        {
            Debug.LogError("[COMBO] 接线后找不到连段 / 回 Attack1 过渡");
            return;
        }

        if (chain != null) chain.duration = Mathf.Max(0f, _chainDuration);

        late.duration = Mathf.Max(0f, _lateDuration);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        WritePrefabSettings(Mathf.Clamp01(_openAt), Mathf.Clamp01(Mathf.Max(_closeAt, _openAt + 0.02f)));

        AssetDatabase.Refresh();

        float totalSeconds = GetTotalSeconds(machine, _segment);

        Debug.Log($"[COMBO] {report}；已写入最早 {_openAt:0.00}（{_openAt * totalSeconds:0.00}s）、"
                  + $"最晚 {_closeAt:0.00}（{_closeAt * totalSeconds:0.00}s）、"
                  + $"混合 {(isTail ? 0f : _chainDuration):0.00}s / 回 Attack1 {_lateDuration:0.00}s");

        Reload();
    }

    private void RemoveThis()
    {
        var machine = _controller.layers[0].stateMachine;
        int removed = AnimatorComboSetupMenu.RemoveWiredSegment(machine, _segment);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        AnimatorComboSetupMenu.SyncPlayerSettings(_controller);

        Debug.Log($"[COMBO] 已移除 Attack{_segment + 1} 的连段/回 Attack1 过渡 {removed} 条");

        Reload();
    }

    /// <summary>写 prefab：当前段用窗口值，其它已接线段保留原值/补默认。</summary>
    private void WritePrefabSettings(float openAt, float closeAt)
    {
        int count = AnimatorComboSetupMenu.ComputeWiredSegmentCount(_controller);
        var machine = _controller.layers[0].stateMachine;
        var start = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));
        var tailFrom = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(AnimatorComboSetupMenu.MaxAttackStates - 1));
        bool tailWired = AnimatorComboSetupMenu.FindTransitionTo(tailFrom, start) != null;
        int tailIndex = AnimatorComboSetupMenu.MaxAttackStates - 1;

        var opens = new float[AnimatorComboSetupMenu.MaxAttackStates];
        var closes = new float[AnimatorComboSetupMenu.MaxAttackStates];

        AnimatorComboSetupMenu.ReadPrefabValues(opens, closes);

        for (int i = 0; i < AnimatorComboSetupMenu.MaxAttackStates; i++)
        {
            bool wired = i < count || (i == tailIndex && tailWired);

            if (!wired) continue;

            if (opens[i] <= 0f) opens[i] = AnimatorComboSetupMenu.DefaultOpenAt[i];
            if (closes[i] <= opens[i]) closes[i] = AnimatorComboSetupMenu.DefaultCloseAt[i];
        }

        opens[_segment] = openAt;
        closes[_segment] = closeAt;

        AnimatorComboSetupMenu.WritePlayerSettings(true, count, opens, closes);
    }

    private static bool HasTail(AnimatorStateMachine machine)
    {
        var start = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));
        var tail = AnimatorComboSetupMenu.FindState(
            machine, AnimatorComboSetupMenu.StateName(AnimatorComboSetupMenu.MaxAttackStates - 1));

        return AnimatorComboSetupMenu.FindTransitionTo(tail, start) != null;
    }

    private static float GetTotalSeconds(AnimatorStateMachine machine, int segment)
    {
        var state = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(segment));

        if (state == null) return 1f;

        var clip = state.motion as AnimationClip;
        float length = clip != null ? clip.length : 1f;
        float speed = Mathf.Max(0.01f, state.speed);

        return length / speed;
    }

    private static string DescribeState(AnimatorState state)
    {
        if (state == null) return "（不存在）";

        var clip = state.motion as AnimationClip;
        string motion = clip != null
            ? $"{clip.name}，{clip.length:0.00}s"
            : state.motion != null ? state.motion.name : "无动作";

        return $"{state.name}（{motion}，速度 {state.speed:0.00}）";
    }
}
