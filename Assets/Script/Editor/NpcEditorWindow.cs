using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// NPC 编辑器：只编辑 NPC 本身（id、名字、模型、位置、交互半径、闲聊台词）。
/// 任务与对话不在这里配置——那是任务编辑器的事，NPC 不认识任务。
///
/// 菜单：Tools/任务/NPC 编辑器
/// </summary>
public sealed class NpcEditorWindow : EditorWindow
{
    const string DefaultControllerPath = "Assets/Animations/NpcIdle.controller";
    const string IdleClipPath = "Assets/Test_Animations/Idle.anim";

    [SerializeField] private string npcId = "npc_chief";
    [SerializeField] private string speakerName = "村长";
    [SerializeField] private GameObject modelPrefab;
    [SerializeField] private RuntimeAnimatorController controller;
    [SerializeField] private Vector3 spawnPosition = new Vector3(6f, 0f, 6f);
    [SerializeField] private float spawnYaw = 180f;
    [SerializeField] private float triggerRadius = 2.2f;
    [SerializeField] private List<string> idleLines = new List<string>();

    private Vector2 _scroll;

    [MenuItem("Tools/任务/NPC 编辑器", false, 131)]
    public static void Open()
    {
        var window = GetWindow<NpcEditorWindow>("NPC 编辑器");
        window.minSize = new Vector2(560f, 560f);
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
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        EditorGUILayout.LabelField("NPC", EditorStyles.boldLabel);
        npcId = EditorGUILayout.TextField("NPC ID", npcId);
        speakerName = EditorGUILayout.TextField("显示名字", speakerName);

        modelPrefab = (GameObject)EditorGUILayout.ObjectField("模型 Prefab", modelPrefab, typeof(GameObject), false);
        controller = (RuntimeAnimatorController)EditorGUILayout.ObjectField(
            "动画控制器（Idle）", controller, typeof(RuntimeAnimatorController), false);

        EditorGUILayout.Space(6f);
        spawnPosition = EditorGUILayout.Vector3Field("生成位置", spawnPosition);
        spawnYaw = EditorGUILayout.FloatField("朝向 Y", spawnYaw);
        triggerRadius = EditorGUILayout.Slider("交互半径", triggerRadius, 1f, 8f);

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("闲聊台词（没任务时说的话）", EditorStyles.boldLabel);

        for (int i = 0; i < idleLines.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            idleLines[i] = EditorGUILayout.TextField(idleLines[i]);

            if (GUILayout.Button("×", GUILayout.Width(24f)))
            {
                idleLines.RemoveAt(i);
                EditorGUILayout.EndHorizontal();
                break;
            }

            EditorGUILayout.EndHorizontal();
        }

        if (GUILayout.Button("＋ 加一句", GUILayout.Height(20f))) idleLines.Add(string.Empty);

        EditorGUILayout.Space(12f);

        if (GUILayout.Button("在场景中生成 NPC", GUILayout.Height(38f))) Generate();
        if (GUILayout.Button("从选中物体读取", GUILayout.Height(24f))) ReadFromSelection();

        EditorGUILayout.HelpBox("任务里填这个 NPC 的 ID 即可关联；NPC 这边不需要任何任务引用。", MessageType.Info);

        EditorGUILayout.EndScrollView();
    }

    private void Generate()
    {
        if (modelPrefab == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "请先指定模型 Prefab", "好");
            return;
        }

        var objectName = $"NPC_{npcId}";
        var existing = GameObject.Find(objectName);

        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("NPC 已存在", $"场景里已有 {objectName}，覆盖它？", "覆盖", "取消")) return;

            Object.DestroyImmediate(existing);
        }

        var npc = new GameObject(objectName);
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

        var interactable = npc.AddComponent<NpcInteractable>();

        var so = new SerializedObject(interactable);
        so.FindProperty("npcId").stringValue = npcId;
        so.FindProperty("speakerName").stringValue = speakerName;
        so.FindProperty("displayName").stringValue = speakerName;

        var lines = so.FindProperty("idleLines");
        lines.arraySize = idleLines.Count;

        for (int i = 0; i < idleLines.Count; i++)
        {
            lines.GetArrayElementAtIndex(i).stringValue = idleLines[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = npc;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log($"[NPC] 已生成 {objectName}（id={npcId}）。任务里把 giverNpcId 填成 {npcId} 即可。");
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

    private void ReadFromSelection()
    {
        var selected = Selection.activeGameObject;

        if (selected == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "先在场景里选中一个 NPC", "好");
            return;
        }

        var npc = selected.GetComponent<NpcInteractable>();

        if (npc == null)
        {
            EditorUtility.DisplayDialog("NPC 编辑器", "选中的物体上没有 NpcInteractable", "好");
            return;
        }

        npcId = npc.NpcId;
        speakerName = npc.SpeakerName;
        spawnPosition = selected.transform.position;
        spawnYaw = selected.transform.eulerAngles.y;

        var trigger = selected.GetComponent<CapsuleCollider>();
        if (trigger != null) triggerRadius = trigger.radius;

        var so = new SerializedObject(npc);
        var lines = so.FindProperty("idleLines");

        idleLines.Clear();

        for (int i = 0; i < lines.arraySize; i++)
        {
            idleLines.Add(lines.GetArrayElementAtIndex(i).stringValue);
        }

        Repaint();
    }
}
