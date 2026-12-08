using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 把游戏数据接到 CombatHud 上，并让 HUD 跨场景常驻。
/// 场景切换后会重新寻找玩家、敌人和副本入口，所以不需要每个场景各配一份。
/// </summary>
[DefaultExecutionOrder(50)]
public sealed class CombatHudBinder : MonoBehaviour
{
    [SerializeField, Tooltip("跨场景保留 HUD")]
    private bool persistAcrossScenes = true;

    [SerializeField, Tooltip("多久刷新一次（秒），0 表示每帧")]
    private float refreshInterval = 0.05f;

    [SerializeField, Tooltip("Boss 血条显示的搜索半径")]
    private float bossSearchRadius = 30f;

    [SerializeField] private bool debugLogs;

    private CombatHud _hud;
    private Player _player;
    private PlayerHealth _health;
    private PlayerCombat _combat;
    private DungeonPortal _portal;
    private GameObject _slot2;
    private float _nextRefresh;

    private static CombatHudBinder _instance;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;

        // 跨场景常驻交给 UIRoot 处理；HUD 如果是 UIRoot 的子物体就不能自己 DontDestroyOnLoad
        bool hasRoot = GetComponentInParent<UIRoot>() != null;
        if (persistAcrossScenes && !hasRoot) DontDestroyOnLoad(gameObject);

        _hud = GetComponent<CombatHud>();
        _slot2 = FindChildByName(transform, "Slot2");
        SceneManager.sceneLoaded += OnSceneLoaded;

        PrepareBossBar();
        PrepareSkillFill(_hud != null ? _hud.skill1Fill : null);
        PrepareSkillFill(_hud != null ? _hud.skill2Fill : null);

        // 开局先藏起来：等 UpdateBoss 确认附近真的有敌人才显示，避免进场闪一下
        if (_hud != null) _hud.SetBossVisible(false);
    }

    /// <summary>没有拖 BossBar 引用时按名字找。</summary>
    private void PrepareBossBar()
    {
        if (_hud == null) return;
        if (_hud.bossBarRoot != null) return;

        var child = transform.Find("BossBar");
        if (child != null) _hud.bossBarRoot = child.gameObject;
    }

    /// <summary>冷却遮罩：保证是圆形/竖向填充，并且在图标之上。</summary>
    private static void PrepareSkillFill(UnityEngine.UI.Image fill)
    {
        if (fill == null) return;

        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
        fill.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Bottom;
        fill.raycastTarget = false;

        var rect = fill.rectTransform;
        rect.SetAsLastSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_instance == this) _instance = null;
    }

    private void Start()
    {
        Rebind();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (debugLogs) Debug.Log($"[HUD] 场景加载 {scene.name}，重新绑定");
        Rebind();
    }

    /// <summary>重新查找当前场景里的玩家、副本入口。</summary>
    public void Rebind()
    {
        // 玩家可能被场景/网络逻辑临时禁用，这里包含未激活对象
        var localIdentity = NetworkClient.localPlayer;
        _player = localIdentity != null ? localIdentity.GetComponent<Player>() : FindFirst<Player>();
        _health = _player != null ? _player.GetComponent<PlayerHealth>() : FindFirst<PlayerHealth>();
        _combat = _player != null ? _player.GetComponent<PlayerCombat>() : FindFirst<PlayerCombat>();
        _portal = FindFirst<DungeonPortal>();

        if (debugLogs)
        {
            Debug.Log($"[HUD] 绑定: 玩家={(_player != null)} 血量={(_health != null)} 战斗={(_combat != null)} 副本={(_portal != null)}");
        }
    }

    /// <summary>查找场景里的第一个对象（包含未激活的）。</summary>
    private static T FindFirst<T>() where T : Object
    {
        var all = FindObjectsOfType<T>(true);
        return all.Length > 0 ? all[0] : null;
    }

    private void Update()
    {
        if (_hud == null) return;

        // 客户端刚进场景时 localPlayer 可能还没 spawn，Rebind 会退到场景里第一个 Player；
        // 本地玩家真的出现后必须重新绑，否则 HUD 显示的是远端玩家的血/冷却。
        var localIdentity = NetworkClient.localPlayer;
        if (localIdentity != null && (_player == null || _player.gameObject != localIdentity.gameObject))
        {
            Rebind();
        }

        UpdateSlot2();

        if (refreshInterval > 0f && Time.time < _nextRefresh) return;

        _nextRefresh = Time.time + refreshInterval;

        UpdatePlayer();
        UpdateSkills();
        UpdateBoss();
        UpdateQuest();
    }

    private void UpdatePlayer()
    {
        if (_health == null) return;

        _hud.SetPlayer(_health.Current, _health.Max);

        // 目前只有一个角色，小队第一位跟玩家同步，其余留作占位
        _hud.SetSquadHealth(0, _health.Max > 0f ? _health.Current / _health.Max : 0f);
    }

    /// <summary>CombatHud 的 Slot2 是守岸人占位；抽到守岸人后才显示。</summary>
    private void UpdateSlot2()
    {
        if (_slot2 == null) return;

        bool owned = CharacterRoster.IsOwned("character_shorekeeper");
        if (_slot2.activeSelf != owned) _slot2.SetActive(owned);
    }

    private static GameObject FindChildByName(Transform root, string childName)
    {
        foreach (var child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName) return child.gameObject;
        }

        return null;
    }

    private void UpdateSkills()
    {
        if (_combat == null) return;

        _hud.SetSkill(1, _combat.Skill1Remaining, _combat.Skill1Cooldown);
        _hud.SetSkill(2, _combat.Skill2Remaining, _combat.Skill2Cooldown);
    }

    private void UpdateBoss()
    {
        Vector3 origin = _player != null ? _player.transform.position : Vector3.zero;

        // 走登记表，避免每 0.05 秒扫描整个场景
        var target = EnemyRegistry.FindNearest(origin, bossSearchRadius);

        if (target == null)
        {
            _hud.SetBossVisible(false);
            _hud.SetBoss("", 0f, 1f);
            _hud.SetBossStagger(0f);
            return;
        }

        _hud.SetBossVisible(true);
        _hud.SetBoss(target.name, target.Current, target.Max);
        _hud.SetBossStagger(0f);
    }

    private void UpdateQuest()
    {
        if (_portal == null)
        {
            _hud.SetQuest("暂无任务", "");
            return;
        }

        if (_portal.CurrentState == DungeonPortal.State.Fighting)
        {
            int total = _portal.TotalEnemies;
            int killed = total - _portal.RemainingEnemies;
            _hud.SetQuest("讨伐副本", $"击败敌人  {killed} / {total}");
            return;
        }

        if (_portal.CurrentState == DungeonPortal.State.Cleared)
        {
            _hud.SetQuest("讨伐副本", "已清场，可离开");
            return;
        }

        _hud.SetQuest("讨伐副本", "靠近入口开始战斗");
    }
}
