using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器连段调参窗口：逐段调 AttackN → AttackN+1 的
///   最早连段点（到这里有预输入就立刻切）
///   最晚连段点（过了不再接段；窗口内按下立刻切）
///   过渡时长 / 偏移（控制器过渡的混合）
///
/// 过渡本身不设 Exit Time：条件 = If ComboQueued + If ComboWindow，
/// ComboWindow 由代码按最早/最晚点开关。这样两个时间点都能表达，切段仍由控制器做。
///
/// 菜单：Tools/战斗/动画器连段调参
/// </summary>
public sealed class ComboTransitionWindow : EditorWindow
{
    private AnimatorController _controller;
    private int _segment;
    private float _openAt = 0.44f;
    private float _closeAt = 0.74f;
    private float _duration = AnimatorComboSetupMenu.DefaultTransitionDuration;
    private float _offset;
    private Vector2 _scroll;

    [MenuItem("Tools/战斗/动画器连段调参", false, 164)]
    public static void Open()
    {
        var window = GetWindow<ComboTransitionWindow>("连段调参");

        window.minSize = new Vector2(460f, 520f);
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
        _segment = Mathf.Clamp(_segment, 0, AnimatorComboSetupMenu.MaxSegments - 1);

        var machine = _controller != null ? _controller.layers[0].stateMachine : null;
        var transition = GetTransition(machine, _segment);
        var opens = new float[AnimatorComboSetupMenu.MaxSegments];
        var closes = new float[AnimatorComboSetupMenu.MaxSegments];

        AnimatorComboSetupMenu.ReadPrefabValues(opens, closes);

        if (opens[_segment] > 0f)
        {
            _openAt = opens[_segment];
        }
        else
        {
            _openAt = AnimatorComboSetupMenu.DefaultOpenAt[_segment];
        }

        if (closes[_segment] > _openAt)
        {
            _closeAt = closes[_segment];
        }
        else
        {
            _closeAt = Mathf.Clamp01(_openAt + AnimatorComboSetupMenu.DefaultCloseOffset);
        }

        if (transition != null)
        {
            _duration = transition.duration;
            _offset = transition.offset;
        }
        else
        {
            _duration = AnimatorComboSetupMenu.DefaultTransitionDuration;
            _offset = 0f;
        }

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

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("重新读取资产", GUILayout.Width(100f))) Reload();

            GUILayout.FlexibleSpace();

