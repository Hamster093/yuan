using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 生成立绘专用动画控制器：Intro（剑花）→ Idle（待机），并接到场景里的渲染台。
///
/// 菜单：Tools/UI/生成立绘动画控制器
/// 生成后可以打开 Assets/Animations/CharacterPreview.controller 自己换片段。
/// </summary>
public static class CharacterPreviewAnimMenu
{
    const string ControllerPath = "Assets/Animations/CharacterPreview.controller";
    const string IdleClipPath = "Assets/Test_Animations/Idle.anim";
    const string IntroClipPath = "Assets/Test_Animations/Skill_A.anim";

    [MenuItem("Tools/UI/生成立绘动画控制器", false, 91)]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("立绘", "请先退出 Play 模式", "好");
            return;
        }

        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        var introClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IntroClipPath);

        if (idleClip == null)
        {
            Debug.LogError($"[PREVIEW] 找不到待机片段 {IdleClipPath}");
            return;
        }

        if (introClip == null)
        {
            Debug.LogWarning($"[PREVIEW] 找不到开场片段 {IntroClipPath}，开场会用待机代替");
            introClip = idleClip;
        }

        // 已存在就删掉重建，避免残留旧状态
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;

        var idleState = machine.AddState("Idle");
        idleState.motion = idleClip;
        idleState.writeDefaultValues = true;

        var introState = machine.AddState("Intro");
        introState.motion = introClip;
        introState.writeDefaultValues = true;

        machine.defaultState = idleState;

        // Intro 播完 → Idle
        var introToIdle = introState.AddTransition(idleState);
        introToIdle.hasExitTime = true;
        introToIdle.exitTime = 1f;
        introToIdle.duration = 0.2f;

        // Idle 自循环（不依赖片段本身是否勾了 Loop）
        var idleLoop = idleState.AddTransition(idleState);
        idleLoop.hasExitTime = true;
        idleLoop.exitTime = 1f;
        idleLoop.duration = 0f;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        AssignToRig(controller);

        Debug.Log($"[PREVIEW] 控制器已生成：{ControllerPath}（Intro={introClip.name} → Idle={idleClip.name}）");
    }

    static void AssignToRig(RuntimeAnimatorController controller)
    {
        var rig = Object.FindObjectOfType<CharacterPreviewRig>(true);
        if (rig == null)
        {
            Debug.LogWarning("[PREVIEW] 场景里没有 CharacterPreview 渲染台，请先跑 Tools/UI/生成立绘渲染台");
            return;
        }

        var so = new SerializedObject(rig);
        so.FindProperty("controller").objectReferenceValue = controller;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(rig);
        Debug.Log("[PREVIEW] 控制器已接到场景里的渲染台");
    }
}
