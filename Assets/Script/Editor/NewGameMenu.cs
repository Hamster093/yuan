using UnityEditor;
using UnityEngine;

/// <summary>
/// 新档管理：删存档的同时清掉内存里的静态缓存。
///
/// 为什么需要它：删了文件但静态缓存（PlayerProgress / WorldState）还在，
/// 而且退出时 AutoSaveOnExit 会再写一次，导致"删了存档金币还是老样子"。
///
/// 菜单：Tools/存档/开始新档（删除存档并清空内存状态）
/// </summary>
public static class NewGameMenu
{
    /// <summary>调试用初始金币。</summary>
    public const int StartingGold = 9999999;

    [MenuItem("Tools/存档/开始新档（删除存档并清空内存状态）", false, 41)]
    public static void NewGame()
    {
        bool deleted = SaveSystem.Delete();

        PlayerProgress.Reset();
        WorldState.Reset();

        Debug.Log($"[NEWGAME] 存档已删除={deleted}，内存状态已清空。"
                  + (EditorApplication.isPlaying
                      ? "当前处于 Play：请停止 Play 再重新运行，否则退出时会写回旧数据。"
                      : "现在运行 Play 就是全新档。"));
    }

    /// <summary>把 Player 预制体里的初始金币改大（Prefab 上存的值会覆盖代码默认值）。</summary>
    [MenuItem("Tools/存档/把初始金币设为 9999999", false, 42)]
    public static void SetStartingGold()
    {
        const string playerPath = "Assets/Perfab/Player.prefab";

        var contents = PrefabUtility.LoadPrefabContents(playerPath);
        if (contents == null)
        {
            Debug.LogError($"[NEWGAME] 打不开 {playerPath}");
            return;
        }

        try
        {
            var wallet = contents.GetComponent<PlayerWallet>();
            if (wallet == null)
            {
                Debug.LogError("[NEWGAME] Player 上没有 PlayerWallet");
                return;
            }

            var so = new SerializedObject(wallet);
            so.FindProperty("gold").intValue = StartingGold;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, playerPath);

            Debug.Log($"[NEWGAME] Player 预制体初始金币已设为 {StartingGold}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
