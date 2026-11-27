using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 使用 Test_Animations 里手动调整过的片段；受击/死亡仍用 Katana Damage 包。

/// <summary>
/// 一次性：生成敌人控制器与敌人预制体。
/// 动画取自 Assets/Test_Animations（手动调整过的片段），受击/死亡用 Katana Damage 包。
/// 删除 Assets/Perfab/.enemy_boot 可重跑。
/// </summary>
[InitializeOnLoad]
public static class EnemyBootstrap
{
    const string ModelPath = "Assets/Models/ChangLi/ChangLi.prefab";
    const string ControllerPath = "Assets/Animations/Enemy/EnemyController.controller";
    const string PrefabPath = "Assets/Perfab/Enemy.prefab";
    const string Marker = "Assets/Perfab/.enemy_boot";

    const string TestAnim = "Assets/Test_Animations/";
    const string DamageDir = "Assets/Animations/Katana/Damage/";

    static EnemyBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var controller = BuildController();
        if (controller == null) return;

        BuildPrefab(controller);
        EnsurePlayerHealth();

        AssetDatabase.SaveAssets();
        Debug.Log("[ENEMY] 控制器与预制体生成完成");

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static AnimatorController BuildController()
    {
        var idle = LoadAnim(TestAnim + "Idle.anim");
        var walk = LoadAnim(TestAnim + "Walk_Front.anim");
        var side = LoadAnim(TestAnim + "Way_F.anim");
        var run = LoadAnim(TestAnim + "Run_A.anim");

        var attack1 = LoadAnim(TestAnim + "Attack1.anim");
        var attack2 = LoadAnim(TestAnim + "Attack2.anim");
        var attack3 = LoadAnim(TestAnim + "Attack3.anim");

        var damage = LoadAnim(TestAnim + "Damage.anim") ?? LoadClip(DamageDir + "M_katana_Blade@Damage_Front_Small_ver_A.FBX");
        var death = LoadAnim(TestAnim + "Die.anim") ?? LoadClip(DamageDir + "M_katana_Blade@Damage_Die.FBX");

        if (idle == null || attack1 == null)
        {
            Debug.LogWarning("[ENEMY] Test_Animations 里缺少 Idle/Attack1");
            return null;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Animations/Enemy"))
        {
            AssetDatabase.CreateFolder("Assets/Animations", "Enemy");
        }

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);

        var machine = controller.layers[0].stateMachine;

        var locomotion = machine.AddState("Locomotion");
        var tree = new BlendTree
        {
            name = "EnemyLocomotion",
            blendType = BlendTreeType.SimpleDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveZ",
            useAutomaticThresholds = false,
        };
        AssetDatabase.AddObjectToAsset(tree, controller);

        // 占位：Way_F 当左右，Walk_Front 当前后（游戏里跑起来后再换成专门的四方向片段）
        tree.AddChild(idle, new Vector2(0f, 0f));
        if (walk != null)
        {
            tree.AddChild(walk, new Vector2(0f, 1f));    // 前
            tree.AddChild(walk, new Vector2(0f, -1f));   // 后
        }
        if (side != null)
        {
            tree.AddChild(side, new Vector2(1f, 0f));    // 右
            tree.AddChild(side, new Vector2(-1f, 0f));   // 左
        }
        if (run != null) tree.AddChild(run, new Vector2(0f, 2f)); // 跑步（速度大时用）

        locomotion.motion = tree;

        AddState(machine, "Attack1", attack1);
        AddState(machine, "Attack2", attack2);
        AddState(machine, "Attack3", attack3);
        AddState(machine, "Damage", damage);
        AddState(machine, "Death", death != null ? death : damage);

        machine.defaultState = locomotion;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void AddState(AnimatorStateMachine machine, string name, AnimationClip clip)
    {
        if (clip == null) return;
        var state = machine.AddState(name);
        state.motion = clip;
    }

    static AnimationClip LoadAnim(string path)
    {
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    static AnimationClip LoadClip(string path)
    {
        if (!File.Exists(path)) return null;

        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    static void BuildPrefab(AnimatorController controller)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogWarning("[ENEMY] 找不到模型: " + ModelPath);
            return;
        }

        var root = new GameObject("Enemy");
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);

            // 解包成普通层级：否则对嵌套实例设置的 Animator 控制器不会写进 prefab
            PrefabUtility.UnpackPrefabInstance(
                instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            instance.transform.SetParent(root.transform, false);

            var renderers = instance.GetComponentsInChildren<Renderer>();
            float height = 0f;
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                height = bounds.size.y;
            }

            if (height > 0.01f)
            {
                instance.transform.localScale *= 1.75f / height;
            }

            // 模型自带 Animator（带 Avatar），控制器要设在它身上；
            // 根节点再挂一个会导致内外两个 Animator 抢骨骼，动画不会播。
            var animator = instance.GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                animator = root.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/ChangLi/ChangLi.fbx")
                    .OfType<Avatar>()
                    .FirstOrDefault();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            // 嵌套 prefab 上的修改必须显式记录，否则不会写进保存的 prefab
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);

            if (animator.avatar == null)
            {
                Debug.LogWarning("[ENEMY] Animator 没有 Avatar，动画不会播放");
            }

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 55f;

            root.AddComponent<EnemyHealth>();
            root.AddComponent<EnemyAttack>();

            var controllerComponent = root.AddComponent<EnemyController>();
            var controllerSo = new SerializedObject(controllerComponent);
            controllerSo.FindProperty("debugLogs").boolValue = true;
            controllerSo.FindProperty("animatorController").objectReferenceValue = controller;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            // 索敌触发器
            var zone = new GameObject("DetectionZone");
            zone.transform.SetParent(root.transform, false);
            zone.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var sphere = zone.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 10f;
            zone.AddComponent<EnemyDetectionZone>();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>给 Player 补上 PlayerHealth，敌人才能打到玩家。</summary>
    static void EnsurePlayerHealth()
    {
        const string playerPath = "Assets/Perfab/Player.prefab";
        if (!File.Exists(playerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(playerPath);
        try
        {
            if (contents.GetComponent<PlayerHealth>() == null)
            {
                contents.AddComponent<PlayerHealth>();
                PrefabUtility.SaveAsPrefabAsset(contents, playerPath);
                Debug.Log("[ENEMY] 已给 Player 添加 PlayerHealth");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
