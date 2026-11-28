using Mirror;
using UnityEngine;

/// <summary>
/// 单机开发引导：场景里没有 NetworkManager 时，把场景中摆好的 Player 强制启用，
/// 并关掉它身上的 Mirror 组件，这样可以直接在任意场景 Play。
/// 有 NetworkManager 时完全不干预。
/// 这是开发用组件，正式联机流程不受影响。
/// </summary>
[DefaultExecutionOrder(-2000)]
public sealed class OfflineSceneBootstrap : MonoBehaviour
{
    [SerializeField, Tooltip("没有 NetworkManager 时自动进入单机模式")]
    private bool enableOfflineMode = true;

    [SerializeField] private bool debugLogs;

    private Player _player;
    private bool _offline;

    private void Awake()
    {
        if (!enableOfflineMode) return;

        // 有 NetworkManager：走正常联机流程，什么都不做
        if (NetworkManager.singleton != null) return;

        var players = FindObjectsOfType<Player>(true);

        if (players.Length == 0)
        {
            if (debugLogs) Debug.Log("[DEV] 场景里没有 Player（可能由 NetworkManager 动态生成）");
            return;
        }

        _player = players[0];

        foreach (var identity in _player.GetComponents<NetworkIdentity>())
        {
            identity.enabled = false;
        }

        foreach (var sync in _player.GetComponents<NetworkTransformBase>())
        {
            sync.enabled = false;
        }

        _player.gameObject.SetActive(true);
        _offline = true;

        if (debugLogs) Debug.Log("[DEV] 单机模式：Player 已激活，Mirror 组件已关闭");
    }

    private void LateUpdate()
    {
        if (!_offline) return;
        if (_player == null) return;

        // 兜底：万一还有脚本把它关掉
        if (!_player.gameObject.activeSelf) _player.gameObject.SetActive(true);
    }
}
