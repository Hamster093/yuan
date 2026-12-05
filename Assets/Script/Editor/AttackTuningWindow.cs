using UnityEditor;
using UnityEngine;

/// <summary>
/// 攻击调试与吸附调参：
///   - Play 模式下直接编辑"场景里运行中的 PlayerCombat"，改完下一刀就生效
///   - 非 Play 模式编辑 Player 预制体
///   - 点按钮播放指定段，测吸附手感
///   - 可把运行中的参数写回预制体
///
/// 菜单：Tools/战斗/攻击调试与吸附
/// </summary>
public sealed class AttackTuningWindow : EditorWindow
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    private SerializedObject _serialized;
    private PlayerCombat _runtime;
    private Vector2 _scroll;
    private int _segments = 7;
    private bool _editingRuntime;

    [MenuItem("Tools/战斗/攻击调试与吸附", false, 170)]
    public static void Open()
    {
        var window = GetWindow<AttackTuningWindow>("攻击调试");
        window.minSize = new Vector2(520f, 460f);
        window.Rebind();
    }

    private void OnEnable()
    {
        Rebind();
    }

    private void OnFocus()
    {
        Rebind();
    }

    /// <summary>Play 时优先绑运行实例，否则绑预制体。</summary>
    private void Rebind()
    {
        _runtime = Object.FindObjectOfType<PlayerCombat>();

        _editingRuntime = _runtime != null && EditorApplication.isPlaying;

        PlayerCombat target = null;

        if (_editingRuntime)
        {
            target = _runtime;
        }
        else
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            if (prefab != null) target = prefab.GetComponent<PlayerCombat>();
        }

        if (target == null)
        {
            _serialized = null;
            return;
        }

        _serialized = new SerializedObject(target);

        var snap = _serialized.FindProperty("attackSnap");
        if (snap != null && snap.arraySize > 0) _segments = snap.arraySize;

        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button(_editingRuntime ? "当前：运行中的实例（推荐）" : "当前：Player 预制体", GUILayout.Height(24f)))
        {
            Rebind();
        }

        if (GUILayout.Button("刷新绑定", GUILayout.Width(100f), GUILayout.Height(24f)))
        {
            Rebind();
        }

        EditorGUILayout.EndHorizontal();

        if (_serialized == null)
        {
            EditorGUILayout.HelpBox("没找到 PlayerCombat（场景或预制体里都没有）", MessageType.Error);
            return;
        }

        _serialized.Update();

        EditorGUILayout.HelpBox(
            _editingRuntime
                ? "正在编辑运行中的实例：改完立刻对下一次攻击生效（退出 Play 后丢失，可点底部写回预制体）"
                : "正在编辑预制体：退出 Play 后进入游戏才生效",
            MessageType.Info);

        var debugLogs = _serialized.FindProperty("debugLogs");

        if (debugLogs != null)
        {
            debugLogs.boolValue = EditorGUILayout.ToggleLeft(
                "打印调试日志（[SNAP] / [COMBAT]）", debugLogs.boolValue);
        }

        EditorGUILayout.HelpBox(
            "吸附：开始占比 + 持续占比 = 窗口（0~1 动画进度）；靠近速度 = 窗口内每秒靠多少米。\n"
            + "速度曲线模式：X = 窗口进度 0~1，Y = 速度倍率，实际速度 = 基准速度 × 曲线值。\n"
            + "两者不冲突。突进补偿已关时，吸附会从当前距离一直靠到吸附距离；\n"
            + "距离远就把“持续占比”拉长或把“靠近速度”加大。",
            MessageType.None);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("出刀转向 / 吸附跳过", EditorStyles.boldLabel);

        var turnSnap = _serialized.FindProperty("attackTurnSnapAngle");
        var turnMax = _serialized.FindProperty("attackTurnMaxAngle");
        var turnDuration = _serialized.FindProperty("attackTurnDuration");
        var skipDistance = _serialized.FindProperty("snapSkipDistance");

        if (turnSnap != null)
        {
            EditorGUILayout.Slider(turnSnap, 0f, 180f, "顺转阈值(°)：超过就直接面向目标");
        }

        if (turnMax != null)
        {
            EditorGUILayout.Slider(turnMax, 0f, 90f, "平滑转身最大角(°)");
        }

        if (turnDuration != null)
        {
            EditorGUILayout.Slider(turnDuration, 0f, 0.5f, "平滑转身时长(秒)");
        }

        if (skipDistance != null)
        {
            EditorGUILayout.Slider(skipDistance, 0f, 8f, "吸附跳过距离(米)：窗口开始时已在范围内就不靠过去");
        }

        EditorGUILayout.Space(4);

        EditorGUILayout.LabelField("动作预览", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("DashAttack")) PlayPreview(c => c.DebugPlayDashAttack());
                if (GUILayout.Button("Skill1")) PlayPreview(c => c.DebugPlaySkill(1));
                if (GUILayout.Button("Skill2")) PlayPreview(c => c.DebugPlaySkill(2));
                if (GUILayout.Button("UpperAttack")) PlayPreview(c => c.DebugPlayUpperAttack());
            }
        }

        EditorGUILayout.Space(4);

        var snap = _serialized.FindProperty("attackSnap");

        if (snap == null)
        {
            EditorGUILayout.HelpBox("PlayerCombat 上没有 attackSnap 字段", MessageType.Error);
            return;
        }

        _segments = Mathf.Max(1, snap.arraySize);

        EditorGUILayout.Space(4);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        for (int i = 0; i < _segments; i++)
        {
            var element = snap.GetArrayElementAtIndex(i);

            var enabled = element.FindPropertyRelative("enabled");
            var startAt = element.FindPropertyRelative("startAt");
            var duration = element.FindPropertyRelative("duration");
            var targetDistance = element.FindPropertyRelative("targetDistance");
            var speedMode = element.FindPropertyRelative("speedMode");
            var speedCurve = element.FindPropertyRelative("speedCurve");
            var moveSpeed = element.FindPropertyRelative("moveSpeed");
            var keepDistance = element.FindPropertyRelative("keepDistance");

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();

            enabled.boolValue = EditorGUILayout.ToggleLeft($"Attack{i + 1}", enabled.boolValue, GUILayout.Width(110f));

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button(EditorApplication.isPlaying ? "播放" : "Play 后可播放", GUILayout.Width(130f)))
                {
                    _runtime = Object.FindObjectOfType<PlayerCombat>();
                    if (_runtime != null) _runtime.DebugPlayAttack(i + 1);
                }
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                startAt.floatValue = EditorGUILayout.Slider("吸附开始(占比)", startAt.floatValue, 0f, 1f);
                duration.floatValue = EditorGUILayout.Slider("持续占比(窗口)", duration.floatValue, 0.01f, 1f);
                targetDistance.floatValue = EditorGUILayout.FloatField("吸附距离（米）", targetDistance.floatValue);

                speedMode.enumValueIndex = EditorGUILayout.Popup(
                    "速度模式", speedMode.enumValueIndex, new[] { "固定速度", "速度曲线" });

                bool useCurve = speedMode.enumValueIndex == 1;

                moveSpeed.floatValue = EditorGUILayout.FloatField(
                    useCurve ? "基准速度（米/秒）" : "靠近速度（米/秒）", moveSpeed.floatValue);

                if (useCurve)
                {
                    var curve = speedCurve.animationCurveValue;

                    if (curve == null || curve.length == 0)
                    {
                        curve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
                    }

                    speedCurve.animationCurveValue = EditorGUILayout.CurveField(
                        "速度曲线（X=窗口进度, Y=倍率）", curve);
                }

                keepDistance.boolValue = EditorGUILayout.Toggle("保持间距", keepDistance.boolValue);
            }

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("特殊动作吸附", EditorStyles.boldLabel);

        DrawSpecialSnap("dashAttackSnap", "DashAttack", c => c.DebugPlayDashAttack());
        DrawSpecialSnap("skill1Snap", "Skill1", c => c.DebugPlaySkill(1));
        DrawSpecialSnap("skill2Snap", "Skill2", c => c.DebugPlaySkill(2));
        DrawSpecialSnap("upperAttackSnap", "UpperAttack", c => c.DebugPlayUpperAttack());

        _serialized.ApplyModifiedProperties();

        EditorGUILayout.Space();

        if (GUILayout.Button("写回 Player.prefab", GUILayout.Height(32f)))
        {
            CopyRuntimeToPrefab();
        }
    }

    private void DrawSpecialSnap(string propertyName, string label, System.Action<PlayerCombat> play)
    {
        var config = _serialized.FindProperty(propertyName);

        EditorGUILayout.BeginVertical("box");

        if (config == null)
        {
            EditorGUILayout.HelpBox($"PlayerCombat 上没有 {propertyName} 字段", MessageType.Error);
            EditorGUILayout.EndVertical();
            return;
        }

        var enabled = config.FindPropertyRelative("enabled");
        var startAt = config.FindPropertyRelative("startAt");
        var duration = config.FindPropertyRelative("duration");
        var targetDistance = config.FindPropertyRelative("targetDistance");
        var speedMode = config.FindPropertyRelative("speedMode");
        var speedCurve = config.FindPropertyRelative("speedCurve");
        var moveSpeed = config.FindPropertyRelative("moveSpeed");
        var keepDistance = config.FindPropertyRelative("keepDistance");

        if (enabled == null)
        {
            EditorGUILayout.HelpBox($"{propertyName} 为空：在 PlayerCombat 的 Awake/OnValidate 生成后再调", MessageType.Warning);
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.BeginHorizontal();
        enabled.boolValue = EditorGUILayout.ToggleLeft(label, enabled.boolValue, GUILayout.Width(110f));

        using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
        {
            if (GUILayout.Button(EditorApplication.isPlaying ? "播放" : "Play 后可播放", GUILayout.Width(130f)))
            {
                _runtime = Object.FindObjectOfType<PlayerCombat>();
                if (_runtime != null) play(_runtime);
            }
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        using (new EditorGUI.DisabledScope(!enabled.boolValue))
        {
            startAt.floatValue = EditorGUILayout.Slider("吸附开始(占比)", startAt.floatValue, 0f, 1f);
            duration.floatValue = EditorGUILayout.Slider("持续占比(窗口)", duration.floatValue, 0.01f, 1f);
            targetDistance.floatValue = EditorGUILayout.FloatField("吸附距离（米）", targetDistance.floatValue);

            speedMode.enumValueIndex = EditorGUILayout.Popup(
                "速度模式", speedMode.enumValueIndex, new[] { "固定速度", "速度曲线" });

            bool useCurve = speedMode.enumValueIndex == 1;

            moveSpeed.floatValue = EditorGUILayout.FloatField(
                useCurve ? "基准速度（米/秒）" : "靠近速度（米/秒）", moveSpeed.floatValue);

            if (useCurve)
            {
                var curve = speedCurve.animationCurveValue;

                if (curve == null || curve.length == 0) curve = AnimationCurve.Linear(0f, 1f, 1f, 1f);

                speedCurve.animationCurveValue = EditorGUILayout.CurveField(
                    "速度曲线（X=窗口进度, Y=倍率）", curve);
            }

            keepDistance.boolValue = EditorGUILayout.Toggle("保持间距", keepDistance.boolValue);
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>把运行实例的吸附参数复制进预制体。</summary>
    private void PlayPreview(System.Action<PlayerCombat> action)
    {
        _runtime = Object.FindObjectOfType<PlayerCombat>();

        if (_runtime != null) action(_runtime);
    }

    private void CopyRuntimeToPrefab()
    {
        var runtime = Object.FindObjectOfType<PlayerCombat>();

        if (runtime == null)
        {
            Debug.LogWarning("[TUNING] 场景里没有运行中的 PlayerCombat");
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        var target = prefab != null ? prefab.GetComponent<PlayerCombat>() : null;

        if (target == null)
        {
            Debug.LogError($"[TUNING] 找不到 {PlayerPrefab} 上的 PlayerCombat");
            return;
        }

        var runtimeObject = new SerializedObject(runtime);
        var targetObject = new SerializedObject(target);

        var from = runtimeObject.FindProperty("attackSnap");
        var to = targetObject.FindProperty("attackSnap");

        to.arraySize = from.arraySize;

        for (int i = 0; i < from.arraySize; i++)
        {
            CopySnap(from.GetArrayElementAtIndex(i), to.GetArrayElementAtIndex(i));
        }

        foreach (var name in new[] { "dashAttackSnap", "skill1Snap", "skill2Snap", "upperAttackSnap" })
        {
            var src = runtimeObject.FindProperty(name);
            var dst = targetObject.FindProperty(name);

            if (src != null && dst != null) CopySnap(src, dst);
        }

        targetObject.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        Debug.Log("[TUNING] 运行中的吸附参数已写回 Player.prefab");
    }

    private static void CopySnap(SerializedProperty src, SerializedProperty dst)
    {
        dst.FindPropertyRelative("enabled").boolValue = src.FindPropertyRelative("enabled").boolValue;
        dst.FindPropertyRelative("startAt").floatValue = src.FindPropertyRelative("startAt").floatValue;
        dst.FindPropertyRelative("duration").floatValue = src.FindPropertyRelative("duration").floatValue;
        dst.FindPropertyRelative("targetDistance").floatValue = src.FindPropertyRelative("targetDistance").floatValue;
        dst.FindPropertyRelative("moveSpeed").floatValue = src.FindPropertyRelative("moveSpeed").floatValue;
        dst.FindPropertyRelative("keepDistance").boolValue = src.FindPropertyRelative("keepDistance").boolValue;

        var srcMode = src.FindPropertyRelative("speedMode");
        var dstMode = dst.FindPropertyRelative("speedMode");

        if (srcMode != null && dstMode != null) dstMode.enumValueIndex = srcMode.enumValueIndex;

        var srcCurve = src.FindPropertyRelative("speedCurve");
        var dstCurve = dst.FindPropertyRelative("speedCurve");

        if (srcCurve != null && dstCurve != null) dstCurve.animationCurveValue = srcCurve.animationCurveValue;
    }
}
