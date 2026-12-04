using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 动画器驱动连段接线：
///   AttackN → AttackN+1：不设 Exit Time，条件 If ComboQueued + If ComboWindow
///   AttackN → AttackN  ：不设 Exit Time，条件 If ComboLate
///
/// 为什么不用 Exit Time：Unity 的 Exit Time 只在到达那一帧判断一次，过了之后再满足条件不会触发，
/// 所以「0.49~0.65 之间按下立刻切」用 Exit Time 表达不了。最早/最晚点改由 PlayerCombat
/// 按动画进度开关 ComboWindow / ComboLate，状态切换与混合仍由控制器过渡完成。
///
/// 菜单：Tools/战斗/动画器连段（Attack1→Attack2）
/// </summary>
public static class AnimatorComboSetupMenu
{
    public const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>已预输入（窗口前/窗口内按）。</summary>
    public const string ParameterName = "ComboQueued";

    /// <summary>连段窗口开着（最早 ~ 最晚）。</summary>
    public const string WindowParameterName = "ComboWindow";

    /// <summary>过了最晚点，回 Attack1。</summary>
    public const string LateParameterName = "ComboLate";

    public const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    /// <summary>Attack1→2 ... Attack6→7。</summary>
    public const int MaxSegments = 6;

    /// <summary>Attack1 ... Attack7（最后一段只接过最晚点回 Attack1）。</summary>
    public const int MaxAttackStates = 7;

    public const float DefaultComboDuration = 0.08f;
    public const float DefaultRestartDuration = 0.25f;

    /// <summary>逐段默认最早连段点（Segment 0 = Attack1→2，最后一项是 Attack7 的过最晚点）。</summary>
    public static readonly float[] DefaultOpenAt = { 0.49f, 0.45f, 0.52f, 0.13f, 0.25f, 0.70f, 0.70f };

