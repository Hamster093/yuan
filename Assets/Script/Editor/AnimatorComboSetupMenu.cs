using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器驱动连段：接线菜单 + 共用工具（调参窗口也用这里的方法）。
///
/// 一个段需要两条过渡，都吃同一个 Bool「ComboQueued」：
///   AttackN → AttackN+1：Exit Time = 最早连段点（有预输入就这时切）
///   AttackN → AttackN  ：Exit Time = 最晚连段点（过了这个点再按就重开这一段）
/// 两条都是 Has Exit Time + 条件 If ComboQueued。
///
/// 关键：**重开过渡必须排在连段过渡前面**，否则过了最晚点按会错误地接下一段。
/// 菜单：Tools/战斗/动画器连段（Attack1→Attack2）
/// </summary>
public static class AnimatorComboSetupMenu
{
    public const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>控制器里「已预输入」的 Bool；和 PlayerCombat.comboQueueParameter 默认值一致。</summary>
    public const string ParameterName = "ComboQueued";

    /// <summary>旧方案残留的窗口 Bool，接线时顺手清掉。</summary>
    public const string LegacyWindowParameterName = "ComboWindow";

    /// <summary>Attack1→2 ... Attack6→7。</summary>
    public const int MaxSegments = 6;

    public const float DefaultComboExit = 0.49f;
    public const float DefaultComboDuration = 0.08f;
    public const float DefaultRestartExit = 0.65f;
    public const float DefaultRestartDuration = 0.25f;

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

        if (!EnsureWiring(controller, 0, out string report))
        {
            Debug.LogError($"[COMBO] {report}");
            return;
        }

