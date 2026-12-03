using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 允许任意状态（包括 Attack4~7）起跳到 Jump：
/// 给控制器补一条 AnyState → Jump，条件 IsJump（Trigger）。
///
/// 跳跃动画本身由 Player.PlayJumpAnimation() 触发 IsJump，代码不用改。
///
/// 菜单：Tools/战斗/允许连段中起跳
/// </summary>
public static class JumpChannelSetupMenu
{
    static readonly string[] Controllers =
    {
        "Assets/Animations/Katana/QianXiaoController.controller",
        "Assets/Animations/Shorekeeper/ShorekeeperController.controller",
    };

    [MenuItem("Tools/战斗/允许连段中起跳", false, 162)]
    public static void Setup()
    {
        int patched = 0;

        foreach (var path in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);

            if (controller == null) continue;

            var machine = controller.layers[0].stateMachine;
            AnimatorState jump = null;

            foreach (var child in machine.states)
            {
                if (child.state != null && child.state.name == "Jump")
                {
                    jump = child.state;
                    break;
                }
            }

            if (jump == null)
            {
                Debug.LogWarning($"[JUMP] {path} 里没有 Jump 状态，跳过");
                continue;
            }

            // 已经有 AnyState → Jump 就不重复加
            bool exists = false;

            foreach (var transition in machine.anyStateTransitions)
            {
                if (transition.destinationState == jump)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                var transition = machine.AddAnyStateTransition(jump);
                transition.AddCondition(AnimatorConditionMode.If, 0f, "IsJump");
                transition.hasExitTime = false;
                transition.duration = 0.1f;
                transition.canTransitionToSelf = false;
            }

            // Jump 回 Idle
            AnimatorState idle = null;

            foreach (var child in machine.states)
            {
                if (child.state != null && child.state.name == "Idle")
                {
                    idle = child.state;
                    break;
                }
            }

            if (idle != null)
            {
                bool hasBack = false;

                foreach (var transition in jump.transitions)
                {
                    if (transition.destinationState == idle)
                    {
                        hasBack = true;
                        break;
                    }
                }

                if (!hasBack)
                {
                    var back = jump.AddTransition(idle);
                    back.hasExitTime = true;
                    back.exitTime = 0.85f;
                    back.duration = 0.15f;
                }
            }

            EditorUtility.SetDirty(controller);
            patched++;

            Debug.Log($"[JUMP] {path}：AnyState → Jump 已接好（条件 IsJump）");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[JUMP] 完成，处理了 {patched} 个控制器。现在 Attack1~7、技能、冲刺攻击中按空格都能切到跳跃动画。");
    }
}
