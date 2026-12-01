using UnityEngine;

/// <summary>
/// 机关：按 F 激活；同组机关全部激活后触发目标（开门/升起平台等）。
///
/// 用法：给同一机关的几块各挂一个，填相同的 Group Id，
/// Required Count 填总数，然后把要触发的东西拖到 Target。
/// </summary>
public sealed class Mechanism : InteractableBase
{
    [SerializeField, Tooltip("同组标识，同一机关的几块填一样")]
    private string groupId = "mechanism_01";

    [SerializeField, Min(1), Tooltip("本组需要激活的数量")]
    private int requiredCount = 1;

    [SerializeField, Tooltip("全部激活后要显示/启用的物体")]
    private GameObject target;

    [SerializeField, Tooltip("激活后切换成这个子节点（留空则不改）")]
    private string activatedVisualName = "ActivatedVisual";

    [SerializeField, Tooltip("未激活时显示的节点（留空则不改）")]
    private string idleVisualName = "IdleVisual";

    [SerializeField, Tooltip("激活后播放的音效/特效（可选）")]
    private GameObject activateVfx;

    public bool IsActivated { get; private set; }

    public override bool CanInteract => !IsActivated;

    private void Start()
    {
        SetChildActive(activatedVisualName, IsActivated);
        SetChildActive(idleVisualName, !IsActivated);

        if (target != null && target.activeSelf) target.SetActive(false);
    }

    protected override void Interact()
    {
        if (IsActivated) return;

        IsActivated = true;
        SetChildActive(activatedVisualName, true);
        SetChildActive(idleVisualName, false);

        if (activateVfx != null) activateVfx.SetActive(true);

        InteractionPrompt.Hide();

        Debug.Log($"[MECHANISM] 激活 {DisplayName}（组 {groupId}）", this);

        CheckGroup();
    }

    /// <summary>同组全部激活就触发目标。</summary>
    private void CheckGroup()
    {
        int activated = 0;
        int total = 0;

        foreach (var mechanism in FindObjectsOfType<Mechanism>(true))
        {
            if (mechanism.groupId != groupId) continue;

            total++;
            if (mechanism.IsActivated) activated++;
        }

        if (activated < Mathf.Max(requiredCount, total)) return;

        if (target != null)
        {
            target.SetActive(true);
            Debug.Log($"[MECHANISM] 组 {groupId} 全部激活，{target.name} 已启用", this);
        }
        else
        {
            Debug.Log($"[MECHANISM] 组 {groupId} 全部激活（没有配置目标）", this);
        }
    }
}