        SyncPlayerSettings(controller);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] {report}。\n"
                  + "代码只负责按攻击时置 ComboQueued；0.49 前按会等到 0.49 切，0.49~0.65 按立刻切，过 0.65 按重开 Attack1。");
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
            removed += RemoveWiredSegment(machine, i);
        }

        RemoveUnusedParameter(controller, ParameterName);
        RemoveUnusedParameter(controller, LegacyWindowParameterName);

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

    /// <summary>
    /// 给第 segment 段接好两条过渡：连段 + 重开，条件 If ComboQueued，并保证重开排在连段前面。
    /// 已存在的过渡只补条件和顺序，不动你调好的 Exit Time / Duration。
    /// </summary>
    public static bool EnsureWiring(AnimatorController controller, int segment, out string report)
    {
        report = string.Empty;

        if (controller == null)
        {
            report = "控制器为空";
            return false;
        }

        EnsureBoolParameter(controller, ParameterName);

        var machine = controller.layers[0].stateMachine;
        var from = FindState(machine, StateName(segment));
        var next = FindState(machine, StateName(segment + 1));

        if (from == null || next == null)
        {
            report = $"控制器里找不到 {StateName(segment)} 或 {StateName(segment + 1)}";
            return false;
        }

        var chain = FindTransitionTo(from, next);
        bool createdChain = false;

        if (chain == null)
        {
            chain = from.AddTransition(next);
            chain.hasExitTime = true;
            chain.exitTime = DefaultComboExit;
            chain.duration = DefaultComboDuration;
            chain.offset = 0f;
            chain.hasFixedDuration = true;
            chain.interruptionSource = TransitionInterruptionSource.None;
            chain.canTransitionToSelf = false;
            createdChain = true;
        }

        var restart = FindTransitionTo(from, from);
        bool createdRestart = false;

        if (restart == null)
        {
            restart = from.AddTransition(from);
            restart.hasExitTime = true;
            restart.exitTime = DefaultRestartExit;
            restart.duration = DefaultRestartDuration;
            restart.offset = 0f;
            restart.hasFixedDuration = true;
            restart.interruptionSource = TransitionInterruptionSource.None;
            restart.canTransitionToSelf = true;
            createdRestart = true;
        }

        bool reordered = EnsureOrderBefore(from, restart, chain);

        // 重排会重建过渡对象，重新查一遍再设条件
        chain = FindTransitionTo(from, next);
        restart = FindTransitionTo(from, from);

        if (chain == null || restart == null)
        {
            report = "重排后找不到连段/重开过渡";
            return false;
        }

        SetOnlyCondition(chain, ParameterName);
        SetOnlyCondition(restart, ParameterName);

        // 重开过渡必须允许回到自己
        restart.canTransitionToSelf = true;

        // 旧窗口方案的参数没人用了就清掉
        RemoveUnusedParameter(controller, LegacyWindowParameterName);

        report = $"{from.name} → {next.name}（连段，Exit {chain.exitTime:0.00}，{chain.duration:0.00}s）、"
                 + $"{from.name} → {from.name}（重开，Exit {restart.exitTime:0.00}，{restart.duration:0.00}s），"
                 + $"条件 If {ParameterName}";

        if (createdChain) report += "；新建连段过渡";
        if (createdRestart) report += "；新建重开过渡";
        if (reordered) report += "；已把重开过渡排到连段过渡前面";

        return true;
    }

    /// <summary>从 Attack1 起连续接好（连段 + 重开两条都在、条件都对）的段数。</summary>
    public static int ComputeWiredSegmentCount(AnimatorController controller)
    {
        if (controller == null) return 0;

        var machine = controller.layers[0].stateMachine;
        int count = 0;

        for (int i = 0; i < MaxSegments; i++)
        {
            var from = FindState(machine, StateName(i));
            var next = FindState(machine, StateName(i + 1));

            if (from == null || next == null) break;

            var chain = FindTransitionTo(from, next);
            var restart = FindTransitionTo(from, from);

            if (chain == null || restart == null) break;
            if (!HasCondition(chain, ParameterName) || !HasCondition(restart, ParameterName)) break;

            count++;
        }

        return count;
    }

    /// <summary>把 PlayerCombat 的开关 / 段数 / 参数名同步到预制体，避免 Inspector 里还是 0 导致连段不走动画器。</summary>
    public static void SyncPlayerSettings(AnimatorController controller)
    {
        const string prefabPath = "Assets/Perfab/Player.prefab";
        var contents = PrefabUtility.LoadPrefabContents(prefabPath);

        if (contents == null) return;

        try
        {
            var combat = contents.GetComponent<PlayerCombat>();

            if (combat == null) return;

            var so = new SerializedObject(combat);

            var driven = so.FindProperty("animatorDrivenCombo");
            var count = so.FindProperty("animatorComboSegmentCount");
            var queue = so.FindProperty("comboQueueParameter");

            if (driven != null) driven.boolValue = true;
            if (count != null) count.intValue = ComputeWiredSegmentCount(controller);
            if (queue != null) queue.stringValue = ParameterName;

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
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

    /// <summary>from 指向 destination 的第一条过渡（没有就返回 null）。</summary>
    public static AnimatorStateTransition FindTransitionTo(AnimatorState from, AnimatorState destination)
    {
        if (from == null || destination == null) return null;

        foreach (var transition in from.transitions)
        {
            if (transition.destinationState == destination) return transition;
        }

        return null;
    }

    /// <summary>删掉这一段的两条信号过渡（只删带 ComboQueued 条件的，不动别的）。</summary>
    public static int RemoveWiredSegment(AnimatorStateMachine machine, int segment)
    {
        var from = FindState(machine, StateName(segment));
        var next = FindState(machine, StateName(segment + 1));

        return RemoveConditional(from, next) + RemoveConditional(from, from);
    }

    // ───────────────────────── 内部小工具 ─────────────────────────

    private static int RemoveConditional(AnimatorState from, AnimatorState destination)
    {
        if (from == null || destination == null) return 0;

        var transitions = new List<AnimatorStateTransition>(from.transitions);
        int removed = 0;

        foreach (var transition in transitions)
        {
            if (transition.destinationState != destination) continue;
            if (!HasCondition(transition, ParameterName)) continue;

            from.RemoveTransition(transition);
            removed++;
        }

        return removed;
    }

    private static void SetOnlyCondition(AnimatorStateTransition transition, string parameterName)
    {
        transition.conditions = new AnimatorCondition[0];
        transition.AddCondition(AnimatorConditionMode.If, 0f, parameterName);
    }

    /// <summary>保证 first 在 second 前面；需要时重建两条过渡并保留数值。</summary>
    private static bool EnsureOrderBefore(
        AnimatorState state, AnimatorStateTransition first, AnimatorStateTransition second)
    {
        if (IndexInState(state, first) < IndexInState(state, second)) return false;

        var firstData = TransitionData.Capture(first);
        var secondData = TransitionData.Capture(second);

        state.RemoveTransition(first);
        state.RemoveTransition(second);

        var newFirst = state.AddTransition(firstData.Destination);
        firstData.ApplyTo(newFirst);

        var newSecond = state.AddTransition(secondData.Destination);
        secondData.ApplyTo(newSecond);

        return true;
    }

    private static int IndexInState(AnimatorState state, AnimatorStateTransition transition)
    {
        var transitions = state.transitions;

        for (int i = 0; i < transitions.Length; i++)
        {
            if (transitions[i] == transition) return i;
        }

        return -1;
    }

    private static bool HasCondition(AnimatorStateTransition transition, string parameterName)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == parameterName) return true;
        }

        return false;
    }

    private static bool IsParameterUsed(AnimatorController controller, string parameterName)
    {
        if (string.IsNullOrEmpty(parameterName)) return false;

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
                if (HasCondition(transition, parameterName)) return true;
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

    private static void RemoveUnusedParameter(AnimatorController controller, string parameterName)
    {
        if (IsParameterUsed(controller, parameterName)) return;

        for (int i = 0; i < controller.parameters.Length; i++)
        {
            if (controller.parameters[i].name != parameterName) continue;

            controller.RemoveParameter(i);
            Debug.Log($"[COMBO] 已删除未使用的参数「{parameterName}」");
            return;
        }
    }

    private struct TransitionData
    {
        public AnimatorState Destination;
        public bool HasExitTime;
        public float ExitTime;
        public float Duration;
        public float Offset;
        public bool HasFixedDuration;
        public TransitionInterruptionSource Interruption;
        public bool CanTransitionToSelf;

        public static TransitionData Capture(AnimatorStateTransition transition)
        {
            return new TransitionData
            {
                Destination = transition.destinationState,
                HasExitTime = transition.hasExitTime,
                ExitTime = transition.exitTime,
                Duration = transition.duration,
                Offset = transition.offset,
                HasFixedDuration = transition.hasFixedDuration,
                Interruption = transition.interruptionSource,
                CanTransitionToSelf = transition.canTransitionToSelf,
            };
        }

        public void ApplyTo(AnimatorStateTransition transition)
        {
            transition.hasExitTime = HasExitTime;
            transition.exitTime = ExitTime;
            transition.duration = Duration;
            transition.offset = Offset;
            transition.hasFixedDuration = HasFixedDuration;
            transition.interruptionSource = Interruption;
            transition.canTransitionToSelf = CanTransitionToSelf;
        }
    }
}

