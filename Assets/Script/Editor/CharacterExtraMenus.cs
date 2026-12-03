using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 角色配置的补充工具：
///   1. 同步角色名册：扫描 Assets/Data/Characters 下所有 PlayableCharacter，写进 Resources/CharacterRoster
///   2. 为守岸人复制一份控制器（结构照抄千晓，动作自己换）
///
/// 菜单在 Tools/角色/ 下。
/// </summary>
public static class CharacterExtraMenus
{
    const string CharacterFolder = "Assets/Data/Characters";
    const string RosterPath = "Assets/Resources/CharacterRoster.asset";
    const string SourceController = "Assets/Animations/Katana/QianXiaoController.controller";
    const string TargetController = "Assets/Animations/Shorekeeper/ShorekeeperController.controller";

    /// <summary>
    /// 重建名册：先删掉可能损坏的 Resources/CharacterRoster.asset，再重新生成。
    /// 之前 CharacterRosterAsset 类写在别的文件里，导致资产变成 Missing script，需要重建。
    /// </summary>
    [MenuItem("Tools/角色/重建角色名册（修复 Missing script）", false, 143)]
    public static void RebuildRoster()
    {
        if (AssetDatabase.LoadAssetAtPath<CharacterRosterAsset>(RosterPath) != null)
        {
            AssetDatabase.DeleteAsset(RosterPath);
        }
        else
        {
            // 资产存在但脚本缺失时，LoadAsset 返回 null，直接按路径删
            if (System.IO.File.Exists(RosterPath)) AssetDatabase.DeleteAsset(RosterPath);
        }

        AssetDatabase.Refresh();
        SyncRoster();
    }
    [MenuItem("Tools/角色/同步角色名册", false, 141)]
    public static void SyncRoster()
    {
        var characters = new List<PlayableCharacter>();

        if (AssetDatabase.IsValidFolder(CharacterFolder))
        {
            foreach (var guid in AssetDatabase.FindAssets("t:PlayableCharacter", new[] { CharacterFolder }))
            {
                var character = AssetDatabase.LoadAssetAtPath<PlayableCharacter>(AssetDatabase.GUIDToAssetPath(guid));
                if (character != null) characters.Add(character);
            }
        }

        characters.Sort((a, b) => string.Compare(a.CharacterId, b.CharacterId, System.StringComparison.Ordinal));

        if (characters.Count == 0)
        {
            Debug.LogError($"[ROSTER] {CharacterFolder} 下没有 PlayableCharacter 资产");
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            System.IO.Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();
        }

        var existing = AssetDatabase.LoadAssetAtPath<CharacterRosterAsset>(RosterPath);
        var roster = existing != null ? existing : ScriptableObject.CreateInstance<CharacterRosterAsset>();

        if (existing == null) AssetDatabase.CreateAsset(roster, RosterPath);

        var so = new SerializedObject(roster);
        var list = so.FindProperty("characters");
        list.arraySize = characters.Count;

        for (int i = 0; i < characters.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = characters[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(roster);
        AssetDatabase.SaveAssets();

        Debug.Log($"[ROSTER] 名册已同步：{characters.Count} 个角色 → {RosterPath}");
    }

    [MenuItem("Tools/角色/复制千晓控制器给守岸人（覆盖）", false, 142)]
    public static void CopyController()
    {
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SourceController) == null)
        {
            Debug.LogError($"[ROSTER] 找不到源控制器 {SourceController}");
            return;
        }

        string folder = System.IO.Path.GetDirectoryName(TargetController).Replace('\\', '/');

        if (!AssetDatabase.IsValidFolder(folder))
        {
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        // 覆盖：先删旧的（里面可能是自动生成的平铺状态机）
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(TargetController) != null)
        {
            AssetDatabase.DeleteAsset(TargetController);
        }

        if (!AssetDatabase.CopyAsset(SourceController, TargetController))
        {
            Debug.LogError("[ROSTER] 复制控制器失败");
            return;
        }

        AssetDatabase.Refresh();

        // 复制后把内部名字改掉，避免两个控制器同名
        var copied = AssetDatabase.LoadAssetAtPath<AnimatorController>(TargetController);

        if (copied != null)
        {
            copied.name = "ShorekeeperController";
            EditorUtility.SetDirty(copied);
        }

        AssignToShouAnRen(copied);

        Debug.Log("[ROSTER] 已把千晓控制器（含混合树）整份复制为 ShorekeeperController。\n"
                  + "接下来打开它，把各状态和混合树里的 Motion 换成 M_Big_Sword 的动作；\n"
                  + "参数名（Speed/IsGrounded/IsJump/Dodge/Attack1-3/Skill1-2）保持不变，代码不用改。");
    }

    static void AssignToShouAnRen(AnimatorController controller)
    {
        var character = AssetDatabase.LoadAssetAtPath<PlayableCharacter>($"{CharacterFolder}/Playable_ShouAnRen.asset");

        if (character == null)
        {
            Debug.LogWarning($"[ROSTER] 找不到 Playable_ShouAnRen，控制器已生成但没挂上");
            return;
        }

        var so = new SerializedObject(character);
        so.FindProperty("controller").objectReferenceValue = controller;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(character);
        AssetDatabase.SaveAssets();
    }
}
