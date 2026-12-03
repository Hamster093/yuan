using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 存档数据模型。用 JsonUtility 序列化，所以只允许扁平字段 + List，不要用 Dictionary。
/// 新增字段时记得给默认值，旧存档读进来缺字段会拿到默认值。
/// </summary>
[Serializable]
public sealed class SaveData
{
    /// <summary>存档结构版本。字段有不兼容改动时 +1，并在 SaveSystem 里做迁移。</summary>
    public int version = 2;

    public string savedAtUtc;

    public string sceneName;

    public PlayerSnapshot player = new PlayerSnapshot();

    /// <summary>金币（M1 起入档）。</summary>
    public int gold = 2000;

    /// <summary>已解锁的传送锚点 id（M2 接入）。</summary>
    public List<string> unlockedAnchors = new List<string>();

    /// <summary>背包（M1 接入）。</summary>
    public List<ItemStack> inventory = new List<ItemStack>();

    /// <summary>仓库内容（与背包分开存）。</summary>
    public List<ItemStack> warehouse = new List<ItemStack>();

    /// <summary>角色等级。</summary>
    public int level = 1;

    /// <summary>已装备的物品（槽位 + 物品 id）。</summary>
    public List<EquippedItem> equipped = new List<EquippedItem>();

    /// <summary>抽卡保底计数（M4 接入）。</summary>
    public int gachaPity;

    /// <summary>任务进度（接取/完成/各项计数）。</summary>
    public List<QuestProgress> quests = new List<QuestProgress>();

    /// <summary>已开启的宝箱 id（开过的不会再出现）。</summary>
    public List<string> openedChests = new List<string>();

    /// <summary>采集物冷却（读档后不立刻刷新）。</summary>
    public List<GatherState> gathers = new List<GatherState>();

    /// <summary>已拥有的角色 id 列表。</summary>
    public List<string> ownedCharacters = new List<string>();

    /// <summary>当前出战角色 id。</summary>
    public string currentCharacter;
}

[Serializable]
public sealed class EquippedItem
{
    public int slot;
    public string itemId;
}

[Serializable]
public sealed class PlayerSnapshot
{
    public Vector3 position;
    public float yaw;
    public float health = 100f;
}

[Serializable]
public sealed class ItemStack
{
    public string itemId;
    public int count;
}
