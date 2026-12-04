using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器驱动连段：接线菜单 + 共用工具（调参窗口也用这里的方法）。
///
/// 过渡形如 AttackN → AttackN+1：**不设 Exit Time**，条件 = If ComboQueued + If ComboWindow。
///   最早连段点：ComboWindow 打开 → 已预输入就立刻切
///   最长到最晚连段点：窗口内按也立刻切
///   过了最晚点：ComboWindow 关闭，不再接段
/// 代码只负责翻这两个 Bool，切段和混合完全由控制器过渡完成。
///
/// 菜单：
///   Tools/战斗/动画器连段（Attack1→Attack2）   只接第一段，不覆盖已接好的
///   Tools/战斗/动画器连段：回退全部              删掉所有 AttackN→AttackN+1 信号过渡
/// </summary>
public static class AnimatorComboSetupMenu
{
    public const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>「已预输入下一段」，和 PlayerCombat.comboQueueParameter 的默认值一致。</summary>
    public const string ParameterName = "ComboQueued";

    /// <summary>「连段窗口开着」，和 PlayerCombat.comboWindowParameter 的默认值一致。</summary>
    public const string WindowParameterName = "ComboWindow";

    public const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    /// <summary>Attack1→2 ... Attack6→7。</summary>
    public const int MaxSegments = 6;

    public const float DefaultTransitionDuration = 0.08f;

    /// <summary>没配最晚点时，默认 = 最早点 + 这么多。</summary>
    public const float DefaultCloseOffset = 0.3f;

    /// <summary>实测连段切换点；没调过时作为默认「最早连段点」。</summary>
    public static readonly float[] DefaultOpenAt = { 0.44f, 0.45f, 0.52f, 0.13f, 0.25f, 0.70f };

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

