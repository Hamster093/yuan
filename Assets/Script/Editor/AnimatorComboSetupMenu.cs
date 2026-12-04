using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器驱动连段接线（先只做 Attack1 → Attack2）：
///   1. 给控制器补 Bool 参数 ComboQueued
///   2. 建 Attack1 → Attack2 过渡：Has Exit Time + 固定退出时间 + 条件 If ComboQueued
///   3. 把 Player.prefab 上 PlayerCombat 的动画器连段开关打开（只接管第 1 段）
///
/// 代码侧只 SetBool，切不切、什么时候切全部由这条过渡的 Exit Time 决定。
/// 已经存在带 ComboQueued 条件的 Attack1→Attack2 时不会覆盖（方便在 Animator 窗口里手调后再点）。
///
/// 菜单：Tools/战斗/动画器连段（Attack1→Attack2）
/// </summary>
public static class AnimatorComboSetupMenu
{
    public const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>和 PlayerCombat.comboQueueParameter 的默认值保持一致。</summary>
    public const string ParameterName = "ComboQueued";

    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    const string FromStateName = "Attack1";
    const string ToStateName = "Attack2";

    /// <summary>实测的连段切换点；和 comboOpenAt 第一段一致，可在 Animator 窗口里再调。</summary>
    const float DefaultExitTime = 0.44f;

    const float DefaultTransitionDuration = 0.08f;

    [MenuItem("Tools/战斗/动画器连段（Attack1→Attack2）", false, 162)]
    public static void Setup()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        if (controller == null)
        {
            Debug.LogError($"[COMBO] 找不到控制器：{ControllerPath}");
            return;
        }

        EnsureBoolParameter(controller);

        var machine = controller.layers[0].stateMachine;
        var from = FindState(machine, FromStateName);
        var to = FindState(machine, ToStateName);

        if (from == null || to == null)
        {
            Debug.LogError($"[COMBO] 控制器里找不到 {FromStateName} 或 {ToStateName}");
            return;
        }

        var existing = FindChainTransition(from, to);

        if (existing != null)
        {
            Debug.Log($"[COMBO] {FromStateName} → {ToStateName} 已经接好，未覆盖。"
                      + $"当前：Has Exit Time = {existing.hasExitTime}，Exit Time = {existing.exitTime:0.00}，"
                      + $"混合 = {existing.duration:0.00}s");
        }
        else
        {
            int removed = RemoveTransitions(from, to);

            var transition = from.AddTransition(to);

            transition.hasExitTime = true;
            transition.exitTime = DefaultExitTime;
            transition.duration = DefaultTransitionDuration;
            transition.hasFixedDuration = true;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.canTransitionToSelf = false;
            transition.conditions = new AnimatorCondition[0];
            transition.AddCondition(AnimatorConditionMode.If, 0f, ParameterName);

            Debug.Log($"[COMBO] 已接线 {FromStateName} → {ToStateName}：Has Exit Time，Exit Time {DefaultExitTime:0.00}，"
                      + $"混合 {DefaultTransitionDuration:0.00}s，条件 If {ParameterName}"
                      + (removed > 0 ? $"（替换旧过渡 {removed} 条）" : string.Empty));
        }

