using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 任务调试窗口：不用从头做前四个任务，直接跳到任意任务。
///
/// 仅在 Play 模式下可用（要连场景里的 QuestManager）。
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
        window.minSize = new Vector2(520f, 420f);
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
        var manager = FindObjectOfType<QuestManager>(true);

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("进入 Play 模式后才能操作任务（需要场景里的 QuestManager）。", MessageType.Info);
        }

        if (manager == null)
        {
            EditorGUILayout.HelpBox("场景里没有 QuestManager。", MessageType.Warning);
        }

        if (GUILayout.Button("刷新任务列表", GUILayout.Height(24f))) Reload();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        foreach (var quest in _quests)
        {
            if (quest == null) continue;

            EditorGUILayout.BeginVertical("box");

            var progress = manager != null ? manager.GetProgress(quest.QuestId) : null;

            string state = "未接";

            if (progress != null)
            {
                if (progress.completed) state = "已完成";
                else if (progress.readyToTurnIn) state = "待交付";
                else if (progress.accepted) state = $"进行中 目标{progress.currentObjective + 1}/{quest.Objectives.Count}";
            }

            EditorGUILayout.LabelField($"{quest.QuestId}  {quest.Title}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"状态：{state}", EditorStyles.miniLabel);

            EditorGUILayout.BeginHorizontal();

            GUI.enabled = manager != null;

            if (manager != null) manager.RegisterQuest(quest);

            if (GUILayout.Button("接取"))
            {
                manager.Accept(quest.QuestId);
            }

            if (GUILayout.Button("当前目标 +1"))
            {
                var p = manager.GetProgress(quest.QuestId);

                if (p == null) manager.Accept(quest.QuestId);

                p = manager.GetProgress(quest.QuestId);

                if (p != null) manager.AddProgress(quest.QuestId, p.currentObjective, 1);
            }

            if (GUILayout.Button("一键跳过本任务"))
            {
                if (manager.GetProgress(quest.QuestId) == null) manager.Accept(quest.QuestId);

                var p = manager.GetProgress(quest.QuestId);

                if (p != null)
                {
                    for (int i = 0; i < quest.Objectives.Count; i++)
                    {
                        manager.AddProgress(quest.QuestId, i, quest.Objectives[i].required);
                    }

                    manager.TurnIn(quest.QuestId);
                }
            }

            if (GUILayout.Button("重置"))
            {
                manager.DebugReset(quest.QuestId);
            }

            GUI.enabled = true;

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();
    }
}
