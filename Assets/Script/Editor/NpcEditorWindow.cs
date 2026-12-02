using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// NPC 编辑器：填好数据点一下，直接在场景里生成带模型、Idle 动画、触发器、
/// 任务与对话配置的 NPC；对话台词也可以在这里直接写，保存时生成/更新对话资产。
///
/// 菜单：Tools/任务/NPC 编辑器
/// </summary>
public sealed class NpcEditorWindow : EditorWindow
{
    const string DefaultControllerPath = "Assets/Animations/NpcIdle.controller";
    const string IdleClipPath = "Assets/Test_Animations/Idle.anim";
    const string QuestFolder = "Assets/Data/Quests";
    const string DialogueFolder = "Assets/Data/Dialogues";

    [SerializeField] private string npcObjectName = "NPC_Quest";
    [SerializeField] private string displayName = "任务 NPC";
    [SerializeField] private GameObject modelPrefab;
    [SerializeField] private Vector3 spawnPosition = new Vector3(6f, 0f, 6f);
    [SerializeField] private float spawnYaw = 180f;
    [SerializeField] private float triggerRadius = 2.2f;
    [SerializeField] private RuntimeAnimatorController controller;

    [SerializeField] private List<QuestDialogueEntry> questEntries = new List<QuestDialogueEntry>();
    [SerializeField] private DialogueData idleDialogue;

    private Vector2 _scroll;

    [System.Serializable]
    private sealed class QuestDialogueEntry
    {
        public string questId = "quest_01";

        [Tooltip("交付后自动接取的下一条任务 id（留空则只交付）")]
        public string nextQuestId;

        [Tooltip("接取对话的台词")]
        public List<string> acceptLines = new List<string>();

        [Tooltip("交付对话的台词")]
        public List<string> turnInLines = new List<string>();
    }

    [MenuItem("Tools/任务/NPC 编辑器", false, 131)]
    public static void Open()
    {
        var window = GetWindow<NpcEditorWindow>("NPC 编辑器");
        window.minSize = new Vector2(600f, 620f);
    }

    private void OnEnable()
    {
        if (modelPrefab == null)
        {
            modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/QianXiao/QianXiao.prefab");
        }

        if (controller == null)
        {
            controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DefaultControllerPath);
        }

        if (questEntries.Count == 0) LoadDefaultQuests();
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        EditorGUILayout.LabelField("NPC 基础", EditorStyles.boldLabel);
        npcObjectName = EditorGUILayout.TextField("场景物体名", npcObjectName);
        displayName = EditorGUILayout.TextField("提示显示名", displayName);

        modelPrefab = (GameObject)EditorGUILayout.ObjectField("模型 Prefab", modelPrefab, typeof(GameObject), false);
        controller = (RuntimeAnimatorController)EditorGUILayout.ObjectField(
            "动画控制器（Idle）", controller, typeof(RuntimeAnimatorController), false);

        EditorGUILayout.Space(6f);
        spawnPosition = EditorGUILayout.Vector3Field("生成位置", spawnPosition);
        spawnYaw = EditorGUILayout.FloatField("朝向 Y", spawnYaw);
        triggerRadius = EditorGUILayout.Slider("交互半径", triggerRadius, 1f, 8f);

        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("任务与对话", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("从任务资产自动填充")) LoadDefaultQuests();
        if (GUILayout.Button("保存全部对话到资产")) SaveAllDialogues();

        EditorGUILayout.EndHorizontal();

        for (int i = 0; i < questEntries.Count; i++)
        {
            DrawEntry(questEntries[i], i);
        }

        if (GUILayout.Button("＋ 添加一条任务"))
        {
            questEntries.Add(new QuestDialogueEntry());
        }

        idleDialogue = (DialogueData)EditorGUILayout.ObjectField(
            "闲聊对话（无可接/可交任务时）", idleDialogue, typeof(DialogueData), false);

        EditorGUILayout.Space(12f);

        if (GUILayout.Button("保存对话并生成 NPC", GUILayout.Height(38f)))
        {
            SaveAllDialogues();
            Generate();
        }

        if (GUILayout.Button("从选中物体读取配置", GUILayout.Height(24f))) ReadFromSelection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawEntry(QuestDialogueEntry entry, int index)
    {
        EditorGUILayout.BeginVertical("box");

        entry.questId = EditorGUILayout.TextField("任务 ID", entry.questId);
        entry.nextQuestId = EditorGUILayout.TextField("交付后接取", entry.nextQuestId);

        DrawLines("接取台词", entry.acceptLines);
        DrawLines("交付台词", entry.turnInLines);

        if (GUILayout.Button("移除这条任务", GUILayout.Height(20f)))
        {
            questEntries.RemoveAt(index);
        }

        EditorGUILayout.EndVertical();
    }

