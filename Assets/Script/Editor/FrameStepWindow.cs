using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 逐帧调试：暂停 / 单帧 / 慢放，并实时显示当前攻击段、动画进度、
/// ComboQueued 与过渡状态，方便确定连段点和排错。
/// 菜单 Tools/3C/单帧调试。
/// </summary>
public sealed class FrameStepWindow : EditorWindow
{
    [SerializeField] private PlayerCombat combat;

    private double _lastRepaint;

    private static readonly int ComboQueuedHash = Animator.StringToHash("ComboQueued");
    private static readonly int ComboWindowHash = Animator.StringToHash("ComboWindow");
    private static readonly int ComboLateHash = Animator.StringToHash("ComboLate");

    private readonly float[] _openCache = new float[AnimatorComboSetupMenu.MaxAttackStates];
    private readonly float[] _closeCache = new float[AnimatorComboSetupMenu.MaxAttackStates];
    private double _nextComboConfigRefresh;

    [MenuItem("Tools/3C/单帧调试")]
    public static void Open()
    {
        var window = GetWindow<FrameStepWindow>("单帧调试");
        window.minSize = new Vector2(340f, 300f);
    }

    private void OnEnable()
    {
        EditorApplication.update += OnEditorUpdate;
    }

    private void OnDisable()
    {
        EditorApplication.update -= OnEditorUpdate;
    }

    private void OnEditorUpdate()
    {
        if (!EditorApplication.isPlaying) return;

        // 播放中也要刷新进度显示
        if (EditorApplication.timeSinceStartup - _lastRepaint < 0.05) return;

        _lastRepaint = EditorApplication.timeSinceStartup;
        Repaint();
    }

