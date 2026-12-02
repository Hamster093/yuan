using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 只增不删的世界标记：目前记录"哪些宝箱已经开过"。
/// 存进存档，读档后开过的宝箱不会再出现。
/// </summary>
public static class WorldFlags
{
    private static readonly HashSet<string> OpenedChests = new HashSet<string>();

    public static bool IsChestOpened(string chestId)
    {
        return !string.IsNullOrEmpty(chestId) && OpenedChests.Contains(chestId);
    }

    public static void MarkChestOpened(string chestId)
    {
        if (string.IsNullOrEmpty(chestId)) return;

        OpenedChests.Add(chestId);
    }

    public static List<string> SnapshotChests()
    {
        return new List<string>(OpenedChests);
    }

    public static void LoadChests(List<string> ids)
    {
        OpenedChests.Clear();

        if (ids == null) return;

        foreach (var id in ids)
        {
            if (!string.IsNullOrEmpty(id)) OpenedChests.Add(id);
        }
    }

    public static void Reset()
    {
        OpenedChests.Clear();
    }
}
