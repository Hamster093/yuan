using System.IO;
using Mirror;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 生成联机敌人预制体：Assets/Resources/Network/NetworkEnemy.prefab
/// 从 Enemy.prefab 复制，加 NetworkIdentity / NetworkTransformReliable / NetworkEnemy。
/// 原始 Enemy.prefab 继续给单机用，不动它。
/// </summary>
public static class NetworkEnemyPrefabBuilder
{
    private const string SourcePath = "Assets/Perfab/Enemy.prefab";
    private const string Folder = "Assets/Resources/Network";
    private const string TargetPath = Folder + "/NetworkEnemy.prefab";

    [MenuItem("Tools/联机/生成联机敌人预制体")]
    public static void Build()
    {
        if (!File.Exists(SourcePath))
        {
            Debug.LogError($"[NETENEMY] 找不到源预制体：{SourcePath}");
            return;
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder(Folder);

        var contents = PrefabUtility.LoadPrefabContents(SourcePath);

        if (contents.GetComponent<NetworkIdentity>() == null)
        {
            contents.AddComponent<NetworkIdentity>();
        }

        var transform = contents.GetComponent<NetworkTransformReliable>();
        if (transform == null) transform = contents.AddComponent<NetworkTransformReliable>();

        transform.syncDirection = SyncDirection.ServerToClient;
        transform.syncInterval = 0.1f;
        transform.syncPosition = true;
        transform.syncRotation = true;
        transform.syncScale = false;
        transform.onlySyncOnChange = true;
        transform.compressRotation = true;
        transform.interpolatePosition = true;
        transform.interpolateRotation = true;

        if (contents.GetComponent<NetworkEnemy>() == null)
        {
            contents.AddComponent<NetworkEnemy>();
        }

        PrefabUtility.SaveAsPrefabAsset(contents, TargetPath);
        PrefabUtility.UnloadPrefabContents(contents);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("联机敌人", "已生成：\n" + TargetPath, "好");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
