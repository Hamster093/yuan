using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 装备系统接线：
/// 1. 把「头像 千xiao.png」设成 Sprite
/// 2. 给 Player.prefab 加 PlayerEquipment，并接好 ItemDatabase / PlayerStats
/// 3. 给 BackpackPanel.prefab 里的两个物品网格设好「已装备」头像
///
/// 菜单：Tools/装备/接线（PlayerEquipment + 已装备标记）
/// </summary>
public static class EquipmentSetupMenu
{
    const string AvatarPath = "Assets/UI/头像 千xiao.png";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";
    const string PlayerPrefabPath = "Assets/Perfab/Player.prefab";
    const string BackpackPrefabPath = "Assets/UI/BackpackPanel.prefab";
    const string EnhancePrefabPath = "Assets/UI/EnhancePanel.prefab";

    [MenuItem("Tools/装备/接线（PlayerEquipment + 已装备标记）", false, 80)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("装备", "请先退出 Play 模式", "好");
            return;
        }

        EnsureSprite(AvatarPath);
        var avatar = AssetDatabase.LoadAssetAtPath<Sprite>(AvatarPath);
        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);

        if (avatar == null) Debug.LogWarning($"[EQUIP] 找不到头像 Sprite：{AvatarPath}");

        SetupPlayer(database);
        SetupGrids(BackpackPrefabPath, avatar);
        SetupGrids(EnhancePrefabPath, avatar);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[EQUIP] 接线完成：Player 有 PlayerEquipment，背包/强化网格已设置已装备头像。");
    }

    static void SetupPlayer(ItemDatabase database)
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (contents == null)
        {
            Debug.LogError($"[EQUIP] 打不开 {PlayerPrefabPath}");
            return;
        }

        try
        {
            var equipment = contents.GetComponent<PlayerEquipment>();
            if (equipment == null) equipment = contents.AddComponent<PlayerEquipment>();

            var stats = contents.GetComponent<PlayerStats>();
            if (stats == null) stats = contents.AddComponent<PlayerStats>();

            var so = new SerializedObject(equipment);
            so.FindProperty("database").objectReferenceValue = database;
            so.FindProperty("stats").objectReferenceValue = stats;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void SetupGrids(string prefabPath, Sprite avatar)
    {
        if (avatar == null || !File.Exists(prefabPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(prefabPath);
        if (contents == null) return;

        try
        {
            foreach (var grid in contents.GetComponentsInChildren<ItemGridView>(true))
            {
                var so = new SerializedObject(grid);
                so.FindProperty("badgeSprite").objectReferenceValue = avatar;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static void EnsureSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[EQUIP] 素材不存在：{path}");
            return;
        }

        if (importer.textureType == TextureImporterType.Sprite &&
            importer.spriteImportMode == SpriteImportMode.Single) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 512;
        importer.SaveAndReimport();
    }
}