    private static void DrawLines(string label, List<string> lines)
    {
        EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);

        for (int i = 0; i < lines.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();

            lines[i] = EditorGUILayout.TextField(lines[i]);

            if (GUILayout.Button("×", GUILayout.Width(24f)))
            {
                lines.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                break;
            }

            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("＋ 加一句", GUILayout.Height(20f))) lines.Add(string.Empty);
    }

    // ---------------------------------------------------------------- 数据

    private void LoadDefaultQuests()
    {
        questEntries.Clear();

        if (!AssetDatabase.IsValidFolder(QuestFolder)) return;

        var ids = new List<string>();

        foreach (var guid in AssetDatabase.FindAssets("t:QuestData", new[] { QuestFolder }))
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(guid));
            if (quest != null) ids.Add(quest.QuestId);
        }

        ids.Sort(System.StringComparer.Ordinal);

        foreach (var id in ids)
        {
            var entry = new QuestDialogueEntry { questId = id };

            var accept = LoadDialogue(DialoguePath(id, true));
            var turnIn = LoadDialogue(DialoguePath(id, false));

            if (accept != null) entry.acceptLines.AddRange(ReadLines(accept));
            if (turnIn != null) entry.turnInLines.AddRange(ReadLines(turnIn));

            // 交付对话里 accept 的第一条视为"下一条任务"
            if (turnIn != null && turnIn.AcceptQuests.Count > 0) entry.nextQuestId = turnIn.AcceptQuests[0];

            questEntries.Add(entry);
        }

        if (idleDialogue == null) idleDialogue = LoadDialogue($"{DialogueFolder}/Dialogue_dlg_idle.asset");
    }

    private static List<string> ReadLines(DialogueData dialogue)
    {
        var list = new List<string>();

        foreach (var line in dialogue.Lines) list.Add(line.text);

        return list;
    }

    /// <summary>把界面上的台词写进对话资产（不存在就新建）。</summary>
    private void SaveAllDialogues()
    {
        EnsureFolder(DialogueFolder);

        foreach (var entry in questEntries)
        {
            if (string.IsNullOrEmpty(entry.questId)) continue;

            WriteDialogue(DialoguePath(entry.questId, true), entry.questId + "_accept", entry.acceptLines,
                null, new[] { entry.questId });

            WriteDialogue(DialoguePath(entry.questId, false), entry.questId + "_turnin", entry.turnInLines,
                new[] { entry.questId },
                string.IsNullOrEmpty(entry.nextQuestId) ? null : new[] { entry.nextQuestId });
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("NPC 编辑器", $"已保存 {questEntries.Count} 条任务的对话。", "好");
    }

    private void WriteDialogue(string path, string dialogueId, List<string> lines,
        string[] turnInQuests, string[] acceptQuests)
    {
        if (lines == null || lines.Count == 0) return;

        var asset = LoadDialogue(path);
        var created = asset == null;

        if (created) asset = ScriptableObject.CreateInstance<DialogueData>();

        var so = new SerializedObject(asset);
        so.FindProperty("dialogueId").stringValue = dialogueId;
        so.FindProperty("speakerName").stringValue = displayName;

        var lineList = so.FindProperty("lines");
        lineList.arraySize = lines.Count;

        for (int i = 0; i < lines.Count; i++)
        {
            lineList.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = lines[i];
        }

        FillList(so.FindProperty("turnInQuests"), turnInQuests);
        FillList(so.FindProperty("acceptQuests"), acceptQuests);
        so.ApplyModifiedPropertiesWithoutUndo();

        if (created) AssetDatabase.CreateAsset(asset, path);

        EditorUtility.SetDirty(asset);
    }

    private static void FillList(SerializedProperty list, string[] values)
    {
        list.arraySize = values != null ? values.Length : 0;

        for (int i = 0; i < list.arraySize; i++)
        {
            list.GetArrayElementAtIndex(i).stringValue = values[i];
        }
    }

    private string DialoguePath(string questId, bool accept)
    {
        return $"{DialogueFolder}/Dialogue_{questId}_{(accept ? "accept" : "turnin")}.asset";
    }

    private static DialogueData LoadDialogue(string path)
    {
        return AssetDatabase.LoadAssetAtPath<DialogueData>(path);
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }

    // ---------------------------------------------------------------- 生成

    private void Generate()
    {
        if (modelPrefab == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "请先指定模型 Prefab", "好");
            return;
        }

        var existing = GameObject.Find(npcObjectName);

        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("NPC 已存在", $"场景里已有 {npcObjectName}，覆盖它？", "覆盖", "取消")) return;

            Object.DestroyImmediate(existing);
        }

        var npc = new GameObject(npcObjectName);
        Undo.RegisterCreatedObjectUndo(npc, "生成 NPC");
        npc.transform.position = spawnPosition;
        npc.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, npc.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        var animator = instance.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = instance.AddComponent<Animator>();

        var runtimeController = controller != null ? controller : EnsureIdleController();
        if (runtimeController != null) animator.runtimeAnimatorController = runtimeController;

        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        var trigger = npc.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.radius = triggerRadius;
        trigger.height = Mathf.Max(3f, triggerRadius * 1.6f);
        trigger.center = new Vector3(0f, 1.2f, 0f);

        var giver = npc.AddComponent<QuestGiver>();
        var manager = Object.FindObjectOfType<QuestManager>(true);

        var so = new SerializedObject(giver);
        so.FindProperty("displayName").stringValue = displayName;
        so.FindProperty("manager").objectReferenceValue = manager;
        so.FindProperty("idleDialogue").objectReferenceValue = idleDialogue;

        var questIds = so.FindProperty("questIds");
        var dialogues = so.FindProperty("dialogues");

        questIds.arraySize = questEntries.Count;
        dialogues.arraySize = questEntries.Count;

        for (int i = 0; i < questEntries.Count; i++)
        {
            var entry = questEntries[i];

            questIds.GetArrayElementAtIndex(i).stringValue = entry.questId;

            var dialogueEntry = dialogues.GetArrayElementAtIndex(i);
            dialogueEntry.FindPropertyRelative("questId").stringValue = entry.questId;
            dialogueEntry.FindPropertyRelative("acceptDialogue").objectReferenceValue =
                LoadDialogue(DialoguePath(entry.questId, true));
            dialogueEntry.FindPropertyRelative("turnInDialogue").objectReferenceValue =
                LoadDialogue(DialoguePath(entry.questId, false));
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = npc;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log($"[NPC] 已生成 {npcObjectName}：{questEntries.Count} 条任务，对话已写入 {DialogueFolder}。");
    }

    private RuntimeAnimatorController EnsureIdleController()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(DefaultControllerPath);
        if (existing != null) return existing;

        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (idleClip == null) return null;

        var controllerAsset = AnimatorController.CreateAnimatorControllerAtPath(DefaultControllerPath);
        var machine = controllerAsset.layers[0].stateMachine;

        var idle = machine.AddState("Idle");
        idle.motion = idleClip;
        machine.defaultState = idle;

        var loop = idle.AddTransition(idle);
        loop.hasExitTime = true;
        loop.exitTime = 1f;
        loop.duration = 0f;

        AssetDatabase.SaveAssets();

        return controllerAsset;
    }

    /// <summary>把场景里已有 NPC 的配置读回编辑器（含对话台词）。</summary>
    private void ReadFromSelection()
    {
        var selected = Selection.activeGameObject;

        if (selected == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "先在场景里选中一个 NPC", "好");
            return;
        }

        var giver = selected.GetComponent<QuestGiver>();

        if (giver == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "选中的物体上没有 QuestGiver", "好");
            return;
        }

        npcObjectName = selected.name;
        displayName = giver.DisplayName;
        spawnPosition = selected.transform.position;
        spawnYaw = selected.transform.eulerAngles.y;

        var trigger = selected.GetComponent<CapsuleCollider>();
        if (trigger != null) triggerRadius = trigger.radius;

        var so = new SerializedObject(giver);
        idleDialogue = so.FindProperty("idleDialogue").objectReferenceValue as DialogueData;

        questEntries.Clear();

        var questIds = so.FindProperty("questIds");
        var dialogues = so.FindProperty("dialogues");

        for (int i = 0; i < questIds.arraySize; i++)
        {
            var entry = new QuestDialogueEntry { questId = questIds.GetArrayElementAtIndex(i).stringValue };

            for (int j = 0; j < dialogues.arraySize; j++)
            {
                var item = dialogues.GetArrayElementAtIndex(j);
                if (item.FindPropertyRelative("questId").stringValue != entry.questId) continue;

                var accept = item.FindPropertyRelative("acceptDialogue").objectReferenceValue as DialogueData;
                var turnIn = item.FindPropertyRelative("turnInDialogue").objectReferenceValue as DialogueData;

                if (accept != null) entry.acceptLines.AddRange(ReadLines(accept));
                if (turnIn != null) entry.turnInLines.AddRange(ReadLines(turnIn));
                if (turnIn != null && turnIn.AcceptQuests.Count > 0) entry.nextQuestId = turnIn.AcceptQuests[0];

                break;
            }

            questEntries.Add(entry);
        }

        Repaint();
        Debug.Log($"[NPC] 已从 {selected.name} 读取配置。");
    }
}
