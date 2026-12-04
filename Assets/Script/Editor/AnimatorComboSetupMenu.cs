using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器驱动连段：接线菜单 + 共用工具（调参窗口也用这里的方法）。
///
/// 过渡形如 AttackN → AttackN+1：Has Exit Time + 固定退出时间 + 条件 If ComboQueued。
/// 代码侧只 SetBool，切不切、什么时候切全部由这条过渡的 Exit Time 决定。
///
/// 菜单：
///   Tools/战斗/动画器连段（Attack1→Attack2）   只接第一段，不覆盖已接好的
///   Tools/战斗/动画器连段：回退全部              删掉所有 AttackN→AttackN+1 信号过渡
/// </summary>
public static class AnimatorComboSetupMenu
{
    public const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>和 PlayerCombat.comboQueueParameter 的默认值保持一致。</summary>
    public const string ParameterName = "ComboQueued";

    public const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    /// <summary>Attack1→2 ... Attack6→7。</summary>
    public const int MaxSegments = 6;

    public const float DefaultTransitionDuration = 0.08f;

    /// <summary>输入截止默认比 Exit Time 早这么多（进度），避免晚按立刻切段。</summary>
    public const float DefaultInputEndMargin = 0.04f;

    /// <summary>实测连段切换点；没调过时作为默认 Exit Time。</summary>
    public static readonly float[] DefaultExitTimes = { 0.44f, 0.45f, 0.52f, 0.13f, 0.25f, 0.70f };

    public static string StateName(int segment)
    {
        return "Attack" + (segment + 1);
    }

