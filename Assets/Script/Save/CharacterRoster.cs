using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 角色名册服务：拥有列表、当前出战、切换事件。
///
/// 未拥有不能切；初始只拥有"默认角色"。
/// </summary>
public static class CharacterRoster
{
    private static readonly Dictionary<string, PlayableCharacter> ById = new Dictionary<string, PlayableCharacter>();
    private static readonly List<string> Owned = new List<string>();

    private static bool _initialized;
    private static string _currentId;

    /// <summary>切换完成（参数为新角色）。</summary>
    public static event Action<PlayableCharacter> Changed;

    public static IEnumerable<PlayableCharacter> All
    {
        get
        {
            EnsureInitialized();
            return ById.Values;
        }
    }

    public static PlayableCharacter Current
    {
        get
        {
            EnsureInitialized();

            return _currentId != null && ById.TryGetValue(_currentId, out var character) ? character : null;
        }
    }

    public static string CurrentId => Current != null ? Current.CharacterId : null;

    /// <summary>按 id 查角色配置（不要求已拥有，网络同步远端外观时用）。</summary>
    public static PlayableCharacter Find(string characterId)
    {
        EnsureInitialized();

        if (string.IsNullOrEmpty(characterId)) return null;

        return ById.TryGetValue(characterId, out var character) ? character : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        EnsureInitialized();
    }

    public static void EnsureInitialized()
    {
        if (_initialized) return;

        _initialized = true;

        var asset = Resources.Load<CharacterRosterAsset>("CharacterRoster");

        if (asset == null)
        {
            Debug.LogWarning("[ROSTER] 没有 Resources/CharacterRoster，角色切换不可用。"
                             + "跑一次 Tools/角色/生成角色配置");
            return;
        }

        foreach (var character in asset.Characters)
        {
            if (character == null || string.IsNullOrEmpty(character.CharacterId)) continue;

            ById[character.CharacterId] = character;
        }

        // 默认只拥有千咲；守岸人等寻访获得
        if (ById.Count > 0)
        {
            var first = ById.ContainsKey("character_qianxiao")
                ? ById["character_qianxiao"]
                : new List<PlayableCharacter>(ById.Values)[0];

            Owned.Add(first.CharacterId);
            _currentId = first.CharacterId;
        }
    }

    public static bool IsOwned(string characterId)
    {
        EnsureInitialized();

        return !string.IsNullOrEmpty(characterId) && Owned.Contains(characterId);
    }

    public static void Grant(string characterId)
    {
        EnsureInitialized();

        if (!ById.ContainsKey(characterId) || Owned.Contains(characterId)) return;

        Owned.Add(characterId);

        Debug.Log($"[ROSTER] 获得角色：{ById[characterId].DisplayName}");
    }

    /// <summary>把名册里所有角色都设为已拥有（旧存档迁移 / 调试用）。</summary>
    public static void GrantAll()
    {
        EnsureInitialized();

        foreach (var id in ById.Keys)
        {
            if (!Owned.Contains(id)) Owned.Add(id);
        }

        Debug.Log($"[ROSTER] 已解锁全部角色（{Owned.Count} 个）");
    }
    public static List<string> SnapshotOwned()
    {
        EnsureInitialized();

        return new List<string>(Owned);
    }

    public static void LoadOwned(List<string> ids, string currentId)
    {
        EnsureInitialized();

        Owned.Clear();

        if (ids != null)
        {
            foreach (var id in ids)
            {
                if (ById.ContainsKey(id) && !Owned.Contains(id)) Owned.Add(id);
            }
        }

        if (Owned.Count == 0 && ById.Count > 0) Owned.Add(new List<PlayableCharacter>(ById.Values)[0].CharacterId);

        _currentId = !string.IsNullOrEmpty(currentId) && Owned.Contains(currentId) ? currentId : Owned[0];

        // 读档后通知表现层切到已保存的角色
        if (ById.TryGetValue(_currentId, out var current)) Changed?.Invoke(current);
    }

    /// <summary>切换出战角色；未拥有返回 false。</summary>
    public static bool Switch(string characterId)
    {
        EnsureInitialized();

        if (string.IsNullOrEmpty(characterId) || characterId == _currentId) return false;
        if (!ById.TryGetValue(characterId, out var character)) return false;

        if (!Owned.Contains(characterId))
        {
            Debug.Log($"[ROSTER] {character.DisplayName} 还未拥有，不能切换");
            return false;
        }

        _currentId = characterId;
        Changed?.Invoke(character);

        Debug.Log($"[ROSTER] 切换到 {character.DisplayName}");

        return true;
    }

    /// <summary>按序号切换（1 开始），用于数字键。</summary>
    public static bool SwitchByIndex(int index)
    {
        EnsureInitialized();

        int i = 0;

        foreach (var id in Owned)
        {
            i++;

            if (i != index) continue;
            if (id == _currentId) return false;

            return Switch(id);
        }

        return false;
    }
}
