using UnityEngine;

/// <summary>
/// 敌人数据表：血量、防御与受击表现。
/// 表现参数（硬直/消失延迟/闪白强度）也放这里，方便一次调一类怪的观感。
/// </summary>
[CreateAssetMenu(fileName = "EnemyData", menuName = "Game/敌人数据", order = 1)]
public sealed class EnemyData : ScriptableObject
{
    [SerializeField, Tooltip("程序内标识，掉落表/波次配置用")]
    private string enemyId = "enemy_01";

    [SerializeField] private string displayName = "敌人";

    [Header("生命")]
    [SerializeField, Min(1f)] private float maxHealth = 200f;

    [SerializeField, Min(0f), Tooltip("防御。减伤公式 100 / (100 + 防御)")]
    private float defense;

    [Header("受击表现")]
    [SerializeField, Min(0f), Tooltip("受击硬直时间（霸体时不生效）")]
    private float staggerTime = 0.35f;

    [SerializeField, Tooltip("死亡后多久销毁")]
    private float deathLinger = 2.5f;

    [SerializeField, Tooltip("受击闪白强度")]
    private float flashIntensity = 6f;

    public string EnemyId => enemyId;
    public string DisplayName => displayName;
    public float MaxHealth => maxHealth;
    public float Defense => defense;
    public float StaggerTime => staggerTime;
    public float DeathLinger => deathLinger;
    public float FlashIntensity => flashIntensity;
}
