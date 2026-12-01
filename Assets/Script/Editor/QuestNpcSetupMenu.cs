using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 放一个任务 NPC：模型 + Idle 动画控制器 + 触发器 + QuestGiver（绑定 4 条示例任务）。
///
/// 菜单：Tools/任务/放置任务 NPC
/// 模型默认用 QianXiao；想换模型改 NpcModelPath 即可。
/// </summary>
public static class QuestNpcSetupMenu
{
    const string NpcModelPath = "Assets/Models/QianXiao/QianXiao.prefab";
    const string ControllerPath = "Assets/Animations/NpcIdle.controller";
    const string IdleClipPath = "Assets/Test_Animations/Idle.anim";
    const string NpcName = "NPC_Quest";

    [MenuItem("Tools/任务/放置任务 NPC", false, 121)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("任务 NPC", "请先退出 Play 模式", "好");
            return;
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(NpcModelPath);
        if (model == null)
        {
            Debug.LogError($"[NPC] 找不到模型：{NpcModelPath}");
            return;
        }

        var controller = EnsureIdleController();

        var existing = GameObject.Find(NpcName);
        if (existing != null) Object.DestroyImmediate(existing);

        var npc = new GameObject(NpcName);
        Undo.RegisterCreatedObjectUndo(npc, "创建任务 NPC");
        npc.transform.position = new Vector3(6f, 0f, 6f);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, npc.transform);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        // 动画：缺控制器的话这里补上
        var animator = instance.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = instance.AddComponent<Animator>();

        if (controller != null) animator.runtimeAnimatorController = controller;

        // NPC 不参与物理推挤
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        // 交互触发器
        var trigger = npc.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.radius = 2.2f;
        trigger.height = 3.5f;
        trigger.center = new Vector3(0f, 1.2f, 0f);

        var giver = npc.AddComponent<QuestGiver>();

        var manager = Object.FindObjectOfType<QuestManager>(true);
        var so = new SerializedObject(giver);
        so.FindProperty("manager").objectReferenceValue = manager;

        var ids = so.FindProperty("questIds");
        ids.arraySize = 4;

        for (int i = 0; i < 4; i++)
        {
            ids.GetArrayElementAtIndex(i).stringValue = $"quest_0{i + 1}";
        }

        so.FindProperty("displayName").stringValue = "任务 NPC";
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = npc;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        Debug.Log($"[NPC] 已放置 {NpcName}（位置 6,0,6），绑定 quest_01~04，动画控制器 {ControllerPath}。");
    }

    static RuntimeAnimatorController EnsureIdleController()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null) return existing;

        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (idleClip == null)
        {
            Debug.LogWarning($"[NPC] 找不到待机片段 {IdleClipPath}");
            return null;
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;

        var idle = machine.AddState("Idle");
        idle.motion = idleClip;
        machine.defaultState = idle;

        // 片段没勾 Loop 时靠自循环兜底
        var loop = idle.AddTransition(idle);
        loop.hasExitTime = true;
        loop.exitTime = 1f;
        loop.duration = 0f;

        AssetDatabase.SaveAssets();

        return controller;
    }
}
