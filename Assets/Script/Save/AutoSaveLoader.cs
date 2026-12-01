using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 存档驱动：进入第一个场景时自动读档（如果存在），
/// 之后切场景靠 PlayerProgress / WorldState 保持。
///
/// 想从零开始就删存档：Tools/存档/删除存档。
/// </summary>
public static class AutoSaveLoader
{
    private static bool _handledFirstScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        TryLoadOnFirstScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryLoadOnFirstScene();
    }

    private static void TryLoadOnFirstScene()
    {
        if (_handledFirstScene) return;

        _handledFirstScene = true;

        EnsureQuitSaver();

        if (!SaveSystem.Exists())
        {
            Debug.Log("[SAVE] 没有存档，按新游戏开始");
            return;
        }

        var data = SaveSystem.Load();
        if (data == null)
        {
            Debug.LogWarning("[SAVE] 存档读取失败，按新游戏开始");
            return;
        }

        SaveSystem.Apply(data);

        // 读档后把运行时状态同步到静态缓存，保证后续切场景不丢
        PlayerProgress.Restore(data.gold, data.level, data.equipped);
        WorldState.Restore(data.inventory, data.warehouse, data.quests, data.unlockedAnchors);

        Debug.Log("[SAVE] 已自动读取存档");
    }

    /// <summary>退出游戏时自动写盘，避免玩家忘了点保存。</summary>
    private static void EnsureQuitSaver()
    {
        if (Object.FindObjectOfType<AutoSaveOnExit>() != null) return;

        var go = new GameObject("[AutoSave]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<AutoSaveOnExit>();
    }
}

/// <summary>退出时保存一次。</summary>
public sealed class AutoSaveOnExit : MonoBehaviour
{
    private void OnApplicationQuit()
    {
        if (SaveSystem.Save(SaveSystem.Capture()))
        {
            Debug.Log("[SAVE] 退出前已自动保存");
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;

        SaveSystem.Save(SaveSystem.Capture());
    }
}
