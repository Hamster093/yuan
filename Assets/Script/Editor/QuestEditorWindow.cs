using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 任务编辑器：左侧任务列表，右侧直接改字段，不用逐个打开资产。
///
/// 菜单：Tools/任务/任务编辑器
/// 资产统一放在 Assets/Data/Quests。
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
        window.minSize = new Vector2(720f, 520f);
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
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (quest != null) _quests.Add(quest);
        }

        _quests.Sort((a, b) => string.Compare(a.QuestId, b.QuestId, System.StringComparison.Ordinal));

        if (_selected == null || !_quests.Contains(_selected))
        {
            Select(_quests.Count > 0 ? _quests[0] : null);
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
    }

    private void DrawList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(220f));

        if (GUILayout.Button("＋ 新建任务", GUILayout.Height(28f))) CreateNew();

        EditorGUILayout.Space(6f);
        _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

        foreach (var quest in _quests)
        {
            if (quest == null) continue;

            bool isSelected = quest == _selected;
            var style = isSelected ? EditorStyles.toolbarButton : EditorStyles.miniButton;

            var label = $"{quest.QuestId}\n{quest.Title}";

            if (GUILayout.Button(label, style, GUILayout.Height(44f)))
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
        EditorGUILayout.LabelField("目标", EditorStyles.boldLabel);

        var objectives = _serialized.FindProperty("objectives");
        EditorGUILayout.PropertyField(objectives, new GUIContent("目标列表"), true);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("奖励与前置", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_serialized.FindProperty("rewardGold"), new GUIContent("奖励金币（摩拉）"));
        DrawPrerequisite();
        EditorGUILayout.PropertyField(_serialized.FindProperty("autoAccept"), new GUIContent("自动接取（调试）"));

        EditorGUILayout.Space(10f);

        if (GUILayout.Button("保存", GUILayout.Height(30f)))
        {
            _serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(_selected);
            AssetDatabase.SaveAssets();
        }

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
                Reload();
            }
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    /// <summary>前置任务用下拉选，避免手打 id 打错。</summary>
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
        var value = property.stringValue;

        if (!string.IsNullOrEmpty(value))
        {
            int index = ids.IndexOf(value);
            current = index >= 0 ? index : 0;
        }

        int picked = EditorGUILayout.Popup("前置任务", current, ids.ToArray());

        property.stringValue = picked <= 0 ? string.Empty : ids[picked];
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
