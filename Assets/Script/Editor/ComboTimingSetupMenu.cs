using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 连段节奏接线（代码驱动）：
///   1. 把实测的连段切换点写进 PlayerCombat.comboOpenAt
///   2. 删掉控制器里 AttackN → AttackN+1 的自动过渡（只保留 AttackN → Idle）
///      —— 但动画器驱动的连段过渡（条件带 ComboQueued）会保留，不能被这里删掉
///
/// 菜单：Tools/战斗/应用连段切换时间
/// </summary>
public static class ComboTimingSetupMenu
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";

    /// <summary>实测值：Attack1→2、2→3、3→4、4→5、5→6、6→7。</summary>
    static readonly float[] Timings = { 0.44f, 0.45f, 0.52f, 0.13f, 0.25f, 0.63f };

    static readonly string[] Controllers =
    {
        "Assets/Animations/Katana/QianXiaoController.controller",
        "Assets/Animations/Shorekeeper/ShorekeeperController.controller",
    };

    [MenuItem("Tools/战斗/应用连段切换时间", false, 161)]
    public static void Apply()
    {
        ApplyTimings();
        RemoveAutoChainTransitions();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[COMBO] 已写入连段切换时间：{string.Join(" / ", Timings)}（按段索引 1→2、2→3 …）");
    }

    private static void ApplyTimings()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        if (contents == null)
        {
            Debug.LogError($"[COMBO] 打不开 {PlayerPrefab}");
            return;
        }

        try
        {
            var combat = contents.GetComponent<PlayerCombat>();

            if (combat == null)
            {
                Debug.LogError("[COMBO] Player 上没有 PlayerCombat");
                return;
            }

            var so = new SerializedObject(combat);
            var array = so.FindProperty("comboOpenAt");

            array.arraySize = Timings.Length;

            for (int i = 0; i < Timings.Length; i++)
            {
                array.GetArrayElementAtIndex(i).floatValue = Timings[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>删掉 AttackN → AttackN+1 的自动过渡，避免和代码抢切状态。</summary>
    private static void RemoveAutoChainTransitions()
    {
        int removed = 0;

        foreach (var path in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);

            if (controller == null) continue;

            var machine = controller.layers[0].stateMachine;

            foreach (var child in machine.states)
            {
                var state = child.state;

                if (state == null) continue;
                if (!state.name.StartsWith("Attack")) continue;

                var transitions = new List<AnimatorStateTransition>(state.transitions);

                foreach (var transition in transitions)
                {
                    var destination = transition.destinationState;

                    if (destination == null) continue;
                    if (!destination.name.StartsWith("Attack")) continue;

                    // 动画器驱动的连段过渡要留着，删了就连段失效
                    if (HasCondition(transition, AnimatorComboSetupMenu.ParameterName))
                    {
                        Debug.Log($"[COMBO] 保留动画器连段过渡：{state.name} → {destination.name}（{path}）");
                        continue;
                    }

                    state.RemoveTransition(transition);
                    removed++;

                    Debug.Log($"[COMBO] 删除自动过渡：{state.name} → {destination.name}（{path}）");
                }
            }

            EditorUtility.SetDirty(controller);
        }

        Debug.Log($"[COMBO] 共删除 {removed} 条 Attack→Attack 自动过渡");
    }

    /// <summary>过渡条件里有没有用到指定参数。</summary>
    private static bool HasCondition(AnimatorStateTransition transition, string parameterName)
    {
        foreach (var condition in transition.conditions)
        {
            if (condition.parameter == parameterName) return true;
        }

        return false;
    }
}
