using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键修好角色切换：
///   1. 给 Player 预制体补 PlayerCharacterView
///   2. 自动识别 Default Model（带控制器的那层模型）
///   3. 设置 Default Character Id
///   4. 同步角色名册
///
/// 菜单：Tools/角色/修好角色切换（补组件 + 名册）
/// </summary>
public static class PlayerCharacterViewSetupMenu
{
    const string PlayerPrefab = "Assets/Perfab/Player.prefab";
    const string DefaultCharacterId = "character_qianxiao";

    [MenuItem("Tools/角色/修好角色切换（补组件 + 名册）", false, 147)]
    public static void Setup()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefab);

        if (contents == null)
        {
            Debug.LogError($"[CHARACTER] 打不开 {PlayerPrefab}");
            return;
        }

        try
        {
            var view = contents.GetComponent<PlayerCharacterView>();

            if (view == null)
            {
                view = contents.AddComponent<PlayerCharacterView>();
                Debug.Log("[CHARACTER] 已给 Player 添加 PlayerCharacterView");
            }

            // 找默认模型：优先带控制器的 Animator
            Transform model = null;
            Animator chosen = null;

            foreach (var animator in contents.GetComponentsInChildren<Animator>(true))
            {
                if (animator == null) continue;

                if (animator.runtimeAnimatorController == null) continue;

                chosen = animator;
                model = animator.transform;
                break;
            }

            if (model == null)
            {
                Debug.LogWarning("[CHARACTER] 没找到带控制器的 Animator，Default Model 需要你手动指定");
            }

            var so = new SerializedObject(view);

            if (model != null) so.FindProperty("defaultModel").objectReferenceValue = model;

            so.FindProperty("defaultCharacterId").stringValue = DefaultCharacterId;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefab);

            Debug.Log($"[CHARACTER] PlayerCharacterView 就绪：Default Model={(model != null ? model.name : "空")}，"
                      + $"Default Character Id={DefaultCharacterId}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        // 顺带同步名册
        CharacterExtraMenus.SyncRoster();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[CHARACTER] 完成。Play 后按 0 可解锁全部角色（调试），再按 1/2 切换。");
    }
}
