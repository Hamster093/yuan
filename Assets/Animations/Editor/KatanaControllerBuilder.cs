using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 生成 KatanaController：Locomotion 一维混合树 + Jump 三段 + Dodge + 5 段连招。
/// 只在菜单里手动触发，不会自动运行——自动重建会换掉控制器资产的 GUID，
/// 导致 Animator 上的引用失效，而且会覆盖手工调过的过渡。
/// </summary>
public static class KatanaControllerBuilder
{
    const string Root = "Assets/Animations/Katana";
    const string ControllerPath = Root + "/KatanaController.controller";

    [MenuItem("Tools/3C/重建角色控制器")]
    public static void RebuildFromMenu()
    {
        bool confirmed = EditorUtility.DisplayDialog(
            "重建角色控制器",
            "会删除并重新生成 KatanaController.controller。\n\n" +
            "手工调过的过渡、状态和参数都会丢失，Animator 上的引用也会断。\n\n确定继续？",
            "重建", "取消");

        if (!confirmed) return;

        try
        {
            Build();
        }
        catch (Exception e)
        {
            Debug.LogError("[KATANA-CTRL] " + e);
        }

        AssetDatabase.SaveAssets();
    }

    static void Build()
    {
        var idle = LoadClip("Locomotion/M_katana_Blade@Idle_ver_A.FBX");
        var walk = LoadClip("Locomotion/M_katana_Blade@Walk_ver_A_Front.FBX");
        var jog = LoadClip("Locomotion/M_katana_Blade@Jogging_8Way_verA_F.FBX");
        var run = LoadClip("Locomotion/M_katana_Blade@Run_ver_A.FBX");
        var jumpStart = LoadClip("Jump/M_katana_Blade@Jump_Start_ZeroHeight.FBX");
        var jumpLoop = LoadClip("Jump/M_katana_Blade@Jump_Loop_ZeroHeight.FBX");
        var jumpEnd = LoadClip("Jump/M_katana_Blade@Jump_End_ZeroHeight.FBX");
        var dodge = LoadClip("Dodge/M_katana_Blade@Dodge_Front.FBX");
        var attacks = Enumerable.Range(1, 5)
            .Select(i => LoadClip($"Attack/M_katana_Blade@Attack_5Combo_{i}.FBX"))
            .ToArray();

        if (idle == null || walk == null || jog == null || run == null ||
            jumpStart == null || jumpLoop == null || jumpEnd == null || dodge == null ||
            attacks.Any(a => a == null))
        {
            Debug.LogError("[KATANA-CTRL] 有片段没找到，检查路径");
            return;
        }

        AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsJump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

        var machine = controller.layers[0].stateMachine;

        // ---------- Locomotion ----------
        var locomotion = machine.AddState("Locomotion");
        var tree = new BlendTree
        {
            name = "LocomotionBlend",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false,
        };
        AssetDatabase.AddObjectToAsset(tree, controller);
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 2.5f);
        tree.AddChild(jog, 5f);
        tree.AddChild(run, 7.5f);
        locomotion.motion = tree;
        machine.defaultState = locomotion;

        // ---------- 其它状态 ----------
        var jump = machine.AddState("Jump");
        jump.motion = jumpStart;

        var jumpAir = machine.AddState("JumpAir");
        jumpAir.motion = jumpLoop;

        var jumpLand = machine.AddState("JumpLand");
        jumpLand.motion = jumpEnd;

        var dodgeState = machine.AddState("Dodge");
        dodgeState.motion = dodge;

        var attackStates = new AnimatorState[attacks.Length];
        for (int i = 0; i < attacks.Length; i++)
        {
            attackStates[i] = machine.AddState("Attack" + (i + 1));
            attackStates[i].motion = attacks[i];
        }

        // ---------- 过渡 ----------
        var toJump = locomotion.AddTransition(jump);
        toJump.hasExitTime = false;
        toJump.duration = 0.08f;
        toJump.AddCondition(AnimatorConditionMode.If, 0f, "IsJump");

        var jumpToAir = jump.AddTransition(jumpAir);
        jumpToAir.hasExitTime = true;
        jumpToAir.exitTime = 0.9f;
        jumpToAir.duration = 0.05f;

        var airToLand = jumpAir.AddTransition(jumpLand);
        airToLand.hasExitTime = false;
        airToLand.duration = 0.05f;
        airToLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

        var landToLoco = jumpLand.AddTransition(locomotion);
        landToLoco.hasExitTime = true;
        landToLoco.exitTime = 0.85f;
        landToLoco.duration = 0.15f;

        var toDodge = locomotion.AddTransition(dodgeState);
        toDodge.hasExitTime = false;
        toDodge.duration = 0.05f;
        toDodge.AddCondition(AnimatorConditionMode.If, 0f, "Dodge");

        var dodgeToLoco = dodgeState.AddTransition(locomotion);
        dodgeToLoco.hasExitTime = true;
        dodgeToLoco.exitTime = 0.85f;
        dodgeToLoco.duration = 0.12f;

        // 连招链：每段在 15% 后就开放下一段（松一点，连点更容易接上）
        var toFirst = locomotion.AddTransition(attackStates[0]);
        toFirst.hasExitTime = false;
        toFirst.duration = 0.1f;
        toFirst.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        for (int i = 0; i < attackStates.Length - 1; i++)
        {
            var next = attackStates[i].AddTransition(attackStates[i + 1]);
            next.hasExitTime = true;
            next.exitTime = 0.1f;
            next.duration = 0.08f;
            next.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        }

        // 任意时刻都能被闪避 / 跳跃取消
        foreach (var state in attackStates)
        {
            var cancel = state.AddTransition(dodgeState);
            cancel.hasExitTime = false;
            cancel.duration = 0.05f;
            cancel.AddCondition(AnimatorConditionMode.If, 0f, "Dodge");

            var jumpCancel = state.AddTransition(jump);
            jumpCancel.hasExitTime = false;
            jumpCancel.duration = 0.05f;
            jumpCancel.AddCondition(AnimatorConditionMode.If, 0f, "IsJump");

            var back = state.AddTransition(locomotion);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.12f;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        AssignToPlayer(controller);

        Debug.Log($"[KATANA-CTRL] created {ControllerPath} states={machine.states.Length} " +
                  $"clips={attacks.Length + 8}");
    }

    static AnimationClip LoadClip(string relative)
    {
        string path = Root + "/" + relative;
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        var clip = assets.OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) Debug.LogWarning("[KATANA-CTRL] 没找到片段: " + path);
        return clip;
    }

    static void AssignToPlayer(AnimatorController controller)
    {
        // 会顺手补上 PlayerCombat 组件（如果 prefab 上还没有）
        const string playerPath = "Assets/Perfab/Player.prefab";
        if (!File.Exists(playerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(playerPath);
        try
        {
            var animator = contents.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                Debug.LogWarning("[KATANA-CTRL] Player 上没找到 Animator，需手动挂");
                return;
            }

            animator.runtimeAnimatorController = controller;

            if (contents.GetComponent<PlayerCombat>() == null)
            {
                contents.AddComponent<PlayerCombat>();
            }

            // 蒙皮网格默认按包围盒剔除，Humanoid + 根运动时包围盒经常算歪，
            // 表现为“角色突然不见了”。强制每帧更新可以彻底避免。
            foreach (var smr in contents.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.updateWhenOffscreen) smr.updateWhenOffscreen = true;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, playerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
