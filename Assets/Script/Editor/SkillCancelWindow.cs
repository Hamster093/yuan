using UnityEditor;
using UnityEngine;

/// <summary>
/// 技能取消表：技能 × 攻击段的取消门槛，可视化编辑。
/// 菜单 Tools/3C/技能取消表。
/// </summary>
public sealed class SkillCancelWindow : EditorWindow
{
    [SerializeField] private PlayerCombat combat;
    private SerializedObject _so;
    private Vector2 _scroll;

    [MenuItem("Tools/3C/技能取消表")]
    public static void Open()
    {
        var window = GetWindow<SkillCancelWindow>("技能取消表");
        window.minSize = new Vector2(420f, 220f);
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
            EditorGUILayout.HelpBox(
                "把场景里 Player 上的 PlayerCombat 拖进来（要拖场景实例，不是 prefab）。",
                MessageType.Info);
            return;
        }

        if (_so == null) Rebuild();
        if (_so == null) return;

        _so.Update();

        var segmentsProp = _so.FindProperty("attackStateCount");
        int segmentCount = segmentsProp != null ? Mathf.Max(1, segmentsProp.intValue) : 3;

        EditorGUILayout.LabelField(
            "数值 = 该段攻击播到多少进度后，才允许用技能取消（0.5 = 50%）",
            EditorStyles.miniLabel);

        EditorGUILayout.Space();

        var table = _so.FindProperty("skillCancelTable");
        if (table == null)
        {
            EditorGUILayout.HelpBox("找不到 skillCancelTable 字段", MessageType.Error);
            return;
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        // 表头
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("技能", EditorStyles.boldLabel, GUILayout.Width(70f));
        for (int s = 0; s < segmentCount; s++)
        {
            EditorGUILayout.LabelField($"第 {s + 1} 段", EditorStyles.boldLabel, GUILayout.Width(70f));
        }
        EditorGUILayout.LabelField("接攻击", EditorStyles.boldLabel, GUILayout.Width(70f));
        EditorGUILayout.LabelField("接技能", EditorStyles.boldLabel, GUILayout.Width(70f));
        EditorGUILayout.EndHorizontal();

        for (int i = 0; i < table.arraySize; i++)
        {
            var row = table.GetArrayElementAtIndex(i);
            var skillProp = row.FindPropertyRelative("skill");
            var thresholds = row.FindPropertyRelative("attackThresholds");

            if (thresholds != null)
            {
                while (thresholds.arraySize < segmentCount)
                {
                    thresholds.InsertArrayElementAtIndex(thresholds.arraySize);
                    thresholds.GetArrayElementAtIndex(thresholds.arraySize - 1).floatValue = 0.5f;
                }
            }

            EditorGUILayout.BeginHorizontal();

            skillProp.intValue = EditorGUILayout.IntField(skillProp.intValue, GUILayout.Width(70f));

            for (int s = 0; s < segmentCount && thresholds != null && s < thresholds.arraySize; s++)
            {
                var cell = thresholds.GetArrayElementAtIndex(s);
                EditorGUILayout.PropertyField(cell, GUIContent.none, GUILayout.Width(70f));
            }

            var attackCancel = row.FindPropertyRelative("attackCancelAt");
            if (attackCancel != null)
            {
                EditorGUILayout.PropertyField(attackCancel, GUIContent.none, GUILayout.Width(70f));
            }

            var skillCancel = row.FindPropertyRelative("skillCancelAt");
            if (skillCancel != null)
            {
                EditorGUILayout.PropertyField(skillCancel, GUIContent.none, GUILayout.Width(70f));
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("＋ 添加技能行"))
        {
            table.InsertArrayElementAtIndex(table.arraySize);
            var added = table.GetArrayElementAtIndex(table.arraySize - 1);
            added.FindPropertyRelative("skill").intValue = table.arraySize;
            added.FindPropertyRelative("attackCancelAt").floatValue = 0.65f;
            added.FindPropertyRelative("skillCancelAt").floatValue = 0.5f;
            var thresholds = added.FindPropertyRelative("attackThresholds");
            thresholds.arraySize = segmentCount;
            for (int s = 0; s < segmentCount; s++)
            {
                thresholds.GetArrayElementAtIndex(s).floatValue = 0.5f;
            }
        }

        if (GUILayout.Button("恢复默认 0.5"))
        {
            for (int i = 0; i < table.arraySize; i++)
            {
                var thresholds = table.GetArrayElementAtIndex(i).FindPropertyRelative("attackThresholds");
                for (int s = 0; s < thresholds.arraySize; s++)
                {
                    thresholds.GetArrayElementAtIndex(s).floatValue = 0.5f;
                }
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
