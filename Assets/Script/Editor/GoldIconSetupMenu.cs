using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把金币素材复制到 Resources 并设成 Sprite，供 GoldToast 运行时读取。
///
/// 源图：Assets/UI/Unity透明金币素材生成 (1).png
/// 目标：Assets/Resources/UI/gold_icon.png
///
/// 菜单：Tools/UI/准备金币图标
/// </summary>
public static class GoldIconSetupMenu
{
    const string SourcePath = "Assets/UI/Unity透明金币素材生成 (1).png";
    const string TargetFolder = "Assets/Resources/UI";
    const string TargetPath = TargetFolder + "/gold_icon.png";

    [MenuItem("Tools/UI/准备金币图标", false, 93)]
    public static void Prepare()
    {
        if (!File.Exists(SourcePath))
        {
            Debug.LogError($"[GOLD] 找不到源图：{SourcePath}");
            return;
        }

        if (!Directory.Exists(TargetFolder)) Directory.CreateDirectory(TargetFolder);

        if (File.Exists(TargetPath))
        {
            Debug.Log("[GOLD] 目标已存在，仅重新设置导入参数");
        }
        else
        {
            AssetDatabase.CopyAsset(SourcePath, TargetPath);
            AssetDatabase.Refresh();
        }

        var importer = AssetImporter.GetAtPath(TargetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[GOLD] 无法读取导入设置：{TargetPath}");
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 256;
        importer.SaveAndReimport();

        AssetDatabase.SaveAssets();

        Debug.Log($"[GOLD] 金币图标已就绪：{TargetPath}");
    }
}