        EnsureBoolParameter(controller, ParameterName);
        EnsureBoolParameter(controller, WindowParameterName);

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
                      + $"当前：Has Exit Time = {existing.hasExitTime}，混合 = {existing.duration:0.00}s");
        }
        else
        {
            WireSegment(from, to, DefaultTransitionDuration, 0f);

            Debug.Log($"[COMBO] 已接线 {from.name} → {to.name}：无 Exit Time，"
                      + $"条件 If {ParameterName} + If {WindowParameterName}，混合 {DefaultTransitionDuration:0.00}s");
        }

        SaveSettingsForWiredSegments(controller);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[COMBO] 动画器驱动连段已启用：最早/最晚连段点在「连段调参」窗口里调。");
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

        // 没有别的过渡再用这些 Bool 时就一并删掉，回到干净状态
        if (!IsParameterUsed(controller, ParameterName)) RemoveParameter(controller, ParameterName);
        if (!IsParameterUsed(controller, WindowParameterName)) RemoveParameter(controller, WindowParameterName);

        WritePlayerSettings(false, 0, null, null);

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

    public static void EnsureBoolParameter(AnimatorController controller, string parameterName)
    {
        foreach (var parameter in controller.parameters)
        {
            if (parameter.name != parameterName) continue;

            if (parameter.type != AnimatorControllerParameterType.Bool)
            {
                Debug.LogError($"[COMBO] 参数「{parameterName}」已存在但不是 Bool，请先手动改名/删除");
            }

            return;
        }

        controller.AddParameter(parameterName, AnimatorControllerParameterType.Bool);
        Debug.Log($"[COMBO] 已加 Bool 参数「{parameterName}」");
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

    /// <summary>找一条带 ComboQueued + ComboWindow 条件的 from → to 过渡（没有就返回 null）。</summary>
    public static AnimatorStateTransition FindChainTransition(AnimatorState from, AnimatorState to)
    {
        if (from == null || to == null) return null;

        foreach (var transition in from.transitions)
        {
            if (transition.destinationState != to) continue;
            if (HasCondition(transition, ParameterName) && HasCondition(transition, WindowParameterName))
                return transition;
        }

        return null;
    }

    /// <summary>删掉 from → to 的旧过渡，按给定参数重建并返回。</summary>
    public static AnimatorStateTransition WireSegment(
        AnimatorState from, AnimatorState to, float duration, float offset)
    {
        RemoveSegment(from, to);

        var transition = from.AddTransition(to);

        ApplyValues(transition, duration, offset);

        return transition;
    }

    /// <summary>写过渡参数：不设 Exit Time，条件固定为 预输入 + 窗口开。</summary>
    public static void ApplyValues(AnimatorStateTransition transition, float duration, float offset)
    {
        transition.hasExitTime = false;
        transition.exitTime = 0f;
        transition.duration = Mathf.Max(0f, duration);
        transition.offset = Mathf.Clamp01(offset);
        transition.hasFixedDuration = true;
        transition.interruptionSource = TransitionInterruptionSource.None;
        transition.canTransitionToSelf = false;

        transition.conditions = new AnimatorCondition[0];
        transition.AddCondition(AnimatorConditionMode.If, 0f, ParameterName);
        transition.AddCondition(AnimatorConditionMode.If, 0f, WindowParameterName);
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

    /// <summary>按已接线的段重写 prefab：开关、段数、最早/最晚连段点（保留已调过的值）。</summary>
    public static void SaveSettingsForWiredSegments(
        AnimatorController controller, float closeOffset = DefaultCloseOffset)
    {
        int count = ComputeWiredSegmentCount(controller);
        var openAt = new float[MaxSegments];
        var closeAt = new float[MaxSegments];

        ReadPrefabValues(openAt, closeAt);

        for (int i = 0; i < count; i++)
        {
            if (openAt[i] <= 0f) openAt[i] = DefaultOpenAt[i];
            if (closeAt[i] <= openAt[i]) closeAt[i] = Mathf.Clamp01(openAt[i] + closeOffset);
        }

        for (int i = count; i < MaxSegments; i++)
        {
            openAt[i] = 0f;
            closeAt[i] = 0f;
        }

        WritePlayerSettings(true, count, openAt, closeAt);
    }

    /// <summary>读 prefab 里现在的逐段最早/最晚点。</summary>
    public static void ReadPrefabValues(float[] openAt, float[] closeAt)
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        if (contents == null) return;

        try
        {
            var combat = contents.GetComponent<PlayerCombat>();

            if (combat == null) return;

            var so = new SerializedObject(combat);

            ReadArray(so.FindProperty("animatorComboOpenAt"), openAt);
            ReadArray(so.FindProperty("animatorComboCloseAt"), closeAt);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ───────────────────────── prefab 写回 ─────────────────────────

    public static void WritePlayerSettings(
        bool enabled, int segmentCount, float[] openAt, float[] closeAt)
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
            var queue = so.FindProperty("comboQueueParameter");
            var window = so.FindProperty("comboWindowParameter");
            var segments = so.FindProperty("animatorComboSegmentCount");

            if (driven != null) driven.boolValue = enabled;
            if (queue != null) queue.stringValue = ParameterName;
            if (window != null) window.stringValue = WindowParameterName;
            if (segments != null) segments.intValue = enabled ? segmentCount : 0;

            WriteArray(so.FindProperty("animatorComboOpenAt"), openAt);
            WriteArray(so.FindProperty("animatorComboCloseAt"), closeAt);

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ───────────────────────── 内部小工具 ─────────────────────────

    private static void ReadArray(SerializedProperty property, float[] target)
    {
        if (property == null || target == null) return;
        if (!property.isArray) return;

        int size = Mathf.Min(property.arraySize, target.Length);

        for (int i = 0; i < size; i++)
        {
            target[i] = property.GetArrayElementAtIndex(i).floatValue;
        }
    }

    private static void WriteArray(SerializedProperty property, float[] values)
    {
        if (property == null) return;

        int size = values != null ? values.Length : 0;

        property.arraySize = size;

        for (int i = 0; i < size; i++)
        {
            property.GetArrayElementAtIndex(i).floatValue = values[i];
        }
    }

    private static bool HasCondition(AnimatorStateTransition transition, string parameterName)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == parameterName) return true;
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