    [MenuItem("Tools/战斗/动画器连段（Attack1→Attack2）", false, 162)]
    public static void Setup()
    {
        var controller = LoadController();

        if (controller == null)
        {
            Debug.LogError($"[COMBO] 找不到控制器：{ControllerPath}");
            return;
        }

        EnsureBoolParameter(controller);

        var machine = controller.layers[0].stateMachine;
        var from = FindState(machine, StateName(0));
        var to = FindState(machine, StateName(1));

        if (from == null || to == null)
        {
            Debug.LogError($"[COMBO] 控制器里找不到 {StateName(0)} 或 {StateName(1)}");
            return;
        }

        var existing = FindChainTransition(from, to);

        if (existing != null)
        {
            Debug.Log($"[COMBO] {from.name} → {to.name} 已经接好，未覆盖。"
                      + $"当前：Has Exit Time = {existing.hasExitTime}，Exit Time = {existing.exitTime:0.00}，"
                      + $"混合 = {existing.duration:0.00}s");
        }
        else
        {
            WireSegment(from, to, DefaultExitTimes[0], DefaultTransitionDuration, 0f);

            Debug.Log($"[COMBO] 已接线 {from.name} → {to.name}：Has Exit Time，Exit Time {DefaultExitTimes[0]:0.00}，"
                      + $"混合 {DefaultTransitionDuration:0.00}s，条件 If {ParameterName}");
        }

        SaveSettingsForWiredSegments(controller);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[COMBO] 动画器驱动连段已启用：Attack1 中按攻击只发 ComboQueued，"
                  + "控制器到 Exit Time 自动切 Attack2。其余段仍走旧进度逻辑。");
    }

    [MenuItem("Tools/战斗/动画器连段：回退全部", false, 163)]
    public static void RevertAll()
    {
        var controller = LoadController();

        if (controller == null)
        {
            Debug.LogError($"[COMBO] 找不到控制器：{ControllerPath}");
            return;
        }

        var machine = controller.layers[0].stateMachine;
        int removed = 0;

        for (int i = 0; i < MaxSegments; i++)
        {
            var from = FindState(machine, StateName(i));
            var to = FindState(machine, StateName(i + 1));

            if (from == null || to == null) continue;

            removed += RemoveSegment(from, to);
        }

        // 没有别的过渡再用这个 Bool 时就一并删掉，回到干净状态
        if (!IsParameterUsed(controller, ParameterName))
        {
            RemoveParameter(controller, ParameterName);
        }

        WritePlayerSettings(false, 0, null);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] 已回退动画器连段：删除信号过渡 {removed} 条，PlayerCombat 改回按 comboOpenAt 进度切段。");
    }

    // ───────────────────────── 供调参窗口使用的工具 ─────────────────────────

    public static AnimatorController LoadController()
    {
        return AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
    }

    public static void EnsureBoolParameter(AnimatorController controller)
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

    public static AnimatorState FindState(AnimatorStateMachine machine, string name)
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

    /// <summary>找一条带 ComboQueued 条件的 from → to 过渡（没有就返回 null）。</summary>
    public static AnimatorStateTransition FindChainTransition(AnimatorState from, AnimatorState to)
    {
        if (from == null || to == null) return null;

        foreach (var transition in from.transitions)
        {
            if (transition.destinationState != to) continue;
            if (HasQueueCondition(transition)) return transition;
        }

        return null;
    }

    /// <summary>删掉 from → to 的旧过渡，按给定参数重建并返回。</summary>
    public static AnimatorStateTransition WireSegment(
        AnimatorState from, AnimatorState to, float exitTime, float duration, float offset)
    {
        RemoveSegment(from, to);

        var transition = from.AddTransition(to);

        ApplyValues(transition, exitTime, duration, offset);

        return transition;
    }

    /// <summary>只改过渡数值，不重建（保留已有的其它设置）。</summary>
    public static void ApplyValues(AnimatorStateTransition transition, float exitTime, float duration, float offset)
    {
        transition.hasExitTime = true;
        transition.exitTime = Mathf.Clamp01(exitTime);
        transition.duration = Mathf.Max(0f, duration);
        transition.offset = Mathf.Clamp01(offset);
        transition.hasFixedDuration = true;
        transition.interruptionSource = TransitionInterruptionSource.None;
        transition.canTransitionToSelf = false;
    }

    /// <summary>删掉 from → to 的所有过渡，返回删除条数。</summary>
    public static int RemoveSegment(AnimatorState from, AnimatorState to)
    {
        if (from == null || to == null) return 0;

        var transitions = new List<AnimatorStateTransition>(from.transitions);
        int removed = 0;

        foreach (var transition in transitions)
        {
            if (transition.destinationState != to) continue;

            from.RemoveTransition(transition);
            removed++;
        }

        return removed;
    }

    /// <summary>从 Attack1 开始数，连续接好了几段。</summary>
    public static int ComputeWiredSegmentCount(AnimatorController controller)
    {
        if (controller == null) return 0;

        var machine = controller.layers[0].stateMachine;
        int count = 0;

        for (int i = 0; i < MaxSegments; i++)
        {
            var from = FindState(machine, StateName(i));
            var to = FindState(machine, StateName(i + 1));

            if (FindChainTransition(from, to) == null) break;

            count++;
        }

        return count;
    }

    /// <summary>按已接线的段重写 prefab：开关、段数、逐段输入截止（= Exit Time - 余量）。</summary>
    public static void SaveSettingsForWiredSegments(
        AnimatorController controller, float margin = DefaultInputEndMargin)
    {
        int count = ComputeWiredSegmentCount(controller);
        var inputEnds = new float[MaxSegments];
        var machine = controller.layers[0].stateMachine;

        for (int i = 0; i < count; i++)
        {
            var transition = FindChainTransition(
                FindState(machine, StateName(i)), FindState(machine, StateName(i + 1)));

            if (transition == null) continue;

            inputEnds[i] = Mathf.Max(0.05f, transition.exitTime - margin);
        }

        WritePlayerSettings(true, count, inputEnds);
    }

    // ───────────────────────── prefab 写回 ─────────────────────────

    /// <summary>把开关写进预制体，避免只靠代码默认值、Inspector 里看不到。</summary>
    public static void WritePlayerSettings(bool enabled, int segmentCount, float[] inputEnds)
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
            var parameter = so.FindProperty("comboQueueParameter");
            var segments = so.FindProperty("animatorComboSegmentCount");
            var inputEndAt = so.FindProperty("animatorComboInputEndAt");

            if (driven != null) driven.boolValue = enabled;
            if (parameter != null) parameter.stringValue = ParameterName;
            if (segments != null) segments.intValue = enabled ? segmentCount : 0;

            if (inputEndAt != null)
            {
                int size = inputEnds != null ? inputEnds.Length : 0;

                inputEndAt.arraySize = size;

                for (int i = 0; i < size; i++)
                {
                    inputEndAt.GetArrayElementAtIndex(i).floatValue = inputEnds[i];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ───────────────────────── 内部小工具 ─────────────────────────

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
}
