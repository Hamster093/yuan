using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 任务编辑器：左侧任务列表（两行：ID / 标题），右侧编辑任务与目标。
///
/// 目标可以在这里直接增删、改类型/目标 ID/数量/提示，不用去 Inspector。
/// 前置任务下拉选择后立即写回资产。
///
/// 菜单：Tools/任务/任务编辑器
/// </summary>
public sealed class QuestEditorWindow : EditorWindow
{
    const string Folder = "Assets/Data/Quests";

    private List<QuestData> _quests = new List<QuestData>();
    private QuestData _selected;
    private SerializedObject _serialized;
    private Vector2 _listScroll;
    private Vector2 _detailScroll;

    [MenuItem("Tools/任务/任务编辑器", false, 130)]
    public static void Open()
    {
        var window = GetWindow<QuestEditorWindow>("任务编辑器");
        window.minSize = new Vector2(760f, 560f);
        window.Reload();
    }

    private void OnEnable()
    {
        Reload();
    }

    private void OnFocus()
    {
        Reload();
    }

    private void Reload()
    {
        _quests.Clear();

        if (!AssetDatabase.IsValidFolder(Folder)) return;

        foreach (var guid in AssetDatabase.FindAssets("t:QuestData", new[] { Folder }))
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(guid));
            if (quest != null) _quests.Add(quest);
        }

        _quests.Sort((a, b) => string.Compare(a.QuestId, b.QuestId, System.StringComparison.Ordinal));

        if (_selected == null || !_quests.Contains(_selected))
        {
            Select(_quests.Count > 0 ? _quests[0] : null);
        }
        else
        {
            _serialized = new SerializedObject(_selected);
        }
    }

    private void Select(QuestData quest)
    {
        _selected = quest;
        _serialized = quest != null ? new SerializedObject(quest) : null;
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();

        DrawList();
        DrawDetail();

        EditorGUILayout.EndHorizontal();

        // 关键：每帧把界面上改的内容写回资产。
        // 只 Update 不 Apply 的话，下一帧 Update 会把刚输入的值冲掉，
        // 表现就是"目标里的元素改不了"。
        if (_serialized != null && _serialized.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(_selected);
        }
    }

    private void DrawList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(240f));

        if (GUILayout.Button("＋ 新建任务", GUILayout.Height(28f))) CreateNew();

        EditorGUILayout.Space(6f);
        _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

        foreach (var quest in _quests)
        {
            if (quest == null) continue;

            var style = quest == _selected ? EditorStyles.toolbarButton : EditorStyles.miniButton;

            // 高度给足两行（ID + 标题），之前 44 会把第二行裁掉
            if (GUILayout.Button($"{quest.QuestId}\n{quest.Title}", style, GUILayout.Height(64f)))
            {
                Select(quest);
                GUI.FocusControl(null);
            }
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawDetail()
    {
        EditorGUILayout.BeginVertical();

        if (_selected == null || _serialized == null)
        {
            EditorGUILayout.HelpBox("左侧没有任务，点「新建任务」开始。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        _serialized.Update();

        _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);

        EditorGUILayout.LabelField("基础", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty("questId"), new GUIContent("任务 ID"));
        EditorGUILayout.PropertyField(_serialized.FindProperty("title"), new GUIContent("标题"));
        EditorGUILayout.PropertyField(_serialized.FindProperty("description"), new GUIContent("描述"));

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("NPC（填 NPC 编辑器里的 ID）", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty("giverNpcId"), new GUIContent("发布者 npcId"));
        EditorGUILayout.PropertyField(_serialized.FindProperty("turnInNpcId"), new GUIContent("交付者 npcId（留空=同发布者）"));

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("对话台词（任务里配，NPC 不存对话）", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty("acceptLines"), new GUIContent("接取台词"), true);
        EditorGUILayout.PropertyField(_serialized.FindProperty("turnInLines"), new GUIContent("交付台词"), true);
        EditorGUILayout.PropertyField(_serialized.FindProperty("inProgressLines"), new GUIContent("进行中台词（可空）"), true);

        EditorGUILayout.Space(10f);
        DrawObjectives();

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("奖励与前置", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty("rewardGold"), new GUIContent("奖励金币"));
        DrawPrerequisite();
        EditorGUILayout.PropertyField(_serialized.FindProperty("autoAccept"), new GUIContent("自动接取（调试）"));

        EditorGUILayout.Space(12f);

        if (GUILayout.Button("保存", GUILayout.Height(32f)))
        {
            Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[QUEST-EDITOR] 已保存 {_selected.QuestId}");
        }

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("在 Project 中选中", GUILayout.Height(22f)))
        {
            Selection.activeObject = _selected;
            EditorGUIUtility.PingObject(_selected);
        }

        if (GUILayout.Button("删除这个任务", GUILayout.Height(22f)))
        {
            if (EditorUtility.DisplayDialog("删除任务", $"确定删除 {_selected.QuestId}？", "删除", "取消"))
            {
                var path = AssetDatabase.GetAssetPath(_selected);
                AssetDatabase.DeleteAsset(path);
                _selected = null;
                _serialized = null;
                Reload();
            }
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    /// <summary>目标列表：可增删、逐项编辑，顺序即执行顺序。</summary>
    private void DrawObjectives()
    {
        EditorGUILayout.LabelField("目标（按顺序完成）", EditorStyles.boldLabel);

        var objectives = _serialized.FindProperty("objectives");

        for (int i = 0; i < objectives.arraySize; i++)
        {
            var element = objectives.GetArrayElementAtIndex(i);

            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"目标 {i + 1}", EditorStyles.boldLabel, GUILayout.Width(70f));

            if (GUILayout.Button("↑", GUILayout.Width(24f)) && i > 0)
            {
                objectives.MoveArrayElement(i, i - 1);
                Apply();
                break;
            }

            if (GUILayout.Button("↓", GUILayout.Width(24f)) && i < objectives.arraySize - 1)
            {
                objectives.MoveArrayElement(i, i + 1);
                Apply();
                break;
            }

            if (GUILayout.Button("删除", GUILayout.Width(48f)))
            {
                objectives.DeleteArrayElementAtIndex(i);
                Apply();
                break;
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(element.FindPropertyRelative("type"), new GUIContent("类型"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("targetId"), new GUIContent("目标 ID（可空）"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("required"), new GUIContent("要求数量"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("note"), new GUIContent("提示文字"));
            EditorGUILayout.PropertyField(element.FindPropertyRelative("trackTargetName"), new GUIContent("追踪目标名（留空不显示箭头）"));

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("＋ 添加目标", GUILayout.Height(26f)))
        {
            objectives.InsertArrayElementAtIndex(objectives.arraySize);

            var element = objectives.GetArrayElementAtIndex(objectives.arraySize - 1);
            element.FindPropertyRelative("type").enumValueIndex = 0;
            element.FindPropertyRelative("targetId").stringValue = string.Empty;
            element.FindPropertyRelative("required").intValue = 1;
            element.FindPropertyRelative("note").stringValue = string.Empty;

            Apply();
        }
    }

    /// <summary>前置任务：下拉选择后立即写回，避免下次 OnGUI 被 Update 覆盖。</summary>
    private void DrawPrerequisite()
    {
        var property = _serialized.FindProperty("prerequisiteQuestId");
        var ids = new List<string> { "（无）" };

        foreach (var quest in _quests)
        {
            if (quest == null || quest == _selected) continue;
            ids.Add(quest.QuestId);
        }

        int current = 0;
        int index = ids.IndexOf(property.stringValue);
        if (index >= 0) current = index;

        int picked = EditorGUILayout.Popup("前置任务", current, ids.ToArray());

        if (picked == current) return;

        property.stringValue = picked <= 0 ? string.Empty : ids[picked];
        Apply();
    }

    private void Apply()
    {
        if (_serialized == null) return;

        _serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(_selected);
    }

    private void CreateNew()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        int index = _quests.Count + 1;
        string id;

        do
        {
            id = $"quest_{index:00}";
            index++;
        }
        while (AssetDatabase.LoadAssetAtPath<QuestData>($"{Folder}/Quest_{id}.asset") != null);

        var quest = ScriptableObject.CreateInstance<QuestData>();
        AssetDatabase.CreateAsset(quest, $"{Folder}/Quest_{id}.asset");

        var so = new SerializedObject(quest);
        so.FindProperty("questId").stringValue = id;
        so.FindProperty("title").stringValue = "新任务";
        so.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.SaveAssets();
        Reload();
        Select(quest);
    }
}
