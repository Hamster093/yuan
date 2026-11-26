using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 Assets/Animations/Katana 下的所有 FBX 设为 Humanoid，
/// 让 Unity 自动生成 Avatar（这些是纯动画文件，没有网格）。
/// 删除 Assets/Animations/.katana_rig_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class KatanaImportSetup
{
    const string Root = "Assets/Animations/Katana";
    const string Marker = "Assets/Animations/.katana_rig_done";

    static KatanaImportSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        int total = 0;
        int changed = 0;
        int failed = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            total++;

            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            {
                failed++;
                continue;
            }

            // 武器模型没有骨骼，设成人形只会得到一个无效 Avatar
            if (path.Contains("/Weapon/"))
            {
                if (importer.animationType != ModelImporterAnimationType.None)
                {
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.SaveAndReimport();
                }
                continue;
            }

            if (importer.animationType == ModelImporterAnimationType.Human) continue;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
            importer.SaveAndReimport();
            changed++;
        }

        Debug.Log($"[KATANA] models={total} switchedToHumanoid={changed} failed={failed}");
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
