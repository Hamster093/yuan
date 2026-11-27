using UnityEditor;
using UnityEngine;

/// <summary>
/// 吸附配置：按段编辑吸附的开始进度、停距、速度、最长持续时间。
/// 菜单 Tools/3C/吸附配置。
/// </summary>
public sealed class DashConfigWindow : EditorWindow
{
    [SerializeField] private PlayerCombat combat;
    private SerializedObject _so;

    [MenuItem("Tools/3C/吸附配置")]
    public static void Open()
    {
        var window = GetWindow<DashConfigWindow>("吸附配置");
        window.minSize = new Vector2(460f, 260f);
    }

    private void OnEnable()
    {
        Rebuild();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space();

        var picked = (PlayerCombat)EditorGUILayout.ObjectField(
            "Player Combat", combat, typeof(PlayerCombat), true);

        if (picked != combat)
        {
            combat = picked;
            Rebuild();
        }

        if (combat == null)
        {
            EditorGUILayout.HelpBox("把场景里 Player 上的 PlayerCombat 拖进来。", MessageType.Info);
            return;
        }

        if (_so == null) Rebuild();
        if (_so == null) return;

        _so.Update();

        var modeProp = _so.FindProperty("dashStartMode");
        if (modeProp != null)
        {
            EditorGUILayout.PropertyField(modeProp, new GUIContent("开始方式"));
            if (modeProp.enumValueIndex == 0)
            {
                EditorGUILayout.PropertyField(_so.FindProperty("dashStartDelay"), new GUIContent("按时间延迟"));
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("按段配置（覆盖全局）", EditorStyles.boldLabel);

        var array = _so.FindProperty("dashSegments");
        if (array == null)
        {
            EditorGUILayout.HelpBox("找不到 dashSegments 字段", MessageType.Error);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("段", GUILayout.Width(40f));
        EditorGUILayout.LabelField("启用", GUILayout.Width(40f));
        EditorGUILayout.LabelField("开始进度", GUILayout.Width(90f));
        EditorGUILayout.LabelField("停距", GUILayout.Width(60f));
        EditorGUILayout.LabelField("速度", GUILayout.Width(60f));
        EditorGUILayout.LabelField("最长时长", GUILayout.Width(70f));
        EditorGUILayout.EndHorizontal();

        for (int i = 0; i < array.arraySize; i++)
        {
            var element = array.GetArrayElementAtIndex(i);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"第 {i + 1} 段", GUILayout.Width(40f));

            EditorGUILayout.PropertyField(element.FindPropertyRelative("enabled"), GUIContent.none, GUILayout.Width(40f));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("startProgress"), GUIContent.none, GUILayout.Width(90f));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("stopDistance"), GUIContent.none, GUILayout.Width(60f));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("speed"), GUIContent.none, GUILayout.Width(60f));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("maxDuration"), GUIContent.none, GUILayout.Width(70f));

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("＋ 添加一段"))
        {
            array.InsertArrayElementAtIndex(array.arraySize);
            var added = array.GetArrayElementAtIndex(array.arraySize - 1);
            added.FindPropertyRelative("enabled").boolValue = true;
            added.FindPropertyRelative("startProgress").floatValue = 0.1f;
            added.FindPropertyRelative("stopDistance").floatValue = 2f;
            added.FindPropertyRelative("speed").floatValue = 16f;
            added.FindPropertyRelative("maxDuration").floatValue = 0.3f;
        }

        if (GUILayout.Button("全部设为 0.1 / 2 / 16 / 0.3"))
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("startProgress").floatValue = 0.1f;
                element.FindPropertyRelative("stopDistance").floatValue = 2f;
                element.FindPropertyRelative("speed").floatValue = 16f;
                element.FindPropertyRelative("maxDuration").floatValue = 0.3f;
            }
        }
        EditorGUILayout.EndHorizontal();

        if (_so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(combat);
        }
    }

    private void Rebuild()
    {
        _so = combat != null ? new SerializedObject(combat) : null;
    }
}
