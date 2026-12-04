using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗 HUD 的数据接口：美术结构在 prefab 里，这里只负责把数值写进对应的控件。
/// 具体绑定由外部调用（或在编辑器里手动拖引用后调用）。
/// </summary>
public sealed class CombatHud : MonoBehaviour
{
    [Header("Boss 血条")]
    public GameObject bossBarRoot;
    public Text bossNameText;
    public Image bossHpFill;
    public Image bossStaggerFill;

    [Header("玩家状态")]
    public Image playerHpFill;
    public Image playerShieldFill;
    public Text playerHpText;

    [Header("技能")]
    public Image skill1Fill;
    public Text skill1CdText;
    public Image skill2Fill;
    public Text skill2CdText;

    [Header("任务")]
    public Text questTitleText;
    public Text questProgressText;

    [Header("小队")]
    public Image[] squadHpFills = new Image[4];

    [Header("工具栏")]
    public Button characterButton;
    public Button inventoryButton;

    // ---------------------------------------------------------------- 生命周期

    private void Awake()
    {
        // 伤害飘字层
        if (GetComponent<DamagePopupLayer>() == null)
        {
            gameObject.AddComponent<DamagePopupLayer>();
        }

        // 兜底：把所有按钮设成可点击
        UIRaycastFixer.Fix(gameObject);
    }

    // ---------------------------------------------------------------- 数据接口

    /// <summary>Boss 血条只在有目标时显示。</summary>
    public void SetBossVisible(bool visible)
    {
        if (bossBarRoot == null) return;

        // 只在状态变化时动 SetActive，避免每帧刷新造成闪烁
        if (bossBarRoot.activeSelf == visible) return;

        bossBarRoot.SetActive(visible);
    }

    public void SetBoss(string displayName, float current, float max)
    {
        if (bossNameText != null) bossNameText.text = displayName;
        SetFill(bossHpFill, max > 0f ? current / max : 0f);
    }

    public void SetBossStagger(float ratio)
    {
        SetFill(bossStaggerFill, ratio);
    }

    public void SetPlayer(float current, float max, float shield = 0f)
    {
        SetFill(playerHpFill, max > 0f ? current / max : 0f);
        SetFill(playerShieldFill, max > 0f ? shield / max : 0f);

        if (playerHpText != null)
        {
            playerHpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }
    }

    public void SetSkill(int index, float remaining, float total)
    {
        var fill = index == 1 ? skill1Fill : skill2Fill;
        var text = index == 1 ? skill1CdText : skill2CdText;

        float ratio = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;
        SetFill(fill, ratio);

        if (text != null)
        {
            text.text = remaining > 0.05f ? remaining.ToString("0.0") : "";
        }
    }

    public void SetQuest(string title, string progress)
    {
        if (questTitleText != null) questTitleText.text = title;
        if (questProgressText != null) questProgressText.text = progress;
    }

    public void SetSquadHealth(int index, float ratio)
    {
        if (squadHpFills == null || index < 0 || index >= squadHpFills.Length) return;
        SetFill(squadHpFills[index], ratio);
    }

    private static void SetFill(Image image, float ratio)
    {
        if (image == null) return;

        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.fillAmount = Mathf.Clamp01(ratio);
    }
}
