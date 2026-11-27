using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 主场景 / 测试场景的副本入口一次性配置。

/// <summary>
/// 一次性：把副本入口挂到那栋房子上。
/// 主场景 GameScenes 里没有房子就自动放一栋；BossArena 里你手动摆的那栋也会挂上组件。
/// 删除 Assets/Scenes/.dungeon_portal 可重跑。
/// </summary>
[InitializeOnLoad]
public static class DungeonSceneSetup
{
    const string MainScene = "Assets/Scenes/GameScenes.unity";
    const string ArenaScene = "Assets/Scenes/BossArena.unity";
    const string EnemyPath = "Assets/Perfab/Enemy.prefab";
    const string HousePath = "Assets/PolygonFantasyKingdom/Prefabs/House/SM_Bld_House_Base_Corner_02.prefab";
    const string Marker = "Assets/Scenes/.dungeon_portal";

    static DungeonSceneSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        SetupScene(MainScene, true);
        SetupScene(ArenaScene, false);

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void SetupScene(string scenePath, bool createIfMissing)
    {
        if (!File.Exists(scenePath)) return;

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // 找场景里那栋房子
        GameObject house = null;
        foreach (var transform in Object.FindObjectsOfType<Transform>())
        {
            bool isHouse = transform.name.StartsWith("SM_Bld_House_Base_Corner_02") ||
                           transform.name == "DungeonPortal";

            if (!isHouse) continue;

            house = transform.gameObject;
            break;
        }

        if (house == null && createIfMissing)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HousePath);
            if (prefab == null)
            {
                Debug.LogWarning("[DUNGEON] 找不到房子预制体");
                return;
            }

            house = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            house.transform.position = new Vector3(0f, 0f, 10f);
            Debug.Log($"[DUNGEON] {scene.name} 里没找到房子，已自动放入一栋");
        }

        if (house == null)
        {
            Debug.Log($"[DUNGEON] {scene.name} 里没有房子，跳过");
            return;
        }

        var portal = house.GetComponent<DungeonPortal>();
        if (portal == null) portal = house.AddComponent<DungeonPortal>();

        // 刷怪点：放在房子正前方
        var spawnName = $"EnemySpawnPoint_{scene.name}";
        var spawn = GameObject.Find(spawnName);

        if (spawn == null)
        {
            spawn = new GameObject(spawnName);
            spawn.transform.position = house.transform.position
                                       + house.transform.forward * 5f
                                       + Vector3.up * 0.1f;
        }

        var so = new SerializedObject(portal);
        so.FindProperty("enemyPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPath);

        var points = so.FindProperty("spawnPoints");
        points.arraySize = 1;
        points.GetArrayElementAtIndex(0).objectReferenceValue = spawn.transform;

        so.FindProperty("enemyCount").intValue = 1;
        so.FindProperty("respawnDelay").floatValue = 3f;
        so.FindProperty("interactRadius").floatValue = 4.5f;
        so.FindProperty("visualRoot").objectReferenceValue = house;

        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[DUNGEON] {scene.name}: 入口已挂到 {house.name}，刷怪点 {spawn.transform.position}");
    }
}
