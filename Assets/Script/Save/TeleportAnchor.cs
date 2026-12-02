using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 传送锚点：走进范围即解锁（用触发器，事件驱动，不轮询）。
/// 解锁状态存进存档；已解锁的锚点可以互相传送。
///
/// 场景里放一个带 Trigger Collider 的空物体，挂这个脚本，填好 Id / 显示名。
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class TeleportAnchor : MonoBehaviour
{
    [SerializeField, Tooltip("唯一 id，存档按它记录解锁状态")]
    private string anchorId = "anchor_01";

    [SerializeField, Tooltip("列表/提示里显示的名字")]
    private string displayName = "传送锚点";

    [SerializeField, Tooltip("解锁后玩家落点；留空用本物体位置")]
    private Transform spawnPoint;

    [SerializeField, Tooltip("按这个键打开传送列表 / 解锁")]
    private KeyCode openKey = KeyCode.F;

    public string AnchorId => anchorId;
    public string DisplayName => displayName;

    /// <summary>由 AnchorRoot 统一分配 id 时用。</summary>
    public void SetAnchorId(string id)
    {
        if (string.IsNullOrEmpty(id)) return;

        anchorId = id;
    }

    /// <summary>由 AnchorRoot 统一改名时用。</summary>
    public void SetDisplayName(string value)
    {
        displayName = value;
    }

    public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;

    public Quaternion SpawnRotation => spawnPoint != null ? spawnPoint.rotation : transform.rotation;

    private void Reset()
    {
        var collider = GetComponent<Collider>();
        if (collider != null) collider.isTrigger = true;
    }

    private void OnEnable()
    {
        AnchorRegistry.Register(this);
        AnchorRegistry.UnlockChanged += OnUnlockChanged;
    }

    private void OnDisable()
    {
        AnchorRegistry.Unregister(this);
        AnchorRegistry.UnlockChanged -= OnUnlockChanged;
    }

    private void Start()
    {
        // 已解锁的锚点不显示"解锁"表现
        RefreshVisual();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<Player>() == null) return;

        _playerInside = true;
        _insidePlayer = other.GetComponentInParent<Player>();

        // 注意：这里不自动解锁。
        // 解锁只能靠玩家按 F（见 Update），
        // 之前"靠近就解锁"是旧字段 unlockOnEnter 在场景里存成 true 导致的。
    }

    private bool _playerInside;
    private Player _insidePlayer;

    /// <summary>离得超过这个距离就认为玩家已经离开（传送会跳过 OnTriggerExit）。</summary>
    private const float LeaveDistance = 9f;

    private void Update()
    {
        if (!_playerInside) return;

        // 传送/瞬移会让 OnTriggerExit 不触发，这里用距离兜底，
        // 否则会出现"全图都能和这个锚点交互"。
        if (_insidePlayer != null)
        {
            float distance = Vector3.Distance(_insidePlayer.transform.position, transform.position);

            if (distance > LeaveDistance)
            {
                _playerInside = false;
                _insidePlayer = null;
                InteractionPrompt.Hide();
                return;
            }
        }

        if (!AnchorRegistry.IsUnlocked(anchorId))
        {
            // 未解锁：走近提示按 F 解锁（不再自动解锁）
            InteractionPrompt.Show($"[F] 解锁 {displayName}");

            if (Input.GetKeyDown(openKey))
            {
                AnchorRegistry.Unlock(anchorId);
                FloatingToast.Show($"解锁神像：{displayName}");
            }

            return;
        }

        InteractionPrompt.Show($"[F] {displayName}");

        if (Input.GetKeyDown(openKey))
        {
            UIManager.Open<AnchorMenuPanel>();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<Player>() == null) return;

        _playerInside = false;
        _insidePlayer = null;
        InteractionPrompt.Hide();
    }

    private void OnUnlockChanged()
    {
        RefreshVisual();
    }

    /// <summary>未解锁时可以是暗的/不可见，解锁后亮起（子物体名 UnlockedVisual / LockedVisual）。</summary>
    private void RefreshVisual()
    {
        bool unlocked = AnchorRegistry.IsUnlocked(anchorId);

        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "UnlockedVisual") child.gameObject.SetActive(unlocked);
            if (child.name == "LockedVisual") child.gameObject.SetActive(!unlocked);
        }
    }
}
