using UnityEditor;
using UnityEngine;

/// <summary>攻击位移调参窗口：Tools/3C/攻击位移。</summary>
public sealed class AttackMotionWindow : EditorWindow
{
    const int SegmentCount = 5;

    [SerializeField] private AttackMotionProfile profile;
    private SerializedObject _serialized;
    private Vector2 _scroll;

    [MenuItem("Tools/3C/攻击位移")]
    public static void Open()
    {
        var window = GetWindow<AttackMotionWindow>("攻击位移");
        window.minSize = new Vector2(460f, 380f);
    }

    private void OnEnable()
    {
        if (profile == null) profile = FindProfile();
        Rebuild();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space();
        var picked = (AttackMotionProfile)EditorGUILayout.ObjectField(
            "配置资产", profile, typeof(AttackMotionProfile), false);

        if (picked != profile)
        {
            profile = picked;
            Rebuild();
        }

        if (profile == null)
        {
            EditorGUILayout.HelpBox("还没有攻击位移配置。点下面的按钮创建一份。", MessageType.Info);
            if (GUILayout.Button("创建默认配置"))
            {
                profile = CreateProfile();
                Rebuild();
            }
            return;
        }

        if (GUILayout.Button("按当前 5 段补齐条目"))
        {
            Undo.RecordObject(profile, "Resize Segments");
            profile.EnsureSize(SegmentCount);
            EditorUtility.SetDirty(profile);
            _serialized.Update();
        }

        EditorGUILayout.Space();
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        _serialized.Update();
        var segments = _serialized.FindProperty("segments");

        if (segments != null)
        {
            int pendingDelete = -1;

            for (int i = 0; i < segments.arraySize; i++)
            {
                var segment = segments.GetArrayElementAtIndex(i);
                var phases = segment.FindPropertyRelative("phases");

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"第 {i + 1} 段", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;

                float totalDuration = 0f;
                for (int p = 0; p < phases.arraySize; p++)
                {
                    var phase = phases.GetArrayElementAtIndex(p);
                    var delay = phase.FindPropertyRelative("startDelay");
                    var distance = phase.FindPropertyRelative("distance");
                    var lateral = phase.FindPropertyRelative("lateralDistance");
                    var duration = phase.FindPropertyRelative("duration");
                    var curve = phase.FindPropertyRelative("speedCurve");

                    float startAt = totalDuration;
                    totalDuration += Mathf.Max(0f, delay.floatValue) + Mathf.Max(0f, duration.floatValue);

                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField($"阶段 {p + 1}   起始 {startAt:0.00}s", EditorStyles.boldLabel);
                    if (GUILayout.Button("×", GUILayout.Width(24f)) && phases.arraySize > 1)
                    {
                        pendingDelete = p;
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.PropertyField(delay, new GUIContent("起始间隔 (s)", "本阶段开始前等待多久"));
                    EditorGUILayout.PropertyField(distance, new GUIContent("向前 (m)", "负数表示后退"));
                    EditorGUILayout.PropertyField(lateral, new GUIContent("横向 (m)", "正数往右，负数往左"));
                    EditorGUILayout.PropertyField(duration, new GUIContent("时长 (s)"));

                    float forward = distance.floatValue;
                    float side = lateral.floatValue;
                    float length = Mathf.Sqrt(forward * forward + side * side);
                    float t = Mathf.Max(0.01f, duration.floatValue);

                    string sideHint = Mathf.Abs(side) > 0.001f
                        ? $"（偏{(side > 0f ? "右" : "左")} {Mathf.Abs(side):0.00} m）"
                        : string.Empty;

                    EditorGUILayout.LabelField(
                        "本段位移 / 平均速度",
                        $"{length:0.00} m  /  {length / t:0.00} m/s {sideHint}");

                    EditorGUILayout.PropertyField(curve, new GUIContent("速度曲线"));
                    EditorGUILayout.EndVertical();
                }

                if (pendingDelete >= 0)
                {
                    phases.DeleteArrayElementAtIndex(pendingDelete);
                    EditorGUILayout.EndVertical();
                    break;
                }

                if (GUILayout.Button("＋ 添加阶段"))
                {
                    phases.InsertArrayElementAtIndex(phases.arraySize);
                    var added = phases.GetArrayElementAtIndex(phases.arraySize - 1);
                    added.FindPropertyRelative("startDelay").floatValue = 0f;
                    added.FindPropertyRelative("distance").floatValue = 0f;
                    added.FindPropertyRelative("lateralDistance").floatValue = 0f;
                    added.FindPropertyRelative("duration").floatValue = 0.15f;
                    added.FindPropertyRelative("speedCurve").animationCurveValue =
                        AnimationCurve.Constant(0f, 1f, 1f);
                }

                EditorGUILayout.LabelField("该段总时长", $"{totalDuration:0.00} s");
                EditorGUI.indentLevel--;
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(4f);
            }
        }

        _serialized.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("向前为角色正前方，横向正数往右；阶段按顺序接力播放。",
            EditorStyles.miniLabel);
    }

    private void Rebuild()
    {
        // 老资产里没有 phases 字段，打开窗口时补上默认阶段，避免列表是空的
        if (profile != null) profile.EnsureSize(SegmentCount);

        _serialized = profile != null ? new SerializedObject(profile) : null;
    }

    private static AttackMotionProfile FindProfile()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:AttackMotionProfile"))
        {
            return AssetDatabase.LoadAssetAtPath<AttackMotionProfile>(AssetDatabase.GUIDToAssetPath(guid));
        }
        return null;
    }

    private static AttackMotionProfile CreateProfile()
    {
        const string folder = "Assets/Animations/Katana";
        string path = folder + "/AttackMotion.asset";

        var existing = AssetDatabase.LoadAssetAtPath<AttackMotionProfile>(path);
        if (existing != null) return existing;

        var asset = CreateInstance<AttackMotionProfile>();
        asset.EnsureSize(SegmentCount);

        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        return asset;
    }
}