        WritePlayerSettings();

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[COMBO] 动画器驱动连段已启用：Attack1 中按攻击只发 ComboQueued，"
                  + "控制器到 Exit Time 自动切 Attack2。第 2 段之后仍走旧进度逻辑。");
    }

    [MenuItem("Tools/战斗/动画器连段：回退 Attack1→Attack2", false, 163)]
    public static void Revert()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        if (controller == null)
        {
            Debug.LogError($"[COMBO] 找不到控制器：{ControllerPath}");
            return;
        }

        var machine = controller.layers[0].stateMachine;
        var from = FindState(machine, FromStateName);
        var to = FindState(machine, ToStateName);

        int removed = from != null && to != null ? RemoveTransitions(from, to) : 0;

        // 没有别的过渡再用这个 Bool 时就一并删掉，回到干净状态
        if (!IsParameterUsed(controller, ParameterName))
        {
            RemoveParameter(controller, ParameterName);
        }

        WritePlayerSettings(false);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] 已回退动画器连段：删除 {FromStateName} → {ToStateName} 过渡 {removed} 条，"
                  + "PlayerCombat 改回按 comboOpenAt 进度切段。");
    }

    private static void EnsureBoolParameter(AnimatorController controller)
    {
        foreach (var parameter in controller.parameters)
        {
            if (parameter.name != ParameterName) continue;

            if (parameter.type != AnimatorControllerParameterType.Bool)
            {
                Debug.LogError($"[COMBO] 参数「{ParameterName}」已存在但不是 Bool，请先手动改名/删除");
            }

            return;
        }

        controller.AddParameter(ParameterName, AnimatorControllerParameterType.Bool);
        Debug.Log($"[COMBO] 已加 Bool 参数「{ParameterName}」");
    }

    /// <summary>找一条带 ComboQueued 条件的 Attack1→Attack2 过渡（没有就返回 null）。</summary>
    private static AnimatorStateTransition FindChainTransition(AnimatorState from, AnimatorState to)
    {
        foreach (var transition in from.transitions)
        {
            if (transition.destinationState != to) continue;
            if (HasQueueCondition(transition)) return transition;
        }

        return null;
    }

    /// <summary>删掉 Attack1 → Attack2 的所有过渡，返回删除条数。</summary>
    private static int RemoveTransitions(AnimatorState from, AnimatorState to)
    {
        var transitions = new System.Collections.Generic.List<AnimatorStateTransition>(from.transitions);
        int removed = 0;

        foreach (var transition in transitions)
        {
            if (transition.destinationState != to) continue;

            from.RemoveTransition(transition);
            removed++;
        }

        return removed;
    }

    private static bool HasQueueCondition(AnimatorStateTransition transition)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == ParameterName) return true;
        }

        return false;
    }

    /// <summary>整个控制器里还有没有过渡在用这个参数。</summary>
    private static bool IsParameterUsed(AnimatorController controller, string parameterName)
    {
        foreach (var layer in controller.layers)
        {
            if (UsesParameter(layer.stateMachine, parameterName)) return true;
        }

        return false;
    }

    private static bool UsesParameter(AnimatorStateMachine machine, string parameterName)
    {
        foreach (var child in machine.states)
        {
            if (child.state == null) continue;

            foreach (var transition in child.state.transitions)
            {
                foreach (var condition in transition.conditions)
                {
                    if (condition.parameter == parameterName) return true;
                }
            }
        }

        foreach (var transition in machine.anyStateTransitions)
        {
            foreach (var condition in transition.conditions)
            {
                if (condition.parameter == parameterName) return true;
            }
        }

        foreach (var entry in machine.entryTransitions)
        {
            foreach (var condition in entry.conditions)
            {
                if (condition.parameter == parameterName) return true;
            }
        }

        foreach (var child in machine.stateMachines)
        {
            if (UsesParameter(child.stateMachine, parameterName)) return true;
        }

        return false;
    }

    private static void RemoveParameter(AnimatorController controller, string parameterName)
    {
        for (int i = 0; i < controller.parameters.Length; i++)
        {
            if (controller.parameters[i].name != parameterName) continue;

            controller.RemoveParameter(i);
            Debug.Log($"[COMBO] 已删除 Bool 参数「{parameterName}」");
            return;
        }
    }

    private static AnimatorState FindState(AnimatorStateMachine machine, string name)
    {
        foreach (var child in machine.states)
        {
            if (child.state != null && child.state.name == name) return child.state;
        }

        foreach (var child in machine.stateMachines)
        {
            var state = FindState(child.stateMachine, name);

            if (state != null) return state;
        }

        return null;
    }

    /// <summary>把开关写进预制体，避免只靠代码默认值、Inspector 里看不到。</summary>
    private static void WritePlayerSettings(bool enabled = true)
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
            var driven = so.FindProperty("animatorDrivenCombo");
            var segments = so.FindProperty("animatorComboSegmentCount");
            var parameter = so.FindProperty("comboQueueParameter");

            if (driven != null) driven.boolValue = enabled;
            if (segments != null) segments.intValue = enabled ? 1 : 0;
            if (parameter != null) parameter.stringValue = ParameterName;

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