    private void OnGUI()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("进入 Play 模式后才能逐帧调试。", MessageType.Info);
            return;
        }

        if (combat == null) combat = FindObjectOfType<PlayerCombat>();

        combat = (PlayerCombat)EditorGUILayout.ObjectField(
            "Player Combat", combat, typeof(PlayerCombat), true);

        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(EditorApplication.isPaused ? "▶ 继续" : "⏸ 暂停", GUILayout.Height(28f)))
        {
            EditorApplication.isPaused = !EditorApplication.isPaused;
        }

        using (new EditorGUI.DisabledScope(!EditorApplication.isPaused))
        {
            if (GUILayout.Button("⏭ 单帧", GUILayout.Height(28f)))
            {
                EditorApplication.Step();
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        EditorGUILayout.LabelField("速度", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        foreach (var scale in new[] { 0.05f, 0.1f, 0.25f, 0.5f, 1f })
        {
            if (GUILayout.Button($"{scale:0.##}x"))
            {
                Time.timeScale = scale;
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField($"当前 timeScale = {Time.timeScale:0.00}", EditorStyles.miniLabel);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("实时状态", EditorStyles.boldLabel);

        if (combat == null)
        {
            EditorGUILayout.HelpBox("把 Player 上的 PlayerCombat 拖进来", MessageType.Warning);
            return;
        }

        var animator = combat.Animator != null ? combat.Animator : combat.GetComponentInChildren<Animator>();

        int segment = combat.CurrentSegment;
        int skill = combat.CurrentSkill;

        string state = skill > 0
            ? $"技能 {skill}"
            : segment >= 0 ? $"攻击第 {segment + 1} 段" : "待机";

        EditorGUILayout.LabelField("状态", state);
        EditorGUILayout.LabelField("进度 (combat)", combat.CurrentStateProgress.ToString("0.000"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("动作预览", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("DashAttack")) combat.DebugPlayDashAttack();
                if (GUILayout.Button("Skill1")) combat.DebugPlaySkill(1);
                if (GUILayout.Button("Skill2")) combat.DebugPlaySkill(2);
                if (GUILayout.Button("UpperAttack")) combat.DebugPlayUpperAttack();
            }
        }

        EditorGUILayout.Space();

        // ── 动画器 ──
        EditorGUILayout.LabelField("动画器", EditorStyles.boldLabel);

        EditorGUILayout.LabelField(
            "控制器",
            animator == null
                ? "无"
                : animator.runtimeAnimatorController != null
                    ? animator.runtimeAnimatorController.name
                    : "无控制器");

        EditorGUILayout.LabelField(
            "动画器连段",
            combat.AnimatorDrivenCombo
                ? $"开（段数 {combat.AnimatorComboSegmentCount}）"
                : "关");

        if (combat.AnimatorDrivenCombo && combat.AnimatorComboSegmentCount <= 0)
        {
            EditorGUILayout.HelpBox(
                "Animator Combo Segment Count = 0：代码不会置 ComboQueued，连段仍走旧的代码进度。"
                + "改成 1，或跑 Tools/战斗/动画器连段 同步。",
                MessageType.Error);
        }

        if (animator != null)
        {
            var current = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.GetNextAnimatorStateInfo(0);
            bool inTransition = animator.IsInTransition(0);

            EditorGUILayout.LabelField("当前 clip", ClipName(animator, false));
            EditorGUILayout.LabelField("归一化时间", current.normalizedTime.ToString("0.000"));
            EditorGUILayout.LabelField("是否过渡中", inTransition ? $"是（{current.normalizedTime:0.000} → {next.normalizedTime:0.000}）" : "否");

            if (inTransition)
            {
                EditorGUILayout.LabelField("下一 clip", ClipName(animator, true));
                EditorGUILayout.LabelField("下一归一化时间", next.normalizedTime.ToString("0.000"));
            }

            EditorGUILayout.LabelField("ComboQueued", BoolText(animator, ComboQueuedHash));
            EditorGUILayout.LabelField("ComboWindow", BoolText(animator, ComboWindowHash));
            EditorGUILayout.LabelField("ComboLate", BoolText(animator, ComboLateHash));
            EditorGUILayout.LabelField(
                "代码记录",
                $"Queued {(combat.AnimatorComboQueued ? "True" : "False")}"
                + $" / Pending {(combat.AnimatorComboLatePending ? "True" : "False")}"
                + $" / Late {(combat.AnimatorComboLate ? "True" : "False")}");
        }

        EditorGUILayout.Space();
        DrawComboPoints(segment);

        EditorGUILayout.Space();

        var melee = combat.GetComponent<MeleeAttack>();
        if (melee != null)
        {
            EditorGUILayout.LabelField("伤害结算 (Hit At)", melee.HitProgress.ToString("0.00"));
        }

        EditorGUILayout.LabelField("判定", "选中 Player 看 Scene 视图 Gizmo");
    }

    /// <summary>显示这一段的窗口配置和过渡条件（窗口值每秒刷新一次，避免每帧读 prefab）。</summary>
    private void DrawComboPoints(int segment)
    {
        if (segment < 0) return;
        if (segment >= _openCache.Length) return;

        if (EditorApplication.timeSinceStartup > _nextComboConfigRefresh)
        {
            _nextComboConfigRefresh = EditorApplication.timeSinceStartup + 1.0;
            AnimatorComboSetupMenu.ReadPrefabValues(_openCache, _closeCache);
        }

        int defaultIndex = Mathf.Min(segment, AnimatorComboSetupMenu.DefaultOpenAt.Length - 1);

        float openAt = _openCache[segment] > 0f
            ? _openCache[segment]
            : AnimatorComboSetupMenu.DefaultOpenAt[defaultIndex];

        float closeAt = _closeCache[segment] > openAt
            ? _closeCache[segment]
            : Mathf.Clamp01(openAt + 0.16f);

        EditorGUILayout.LabelField("最早连段点 / 最晚", $"{openAt:0.000} / {closeAt:0.000}");

        var controller = AnimatorComboSetupMenu.LoadController();

        if (controller == null) return;

        var machine = controller.layers[0].stateMachine;
        var from = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(segment));
        var next = segment < AnimatorComboSetupMenu.MaxSegments
            ? AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(segment + 1))
            : null;
        var start = AnimatorComboSetupMenu.FindState(machine, AnimatorComboSetupMenu.StateName(0));

        if (from == null) return;

        var chain = AnimatorComboSetupMenu.FindTransitionTo(from, next);
        var restart = AnimatorComboSetupMenu.FindTransitionTo(from, start);

        EditorGUILayout.LabelField(
            "连段 / 回 Attack1 混合",
            $"{(chain != null ? chain.duration : 0f):0.00}s / {(restart != null ? restart.duration : 0f):0.00}s");

        if (next != null
            && (chain == null
                || !HasCondition(chain, AnimatorComboSetupMenu.ParameterName)
                || !HasCondition(chain, AnimatorComboSetupMenu.WindowParameterName)))
        {
            EditorGUILayout.HelpBox(
                "连段过渡条件应为 If ComboQueued + If ComboWindow，且不要勾 Has Exit Time。",
                MessageType.Warning);
        }

        if (restart == null || !HasCondition(restart, AnimatorComboSetupMenu.LateParameterName))
        {
            EditorGUILayout.HelpBox(
                "过最晚点回 Attack1 的过渡条件应为 If ComboLate，且不要勾 Has Exit Time。",
                MessageType.Warning);
        }
    }

    private static string BoolText(Animator animator, int hash)
    {
        bool? value = ReadBool(animator, hash);

        if (!value.HasValue) return "（控制器没有这个 Bool）";

        return value.Value ? "True" : "False";
    }

    private static bool HasCondition(AnimatorStateTransition transition, string parameterName)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == parameterName) return true;
        }

        return false;
    }

    private static string ClipName(Animator animator, bool next)
    {
        var clips = next ? animator.GetNextAnimatorClipInfo(0) : animator.GetCurrentAnimatorClipInfo(0);

        if (clips == null || clips.Length == 0) return "（无）";

        var clip = clips[0].clip;

        return clip != null ? clip.name : "（无）";
    }

    private static bool? ReadBool(Animator animator, int hash)
    {
        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash != hash) continue;
            if (parameter.type != AnimatorControllerParameterType.Bool) return null;

            return animator.GetBool(hash);
        }

        return null;
    }

    private void OnDestroy()
    {
        // 退出时恢复速度，避免留下 0.05x
        if (EditorApplication.isPlaying) Time.timeScale = 1f;
    }
}
