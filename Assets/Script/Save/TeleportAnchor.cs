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

    [SerializeField, Tooltip("靠近时自动解锁；默认关闭，改为按 F 解锁")]
    private bool unlockOnEnter;

    [SerializeField, Tooltip("按这个键打开传送列表")]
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

        // 默认不自动解锁：需要走近后按 F 解锁
        if (!unlockOnEnter) return;

        if (AnchorRegistry.Unlock(anchorId))
        {
            Debug.Log($"[ANCHOR] 解锁：{displayName}（{anchorId}）");
        }
    }

    private bool _playerInside;

    private void Update()
    {
        if (!_playerInside) return;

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
