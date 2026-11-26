using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 一次性：给 KatanaController 补上 Skill1 / Skill2 两个状态（缺哪个补哪个）。
/// 只新增，不覆盖你已有的改动。
/// 删除 Assets/Animations/.katana_skill_states 可重跑。
/// </summary>
[InitializeOnLoad]
public static class SkillStateBuilder
{
    const string ControllerPath = "Assets/Animations/Katana/KatanaController.controller";
    const string Marker = "Assets/Animations/.katana_skill_states";

    static readonly (string state, string fbx)[] Skills =
    {
        ("Skill1", "Assets/Animations/Katana/Skill/M_katana_Blade@Skill_A.FBX"),
        ("Skill2", "Assets/Animations/Katana/Skill/M_katana_Blade@Skill_B.FBX"),
    };

    static SkillStateBuilder()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogWarning("[SKILL] 找不到控制器");
            return;
        }

        var machine = controller.layers[0].stateMachine;

        var locomotion = machine.states
            .Select(s => s.state)
            .FirstOrDefault(s => s.name == "Locomotion");

        if (locomotion == null)
        {
            Debug.LogWarning("[SKILL] 控制器里没有 Locomotion 状态");
            return;
        }

        int added = 0;

        foreach (var skill in Skills)
        {
            bool exists = machine.states.Any(s => s.state.name == skill.state);
            if (exists) continue;

            var clip = AssetDatabase.LoadAllAssetsAtPath(skill.fbx)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));

            if (clip == null)
            {
                Debug.LogWarning("[SKILL] 找不到片段: " + skill.fbx);
                continue;
            }

            var state = machine.AddState(skill.state);
            state.motion = clip;
            state.writeDefaultValues = true;

            var back = state.AddTransition(locomotion);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.15f;

            added++;
        }

        if (added > 0)
        {
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        Debug.Log($"[SKILL] added={added} states");
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
