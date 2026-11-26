using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把 AttackPool 下的攻击片段全部设为 Humanoid，方便挑完直接拖进控制器。
/// 删除 Assets/Animations/.attackpool_rig_done 可重跑。
/// </summary>
[InitializeOnLoad]
public static class AttackPoolImportSetup
{
    const string Root = "Assets/Animations/Katana/AttackPool";
    const string Marker = "Assets/Animations/.attackpool_rig_done";

    static AttackPoolImportSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        int total = 0;
        int changed = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            total++;

            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
            if (importer.animationType == ModelImporterAnimationType.Human) continue;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
            importer.SaveAndReimport();
            changed++;
        }

        Debug.Log($"[ATTACKPOOL] models={total} switchedToHumanoid={changed}");
        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
