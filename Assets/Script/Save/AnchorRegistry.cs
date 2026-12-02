using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 传送锚点登记表：谁解锁了、怎么存读、怎么传送。
/// 锚点自己负责"进入范围解锁"，这里只管状态与传送。
/// </summary>
public static class AnchorRegistry
{
    private static readonly Dictionary<string, TeleportAnchor> Anchors = new Dictionary<string, TeleportAnchor>();
    private static readonly HashSet<string> Unlocked = new HashSet<string>();

    /// <summary>有锚点完成传送后触发（用于让其它锚点重置交互状态）。</summary>
    public static event Action<TeleportAnchor> TeleportPerformed;

    /// <summary>任意锚点解锁/读档后触发。</summary>
    public static event Action UnlockChanged;

    public static void Register(TeleportAnchor anchor)
    {
        if (anchor == null || string.IsNullOrEmpty(anchor.AnchorId)) return;

        Anchors[anchor.AnchorId] = anchor;
    }

    public static void Unregister(TeleportAnchor anchor)
    {
        if (anchor == null) return;

        if (Anchors.TryGetValue(anchor.AnchorId, out var existing) && existing == anchor)
        {
            Anchors.Remove(anchor.AnchorId);
        }
    }

    public static bool IsUnlocked(string anchorId)
    {
        return !string.IsNullOrEmpty(anchorId) && Unlocked.Contains(anchorId);
    }

    /// <summary>解锁；已经解锁过返回 false。</summary>
    public static bool Unlock(string anchorId)
    {
        if (string.IsNullOrEmpty(anchorId)) return false;
        if (!Unlocked.Add(anchorId)) return false;

        UnlockChanged?.Invoke();
        return true;
    }

    /// <summary>读档：直接用存档里的集合替换。</summary>
    public static void LoadUnlocked(IEnumerable<string> ids)
    {
        Unlocked.Clear();

        if (ids != null)
        {
            foreach (var id in ids)
            {
                if (!string.IsNullOrEmpty(id)) Unlocked.Add(id);
            }
        }

        UnlockChanged?.Invoke();
    }

    public static List<string> Snapshot()
    {
        return new List<string>(Unlocked);
    }

    /// <summary>测试用：把场景里所有锚点一次性解锁。</summary>
    public static void UnlockAll()
    {
        bool changed = false;

        foreach (var pair in Anchors)
        {
            if (string.IsNullOrEmpty(pair.Key)) continue;
            if (Unlocked.Add(pair.Key)) changed = true;
        }

        if (changed) UnlockChanged?.Invoke();
    }

    /// <summary>所有已解锁的锚点（按名字排序，方便列表显示）。</summary>
    public static List<TeleportAnchor> UnlockedAnchors()
    {
        var result = new List<TeleportAnchor>();

        foreach (var pair in Anchors)
        {
            if (pair.Value != null && Unlocked.Contains(pair.Key)) result.Add(pair.Value);
        }

        result.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal));

        return result;
    }

    /// <summary>传送到指定锚点。</summary>
    public static bool TeleportTo(TeleportAnchor anchor)
    {
        if (anchor == null) return false;

        var player = UnityEngine.Object.FindObjectOfType<Player>();
        if (player == null) return false;

        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        if (controller != null) controller.enabled = false;

        player.transform.SetPositionAndRotation(anchor.SpawnPosition, anchor.SpawnRotation);

        if (controller != null) controller.enabled = wasEnabled;

        // 传送会让 OnTriggerExit 不触发，通知所有锚点重置交互状态
        TeleportPerformed?.Invoke(anchor);

        Debug.Log($"[ANCHOR] 传送到 {anchor.DisplayName}");
        return true;
    }
}
