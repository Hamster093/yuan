using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 副本入口物体：靠近显示提示，按 F 开始战斗 → 刷怪 → 物体消失
/// → 全部怪物死亡后延迟数秒重新出现，再交互即为"离开副本"。
/// 怪物死亡通过 CombatEvents.EnemyDied 广播接收，用计数判断是否清场。
/// </summary>
public sealed class DungeonPortal : MonoBehaviour
{
    public enum State
    {
        Ready,     // 可开始战斗
        Fighting,  // 战斗中
        Cleared,   // 已清场，可离开
    }

    [Header("刷怪")]
    [SerializeField, Tooltip("要刷的敌人预制体")]
    private GameObject enemyPrefab;

    [SerializeField, Tooltip("出生点，数量不足时复用最后一个")]
    private Transform[] spawnPoints = new Transform[0];

    [SerializeField, Min(1), Tooltip("本次副本要打几只怪，全部死亡才算清场")]
    private int enemyCount = 1;

    [SerializeField, Min(0f), Tooltip("清场后物体重新出现的延迟")]
    private float respawnDelay = 3f;

    [Header("交互")]
    [SerializeField, Min(0.5f), Tooltip("玩家进入这个距离才显示提示")]
    private float interactRadius = 2.5f;

    [SerializeField] private KeyCode interactKey = KeyCode.F;

    [SerializeField] private string startLabel = "开始战斗";

    [SerializeField] private string leaveLabel = "离开副本";

    [Header("表现")]
    [SerializeField, Tooltip("物体自身的可见表现，隐藏时用")]
    private GameObject visualRoot;

    [SerializeField, Tooltip("清场后是否允许再次挑战")]
    private bool repeatable = true;

    [SerializeField, Tooltip("离开副本时加载的场景名（要加进 Build Settings）")]
    private string exitSceneName = "GameScenes";

    [SerializeField] private bool debugLogs;

    private State _state = State.Ready;
    private Transform _player;
    private readonly List<EnemyHealth> _alive = new List<EnemyHealth>();
    private bool _promptVisible;

    public State CurrentState => _state;

    /// <summary>本次副本的怪物总数。</summary>
    public int TotalEnemies => enemyCount;

    /// <summary>还活着的怪物数量。</summary>
    public int RemainingEnemies => _alive.Count;

    public bool IsFighting => _state == State.Fighting;

    private void Awake()
    {
        if (visualRoot == null) visualRoot = gameObject;

        var player = FindObjectOfType<Player>();
        if (player != null) _player = player.transform;
    }

    private void OnEnable()
    {
        CombatEvents.EnemyDied += OnEnemyDied;
    }

    private void OnDisable()
    {
        CombatEvents.EnemyDied -= OnEnemyDied;
    }

    private void Update()
    {
        if (_player == null)
        {
            var player = FindObjectOfType<Player>();
            if (player != null) _player = player.transform;
            return;
        }

        bool inRange = Vector3.Distance(_player.position, transform.position) <= interactRadius;

        switch (_state)
        {
            case State.Ready:
                SetPrompt(inRange, startLabel);
                if (inRange && Input.GetKeyDown(interactKey)) StartFight();
                break;

            case State.Cleared:
                SetPrompt(inRange, leaveLabel);
                if (inRange && Input.GetKeyDown(interactKey)) Leave();
                break;

            case State.Fighting:
                SetPrompt(false, null);
                break;
        }
    }

    private void SetPrompt(bool visible, string label)
    {
        if (visible == _promptVisible && (!visible || InteractionPrompt.Current == label)) return;

        _promptVisible = visible;

        if (visible) InteractionPrompt.Show(label);
        else InteractionPrompt.Hide();
    }

    private void StartFight()
    {
        if (enemyPrefab == null)
        {
            Debug.LogWarning("[DUNGEON] 没有配置敌人预制体");
            return;
        }

        _state = State.Fighting;
        _alive.Clear();
        SetPrompt(false, null);

        for (int i = 0; i < enemyCount; i++)
        {
            Transform spawn = spawnPoints.Length > 0
                ? spawnPoints[Mathf.Min(i, spawnPoints.Length - 1)]
                : transform;

            var instance = Instantiate(enemyPrefab, spawn.position, spawn.rotation);
            var health = instance.GetComponent<EnemyHealth>();
            if (health != null) _alive.Add(health);
        }

        SetVisible(false);

        if (debugLogs) Debug.Log($"[DUNGEON] 开始战斗，刷出 {enemyCount} 只怪");
    }

    private void OnEnemyDied(EnemyHealth enemy)
    {
        if (_state != State.Fighting) return;
        if (!_alive.Remove(enemy)) return;

        if (debugLogs) Debug.Log($"[DUNGEON] 剩余 {_alive.Count} 只");

        if (_alive.Count > 0) return;

        if (debugLogs) Debug.Log($"[DUNGEON] 清场，{respawnDelay:0.0} 秒后物体重新出现");
        Invoke(nameof(Reappear), respawnDelay);
    }

    private void Reappear()
    {
        _state = repeatable ? State.Cleared : State.Ready;
        SetVisible(true);
    }

    private void Leave()
    {
        if (debugLogs) Debug.Log($"[DUNGEON] 离开副本 → 加载 {exitSceneName}");

        if (string.IsNullOrEmpty(exitSceneName))
        {
            Debug.LogWarning("[DUNGEON] 没有配置离开场景名");
            return;
        }

        // 切场景会销毁所有对象，所以这里不需要额外清理
        SceneManager.LoadScene(exitSceneName);
    }

    private void SetVisible(bool visible)
    {
        if (visualRoot == null) return;

        foreach (var renderer in visualRoot.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = visible;
        }

        foreach (var collider in visualRoot.GetComponentsInChildren<Collider>(true))
        {
            if (collider.isTrigger) continue;
            collider.enabled = visible;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);

        if (spawnPoints == null) return;

        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
        foreach (var point in spawnPoints)
        {
            if (point == null) continue;
            Gizmos.DrawWireSphere(point.position, 0.5f);
            Gizmos.DrawLine(transform.position, point.position);
        }
    }
}
