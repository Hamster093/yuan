using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 锚点根管理器：放在所有神像/锚点的父节点上。
///
/// 它不负责"收集"（每个 TeleportAnchor 会自己注册），
/// 负责解决复制多个锚点后 **anchorId 撞车** 的问题：
/// 重名的、空 id 的，在这里自动改成唯一编号。
/// </summary>
public sealed class AnchorRoot : MonoBehaviour
{
    [SerializeField, Tooltip("启动时把重复/为空的 anchorId 自动改成唯一编号")]
    private bool ensureUniqueIds = true;

    [SerializeField, Min(1), Tooltip("自动编号的起始数字")]
    private int startIndex = 1;

    private void Awake()
    {
        if (ensureUniqueIds) EnsureUniqueIds();
    }

    private void EnsureUniqueIds()
    {
        var used = new HashSet<string>();
        int next = Mathf.Max(1, startIndex);

        foreach (var anchor in GetComponentsInChildren<TeleportAnchor>(true))
        {
            if (anchor == null) continue;

            string id = anchor.AnchorId;

            if (string.IsNullOrEmpty(id) || used.Contains(id))
            {
                do
                {
                    id = $"anchor_{next:00}";
                    next++;
                }
                while (used.Contains(id));

                anchor.SetAnchorId(id);

                if (string.IsNullOrEmpty(anchor.DisplayName) || anchor.DisplayName == anchor.name)
                {
                    anchor.SetDisplayName($"传送锚点 {id}");
                }
            }

            used.Add(id);
        }
    }
}
