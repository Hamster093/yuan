using UnityEditor;
using UnityEngine;

/// <summary>
/// 敌人动作调试面板：暂停 AI、强制切状态、逐段播放攻击，方便在 Play 模式里逐个看动作。
/// 菜单 Tools/3C/敌人调试。
/// </summary>
public sealed class EnemyDebugWindow : EditorWindow
{
    private EnemyController _enemy;
    private double _lastRepaint;

    [MenuItem("Tools/3C/敌人调试")]
    public static void Open()
    {
        var window = GetWindow<EnemyDebugWindow>("敌人调试");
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
        if (EditorApplication.timeSinceStartup - _lastRepaint < 0.1) return;

        _lastRepaint = EditorApplication.timeSinceStartup;
        Repaint();
    }

    private void OnGUI()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("进入 Play 模式后使用。", MessageType.Info);
            return;
        }

        if (_enemy == null) _enemy = FindObjectOfType<EnemyController>();

        _enemy = (EnemyController)EditorGUILayout.ObjectField(
            "Enemy", _enemy, typeof(EnemyController), true);

        if (_enemy == null)
        {
            EditorGUILayout.HelpBox("把场景里的敌人拖进来。", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("状态", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("当前状态", _enemy.CurrentState.ToString());
        EditorGUILayout.LabelField("AI", _enemy.AiEnabled ? "运行中" : "已暂停");
        EditorGUILayout.LabelField("距玩家", _enemy.DistanceToPlayer.ToString("0.00") + " m");
        EditorGUILayout.LabelField("攻击冷却", _enemy.CooldownRemaining.ToString("0.00") + " s");

        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(_enemy.AiEnabled ? "⏸ 暂停 AI" : "▶ 恢复 AI", GUILayout.Height(26f)))
        {
            _enemy.SetAiEnabled(!_enemy.AiEnabled);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("强制状态", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Patrol")) _enemy.ForceState(EnemyController.State.Patrol);
        if (GUILayout.Button("Chase")) _enemy.ForceState(EnemyController.State.Chase);
        if (GUILayout.Button("Combat")) _enemy.ForceState(EnemyController.State.Combat);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Search")) _enemy.ForceState(EnemyController.State.Search);
        if (GUILayout.Button("Return")) _enemy.ForceState(EnemyController.State.Return);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("动作", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Attack1")) _enemy.ForceAttack(1);
        if (GUILayout.Button("Attack2")) _enemy.ForceAttack(2);
        if (GUILayout.Button("Attack3")) _enemy.ForceAttack(3);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Damage")) _enemy.ForceDamage();
        if (GUILayout.Button("Death")) _enemy.ForceDeath();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "建议流程：先「暂停 AI」，再把 Scene 视图对准敌人（选中后按 F 框选），" +
            "然后逐个点动作按钮观察。",
            MessageType.Info);
    }
}
