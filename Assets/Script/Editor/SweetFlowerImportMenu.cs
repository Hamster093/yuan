using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 导入甜甜花与甜甜花种子：复制图片、设为 Sprite、创建 ItemData、追加到 ItemDatabase。
///
/// 产物：
///   Assets/Art/Items/Materials/011.png → mat_011 甜甜花
///   Assets/Art/Items/Materials/012.png → mat_012 甜甜花种子
///
/// 菜单：Tools/素材/导入甜甜花与种子
/// </summary>
public static class SweetFlowerImportMenu
{
    const string ArtFolder = "Assets/Art/Items/Materials";
    const string ItemFolder = "Assets/Data/Items";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    [MenuItem("Tools/素材/导入甜甜花与种子", false, 62)]
    public static void Import()
    {
        EnsureFolder(ArtFolder);
        EnsureFolder(ItemFolder);

        CreateItem("mat_011", "甜甜花", "Assets/UI/甜甜花.png", "野外采集获得的花朵材料。", "011");
        CreateItem("mat_012", "甜甜花种子", "Assets/UI/甜甜花种子.png", "在农田播种用的种子。", "012");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[ITEM] 甜甜花(mat_011) 与 甜甜花种子(mat_012) 已创建并加入物品总表。");
    }

    static void CreateItem(string itemId, string displayName, string sourcePng, string description, string fileBase)
    {
        if (!File.Exists(sourcePng))
        {
            Debug.LogError($"[ITEM] 找不到图片：{sourcePng}");
            return;
        }

        string targetPng = $"{ArtFolder}/{fileBase}.png";

        if (!File.Exists(targetPng))
        {
            AssetDatabase.CopyAsset(sourcePng, targetPng);
            AssetDatabase.Refresh();
        }

        var importer = AssetImporter.GetAtPath(targetPng) as TextureImporter;

        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }

        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(targetPng);
        var path = $"{ItemFolder}/{itemId}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ItemData>(path);

        var item = existing != null ? existing : ScriptableObject.CreateInstance<ItemData>();

        if (existing == null) AssetDatabase.CreateAsset(item, path);

        var so = new SerializedObject(item);
        so.FindProperty("itemId").stringValue = itemId;
        so.FindProperty("displayName").stringValue = displayName;
        so.FindProperty("category").enumValueIndex = (int)ItemData.Category.Material;
        so.FindProperty("rarity").intValue = 1;
        so.FindProperty("maxStack").intValue = 999;
        so.FindProperty("icon").objectReferenceValue = sprite;
        so.FindProperty("description").stringValue = description;
        so.FindProperty("attackBonus").intValue = 0;
        so.FindProperty("enhanceCostBase").intValue = 0;
        so.FindProperty("equipSlot").enumValueIndex = (int)ItemData.EquipSlot.None;
        so.ApplyModifiedPropertiesWithoutUndo();

        AddToDatabase(item);
    }

    static void AddToDatabase(ItemData item)
    {
        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);

        if (database == null)
        {
            Debug.LogError($"[ITEM] 找不到物品总表 {DatabasePath}");
            return;
        }

        var so = new SerializedObject(database);
        var list = so.FindProperty("items");

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == item)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(database);
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }
}
