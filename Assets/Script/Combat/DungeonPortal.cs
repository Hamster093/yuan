using System.Collections.Generic;
using Mirror;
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
    [SerializeField, Tooltip("单机用的敌人预制体")]
    private GameObject enemyPrefab;

    [SerializeField, Tooltip("联机用的敌人预制体；留空则 Resources/Network/NetworkEnemy")]
    private GameObject networkEnemyPrefab;

    [SerializeField, Tooltip("出生点，数量不足时复用最后一个")]
    private Transform[] spawnPoints = new Transform[0];

    [SerializeField, Min(1), Tooltip("本次副本要打几只怪，全部死亡才算清场")]
    private int enemyCount = 1;

    [SerializeField, Min(0f), Tooltip("清场后物体重新出现的延迟")]
    private float respawnDelay = 3f;

    [SerializeField, Min(0f), Tooltip("清场后自动回主城的延迟（当前不做结算，直接返回）")]
    private float returnDelay = 2f;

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
    private float _fightStartedAt;
    private bool _clearScheduled;
    private bool _returning;

    public State CurrentState => _state;

    /// <summary>本次副本的怪物总数。</summary>
    public int TotalEnemies => enemyCount;

    /// <summary>还活着的怪物数量。</summary>
    public int RemainingEnemies => _alive.Count;

    public bool IsFighting => _state == State.Fighting;

    private void Awake()
    {
        if (visualRoot == null) visualRoot = gameObject;

        _player = FindLocalPlayer()?.transform;
    }

    private static Player FindLocalPlayer()
    {
        var identity = NetworkClient.localPlayer;
        if (identity != null)
        {
            var local = identity.GetComponent<Player>();
            if (local != null) return local;
        }

        foreach (var player in FindObjectsOfType<Player>())
        {
            if (player.IsLocallyControlled) return player;
        }

        return null;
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
            var local = FindLocalPlayer();
            if (local != null) _player = local.transform;
            return;
        }

        bool inRange = Vector3.Distance(_player.position, transform.position) <= interactRadius;

        // 别的客户端触发刷怪时，这边也要切到战斗状态（服务器只负责刷怪）
        if (_state == State.Ready && EnemyRegistry.AliveCount > 0)
        {
            _state = State.Fighting;
            _fightStartedAt = Time.time;
            _clearScheduled = false;
            SetVisible(false);
        }

        switch (_state)
        {
            case State.Ready:
                SetPrompt(inRange, startLabel);
                if (inRange && !SocialUI.IsOpen && !FriendPanel.IsOpen && !PartyPanel.IsOpen && !SocialOverlay.AnyModalOpen && Input.GetKeyDown(interactKey)) StartFight();
                break;

            case State.Cleared:
                SetPrompt(inRange, leaveLabel);
                if (inRange && !SocialUI.IsOpen && !FriendPanel.IsOpen && !PartyPanel.IsOpen && !SocialOverlay.AnyModalOpen && Input.GetKeyDown(interactKey)) Leave();
                break;

            case State.Fighting:
                SetPrompt(false, null);

                // 客户端不刷怪，用网络敌人的存活数判断清场
                if (NetworkClient.active && !NetworkServer.active && !_clearScheduled
                    && Time.time - _fightStartedAt > 1f
                    && EnemyRegistry.AliveCount == 0)
                {
                    _clearScheduled = true;
                    Invoke(nameof(Reappear), respawnDelay);
                }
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
        if (!NetworkServer.active && !NetworkClient.active)
        {
            StartOfflineFight();
            return;
        }

        if (!SocialClient.CanStartDungeon)
        {
            SocialClient.ShowSystem("只有队长可以开怪");
            return;
        }

        if (NetworkServer.active)
        {
            ServerStartFight();
            return;
        }

        // 客户端只负责发请求和本地表现，敌人由服务器生成
        var player = FindLocalPlayer();
        if (player == null || !player.isLocalPlayer) return;

        _state = State.Fighting;
        _alive.Clear();
        _clearScheduled = false;
        _fightStartedAt = Time.time;

        SetPrompt(false, null);
        SetVisible(false);

        player.RequestDungeonStart();
    }

    /// <summary>单机直接本地刷怪，保留原来的副本流程。</summary>
    private void StartOfflineFight()
    {
        if (enemyPrefab == null)
        {
            Debug.LogWarning("[DUNGEON] 没有配置敌人预制体");
            return;
        }

        _state = State.Fighting;
        _alive.Clear();
        _clearScheduled = false;
        _fightStartedAt = Time.time;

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
    }

    /// <summary>服务器刷怪；客户端通过 CmdRequestDungeonStart 触发。</summary>
    public void ServerStartFight()
    {
        if (!NetworkServer.active || _state == State.Fighting) return;

        var prefab = networkEnemyPrefab;

        if (prefab == null) prefab = Resources.Load<GameObject>("Network/NetworkEnemy");
        if (prefab == null) prefab = enemyPrefab;

        if (prefab == null)
        {
            Debug.LogWarning("[DUNGEON] 没有配置敌人预制体");
            return;
        }

        _state = State.Fighting;
        _alive.Clear();
        _clearScheduled = false;
        _fightStartedAt = Time.time;

        SetPrompt(false, null);

        for (int i = 0; i < enemyCount; i++)
        {
            Transform spawn = spawnPoints.Length > 0
                ? spawnPoints[Mathf.Min(i, spawnPoints.Length - 1)]
                : transform;

            var instance = Instantiate(prefab, spawn.position, spawn.rotation);
            var health = instance.GetComponent<EnemyHealth>();
            if (health != null) _alive.Add(health);

            if (instance.GetComponent<NetworkIdentity>() != null)
            {
                NetworkServer.Spawn(instance);
            }
            else
            {
                Debug.LogWarning("[DUNGEON] 敌人预制体没有 NetworkIdentity，客户端看不到。请生成联机敌人预制体。");
            }
        }

        SetVisible(false);

        if (debugLogs) Debug.Log($"[DUNGEON] 服务器刷出 {enemyCount} 只怪");
    }

    private void OnEnemyDied(EnemyHealth enemy)
    {
        if (_state != State.Fighting) return;
        if (!_alive.Remove(enemy)) return;

        if (debugLogs) Debug.Log($"[DUNGEON] 剩余 {_alive.Count} 只");

        if (_alive.Count > 0) return;

        float delay = returnDelay > 0f ? returnDelay : 2f;

        if (NetworkServer.active)
        {
            if (debugLogs) Debug.Log($"[DUNGEON] 清场，{delay:0.0} 秒后弹出结算");
            Invoke(nameof(ShowSettlement), delay);
            return;
        }

        if (NetworkClient.active) return;

        if (debugLogs) Debug.Log($"[DUNGEON] 清场，{delay:0.0} 秒后自动返回主城");
        Invoke(nameof(ReturnToMainCity), delay);
    }

    private void ShowSettlement()
    {
        if (!NetworkServer.active) return;

        DungeonSettlementServer.Begin(DungeonSettlementServer.RewardGold);
    }

    /// <summary>当前副本当 Boss 战用，不结算，清场后直接回主城。</summary>
    private void ReturnToMainCity()
    {
        if (_returning) return;
        _returning = true;

        if (string.IsNullOrEmpty(exitSceneName))
        {
            Debug.LogWarning("[DUNGEON] 没有配置返回场景名");
            return;
        }

        // 联机由服务器切场景，所有客户端跟随
        if (NetworkServer.active)
        {
            NetworkManager.singleton.ServerChangeScene(exitSceneName);
            return;
        }

        // 客户端本地不切，等服务器的 SceneMessage
        if (NetworkClient.active) return;

        // 单机
        SceneManager.LoadScene(exitSceneName);
    }

    private void Reappear()
    {
        _clearScheduled = false;
        _state = repeatable ? State.Cleared : State.Ready;
        SetVisible(true);
    }

    private void Leave()
    {
        if (string.IsNullOrEmpty(exitSceneName))
        {
            Debug.LogWarning("[DUNGEON] 没有配置离开场景名");
            return;
        }

        if (NetworkServer.active)
        {
            NetworkManager.singleton.ServerChangeScene(exitSceneName);
            return;
        }

        var player = FindLocalPlayer();
        if (player != null && player.isLocalPlayer)
        {
            player.RequestScene(exitSceneName);
            return;
        }

        // 单机回退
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
