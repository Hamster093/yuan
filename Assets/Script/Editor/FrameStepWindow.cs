using UnityEditor;
using UnityEngine;

/// <summary>
/// 逐帧调试：暂停 / 单帧 / 慢放，并实时显示当前攻击段与进度，
/// 方便确定拖尾、刀光这类"按动画进度触发"的参数。
/// 菜单 Tools/3C/单帧调试。
/// </summary>
public sealed class FrameStepWindow : EditorWindow
{
    [SerializeField] private PlayerCombat combat;
    private double _lastRepaint;

    [MenuItem("Tools/3C/单帧调试")]
    public static void Open()
    {
        var window = GetWindow<FrameStepWindow>("单帧调试");
        window.minSize = new Vector2(320f, 240f);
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

        int segment = combat.CurrentSegment;
        int skill = combat.CurrentSkill;

        string state = skill > 0
            ? $"技能 {skill}"
            : segment >= 0 ? $"攻击第 {segment + 1} 段" : "待机";

        EditorGUILayout.LabelField("状态", state);
        EditorGUILayout.LabelField("进度", combat.CurrentStateProgress.ToString("0.000"));

        EditorGUILayout.Space();

        var melee = combat.GetComponent<MeleeAttack>();
        if (melee != null)
        {
            EditorGUILayout.LabelField("伤害结算 (Hit At)", melee.HitProgress.ToString("0.00"));
        }

        EditorGUILayout.LabelField("判定", "选中 Player 看 Scene 视图 Gizmo");
    }

    private void OnDestroy()
    {
        // 退出时恢复速度，避免留下 0.05x
        if (EditorApplication.isPlaying) Time.timeScale = 1f;
    }
}
