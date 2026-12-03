using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 用大剑包（M_Big_Sword）里的 Humanoid 动画，自动搭一个守岸人用的控制器：
///   Idle / Walk / Run / Jump / Attack1-3 / Dodge / Skill1-2
/// 参数名和千晓保持一致（Speed / IsGrounded / IsJump / Dodge / Attack1-3 / Skill1-2），
/// 代码不用改。生成后你可以逐个替换成更合适的动作。
///
/// 菜单：Tools/角色/生成守岸人控制器（大剑）
/// </summary>
public static class ShorekeeperControllerMenu
{
    const string ClipFolder = "Assets/Grruzam Powerful Sword Animation(Great Sword, Katana)/Animation/M_Big_Sword";
    const string ControllerPath = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";
    const string PlayablePath = "Assets/Data/Characters/Playable_ShouAnRen.asset";

    [MenuItem("Tools/角色/生成守岸人控制器（大剑）", false, 148)]
    public static void Generate()
    {
        var clips = LoadClips();

        if (clips.Count == 0)
        {
            Debug.LogError($"[ANIM] {ClipFolder} 下没有找到可用的动画片段");
            return;
        }

        var idle = Pick(clips, "idle", "idle_to");
        var run = Pick(clips, "run_ver", "run_a", "run_b", "jogging");
        var walk = Pick(clips, "walk_ver", "walkfront", "walk_front");
        var jump = Pick(clips, "jump");
        var dodge = Pick(clips, "dodge", "roll", "evade");
        var skill1 = Pick(clips, "skill_a", "skill_1", "skill");
        var skill2 = Pick(clips, "skill_b", "skill_2");

        var attacks = new List<AnimationClip>();
        foreach (var clip in clips)
        {
            var lower = clip.name.ToLowerInvariant();
            if (!lower.Contains("attack")) continue;
            if (attacks.Contains(clip)) continue;

            attacks.Add(clip);
            if (attacks.Count >= 3) break;
        }

        if (idle == null) idle = clips[0];

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }

        string folder = System.IO.Path.GetDirectoryName(ControllerPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
        {
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;

        // 参数（与千晓一致）
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsJump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

        for (int i = 1; i <= 3; i++)
        {
            controller.AddParameter($"Attack{i}", AnimatorControllerParameterType.Trigger);
        }

        for (int i = 1; i <= 2; i++)
        {
            controller.AddParameter($"Skill{i}", AnimatorControllerParameterType.Trigger);
        }

        var idleState = AddState(machine, "Idle", idle);
        var walkState = AddState(machine, "Walk", walk ?? idle);
        var runState = AddState(machine, "Run", run ?? idle);
        var jumpState = AddState(machine, "Jump", jump ?? idle);
        var dodgeState = AddState(machine, "Dodge", dodge ?? idle);
        var skill1State = AddState(machine, "Skill1", skill1 ?? idle);
        var skill2State = AddState(machine, "Skill2", skill2 ?? idle);

        var attackStates = new List<AnimatorState>();

        for (int i = 0; i < 3; i++)
        {
            var clip = i < attacks.Count ? attacks[i] : idle;
            attackStates.Add(AddState(machine, $"Attack{i + 1}", clip));
        }

        machine.defaultState = idleState;

        // Speed 驱动 Idle ↔ Run/Walk
        var idleToWalk = idleState.AddTransition(walkState);
        idleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0.15f;

        var idleToRun = idleState.AddTransition(runState);
        idleToRun.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Speed");
        idleToRun.hasExitTime = false;
        idleToRun.duration = 0.15f;

        var walkToRun = walkState.AddTransition(runState);
        walkToRun.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Speed");
        walkToRun.hasExitTime = false;
        walkToRun.duration = 0.15f;

        var walkToIdle = walkState.AddTransition(idleState);
        walkToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0.15f;

        var runToWalk = runState.AddTransition(walkState);
        runToWalk.AddCondition(AnimatorConditionMode.Less, 0.5f, "Speed");
        runToWalk.hasExitTime = false;
        runToWalk.duration = 0.15f;

        var runToIdle = runState.AddTransition(idleState);
        runToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        runToIdle.hasExitTime = false;
        runToIdle.duration = 0.15f;

        // 动作：任意状态触发 → 播完回 Idle
        AddTriggerAction(machine, idleState, jumpState, "IsJump");
        AddTriggerAction(machine, idleState, dodgeState, "Dodge");
        AddTriggerAction(machine, idleState, skill1State, "Skill1");
        AddTriggerAction(machine, idleState, skill2State, "Skill2");

        for (int i = 0; i < attackStates.Count; i++)
        {
            AddTriggerAction(machine, idleState, attackStates[i], $"Attack{i + 1}");
        }

        machine.AddAnyStateTransition(dodgeState).AddCondition(AnimatorConditionMode.If, 0f, "Dodge");

        var anyAttack = machine.AddAnyStateTransition(attackStates[0]);
        anyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        AssignToPlayable(controller);

        Debug.Log($"[ANIM] 守岸人控制器已生成：{ControllerPath}\n"
                  + $"  Idle={NameOf(idle)}  Run={NameOf(run)}  Walk={NameOf(walk)}\n"
                  + $"  Jump={NameOf(jump)}  Dodge={NameOf(dodge)}  Skill1={NameOf(skill1)}  Skill2={NameOf(skill2)}\n"
                  + $"  Attack={string.Join(", ", attacks.ConvertAll(a => a.name))}\n"
                  + "动作不合适可以直接在 Animator 里换 Motion。");
    }

    private static void AddTriggerAction(AnimatorStateMachine machine, AnimatorState idle,
        AnimatorState action, string parameter)
    {
        var into = machine.AddAnyStateTransition(action);
        into.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        into.hasExitTime = false;
        into.duration = 0.1f;

        var back = action.AddTransition(idle);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.15f;
    }

    private static AnimatorState AddState(AnimatorStateMachine machine, string name, AnimationClip clip)
    {
        var state = machine.AddState(name);
        state.motion = clip;

        return state;
    }

    private static string NameOf(AnimationClip clip)
    {
        return clip != null ? clip.name : "（无）";
    }

    private static AnimationClip Pick(List<AnimationClip> clips, params string[] keywords)
    {
        foreach (var keyword in keywords)
        {
            foreach (var clip in clips)
            {
                if (clip.name.ToLowerInvariant().Contains(keyword)) return clip;
            }
        }

        return null;
    }

    private static List<AnimationClip> LoadClips()
    {
        var result = new List<AnimationClip>();

        if (!AssetDatabase.IsValidFolder(ClipFolder)) return result;

        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ClipFolder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);

            if (!path.EndsWith(".FBX", System.StringComparison.OrdinalIgnoreCase)) continue;

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    result.Add(clip);
                }
            }
        }

        return result;
    }

    private static void AssignToPlayable(RuntimeAnimatorController controller)
    {
        var character = AssetDatabase.LoadAssetAtPath<PlayableCharacter>(PlayablePath);

        if (character == null)
        {
            Debug.LogWarning($"[ANIM] 找不到 {PlayablePath}，控制器生成好了但没挂上");
            return;
        }

        var so = new SerializedObject(character);
        so.FindProperty("controller").objectReferenceValue = controller;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(character);

        Debug.Log("[ANIM] 已挂到 Playable_ShouAnRen");
    }
}
