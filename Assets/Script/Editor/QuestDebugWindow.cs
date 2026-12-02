using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 任务调试窗口：不用从头做前面的任务，直接操作任意任务。
/// 仅在 Play 模式下可用（任务状态在运行时服务里）。
///
/// 菜单：Tools/任务/任务调试
/// </summary>
public sealed class QuestDebugWindow : EditorWindow
{
    const string Folder = "Assets/Data/Quests";

    private List<QuestData> _quests = new List<QuestData>();
    private Vector2 _scroll;

    [MenuItem("Tools/任务/任务调试", false, 132)]
    public static void Open()
    {
        var window = GetWindow<QuestDebugWindow>("任务调试");
        window.minSize = new Vector2(540f, 460f);
        window.Reload();
    }

    private void OnEnable() => Reload();

    private void OnFocus() => Reload();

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
    }

    private void OnGUI()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("进入 Play 模式后可用（任务状态在运行时）。", MessageType.Info);
        }

        if (GUILayout.Button("刷新任务列表", GUILayout.Height(24f))) Reload();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        foreach (var quest in _quests)
        {
            if (quest == null) continue;

            EditorGUILayout.BeginVertical("box");

            var progress = EditorApplication.isPlaying ? QuestSystem.GetProgress(quest.QuestId) : null;

            string state = "未接";

            if (progress != null)
            {
                if (progress.completed) state = "已完成";
                else if (progress.readyToTurnIn) state = "待交付";
                else if (progress.accepted) state = $"进行中 目标{progress.currentObjective + 1}/{quest.Objectives.Count}";
            }

            EditorGUILayout.LabelField($"{quest.QuestId}  {quest.Title}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"发布：{quest.GiverNpcId}  交付：{quest.TurnInNpcId}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"状态：{state}", EditorStyles.miniLabel);

            GUI.enabled = EditorApplication.isPlaying;

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("接取")) QuestSystem.Accept(quest.QuestId);

            if (GUILayout.Button("当前目标 +1"))
            {
                if (QuestSystem.GetProgress(quest.QuestId) == null) QuestSystem.Accept(quest.QuestId);

                var p = QuestSystem.GetProgress(quest.QuestId);
                if (p != null) QuestSystem.AddProgress(quest.QuestId, p.currentObjective, 1);
            }

            if (GUILayout.Button("跳过并交付"))
            {
                if (QuestSystem.GetProgress(quest.QuestId) == null) QuestSystem.Accept(quest.QuestId);

                for (int i = 0; i < quest.Objectives.Count; i++)
                {
                    QuestSystem.AddProgress(quest.QuestId, i, quest.Objectives[i].required);
                }

                QuestSystem.TurnIn(quest.QuestId);
            }

            if (GUILayout.Button("重置")) QuestSystem.ResetQuest(quest.QuestId);

            EditorGUILayout.EndHorizontal();
            GUI.enabled = true;

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();
    }
}