            EditorGUILayout.LabelField(
                $"已接线 {AnimatorComboSetupMenu.ComputeWiredSegmentCount(_controller)} / "
                + $"{AnimatorComboSetupMenu.MaxSegments} 段", GUILayout.Width(150f));
        }

        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 模式下只读。先退出运行，再改最早/最晚连段点，然后点「应用」。", MessageType.Warning);
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("选择段", EditorStyles.boldLabel);

        var machine = _controller.layers[0].stateMachine;

        using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll, GUILayout.Height(132f)))
        {
            _scroll = scroll.scrollPosition;

            for (int i = 0; i < AnimatorComboSetupMenu.MaxSegments; i++)
            {
                var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i));
                var to = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i + 1));
                bool wired = AnimatorComboSetupMenu.FindChainTransition(from, to) != null;
                bool selected = _segment == i;

                string label = $"Attack{i + 1} → Attack{i + 2}      {(wired ? "已接线" : "未接线")}";

                if (GUILayout.Toggle(selected, label, EditorStyles.miniButton) != selected)
                {
                    _segment = i;
                    Reload();
                }
            }
        }

        EditorGUILayout.Space(6);

        var fromState = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var toState = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        if (fromState == null || toState == null)
        {
            EditorGUILayout.HelpBox(
                $"控制器里没有 Attack{_segment + 1} 或 Attack{_segment + 2} 状态，先跑「七连与冲刺攻击上挑接线」。",
                MessageType.Info);
            return;
        }

        bool wiredNow = AnimatorComboSetupMenu.FindChainTransition(fromState, toState) != null;
        float totalSeconds = GetTotalSeconds(machine, _segment);

        EditorGUILayout.LabelField($"Attack{_segment + 1} → Attack{_segment + 2}"
                                   + (wiredNow ? "（已接线）" : "（未接线）"), EditorStyles.boldLabel);
        EditorGUILayout.LabelField("源", DescribeState(fromState));
        EditorGUILayout.LabelField("目标", DescribeState(toState));

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            _openAt = EditorGUILayout.Slider("最早连段点", _openAt, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_openAt * totalSeconds:0.00}s（到这里已有预输入就立刻切）");

            _closeAt = EditorGUILayout.Slider("最晚连段点", _closeAt, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_closeAt * totalSeconds:0.00}s（窗口内按立刻切，过了不再接段）");

            _duration = EditorGUILayout.Slider("过渡时长（秒）", _duration, 0f, 0.5f);
            _offset = EditorGUILayout.Slider("过渡偏移", _offset, 0f, 1f);

            if (_closeAt <= _openAt)
            {
                EditorGUILayout.HelpBox(
                    "最晚连段点必须大于最早连段点，否则窗口是空的、永远接不上。",
                    MessageType.Error);
            }
        }

        DrawTimeline(totalSeconds);

        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(Application.isPlaying || _closeAt <= _openAt))
        {
            string applyLabel = wiredNow ? "应用（写控制器 + prefab）" : "接线并应用（写控制器 + prefab）";

            if (GUILayout.Button(applyLabel, GUILayout.Height(30f))) Apply();

            if (wiredNow && GUILayout.Button("移除这一段过渡", GUILayout.Height(22f))) RemoveThis();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "过渡不设 Exit Time：条件 = If ComboQueued + If ComboWindow。"
            + "最早点前按会等到最早点切；窗口内按立刻切；过了最晚点不再接段。\n"
            + "只有从 Attack1 起连续接好的段才会被代码使用。",
            MessageType.None);
    }

    /// <summary>时间轴：灰 = 预输入缓冲，绿 = 连段窗口，深色 = 已关闭。</summary>
    private void DrawTimeline(float totalSeconds)
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f, 1f));

        float openAt = Mathf.Clamp01(_openAt);
        float closeAt = Mathf.Clamp01(Mathf.Max(_closeAt, openAt));

        float openX = rect.x + rect.width * openAt;
        float closeX = rect.x + rect.width * closeAt;

        // 预输入缓冲
        EditorGUI.DrawRect(
            new Rect(rect.x, rect.y, Mathf.Max(0f, openX - rect.x), rect.height),
            new Color(0.35f, 0.35f, 0.42f, 0.9f));

        // 连段窗口
        EditorGUI.DrawRect(
            new Rect(openX, rect.y, Mathf.Max(0f, closeX - openX), rect.height),
            new Color(0.20f, 0.60f, 0.30f, 0.9f));

        // 已关闭
        EditorGUI.DrawRect(
            new Rect(closeX, rect.y, Mathf.Max(0f, rect.xMax - closeX), rect.height),
            new Color(0.30f, 0.16f, 0.16f, 0.9f));

        EditorGUI.DrawRect(new Rect(openX - 1f, rect.y, 2f, rect.height), Color.white);
        EditorGUI.DrawRect(new Rect(closeX - 1f, rect.y, 2f, rect.height), Color.white);

        var style = new GUIStyle(EditorStyles.miniLabel);
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 18f),
            $"最早 {openAt:0.00}（{openAt * totalSeconds:0.00}s）    "
            + $"最晚 {closeAt:0.00}（{closeAt * totalSeconds:0.00}s）    混合 {_duration:0.00}s",
            style);
    }

    private void Apply()
    {
        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var to = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        if (from == null || to == null) return;

        float openAt = Mathf.Clamp01(_openAt);
        float closeAt = Mathf.Clamp(Mathf.Max(_closeAt, openAt + 0.02f), 0f, 1f);

        AnimatorComboSetupMenu.EnsureBoolParameter(_controller, AnimatorComboSetupMenu.ParameterName);
        AnimatorComboSetupMenu.EnsureBoolParameter(_controller, AnimatorComboSetupMenu.WindowParameterName);

        var transition = AnimatorComboSetupMenu.FindChainTransition(from, to);

        if (transition == null)
        {
            transition = AnimatorComboSetupMenu.WireSegment(from, to, _duration, _offset);
            Debug.Log($"[COMBO] 新接线 {from.name} → {to.name}");
        }
        else
        {
            AnimatorComboSetupMenu.ApplyValues(transition, _duration, _offset);
        }

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        WritePrefabSettings(openAt, closeAt);

        AssetDatabase.Refresh();

        float totalSeconds = GetTotalSeconds(machine, _segment);

        Debug.Log($"[COMBO] {from.name} → {to.name}：最早 {openAt:0.00}（{openAt * totalSeconds:0.00}s），"
                  + $"最晚 {closeAt:0.00}（{closeAt * totalSeconds:0.00}s），混合 {_duration:0.00}s；已写回 prefab。");
    }

    private void RemoveThis()
    {
        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var to = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        int removed = AnimatorComboSetupMenu.RemoveSegment(from, to);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        AnimatorComboSetupMenu.SaveSettingsForWiredSegments(_controller);

        Debug.Log($"[COMBO] 已移除 {from?.name} → {to?.name} 过渡 {removed} 条");

        Reload();
    }

    /// <summary>写 prefab：当前段用窗口值，其它已接线段保留原值/补默认。</summary>
    private void WritePrefabSettings(float openAt, float closeAt)
    {
        int count = AnimatorComboSetupMenu.ComputeWiredSegmentCount(_controller);
        var opens = new float[AnimatorComboSetupMenu.MaxSegments];
        var closes = new float[AnimatorComboSetupMenu.MaxSegments];

        AnimatorComboSetupMenu.ReadPrefabValues(opens, closes);

        for (int i = 0; i < count; i++)
        {
            if (opens[i] <= 0f) opens[i] = AnimatorComboSetupMenu.DefaultOpenAt[i];
            if (closes[i] <= opens[i]) closes[i] = Mathf.Clamp01(opens[i] + AnimatorComboSetupMenu.DefaultCloseOffset);
        }

        opens[_segment] = openAt;
        closes[_segment] = closeAt;

        AnimatorComboSetupMenu.WritePlayerSettings(true, count, opens, closes);
    }

    private static AnimatorStateTransition GetTransition(AnimatorStateMachine machine, int segment)
    {
        if (machine == null) return null;

        return AnimatorComboSetupMenu.FindChainTransition(
            AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(segment)),
            AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(segment + 1)));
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
