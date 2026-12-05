using UnityEditor;
using UnityEngine;

/// <summary>
/// 守岸人刀光：逐段出现窗口在 Inspector 里直接调。
/// 数组仍然序列化在 prefab 上，这个编辑器只是把 Attack1~7 / Skill1~2 排成表格。
/// </summary>
[CustomEditor(typeof(ShorekeeperSwordTrail))]
public sealed class ShorekeeperTrailEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        var iterator = serializedObject.GetIterator();
        iterator.NextVisible(true);

        while (iterator.NextVisible(false))
        {
            if (iterator.name == "attackWindows" || iterator.name == "skillWindows") continue;

            EditorGUILayout.PropertyField(iterator, true);
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("逐段出现窗口", EditorStyles.boldLabel);

        DrawAttackToggles();
        DrawWindows("attackWindows", "Attack", 7);
        DrawWindows("skillWindows", "Skill", 2);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("逐段拖尾时长（秒，0 = 全局）", EditorStyles.boldLabel);
        DrawTrailTimes();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("特殊攻击", EditorStyles.boldLabel);
        DrawSingleWindow("dashAttackWindow", "DashAttack");
        DrawSingleWindow("upperAttackWindow", "UpperAttack");

        EditorGUILayout.HelpBox(
            "x = 开始进度，y = 结束进度；y <= x 时用上面的全局 Emit Start/End。\n"
            + "手摆采样点：在剑下建空物体放好位置，按剑根 → 剑尖拖进 Blade Points。",
            MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawSingleWindow(string propertyName, string label)
    {
        var property = serializedObject.FindProperty(propertyName);

        if (property == null)
        {
            EditorGUILayout.HelpBox($"没有字段 {propertyName}", MessageType.Error);
            return;
        }

        var start = property.FindPropertyRelative("x");
        var end = property.FindPropertyRelative("y");

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(label, GUILayout.Width(70f));

            start.floatValue = EditorGUILayout.FloatField(start.floatValue, GUILayout.Width(55f));
            EditorGUILayout.LabelField("~", GUILayout.Width(12f));
            end.floatValue = EditorGUILayout.FloatField(end.floatValue, GUILayout.Width(55f));

            if (end.floatValue <= start.floatValue)
            {
                EditorGUILayout.LabelField("用全局", EditorStyles.miniLabel);
            }
        }
    }

    private void DrawAttackToggles()
    {
        var property = serializedObject.FindProperty("attackEnabled");

        if (property == null) return;

        if (property.arraySize != 7) property.arraySize = 7;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("启用", GUILayout.Width(70f));

            for (int i = 0; i < 7; i++)
            {
                var element = property.GetArrayElementAtIndex(i);
                element.boolValue = EditorGUILayout.ToggleLeft($"A{i + 1}", element.boolValue, GUILayout.Width(38f));
            }
        }
    }

    private void DrawTrailTimes()
    {
        var property = serializedObject.FindProperty("segmentTrailTime");

        if (property == null)
        {
            EditorGUILayout.HelpBox("没有字段 segmentTrailTime", MessageType.Error);
            return;
        }

        if (property.arraySize != 7) property.arraySize = 7;

        for (int i = 0; i < 7; i++)
        {
            var element = property.GetArrayElementAtIndex(i);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Attack{i + 1}", GUILayout.Width(70f));
                element.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(element.floatValue, GUILayout.Width(60f)));
            }
        }
    }

    private void DrawWindows(string propertyName, string label, int count)
    {
        var property = serializedObject.FindProperty(propertyName);

        if (property == null)
        {
            EditorGUILayout.HelpBox($"没有字段 {propertyName}", MessageType.Error);
            return;
        }

        if (property.arraySize != count) property.arraySize = count;

        for (int i = 0; i < count; i++)
        {
            var element = property.GetArrayElementAtIndex(i);
            var start = element.FindPropertyRelative("x");
            var end = element.FindPropertyRelative("y");

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{label}{i + 1}", GUILayout.Width(70f));

                start.floatValue = EditorGUILayout.FloatField(start.floatValue, GUILayout.Width(55f));
                EditorGUILayout.LabelField("~", GUILayout.Width(12f));
                end.floatValue = EditorGUILayout.FloatField(end.floatValue, GUILayout.Width(55f));

                if (end.floatValue <= start.floatValue)
                {
                    EditorGUILayout.LabelField("用全局", EditorStyles.miniLabel);
                }
            }
        }
    }
}
