using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器连段调参窗口：一屏调好一段的两条过渡——
///   连段点 AttackN → AttackN+1：Exit Time = 最早连段点（有预输入就这时切）
///   重开点 AttackN → AttackN  ：Exit Time = 最晚连段点（过了这个点按就重开这一段）
/// 两条都是 Has Exit Time + 条件 If ComboQueued，重开过渡自动排在连段过渡前面。
///
/// 菜单：Tools/战斗/动画器连段调参
/// </summary>
public sealed class ComboTransitionWindow : EditorWindow
{
    private AnimatorController _controller;
    private int _segment;
    private float _chainExit = AnimatorComboSetupMenu.DefaultComboExit;
    private float _chainDuration = AnimatorComboSetupMenu.DefaultComboDuration;
    private float _restartExit = AnimatorComboSetupMenu.DefaultRestartExit;
    private float _restartDuration = AnimatorComboSetupMenu.DefaultRestartDuration;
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
        _segment = Mathf.Clamp(_segment, 0, AnimatorComboSetupMenu.MaxSegments - 1);

        var machine = _controller != null ? _controller.layers[0].stateMachine : null;
        var from = machine != null
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment))
            : null;
        var next = machine != null
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1))
            : null;

        var chain = AnimatorComboSetupMenu.FindTransitionTo(from, next);
        var restart = AnimatorComboSetupMenu.FindTransitionTo(from, from);

        _chainExit = chain != null ? chain.exitTime : AnimatorComboSetupMenu.DefaultComboExit;
        _chainDuration = chain != null ? chain.duration : AnimatorComboSetupMenu.DefaultComboDuration;
        _restartExit = restart != null ? restart.exitTime : AnimatorComboSetupMenu.DefaultRestartExit;
        _restartDuration = restart != null ? restart.duration : AnimatorComboSetupMenu.DefaultRestartDuration;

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
                $"已接线 {CountWired()} / {AnimatorComboSetupMenu.MaxSegments} 段", GUILayout.Width(130f));
        }

        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 模式下只读。先退出运行再改，改完点「应用」。", MessageType.Warning);
        }

        var machine = _controller.layers[0].stateMachine;

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("选择段", EditorStyles.boldLabel);

        using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll, GUILayout.Height(132f)))
        {
            _scroll = scroll.scrollPosition;

            for (int i = 0; i < AnimatorComboSetupMenu.MaxSegments; i++)
            {
                var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i));
                var next = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i + 1));
                bool wired = AnimatorComboSetupMenu.FindTransitionTo(from, next) != null
                             && AnimatorComboSetupMenu.FindTransitionTo(from, from) != null;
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
        var nextState = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        if (fromState == null || nextState == null)
        {
            EditorGUILayout.HelpBox(
                $"控制器里没有 Attack{_segment + 1} 或 Attack{_segment + 2} 状态，先跑「七连与冲刺攻击上挑接线」。",
                MessageType.Info);
            return;
        }

        bool wiredNow = AnimatorComboSetupMenu.FindTransitionTo(fromState, nextState) != null
                        && AnimatorComboSetupMenu.FindTransitionTo(fromState, fromState) != null;
        float totalSeconds = GetTotalSeconds(machine, _segment);

        EditorGUILayout.LabelField($"Attack{_segment + 1} → Attack{_segment + 2}"
                                   + (wiredNow ? "（已接线）" : "（未接线）"), EditorStyles.boldLabel);
        EditorGUILayout.LabelField("源", DescribeState(fromState));
        EditorGUILayout.LabelField("目标", DescribeState(nextState));

        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("连段点", EditorStyles.boldLabel);
            _chainExit = EditorGUILayout.Slider("Exit Time", _chainExit, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_chainExit * totalSeconds:0.00}s（到这里已有预输入就切下一段）");
            _chainDuration = EditorGUILayout.Slider("过渡时长（秒）", _chainDuration, 0f, 0.5f);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("重开点", EditorStyles.boldLabel);
            _restartExit = EditorGUILayout.Slider("Exit Time", _restartExit, 0f, 1f);
            EditorGUILayout.LabelField(" ", $"≈ {_restartExit * totalSeconds:0.00}s（过了这个点按攻击就重开这一段）");
            _restartDuration = EditorGUILayout.Slider("过渡时长（秒）", _restartDuration, 0f, 0.5f);

            if (_restartExit <= _chainExit)
            {
                EditorGUILayout.HelpBox(
                    "重开点必须大于连段点：否则按攻击会先触发重开，永远接不上下一段。",
                    MessageType.Error);
            }
        }

        DrawTimeline(totalSeconds);

        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(Application.isPlaying || _restartExit <= _chainExit))
        {
            string applyLabel = wiredNow ? "应用（写控制器）" : "接线并应用（写控制器）";

            if (GUILayout.Button(applyLabel, GUILayout.Height(30f))) Apply();

            if (wiredNow && GUILayout.Button("移除这一段过渡", GUILayout.Height(22f))) RemoveThis();
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "两条过渡都吃 If ComboQueued：\n"
            + "· 连段点前按 → 到连段点才切（预输入）\n"
            + "· 连段点 ~ 重开点之间按 → 立刻切下一段\n"
            + "· 过了重开点按 → 重开这一段（混合用上面的重开时长）\n"
            + "重开过渡会自动排在连段过渡前面；没有输入就走 AttackN→Locomotion。",
            MessageType.None);
    }

    /// <summary>时间轴：灰蓝 = 预输入，绿 = 连段窗口，橙 = 重开窗口。</summary>
    private void DrawTimeline(float totalSeconds)
    {
        Rect rect = GUILayoutUtility.GetRect(0f, 22f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.16f, 0.16f, 1f));

        float chain = Mathf.Clamp01(_chainExit);
        float restart = Mathf.Clamp01(Mathf.Max(_restartExit, chain));

        float chainX = rect.x + rect.width * chain;
        float restartX = rect.x + rect.width * restart;

        EditorGUI.DrawRect(
            new Rect(rect.x, rect.y, Mathf.Max(0f, chainX - rect.x), rect.height),
            new Color(0.35f, 0.38f, 0.48f, 0.9f));

        EditorGUI.DrawRect(
            new Rect(chainX, rect.y, Mathf.Max(0f, restartX - chainX), rect.height),
            new Color(0.20f, 0.60f, 0.30f, 0.9f));

        EditorGUI.DrawRect(
            new Rect(restartX, rect.y, Mathf.Max(0f, rect.xMax - restartX), rect.height),
            new Color(0.80f, 0.48f, 0.18f, 0.9f));

        EditorGUI.DrawRect(new Rect(chainX - 1f, rect.y, 2f, rect.height), Color.white);
        EditorGUI.DrawRect(new Rect(restartX - 1f, rect.y, 2f, rect.height), Color.white);

        var style = new GUIStyle(EditorStyles.miniLabel);
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, 18f),
            $"连段 {chain:0.00}（{chain * totalSeconds:0.00}s，{_chainDuration:0.00}s）    "
            + $"重开 {restart:0.00}（{restart * totalSeconds:0.00}s，{_restartDuration:0.00}s）",
            style);
    }

    private void Apply()
    {
        if (!AnimatorComboSetupMenu.EnsureWiring(_controller, _segment, out string report))
        {
            Debug.LogError($"[COMBO] {report}");
            return;
        }

        var machine = _controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment));
        var next = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(_segment + 1));

        var chain = AnimatorComboSetupMenu.FindTransitionTo(from, next);
        var restart = AnimatorComboSetupMenu.FindTransitionTo(from, from);

        if (chain == null || restart == null)
        {
            Debug.LogError("[COMBO] 接线后找不到连段/重开过渡");
            return;
        }

        chain.hasExitTime = true;
        chain.exitTime = Mathf.Clamp01(_chainExit);
        chain.duration = Mathf.Max(0f, _chainDuration);

        restart.hasExitTime = true;
        restart.exitTime = Mathf.Clamp01(_restartExit);
        restart.duration = Mathf.Max(0f, _restartDuration);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        AnimatorComboSetupMenu.SyncPlayerSettings(_controller);

        AssetDatabase.Refresh();

        float totalSeconds = GetTotalSeconds(machine, _segment);

        Debug.Log($"[COMBO] {report}；已写入连段 {chain.exitTime:0.00}（{chain.exitTime * totalSeconds:0.00}s）"
                  + $"/{chain.duration:0.00}s、重开 {restart.exitTime:0.00}（{restart.exitTime * totalSeconds:0.00}s）"
                  + $"/{restart.duration:0.00}s");

        Reload();
    }

    private void RemoveThis()
    {
        var machine = _controller.layers[0].stateMachine;
        int removed = AnimatorComboSetupMenu.RemoveWiredSegment(machine, _segment);

        EditorUtility.SetDirty(_controller);
        AssetDatabase.SaveAssets();

        Debug.Log($"[COMBO] 已移除 Attack{_segment + 1} 的连段/重开过渡 {removed} 条");

        Reload();
    }

    private int CountWired()
    {
        var machine = _controller.layers[0].stateMachine;
        int count = 0;

        for (int i = 0; i < AnimatorComboSetupMenu.MaxSegments; i++)
        {
            var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i));
            var next = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(i + 1));

            if (AnimatorComboSetupMenu.FindTransitionTo(from, next) == null) break;
            if (AnimatorComboSetupMenu.FindTransitionTo(from, from) == null) break;

            count++;
        }

        return count;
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