    /// <summary>逐段默认最晚连段点。</summary>
    public static readonly float[] DefaultCloseAt = { 0.65f, 0.72f, 0.78f, 0.40f, 0.52f, 0.95f, 0.95f };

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
                  + "连段窗口和回 Attack1 的点由 PlayerCombat 按进度驱动：窗口内按立刻切，过最晚点按回 Attack1，没输入走 Locomotion。");
    }

    [MenuItem("Tools/战斗/动画器连段（全部 1→7）", false, 165)]
    public static void SetupAll()
    {
        var controller = LoadController();

        if (controller == null)
        {
            Debug.LogError($"[COMBO] 找不到控制器：{ControllerPath}");
            return;
        }

        if (!EnsureAllWiring(controller, out string report))
        {
            Debug.LogError($"[COMBO] {report}");
            return;
        }

        SyncPlayerSettings(controller);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] 全部接线完成：{report}。\n"
                  + "最早/最晚连段点在 Tools/战斗/动画器连段调参 里逐段调；过渡的 Exit Time 保持关闭。");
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

        for (int i = 0; i < MaxAttackStates; i++)
        {
            removed += RemoveWiredSegment(machine, i);
        }

        RemoveUnusedParameter(controller, ParameterName);
        RemoveUnusedParameter(controller, WindowParameterName);
        RemoveUnusedParameter(controller, LateParameterName);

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

    /// <summary>
    /// 接好第 segment 段的两条过渡：连段（ComboQueued + ComboWindow）和过最晚点回 Attack1（ComboLate）。
    /// 已存在的过渡只改条件 / 关掉 Exit Time，不动你调好的混合时长。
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
        EnsureBoolParameter(controller, WindowParameterName);
        EnsureBoolParameter(controller, LateParameterName);

        var machine = controller.layers[0].stateMachine;
        bool isTail = segment >= MaxSegments;

        var from = FindState(machine, StateName(segment));
        var next = isTail ? null : FindState(machine, StateName(segment + 1));
        var start = FindState(machine, StateName(0));

        if (from == null || start == null || (!isTail && next == null))
        {
            report = $"控制器里找不到 {StateName(segment)} / Attack1"
                     + (isTail ? string.Empty : $" / {StateName(segment + 1)}");
            return false;
        }

        AnimatorStateTransition chain = null;
        bool createdChain = false;

        if (!isTail)
        {
            chain = FindTransitionTo(from, next);

            if (chain == null)
            {
                chain = from.AddTransition(next);
                chain.hasFixedDuration = true;
                chain.duration = DefaultComboDuration;
                chain.offset = 0f;
                chain.interruptionSource = TransitionInterruptionSource.None;
                chain.canTransitionToSelf = false;
                createdChain = true;
            }
        }

        // 过了最晚点按 → Attack1（第 1 段自己就是自过渡）
        var restart = FindTransitionTo(from, start);
        bool createdRestart = false;

        if (restart == null)
        {
            restart = from.AddTransition(start);
            restart.hasFixedDuration = true;
            restart.duration = DefaultRestartDuration;
            restart.offset = 0f;
            restart.interruptionSource = TransitionInterruptionSource.None;
            restart.canTransitionToSelf = from == start;
            createdRestart = true;
        }

        if (chain != null)
        {
            chain.hasExitTime = false;
            chain.exitTime = 0f;
            SetConditions(chain, ParameterName, WindowParameterName);
        }

        restart.hasExitTime = false;
        restart.exitTime = 0f;
        restart.canTransitionToSelf = from == start;
        SetConditions(restart, LateParameterName);

        // 同一目标只留这一条过渡，避免旧的自动过渡（Exit Time 0.9）抢切
        if (chain != null) RemoveOtherTransitions(from, next, chain);
        RemoveOtherTransitions(from, start, restart);

        // 清掉以前接成「AttackN→AttackN」的过最晚点过渡（现在统一回 Attack1）
        RemoveLateSelfTransition(from, start);

        report = isTail
            ? $"{from.name} → {start.name}（过最晚点：If {LateParameterName}，{restart.duration:0.00}s）"
            : $"{from.name} → {next.name}（连段：If {ParameterName} + If {WindowParameterName}，{chain.duration:0.00}s）、"
              + $"{from.name} → {start.name}（过最晚点：If {LateParameterName}，{restart.duration:0.00}s）";

        if (createdChain) report += "；新建连段过渡";
        if (createdRestart) report += "；新建回 Attack1 过渡";

        return true;
    }

    /// <summary>把 Attack1→2 ... Attack6→7 一次性全接好。</summary>
    public static bool EnsureAllWiring(AnimatorController controller, out string report)
    {
        var parts = new List<string>();

        for (int i = 0; i < MaxAttackStates; i++)
        {
            if (!EnsureWiring(controller, i, out string part))
            {
                report = $"第 {i + 1} 段失败：{part}";
                return false;
            }

            parts.Add(part);
        }

        report = string.Join("；", parts);
        return true;
    }

    /// <summary>从 Attack1 起连续接好的段数（两条过渡都在）。</summary>
    public static int ComputeWiredSegmentCount(AnimatorController controller)
    {
        if (controller == null) return 0;

        var machine = controller.layers[0].stateMachine;
        var start = FindState(machine, StateName(0));
        int count = 0;

        for (int i = 0; i < MaxSegments; i++)
        {
            var from = FindState(machine, StateName(i));
            var next = FindState(machine, StateName(i + 1));

            if (from == null || next == null) break;
            if (FindTransitionTo(from, next) == null) break;
            if (FindTransitionTo(from, start) == null) break;

            count++;
        }

        return count;
    }

    /// <summary>把开关 / 段数 / 参数名 / 逐段窗口（含 Attack7 的过最晚点）同步到 prefab。</summary>
    public static void SyncPlayerSettings(AnimatorController controller)
    {
        int count = ComputeWiredSegmentCount(controller);

        var machine = controller.layers[0].stateMachine;
        var start = FindState(machine, StateName(0));
        var tailFrom = FindState(machine, StateName(MaxAttackStates - 1));
        bool tailWired = FindTransitionTo(tailFrom, start) != null;
        int tailIndex = MaxAttackStates - 1;

        var openAt = new float[MaxAttackStates];
        var closeAt = new float[MaxAttackStates];

        ReadPrefabValues(openAt, closeAt);

        for (int i = 0; i < MaxAttackStates; i++)
        {
            bool wired = i < count || (i == tailIndex && tailWired);

            if (!wired)
            {
                openAt[i] = 0f;
                closeAt[i] = 0f;
                continue;
            }

            if (openAt[i] <= 0f) openAt[i] = DefaultOpenAt[i];

            if (closeAt[i] <= openAt[i])
            {
                closeAt[i] = DefaultCloseAt[i] > openAt[i] ? DefaultCloseAt[i] : Mathf.Clamp01(openAt[i] + 0.16f);
            }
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

    public static AnimatorStateTransition FindTransitionTo(AnimatorState from, AnimatorState destination)
    {
        if (from == null || destination == null) return null;

        foreach (var transition in from.transitions)
        {
            if (transition.destinationState == destination) return transition;
        }

        return null;
    }

    /// <summary>删掉这一段的两条信号过渡（只删带我们条件的，不动别的）。</summary>
    public static int RemoveWiredSegment(AnimatorStateMachine machine, int segment)
    {
        var from = FindState(machine, StateName(segment));
        var next = FindState(machine, StateName(segment + 1));
        var start = FindState(machine, StateName(0));

        int removed = RemoveConditional(from, next) + RemoveConditional(from, start);

        if (from != start) removed += RemoveConditional(from, from);

        return removed;
    }

    // ───────────────────────── prefab 写回 ─────────────────────────

    public static void WritePlayerSettings(bool enabled, int segmentCount, float[] openAt, float[] closeAt)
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
            var queue = so.FindProperty("comboQueueParameter");
            var window = so.FindProperty("comboWindowParameter");
            var late = so.FindProperty("comboLateParameter");

            if (driven != null) driven.boolValue = enabled;
            if (segments != null) segments.intValue = enabled ? segmentCount : 0;
            if (queue != null) queue.stringValue = ParameterName;
            if (window != null) window.stringValue = WindowParameterName;
            if (late != null) late.stringValue = LateParameterName;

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

    private static void SetConditions(AnimatorStateTransition transition, params string[] parameters)
    {
        transition.conditions = new AnimatorCondition[0];

        foreach (var parameter in parameters)
        {
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }
    }

    private static void RemoveOtherTransitions(
        AnimatorState from, AnimatorState destination, AnimatorStateTransition keep)
    {
        if (from == null || destination == null) return;

        var transitions = new List<AnimatorStateTransition>(from.transitions);

        foreach (var transition in transitions)
        {
            if (transition == keep) continue;
            if (transition.destinationState != destination) continue;

            from.RemoveTransition(transition);
        }
    }

    /// <summary>删掉非 Attack1 段上以前接的「AttackN→AttackN」过最晚点过渡。</summary>
    private static void RemoveLateSelfTransition(AnimatorState from, AnimatorState start)
    {
        if (from == null || from == start) return;

        var transitions = new List<AnimatorStateTransition>(from.transitions);

        foreach (var transition in transitions)
        {
            if (transition.destinationState != from) continue;
            if (!HasCondition(transition, LateParameterName)) continue;

            from.RemoveTransition(transition);
        }
    }

    private static int RemoveConditional(AnimatorState from, AnimatorState destination)
    {
        if (from == null || destination == null) return 0;

        var transitions = new List<AnimatorStateTransition>(from.transitions);
        int removed = 0;

        foreach (var transition in transitions)
        {
            if (transition.destinationState != destination) continue;

            bool ours = HasCondition(transition, ParameterName)
                        || HasCondition(transition, WindowParameterName)
                        || HasCondition(transition, LateParameterName);

            if (!ours) continue;

            from.RemoveTransition(transition);
            removed++;
        }

        return removed;
    }

    private static bool HasCondition(AnimatorStateTransition transition, string parameterName)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == parameterName) return true;
        }

        return false;
    }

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
}

/// <summary>
/// 一次性自动接线：编译后补条件/参数/窗口配置，保留已调好的混合时长。
/// 只跑一次（EditorPrefs），之后用菜单重跑。
/// </summary>
[InitializeOnLoad]
internal static class AnimatorComboBootstrap
{
    private const string PrefKey = "Yuan.ComboWiring.Attack1To2.v9";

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

        if (!AnimatorComboSetupMenu.EnsureAllWiring(controller, out string report))
        {
            Debug.LogWarning($"[COMBO] 自动接线失败：{report}");
            return;
        }

        AnimatorComboSetupMenu.SyncPlayerSettings(controller);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        EditorPrefs.SetBool(PrefKey, true);

        Debug.Log($"[COMBO] 自动接线完成（1→7 全部）：{report}。\n"
                  + "连段过渡 = 无 Exit Time + If ComboQueued/ComboWindow；过最晚点回 Attack1 = If ComboLate。");
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;

        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        ApplyOnce();
    }
}
