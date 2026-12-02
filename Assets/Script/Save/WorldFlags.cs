using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>采集物冷却状态（存档用）。</summary>
[Serializable]
public sealed class GatherState
{
    public string id;
    public long readyAtUtcTicks;
}

/// <summary>
/// 只增不删的世界标记：
///   - 哪些宝箱已经开过
///   - 采集物什么时候能再次采集
///
/// 都随存档保存，读档后不会"宝箱复活 / 采集物立刻刷新"。
/// </summary>
public static class WorldFlags
{
    private static readonly HashSet<string> OpenedChests = new HashSet<string>();
    private static readonly Dictionary<string, long> GatherReadyUtc = new Dictionary<string, long>();

    // ---------------------------------------------------------------- 宝箱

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

    // ---------------------------------------------------------------- 采集物

    /// <summary>还有多少秒才能再采；没有记录或已到时间返回 0。</summary>
    public static float GatherCooldownLeft(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId)) return 0f;
        if (!GatherReadyUtc.TryGetValue(nodeId, out var ticks)) return 0f;

        long now = DateTime.UtcNow.Ticks;
        if (ticks <= now) return 0f;

        return (float)new TimeSpan(ticks - now).TotalSeconds;
    }

    public static void MarkGathered(string nodeId, float seconds)
    {
        if (string.IsNullOrEmpty(nodeId)) return;

        GatherReadyUtc[nodeId] = DateTime.UtcNow.AddSeconds(Mathf.Max(0f, seconds)).Ticks;
    }

    public static List<GatherState> SnapshotGather()
    {
        var list = new List<GatherState>();

        foreach (var pair in GatherReadyUtc)
        {
            list.Add(new GatherState { id = pair.Key, readyAtUtcTicks = pair.Value });
        }

        return list;
    }

    public static void LoadGather(List<GatherState> states)
    {
        GatherReadyUtc.Clear();

        if (states == null) return;

        foreach (var state in states)
        {
            if (state == null || string.IsNullOrEmpty(state.id)) continue;

            GatherReadyUtc[state.id] = state.readyAtUtcTicks;
        }
    }

    // ---------------------------------------------------------------- 重置

    public static void Reset()
    {
        OpenedChests.Clear();
        GatherReadyUtc.Clear();
    }
}
