using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器连段调参窗口：逐段调 AttackN → AttackN+1 过渡的 Exit Time / 过渡时长 / 偏移。
/// 「应用」会写控制器，并同步 PlayerCombat 的逐段输入截止（默认 Exit Time - 余量），不用手算。
/// 只有从 Attack1 起连续接好的段才会被代码使用。
///
/// 菜单：Tools/战斗/动画器连段调参
/// </summary>
public sealed class ComboTransitionWindow : EditorWindow
{
    private AnimatorController _controller;
    private int _segment;
    private bool _autoInputEnd = true;
    private float _inputMargin = AnimatorComboSetupMenu.DefaultInputEndMargin;
    private float _exitTime = 0.44f;
    private float _duration = AnimatorComboSetupMenu.DefaultTransitionDuration;
    private float _offset;
    private float _inputEnd = 0.4f;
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

        if (transition != null)
        {
            _exitTime = transition.exitTime;
            _duration = transition.duration;
            _offset = transition.offset;
        }
        else
        {
            _exitTime = AnimatorComboSetupMenu.DefaultExitTimes[_segment];
            _duration = AnimatorComboSetupMenu.DefaultTransitionDuration;
            _offset = 0f;
        }

        _inputEnd = Mathf.Max(0.05f, _exitTime - _inputMargin);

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
            EditorGUILayout.HelpBox("Play 模式下只读。先退出运行，再改 Exit Time / 时长，然后点「应用」。", MessageType.Warning);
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
            _exitTime = EditorGUILayout.Slider("Exit Time", _exitTime, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_exitTime * totalSeconds:0.00}s（整段 {totalSeconds:0.00}s，已按状态速度换算）");

            _duration = EditorGUILayout.Slider("过渡时长（秒）", _duration, 0f, 0.5f);
            _offset = EditorGUILayout.Slider("过渡偏移", _offset, 0f, 1f);

            EditorGUILayout.Space(4);
            _autoInputEnd = EditorGUILayout.Toggle("输入截止自动跟随", _autoInputEnd);

            if (_autoInputEnd)
            {
                _inputMargin = EditorGUILayout.Slider("自动余量", _inputMargin, 0.01f, 0.2f);
                _inputEnd = Mathf.Max(0.05f, _exitTime - _inputMargin);
                EditorGUILayout.LabelField("输入截止", $"{_inputEnd:0.00}（= Exit Time - {_inputMargin:0.00}）");
            }
            else
            {
                _inputEnd = EditorGUILayout.Slider("输入截止（进度）", _inputEnd, 0.05f, 1f);
            }

            if (_inputEnd >= _exitTime)
            {
                EditorGUILayout.HelpBox(
                    "输入截止 >= Exit Time：晚按会立刻切段，动作会被截断。把输入截止调小。",
                    MessageType.Warning);
            }
        }

        DrawTimeline(totalSeconds);

        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            string applyLabel = wiredNow ? "应用（写控制器 + prefab）" : "接线并应用（写控制器 + prefab）";

            if (GUILayout.Button(applyLabel, GUILayout.Height(30f))) Apply(totalSeconds);

            if (wiredNow && GUILayout.Button("移除这一段过渡", GUILayout.Height(22f))) RemoveThis();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "只有从 Attack1 起连续接好的段才会生效（PlayerCombat 的 Animator Combo Segment Count）。"
            + "后面几段可以先接线，但前一段没接就不会被代码使用。",
            MessageType.None);
    }

    /// <summary>时间轴：绿 = 接受输入的区间，橙 = 过渡混合，白线 = Exit Time。</summary>
    private void DrawTimeline(float totalSeconds)
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f, 1f));

        float inputEnd = Mathf.Clamp01(_inputEnd);

        EditorGUI.DrawRect(
            new Rect(rect.x, rect.y, rect.width * inputEnd, rect.height),
            new Color(0.20f, 0.55f, 0.28f, 0.85f));

        float exitX = rect.x + rect.width * Mathf.Clamp01(_exitTime);
        float blendWidth = totalSeconds > 0.01f ? rect.width * Mathf.Max(0f, _duration) / totalSeconds : 0f;
        blendWidth = Mathf.Min(blendWidth, rect.xMax - exitX);

        if (blendWidth > 0f)
        {
            EditorGUI.DrawRect(
                new Rect(exitX, rect.y, blendWidth, rect.height),
                new Color(0.92f, 0.48f, 0.12f, 0.9f));
        }

        EditorGUI.DrawRect(new Rect(exitX - 1f, rect.y, 2f, rect.height), Color.white);

        var style = new GUIStyle(EditorStyles.miniLabel);
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 18f),
            $"输入 0~{inputEnd:0.00}      Exit {_exitTime:0.00}      混合 {_duration:0.00}s",
            style);
    }

    private void Apply(float totalSeconds)
    {
        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var to = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        if (from == null || to == null) return;

        AnimatorComboSetupMenu.EnsureBoolParameter(_controller);

        var transition = AnimatorComboSetupMenu.FindChainTransition(from, to);

        if (transition == null)
        {
            transition = AnimatorComboSetupMenu.WireSegment(from, to, _exitTime, _duration, _offset);
            Debug.Log($"[COMBO] 新接线 {from.name} → {to.name}");
        }
        else
        {
            AnimatorComboSetupMenu.ApplyValues(transition, _exitTime, _duration, _offset);
        }

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        WritePrefabSettings();

        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] {from.name} → {to.name}：Exit Time {_exitTime:0.00}（{_exitTime * totalSeconds:0.00}s），"
                  + $"过渡 {_duration:0.00}s，输入截止 {_inputEnd:0.00}；已写回 prefab。");
    }

    private void RemoveThis()
    {
        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var to = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        int removed = AnimatorComboSetupMenu.RemoveSegment(from, to);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        WritePrefabSettings();

        Debug.Log($"[COMBO] 已移除 {from?.name} → {to?.name} 过渡 {removed} 条");

        Reload();
    }

    /// <summary>写 prefab：当前段的输入截止用窗口值，其它已接线段按 Exit Time - 余量。</summary>
    private void WritePrefabSettings()
    {
        int count = AnimatorComboSetupMenu.ComputeWiredSegmentCount(_controller);
        var machine = _controller.layers[0].stateMachine;
        var inputEnds = new float[AnimatorComboSetupMenu.MaxSegments];

        for (int i = 0; i < count; i++)
        {
            var transition = AnimatorComboSetupMenu.FindChainTransition(
                AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i)),
                AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i + 1)));

            if (transition == null) continue;

            inputEnds[i] = i == _segment
                ? Mathf.Clamp(_inputEnd, 0.05f, 0.99f)
                : Mathf.Max(0.05f, transition.exitTime - _inputMargin);
        }

        AnimatorComboSetupMenu.WritePlayerSettings(true, count, inputEnds);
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
