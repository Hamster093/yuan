using UnityEngine;

/// <summary>
/// 可玩角色定义：一个角色 = 属性 + 模型 + 动画控制器 + 立绘。
/// 新建：右键 Create → 角色/可玩角色。
/// </summary>
[CreateAssetMenu(menuName = "角色/可玩角色", fileName = "Playable_New")]
public sealed class PlayableCharacter : ScriptableObject
{
    [SerializeField] private string characterId = "character_qianxiao";
    [SerializeField] private string displayName = "千晓";

    [SerializeField, Tooltip("属性表；切换角色时套到 PlayerStats")]
    private CharacterData stats;

    [SerializeField, Tooltip("角色模型（挂到玩家身上的那个）")]
    private GameObject modelPrefab;

    [SerializeField, Tooltip("这个角色用的动画控制器（不同武器不同控制器）")]
    private RuntimeAnimatorController controller;

    [SerializeField, Tooltip("立绘（用于面板/抽卡）")]
    private Sprite portrait;

    public string CharacterId => characterId;
    public string DisplayName => displayName;
    public CharacterData Stats => stats;
    public GameObject ModelPrefab => modelPrefab;
    public RuntimeAnimatorController Controller => controller;
    public Sprite Portrait => portrait;
}
