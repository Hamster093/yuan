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

        var snap = _serialized.FindProperty("attackSnap");

        if (snap == null)
        {
            EditorGUILayout.HelpBox("PlayerCombat 上没有 attackSnap 字段", MessageType.Error);
            return;
        }

        _segments = Mathf.Max(1, snap.arraySize);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        for (int i = 0; i < _segments; i++)
        {
            var element = snap.GetArrayElementAtIndex(i);

            var enabled = element.FindPropertyRelative("enabled");
            var startAt = element.FindPropertyRelative("startAt");
            var duration = element.FindPropertyRelative("duration");
            var targetDistance = element.FindPropertyRelative("targetDistance");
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
                duration.floatValue = EditorGUILayout.Slider("持续占比", duration.floatValue, 0.01f, 1f);
                targetDistance.floatValue = EditorGUILayout.FloatField("吸附距离（米）", targetDistance.floatValue);
                moveSpeed.floatValue = EditorGUILayout.FloatField("靠近速度（米/秒）", moveSpeed.floatValue);
                keepDistance.boolValue = EditorGUILayout.Toggle("保持间距", keepDistance.boolValue);
            }

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();

        _serialized.ApplyModifiedProperties();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("连段节奏（代码驱动）", EditorStyles.boldLabel);

        var openAt = _serialized.FindProperty("comboOpenAt");
        var fadeAt = _serialized.FindProperty("comboFadeAt");

        if (openAt != null && fadeAt != null)
        {
            int chainCount = Mathf.Max(0, _segments - 1);

            for (int i = 0; i < chainCount; i++)
            {
                if (openAt.arraySize <= i) openAt.arraySize = i + 1;
                if (fadeAt.arraySize <= i) fadeAt.arraySize = i + 1;

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Attack{i + 1} → Attack{i + 2}", GUILayout.Width(150f));

                var open = openAt.GetArrayElementAtIndex(i);
                var fade = fadeAt.GetArrayElementAtIndex(i);

                open.floatValue = EditorGUILayout.FloatField("切换占比(0~1)", open.floatValue, GUILayout.Width(150f));
                fade.floatValue = EditorGUILayout.FloatField("混合时长(秒)", fade.floatValue, GUILayout.Width(150f));

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("按图片参数设置 Attack6 → Attack7（0.84375 / 0.25）", GUILayout.Height(26f)))
            {
                openAt.arraySize = Mathf.Max(openAt.arraySize, 6);
                fadeAt.arraySize = Mathf.Max(fadeAt.arraySize, 6);

                openAt.GetArrayElementAtIndex(5).floatValue = 0.84375f;
                fadeAt.GetArrayElementAtIndex(5).floatValue = 0.25f;

                _serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }
        }
            if (GUILayout.Button("写入实测最优切换时间（0.44/0.45/0.52/0.09/0.25/0.70）", GUILayout.Height(26f)))
            {
                var values = new[] { 0.44f, 0.45f, 0.52f, 0.09f, 0.25f, 0.70f };

                openAt.arraySize = values.Length;

                for (int i = 0; i < values.Length; i++)
                {
                    openAt.GetArrayElementAtIndex(i).floatValue = values[i];
                }

                _serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();

                Debug.Log("[TUNING] 已写入实测最优连段切换时间");
            }
        EditorGUILayout.Space();

        if (GUILayout.Button("写回 Player.prefab", GUILayout.Height(32f)))
        {
            CopyRuntimeToPrefab();
        }
    }

    /// <summary>把运行实例的吸附参数复制进预制体。</summary>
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

        var from = new SerializedObject(runtime).FindProperty("attackSnap");
        var to = new SerializedObject(target).FindProperty("attackSnap");

        to.arraySize = from.arraySize;

        for (int i = 0; i < from.arraySize; i++)
        {
            var src = from.GetArrayElementAtIndex(i);
            var dst = to.GetArrayElementAtIndex(i);

            dst.FindPropertyRelative("enabled").boolValue = src.FindPropertyRelative("enabled").boolValue;
            dst.FindPropertyRelative("startAt").floatValue = src.FindPropertyRelative("startAt").floatValue;
            dst.FindPropertyRelative("duration").floatValue = src.FindPropertyRelative("duration").floatValue;
            dst.FindPropertyRelative("targetDistance").floatValue = src.FindPropertyRelative("targetDistance").floatValue;
            dst.FindPropertyRelative("moveSpeed").floatValue = src.FindPropertyRelative("moveSpeed").floatValue;
            dst.FindPropertyRelative("keepDistance").boolValue = src.FindPropertyRelative("keepDistance").boolValue;
        }

        to.serializedObject.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        Debug.Log("[TUNING] 运行中的吸附参数已写回 Player.prefab");
    }
}
