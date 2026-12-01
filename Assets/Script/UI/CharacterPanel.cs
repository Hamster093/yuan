using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 角色主面板。右侧 Side1~Side4 是四个页签：
///   Side1 角色（自己）/ Side2 背包 / Side3 装备 / Side4 强化
///
/// 关键改动：**不再用序列化字段拖按钮**。
/// 按钮按名字（Side2 等）在 Awake 里现找，回调统一走 UIManager.Open&lt;T&gt;()。
/// 这样即使面板实例被删/重新生成，也不会出现"字段是空的、点了没反应还不报错"。
/// </summary>
public sealed class CharacterPanel : UIPanel
{
    protected override void Awake()
    {
        base.Awake();

        BindTab("Side1", () => UIManager.Open<CharacterPanel>());
        BindTab("Side2", () => UIManager.Open<BackpackPanel>());
        BindTab("Side3", () => UIManager.Open<EquipmentPanel>());
        BindTab("Side4", () => UIManager.Open<EnhancePanel>());

        BindTab("Close", CloseSelf);
        BindTab("LevelUp", LevelUpClicked);
    }

    /// <summary>升级：每级 攻击+2 / 生命+10 / 防御+1，数值由 PlayerLevel 推给 PlayerStats。</summary>
    private void LevelUpClicked()
    {
        var level = FindObjectOfType<PlayerLevel>(true);
        if (level == null)
        {
            Debug.LogError("[CHARACTER] 场景里没有 PlayerLevel，点升级不会有反应", this);
            return;
        }

        if (!level.LevelUp())
        {
            Debug.Log("[CHARACTER] 已满级");
        }
    }

    /// <summary>按子物体名字找按钮并注册点击。找不到会明确报错，不再静默。</summary>
    private void BindTab(string childName, UnityEngine.Events.UnityAction action)
    {
        var child = transform.Find(childName);
        if (child == null)
        {
            Debug.LogError($"[CHARACTER] 面板下没有名为 {childName} 的子物体，这个页签会失效", this);
            return;
        }

        var button = child.GetComponent<Button>();
        if (button == null)
        {
            Debug.LogError($"[CHARACTER] {childName} 上没有 Button 组件", this);
            return;
        }

        button.onClick.AddListener(action);
    }

    private void CloseSelf()
    {
        if (UIManager.Instance != null) UIManager.Instance.Close(PanelId);
    }
}
