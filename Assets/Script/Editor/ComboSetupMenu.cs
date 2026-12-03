using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 七连 + 冲刺攻击 + 上挑接线：
///   1. 给控制器补齐 Attack4~Attack7 / DashAttack / UpperAttack 状态（Motion 用现有段做占位）
///   2. 给 Attack4..7 补 Trigger 参数（方便以后在控制器里配条件）
///   3. 把 Player 预制体上的 attackStateCount 改成 7
///
/// 菜单：Tools/战斗/七连与冲刺攻击上挑接线
/// </summary>
public static class ComboSetupMenu
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    // 只动守岸人的控制器；千晓保持 3 段不变
    static readonly string[] Controllers =
    {
        "Assets/Animations/Shorekeeper/ShorekeeperController.controller",
    };

    [MenuItem("Tools/战斗/七连与冲刺攻击上挑接线", false, 160)]
    public static void Setup()
    {
        int touched = 0;

        foreach (var path in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);

            if (controller == null) continue;

            ExtendController(controller);
            touched++;
        }

        SetAttackStateCount();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] 完成：扩展了 {touched} 个控制器（只改守岸人，千晓保持 3 段）。\n"
                  + "Attack4~7 / DashAttack / UpperAttack 的动作是占位（复用了现有段），请逐个换成正式动作。\n"
                  + "连击段数现在由控制器里真实存在的状态自动识别，千晓仍是 3 段。");
    }

    private static void ExtendController(AnimatorController controller)
    {
        var machine = controller.layers[0].stateMachine;

        // 参数
        for (int i = 4; i <= 7; i++)
        {
            string name = $"Attack{i}";

            if (!HasParameter(controller, name))
            {
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
            }
        }

        if (!HasParameter(controller, "UpperAttack"))
        {
            controller.AddParameter("UpperAttack", AnimatorControllerParameterType.Trigger);
        }

        if (!HasParameter(controller, "DashAttack"))
        {
            controller.AddParameter("DashAttack", AnimatorControllerParameterType.Trigger);
        }

        // 现有状态
        var states = new Dictionary<string, AnimatorState>();
        var idle = FindState(machine, "Idle");

        foreach (var child in machine.states)
        {
            if (child.state == null) continue;

            states[child.state.name] = child.state;
        }

        var attack1 = FindState(machine, "Attack1");
        var attack3 = FindState(machine, "Attack3");

        AnimationClip firstMotion = attack1 != null ? attack1.motion as AnimationClip : null;
        AnimationClip lastMotion = attack3 != null ? attack3.motion as AnimationClip : attack3?.motion as AnimationClip;

        // 补齐 Attack4~7
        for (int i = 4; i <= 7; i++)
        {
            string name = $"Attack{i}";

            if (states.ContainsKey(name))
            {
                EnsureExitToIdle(states[name], idle);
                continue;
            }

            var state = machine.AddState(name);
            state.motion = lastMotion != null ? lastMotion : firstMotion;

            states[name] = state;
            EnsureExitToIdle(state, idle);

            // 上一段 → 这一段
            var previous = FindState(machine, $"Attack{i - 1}");

            if (previous != null)
            {
                var transition = previous.AddTransition(state);
                transition.hasExitTime = true;
                transition.exitTime = 0.9f;
                transition.duration = 0.1f;
            }
        }

        // 冲刺攻击 / 上挑
        if (!states.ContainsKey("DashAttack"))
        {
            var jumpAttack = machine.AddState("DashAttack");
            jumpAttack.motion = lastMotion != null ? lastMotion : firstMotion;
            EnsureExitToIdle(jumpAttack, idle);
        }

        if (!states.ContainsKey("UpperAttack"))
        {
            var upperAttack = machine.AddState("UpperAttack");
            upperAttack.motion = firstMotion;
            EnsureExitToIdle(upperAttack, idle);
        }

        // AnyState：冲刺攻击/上挑 直接触发
        if (machine.defaultState == null && idle != null) machine.defaultState = idle;

        EditorUtility.SetDirty(controller);
    }

    private static void EnsureExitToIdle(AnimatorState state, AnimatorState idle)
    {
        if (state == null || idle == null || state == idle) return;

        foreach (var transition in state.transitions)
        {
            if (transition.destinationState == idle) return;
        }

        var back = state.AddTransition(idle);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.15f;
    }

    private static AnimatorState FindState(AnimatorStateMachine machine, string name)
    {
        foreach (var child in machine.states)
        {
            if (child.state != null && child.state.name == name) return child.state;
        }

        return null;
    }

    private static bool HasParameter(AnimatorController controller, string name)
    {
        foreach (var parameter in controller.parameters)
        {
            if (parameter.name == name) return true;
        }

        return false;
    }

    private static void SetAttackStateCount()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        if (contents == null)
        {
            Debug.LogWarning($"[COMBO] 打不开 {PlayerPrefab}");
            return;
        }

        try
        {
            var combat = contents.GetComponent<PlayerCombat>();

            if (combat == null)
            {
                Debug.LogWarning("[COMBO] Player 上没有 PlayerCombat");
                return;
            }

            var so = new SerializedObject(combat);
            so.FindProperty("maxAttackStates").intValue = 7;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
