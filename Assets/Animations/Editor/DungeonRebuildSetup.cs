using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：删掉主场景里的副本入口，改成 BossArena 里手动摆的那栋房子；
/// 并把两个场景加进 Build Settings，保证"离开副本"能回到 GameScenes。
/// 删除 Assets/Scenes/.dungeon_rebuild 可重跑。
/// </summary>
[InitializeOnLoad]
public static class DungeonRebuildSetup
{
    const string MainScene = "Assets/Scenes/GameScenes.unity";
    const string ArenaScene = "Assets/Scenes/BossArena.unity";
    const string EnemyPath = "Assets/Perfab/Enemy.prefab";
    const string HousePrefix = "SM_Bld_House_Base_Corner_02";
    const string Marker = "Assets/Scenes/.dungeon_rebuild";

    static DungeonRebuildSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        CleanMainScene();
        SetupArena();
        EnsureBuildSettings();

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);

        Debug.Log("[DUNGEON] 重建完成：主场景已清理，BossArena 入口就绪");
    }

    /// <summary>删掉 GameScenes 里自动生成的入口和刷怪点。</summary>
    static void CleanMainScene()
    {
        if (!File.Exists(MainScene)) return;

        var scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
        bool changed = false;

        foreach (var portal in Object.FindObjectsOfType<DungeonPortal>())
        {
            Object.DestroyImmediate(portal.gameObject);
            changed = true;
        }

        foreach (var transform in Object.FindObjectsOfType<Transform>())
        {
            if (!transform.name.StartsWith("EnemySpawnPoint")) continue;

            Object.DestroyImmediate(transform.gameObject);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DUNGEON] GameScenes 里的入口已删除");
        }
    }

    /// <summary>把 BossArena 里手动摆的房子变成入口。</summary>
    static void SetupArena()
    {
        if (!File.Exists(ArenaScene)) return;

        var scene = EditorSceneManager.OpenScene(ArenaScene, OpenSceneMode.Single);

        GameObject house = null;
        foreach (var transform in Object.FindObjectsOfType<Transform>())
        {
            if (!transform.name.StartsWith(HousePrefix)) continue;

            house = transform.gameObject;
            break;
        }

        if (house == null)
        {
            Debug.LogWarning($"[DUNGEON] BossArena 里没找到 {HousePrefix}");
            return;
        }

        var portal = house.GetComponent<DungeonPortal>();
        if (portal == null) portal = house.AddComponent<DungeonPortal>();

        var spawnName = "EnemySpawnPoint";
        var spawn = GameObject.Find(spawnName);
        if (spawn == null)
        {
            spawn = new GameObject(spawnName);
            // 房子正前方 6 米，稍微抬高避免陷进地面
            spawn.transform.position = house.transform.position + new Vector3(0f, 0.1f, 6f);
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
        so.FindProperty("exitSceneName").stringValue = "GameScenes";
        so.FindProperty("repeatable").boolValue = true;

        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[DUNGEON] BossArena: 入口挂到 {house.name}，刷怪点 {spawn.transform.position}");
    }

    /// <summary>保证两个场景在 Build Settings 里，否则 LoadScene 会失败。</summary>
    static void EnsureBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes;
        bool Has(string path)
        {
            foreach (var entry in scenes)
            {
                if (entry.path == path) return true;
            }

            return false;
        }

        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);

        if (!Has(MainScene)) list.Insert(0, new EditorBuildSettingsScene(MainScene, true));
        if (!Has(ArenaScene)) list.Add(new EditorBuildSettingsScene(ArenaScene, true));

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[DUNGEON] Build Settings 已包含 GameScenes / BossArena");
    }
}
