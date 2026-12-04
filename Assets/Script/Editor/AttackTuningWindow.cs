using UnityEditor;
using UnityEngine;

/// <summary>
/// 攻击调试与吸附调参：
///   - Play 模式下点按钮直接播放指定段，方便测吸附手感
///   - 逐段设置吸附开始进度、持续时长、转速
///   - 一键写回 Player 预制体
///
/// 菜单：Tools/战斗/攻击调试与吸附
/// </summary>
public sealed class AttackTuningWindow : EditorWindow
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    private SerializedObject _serialized;
    private Vector2 _scroll;
    private int _segments = 7;

    [MenuItem("Tools/战斗/攻击调试与吸附", false, 170)]
    public static void Open()
    {
        GetWindow<AttackTuningWindow>("攻击调试").minSize = new Vector2(520f, 420f);
    }

    private void OnEnable()
    {
        LoadPrefab();
    }

    private void LoadPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);

        if (prefab == null)
        {
            Debug.LogError($"[TUNING] 找不到 {PlayerPrefab}");
            return;
        }

        var combat = prefab.GetComponent<PlayerCombat>();

        if (combat == null)
        {
            Debug.LogError("[TUNING] Player 上没有 PlayerCombat");
            return;
        }

        _serialized = new SerializedObject(combat);

        var snap = _serialized.FindProperty("attackSnap");
        if (snap != null && snap.arraySize > 0) _segments = snap.arraySize;
    }

    private void OnGUI()
    {
        if (_serialized == null)
        {
            if (GUILayout.Button("重新读取 Player.prefab")) LoadPrefab();
            return;
        }

        _serialized.Update();

        EditorGUILayout.HelpBox(
            "Play 模式下点「播放」测试该段动作；调完点底部「写回预制体」。\n"
            + "吸附窗口 = [开始进度, 开始进度 + 持续时长]，期间按转速转向目标。",
            MessageType.Info);

        bool playMode = EditorApplication.isPlaying;

        var snap = _serialized.FindProperty("attackSnap");

        if (snap == null)
        {
            EditorGUILayout.HelpBox("PlayerCombat 上没有 attackSnap 字段，检查脚本是否已编译。", MessageType.Error);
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

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();

            enabled.boolValue = EditorGUILayout.ToggleLeft($"Attack{i + 1}", enabled.boolValue, GUILayout.Width(110f));

            using (new EditorGUI.DisabledScope(!playMode))
            {
                if (GUILayout.Button(playMode ? "播放" : "Play 后可播放", GUILayout.Width(130f)))
                {
                    PlaySegment(i + 1);
                }
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                startAt.floatValue = EditorGUILayout.Slider("吸附开始", startAt.floatValue, 0f, 1f);
                duration.floatValue = EditorGUILayout.Slider("持续时长", duration.floatValue, 0.01f, 1f);
                targetDistance.floatValue = EditorGUILayout.FloatField("吸附距离（米）", targetDistance.floatValue);
                moveSpeed.floatValue = EditorGUILayout.FloatField("靠近速度（米/秒）", moveSpeed.floatValue);
            }

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();

        _serialized.ApplyModifiedProperties();

        EditorGUILayout.Space();

        if (GUILayout.Button("写回 Player.prefab", GUILayout.Height(32f)))
        {
            _serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("[TUNING] 吸附配置已写回 Player.prefab");
        }

        if (playMode)
        {
            EditorGUILayout.HelpBox("Play 模式中修改的是预制体资产；运行时实例需要重新进 Play 才生效。", MessageType.Warning);
        }
    }

    private static void PlaySegment(int segment)
    {
        var combat = Object.FindObjectOfType<PlayerCombat>();

        if (combat == null)
        {
            Debug.LogWarning("[TUNING] 场景里没有 PlayerCombat");
            return;
        }

        combat.DebugPlayAttack(segment);
    }
}
