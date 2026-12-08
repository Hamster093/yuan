using Mirror;
using UnityEngine;

/// <summary>
/// 把 Resources/Network/NetworkEnemy 注册成可动态生成的网络预制体。
/// 在 LogInScenes 点击 Client/StartHost 之前执行，Mirror 会把 spawnPrefabs 注册到客户端。
/// </summary>
public static class NetworkEnemyPrefabBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        var manager = NetworkManager.singleton;
        if (manager == null) return;

        var prefab = Resources.Load<GameObject>("Network/NetworkEnemy");
        if (prefab == null) return;

        if (!manager.spawnPrefabs.Contains(prefab)) manager.spawnPrefabs.Add(prefab);
    }
}
