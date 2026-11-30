using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把你抠好的素材批量导入并生成物品数据：
///   桌面素材 → Assets/Art/Items/&lt;分类&gt;/*.png（设为 Sprite）
///   → 生成 ItemData 资产（Assets/Data/Items/）
///   → 追加进 ItemDatabase
///   → 往场景里的 WarehouseInventory 里塞若干份，方便测试背包/装备/强化
///
/// 菜单：Tools/素材/导入抠图素材并生成物品
/// 可重复执行（已存在的物品资产会跳过，不会覆盖你改过的名字/数值）。
/// </summary>
public static class ArtItemImportMenu
{
    const string SourceRoot = @"C:\Users\15815\Desktop\抠图素材";
    const string TargetRoot = "Assets/Art/Items";
    const string ItemFolder = "Assets/Data/Items";
    const string DatabasePath = "Assets/Data/ItemDatabase.asset";

    struct Batch
    {
        public string sourceFolder;
        public string targetFolder;
        public ItemData.Category category;
        public string idPrefix;
        public string displayPrefix;
        public int maxStack;
        public int attackBonus;
    }

    static readonly Batch[] Batches =
    {
        new Batch { sourceFolder = "素材", targetFolder = "Materials", category = ItemData.Category.Material,
                    idPrefix = "mat", displayPrefix = "材料", maxStack = 999 },
        new Batch { sourceFolder = "装备", targetFolder = "Equipment", category = ItemData.Category.Equipment,
                    idPrefix = "equip", displayPrefix = "装备", maxStack = 1, attackBonus = 12 },
        new Batch { sourceFolder = "武器", targetFolder = "Weapons", category = ItemData.Category.Weapon,
                    idPrefix = "weapon", displayPrefix = "武器", maxStack = 1, attackBonus = 40 },
    };

    [MenuItem("Tools/素材/导入抠图素材并生成物品", false, 60)]
    public static void Import()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("导入素材", "请先退出 Play 模式", "好");
            return;
        }

        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
        if (database == null)
        {
            Debug.LogError($"[ART] 找不到 {DatabasePath}，先跑一次数据生成菜单");
            return;
        }

        EnsureFolder("Assets/Art");
        EnsureFolder(TargetRoot);
        EnsureFolder(ItemFolder);

        int imported = 0;
        int created = 0;

        foreach (var batch in Batches)
        {
            string source = Path.Combine(SourceRoot, batch.sourceFolder);
            if (!Directory.Exists(source))
            {
                Debug.LogWarning($"[ART] 源目录不存在，跳过：{source}");
                continue;
            }

            string target = $"{TargetRoot}/{batch.targetFolder}";
            EnsureFolder(target);

            foreach (var file in Directory.GetFiles(source))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga") continue;

                string fileName = Path.GetFileName(file);
                string destPath = $"{target}/{fileName}";

                // 1) 拷贝 + 导入为 Sprite
                if (!File.Exists(destPath))
                {
                    File.Copy(file, destPath);
                    AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceUpdate);
                    imported++;
                }

                ConfigureSprite(destPath);

                // 2) 建物品资产
                string id = $"{batch.idPrefix}_{Path.GetFileNameWithoutExtension(fileName)}";
                string itemPath = $"{ItemFolder}/{batch.idPrefix}_{Path.GetFileNameWithoutExtension(fileName)}.asset";

                var item = AssetDatabase.LoadAssetAtPath<ItemData>(itemPath);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemData>();
                    AssetDatabase.CreateAsset(item, itemPath);

                    var so = new SerializedObject(item);
                    so.FindProperty("itemId").stringValue = id;
                    so.FindProperty("displayName").stringValue = $"{batch.displayPrefix} {Path.GetFileNameWithoutExtension(fileName)}";
                    so.FindProperty("category").enumValueIndex = (int)batch.category;
                    so.FindProperty("rarity").intValue = batch.category == ItemData.Category.Material ? 2 : 4;
                    so.FindProperty("maxStack").intValue = batch.maxStack;
                    so.FindProperty("attackBonus").intValue = batch.attackBonus;
                    so.FindProperty("enhanceCostBase").intValue = batch.category == ItemData.Category.Weapon ? 500 : 300;
                    so.FindProperty("icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(destPath);
                    so.FindProperty("description").stringValue = $"{batch.displayPrefix}：由抠图素材导入的测试物品。";
                    so.ApplyModifiedPropertiesWithoutUndo();

                    created++;
                }

                // 3) 补进总表
                AddToDatabase(database, item);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        int seeded = SeedWarehouse(database);

        Debug.Log($"[ART] 完成：拷贝 {imported} 张图，新建 {created} 个物品，仓库放入 {seeded} 种。");
    }

    static void ConfigureSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        if (importer.textureType == TextureImporterType.Sprite &&
            importer.spriteImportMode == SpriteImportMode.Single) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
    }

    static void AddToDatabase(ItemDatabase database, ItemData item)
    {
        var so = new SerializedObject(database);
        var list = so.FindProperty("items");

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>把每种物品放几份进场景里的仓库，打开面板就能看到。</summary>
    static int SeedWarehouse(ItemDatabase database)
    {
        Inventory warehouse = null;

        foreach (var inventory in Object.FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == "WarehouseInventory") { warehouse = inventory; break; }
        }

        if (warehouse == null)
        {
            Debug.LogWarning("[ART] 场景里没有 WarehouseInventory，跳过放入仓库");
            return 0;
        }

        int count = 0;
        int[] amounts = { 348, 578, 633, 1485, 27700, 66, 486, 482, 258, 180, 140, 185, 1 };

        foreach (var item in database.All)
        {
            if (item == null) continue;
            if (warehouse.CountOf(item.ItemId) > 0) continue;

            int amount = item.MaxStack > 1 ? amounts[count % amounts.Length] : 1;
            warehouse.Add(item, amount);
            count++;
        }

        return count;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string leaf = slash > 0 ? path.Substring(slash + 1) : path;

        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, leaf);
    }
}
