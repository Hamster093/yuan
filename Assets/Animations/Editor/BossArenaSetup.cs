using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性：新建一个空旷的测试场景（一块大地面 + 平行光 + 玩家 + 敌人），
/// 后续可直接复用为 Boss 战副本。
/// 删除 Assets/Scenes/.boss_arena 可重跑。
/// </summary>
[InitializeOnLoad]
public static class BossArenaSetup
{
    const string ScenePath = "Assets/Scenes/BossArena.unity";
    const string Marker = "Assets/Scenes/.boss_arena";

    static BossArenaSetup()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 地面：默认 Plane 是 10x10，缩放 10 倍 → 100x100 米
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(10f, 1f, 10f);
        ground.GetComponent<Renderer>().sharedMaterial = AssetDatabase
            .GetBuiltinExtraResource<Material>("Default-Diffuse.mat");

        // 平行光
        var lightGo = new GameObject("Directional Light");
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;

        // 出生点标记
        var playerSpawn = new GameObject("PlayerSpawn").transform;
        playerSpawn.position = new Vector3(0f, 0.1f, -4f);

        var enemySpawn = new GameObject("EnemySpawn").transform;
        enemySpawn.position = new Vector3(0f, 0f, 6f);

        // 玩家：放在出生点
        const string playerPrefab = "Assets/Perfab/Player.prefab";
        if (File.Exists(playerPrefab))
        {
            var instance = PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(playerPrefab)) as GameObject;

            if (instance != null)
            {
                instance.transform.position = playerSpawn.position;
                instance.transform.rotation = Quaternion.identity;
            }
        }

        // 敌人
        const string enemyPrefab = "Assets/Perfab/Enemy.prefab";
        if (File.Exists(enemyPrefab))
        {
            var instance = PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(enemyPrefab)) as GameObject;

            if (instance != null)
            {
                instance.transform.position = enemySpawn.position;
            }
        }

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        Debug.Log("[ARENA] 场景已创建: " + ScenePath);

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
