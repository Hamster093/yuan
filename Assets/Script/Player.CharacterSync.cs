using Mirror;
using UnityEngine;

/// <summary>
/// 换人 / 外观同步。
///
/// 只有本地玩家会切换角色，所以同步的是“这个玩家当前用哪个角色”：
///   - 本地切换：CharacterRoster.Changed → CmdSetCharacter(id)
///   - 服务器：写 SyncVar（带校验），纯服务器额外自己应用一次给观察相机看
///   - 客户端：SyncVar hook / OnStartClient 时用 PlayerCharacterView.Apply 换模型与控制器
///
/// 注意：远端玩家只换表现层，不碰本地 CharacterRoster，
/// 否则别人切人会把你自己的人物也切了。
/// </summary>
public sealed partial class Player
{
    [SyncVar(hook = nameof(OnSyncedCharacterChanged))]
    private string syncedCharacterId = "";

    private string _appliedCharacterId;
    private bool _characterRosterBound;

    /// <summary>本地玩家开始接管角色切换（OnStartLocalPlayer 调用）。</summary>
    internal void InitCharacterSync()
    {
        var view = GetComponent<PlayerCharacterView>();
        if (view != null) view.BindLocalRoster();

        // 单机模式没有服务器可上报，表现层自己跟名册就够了
        if (!NetworkClient.active && !NetworkServer.active) return;
        if (_characterRosterBound) return;

        _characterRosterBound = true;

        CharacterRoster.Changed -= OnLocalRosterChanged;
        CharacterRoster.Changed += OnLocalRosterChanged;

        _appliedCharacterId = CharacterRoster.CurrentId;
        CmdSetCharacter(_appliedCharacterId);
    }

    private void OnLocalRosterChanged(PlayableCharacter character)
    {
        if (character == null || !isLocalPlayer) return;

        // 单机调试时没有可上报的服务器
        if (!NetworkClient.active && !NetworkServer.active) return;

        // 本地表现层已经在 CharacterRoster.Changed 里切过了，这里只上报
        _appliedCharacterId = character.CharacterId;
        ResetAnimSyncState();
        CmdSetCharacter(character.CharacterId);
    }

    [Command]
    private void CmdSetCharacter(string characterId)
    {
        if (string.IsNullOrEmpty(characterId) || characterId.Length > 64) return;

        if (CharacterRoster.Find(characterId) == null)
        {
            Debug.LogWarning($"[CHARACTER] 客户端请求了未知角色：{characterId}");
            return;
        }

        syncedCharacterId = characterId;

        // 纯服务器不会执行 SyncVar hook（只有 host 会），这里自己应用一次，
        // 观察相机才能看到客户端换上的模型。
        if (!isLocalPlayer) ApplyCharacterById(characterId);
    }

    private void OnSyncedCharacterChanged(string oldId, string newId)
    {
        ApplyCharacterById(newId);
    }

    /// <summary>远端玩家在 OnStartClient 时补一次，覆盖晚加入的初始 SyncVar。</summary>
    internal void ApplySyncedCharacter()
    {
        if (string.IsNullOrEmpty(syncedCharacterId)) return;

        ApplyCharacterById(syncedCharacterId);
    }

    private void ApplyCharacterById(string characterId)
    {
        if (string.IsNullOrEmpty(characterId)) return;
        if (characterId == _appliedCharacterId) return;

        var character = CharacterRoster.Find(characterId);
        if (character == null)
        {
            Debug.LogWarning($"[CHARACTER] 找不到角色配置：{characterId}");
            return;
        }

        var view = GetComponent<PlayerCharacterView>();
        if (view == null) return;

        _appliedCharacterId = characterId;
        view.Apply(character);
        ResetAnimSyncState();
    }

    private void OnDestroy()
    {
        CharacterRoster.Changed -= OnLocalRosterChanged;
    }
}
