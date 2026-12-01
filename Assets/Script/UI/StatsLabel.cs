using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把 PlayerStats 的数值写到面板文字上（按名字找节点）。
/// CharacterPanel 上已有 Atk / Hp / Def 这些 Text，挂上它就会跟着装备变化。
///
/// 订阅方式：装备变化由 PlayerEquipment.Changed 驱动，不轮询。
/// </summary>
[DisallowMultipleComponent]
public sealed class StatsLabel : MonoBehaviour
{
    [SerializeField, Tooltip("属性来源；留空自动找场景里的 PlayerStats")]
    private PlayerStats stats;

    [SerializeField, Tooltip("装备栏；用于在装备变化时刷新")]
    private PlayerEquipment equipment;

    [SerializeField, Tooltip("攻击力文字节点名")]
    private string attackNode = "Atk";

    [SerializeField, Tooltip("生命文字节点名")]
    private string healthNode = "Hp";

    [SerializeField, Tooltip("防御文字节点名")]
    private string defenseNode = "Def";

    [SerializeField, Tooltip("等级文字节点名")]
    private string levelNode = "Level";

    [SerializeField, Tooltip("等级来源；留空自动找")]
    private PlayerLevel level;

    private Text _attack;
    private Text _health;
    private Text _defense;
    private Text _levelText;
    private string _levelPrefix = string.Empty;

    private void Awake()
    {
        if (stats == null) stats = FindObjectOfType<PlayerStats>(true);
        if (equipment == null) equipment = FindObjectOfType<PlayerEquipment>(true);
        if (level == null) level = FindObjectOfType<PlayerLevel>(true);

        _attack = FindText(attackNode);
        _health = FindText(healthNode);
        _defense = FindText(defenseNode);
        _levelText = FindText(levelNode);

        _attackPrefix = ExtractPrefix(_attack);
        _healthPrefix = ExtractPrefix(_health);
        _defensePrefix = ExtractPrefix(_defense);
        _levelPrefix = ExtractPrefix(_levelText);
    }

    private void OnEnable()
    {
        if (equipment != null) equipment.Changed += Refresh;
        if (level != null) level.Changed += OnLevelChanged;

        Refresh();
    }

    private void OnDisable()
    {
        if (equipment != null) equipment.Changed -= Refresh;
        if (level != null) level.Changed -= OnLevelChanged;
    }

    private void OnLevelChanged(int _)
    {
        Refresh();
    }

    private Text FindText(string nodeName)
    {
        if (string.IsNullOrEmpty(nodeName)) return null;

        foreach (var text in GetComponentsInChildren<Text>(true))
        {
            if (text.name == nodeName) return text;
        }

        return null;
    }

    public void Refresh()
    {
        if (stats == null) return;

        // 保留原文案前缀（"生命 100" → 前缀"生命 "），只替换数字
        if (_attack != null) _attack.text = _attackPrefix + Mathf.RoundToInt(stats.Attack);
        if (_health != null) _health.text = _healthPrefix + Mathf.RoundToInt(stats.MaxHealth);
        if (_defense != null) _defense.text = _defensePrefix + Mathf.RoundToInt(stats.Defense);
        if (_levelText != null && level != null) _levelText.text = _levelPrefix + level.Level;
    }

    /// <summary>把"生命 100"这类文案拆成前缀 + 数字，前缀在 Awake 时缓存一次。</summary>
    private static string ExtractPrefix(Text text)
    {
        if (text == null) return string.Empty;

        return System.Text.RegularExpressions.Regex.Replace(text.text, @"[\d\s.]+$", string.Empty);
    }

    private string _attackPrefix = string.Empty;
    private string _healthPrefix = string.Empty;
    private string _defensePrefix = string.Empty;
}