/// <summary>
/// 一次性自动接线：脚本编译后如果还没接过，就把 Attack1→Attack2 的连段/重开过渡条件和顺序设好。
/// 只做一次（EditorPrefs 记录），之后用菜单手动重跑。
/// 这样你在 Unity 里手调的 Exit Time / Duration 会保留（条件只补不覆盖数值）。
/// </summary>
[InitializeOnLoad]
internal static class AnimatorComboBootstrap
{
    private const string PrefKey = "Yuan.ComboWiring.Attack1To2.v4";

    static AnimatorComboBootstrap()
    {
        if (EditorPrefs.GetBool(PrefKey, false)) return;

        EditorApplication.delayCall += ApplyOnce;
    }

    private static void ApplyOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            return;
        }

        var controller = AnimatorComboSetupMenu.LoadController();

        if (controller == null)
        {
            Debug.LogWarning($"[COMBO] 自动接线跳过：找不到 {AnimatorComboSetupMenu.ControllerPath}");
            return;
        }

        if (!AnimatorComboSetupMenu.EnsureWiring(controller, 0, out string report))
        {
            Debug.LogWarning($"[COMBO] 自动接线失败：{report}");
            return;
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        AnimatorComboSetupMenu.SyncPlayerSettings(controller);

        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log($"[COMBO] 自动接线完成：{report}。\n"
                  + "按攻击只置 ComboQueued：连段点前按等到点切，点位之间按立刻切，过重开点按重开这一段。");
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        ApplyOnce();
    }
}
