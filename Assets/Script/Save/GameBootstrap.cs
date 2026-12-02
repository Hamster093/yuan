using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 游戏状态总入口：把"读档 / 跨场景状态 / 自动保存"合成一条固定流程。
///
/// 每个场景加载完成时按顺序执行：
///   1. 绑定场景对象（Player、背包、仓库、任务系统）
///   2. 第一个场景才尝试读档
///   3. 把缓存状态套到新场景
///   4. 订阅变化事件
///   5. 记录一次当前状态
///
/// 顺序固定，避免"先捕获空状态、后读档"导致数据被覆盖。
/// 不需要在场景里挂任何东西。
/// </summary>
public static class GameBootstrap
{
    /// <summary>新游戏初始金币（调试用）。</summary>
    public const int StartingGold = 9999999;

    private static bool _firstSceneHandled;

    private static GameObject _player;
    private static Inventory _backpack;
    private static Inventory _warehouse;
    private static QuestManager _quests;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        HandleScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HandleScene();
    }

    private static void HandleScene()
    {
        EnsureQuitSaver();

        Bind();

        if (!_firstSceneHandled)
        {
            _firstSceneHandled = true;
            TryLoadSave();
        }

        ApplyState();
        Subscribe();
        Capture();

        // 统一刷新所有金币文本（读档/切场景后一次性推给 UI，避免各自轮询）
        WalletLabel.RefreshAll();

        Debug.Log($"[BOOT] 场景就绪：金币 {PlayerProgress.Gold}，等级 {PlayerProgress.Level}，"
                  + $"背包 {(_backpack != null ? _backpack.Stacks.Count : 0)} 格，"
                  + $"仓库 {(_warehouse != null ? _warehouse.Stacks.Count : 0)} 格");
    }

    // ---------------------------------------------------------------- 绑定

    private static void Bind()
    {
        var player = Object.FindObjectOfType<Player>(true);
        _player = player != null ? player.gameObject : null;

        _backpack = WorldState.FindInventory("BackpackInventory");
        _warehouse = WorldState.FindInventory("WarehouseInventory");
        _quests = Object.FindObjectOfType<QuestManager>(true);

        // 任务系统跨场景：保留第一份并让它常驻，新场景的任务表合并进来后再销毁新的。
        if (_persistentQuests == null)
        {
            _persistentQuests = _quests;

            if (_persistentQuests != null)
            {
                Object.DontDestroyOnLoad(_persistentQuests.gameObject);
                Debug.Log($"[BOOT] 任务系统设为常驻：{_persistentQuests.name}");
            }
        }

        // 场景里一直没有任务系统（例如直接进副本/登录场景）→ 自动建一个全局的，
        // 任务表从 Resources/QuestCatalog 读取，保证击杀、采集等事件有人接。
        if (_persistentQuests == null)
        {
            _persistentQuests = CreateGlobalQuestManager();
        }
        else if (_quests != null && _quests != _persistentQuests)
        {
            Debug.Log($"[BOOT] 新场景自带 QuestManager（{_quests.name}），任务表合并后销毁它");
            _persistentQuests.AbsorbFrom(_quests);
            Object.Destroy(_quests.gameObject);
        }

        _quests = _persistentQuests;
    }

    /// <summary>没有任务系统时自动建一个常驻的，并加载任务目录。</summary>
    private static QuestManager CreateGlobalQuestManager()
    {
        var go = new GameObject("[QuestSystem]");
        Object.DontDestroyOnLoad(go);

        var manager = go.AddComponent<QuestManager>();
        var catalog = Resources.Load<QuestCatalog>("QuestCatalog");

        if (catalog == null)
        {
            Debug.LogWarning("[BOOT] 没有 Resources/QuestCatalog，任务系统是空的。"
                             + "跑一次 Tools/任务/同步任务目录");
            return manager;
        }

        foreach (var quest in catalog.Quests)
        {
            if (quest != null) manager.RegisterQuest(quest);
        }

        Debug.Log($"[BOOT] 已自动创建全局任务系统，加载 {catalog.Quests.Count} 条任务");

        return manager;
    }

    private static QuestManager _persistentQuests;

    private static void TryLoadSave()
    {
        if (!SaveSystem.Exists())
        {
            // 新游戏：清掉上次运行留下的静态缓存（关掉 Domain Reload 时会残留）
            PlayerProgress.Reset();
            WorldState.Reset();

            // PlayerWallet 可能挂在场景物体上（不在 Player 预制体里），
            // 这里统一把初始金币写成调试值，避免受旧序列化值影响。
            var wallet = _player != null ? _player.GetComponent<PlayerWallet>() : null;
            if (wallet == null) wallet = Object.FindObjectOfType<PlayerWallet>(true);

            if (wallet != null) wallet.SetGold(StartingGold);
            else Debug.LogWarning("[BOOT] 场景里没有 PlayerWallet，初始金币没设置");

            Debug.Log($"[BOOT] 没有存档，按新游戏开始（已清空运行时缓存，初始金币 {StartingGold}）");
            return;
        }

        var data = SaveSystem.Load();
        if (data == null)
        {
            Debug.LogWarning("[BOOT] 存档读取失败，按新游戏开始");
            return;
        }

        SaveSystem.Apply(data);

        // 同步到内存缓存，之后切场景靠它们保持
        PlayerProgress.Restore(data.gold, data.level, data.equipped);
        WorldState.Restore(data.inventory, data.warehouse, data.quests, data.unlockedAnchors);

        Debug.Log("[BOOT] 已自动读取存档");

        // 读档时 Player 的 Start（出生点逻辑）还没执行，会覆盖我们设的位置。
        // 等两帧再写一次位置，保证"退出时站哪，读档就在哪"。
        var position = data.player.position;
        var yaw = data.player.yaw;

        DelayedRunner.Run(2, () =>
        {
            var player = Object.FindObjectOfType<Player>(true);
            if (player == null) return;

            var controller = player.GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;

            if (controller != null) controller.enabled = false;

            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            if (controller != null) controller.enabled = wasEnabled;

            Debug.Log($"[BOOT] 已恢复玩家位置 {position}");
        });
    }

    /// <summary>延迟几帧执行（等其它 Start 逻辑跑完）。</summary>
    private static class DelayedRunner
    {
        private static Runner _runner;

        public static void Run(int frames, System.Action action)
        {
            if (_runner == null)
            {
                var go = new GameObject("[DelayedRunner]");
                Object.DontDestroyOnLoad(go);
                _runner = go.AddComponent<Runner>();
            }

            _runner.StartCoroutine(Wait(frames, action));
        }

        private static System.Collections.IEnumerator Wait(int frames, System.Action action)
        {
            for (int i = 0; i < frames; i++) yield return null;

            action?.Invoke();
        }

        private sealed class Runner : MonoBehaviour { }
    }

    // ---------------------------------------------------------------- 套用与记录

    private static void ApplyState()
    {
        PlayerProgress.ApplyTo(_player);
        WorldState.ApplyToScene();
    }

    private static void Subscribe()
    {
        Unsubscribe();

        if (_player != null)
        {
            var wallet = _player.GetComponent<PlayerWallet>();
            if (wallet != null) wallet.Changed += OnGoldChanged;

            var level = _player.GetComponent<PlayerLevel>();
            if (level != null) level.Changed += OnLevelChanged;

            var equipment = _player.GetComponent<PlayerEquipment>();
            if (equipment != null) equipment.Changed += OnEquipmentChanged;
        }

        if (_backpack != null) _backpack.Changed += Capture;
        if (_warehouse != null) _warehouse.Changed += Capture;
        if (_quests != null) _quests.Changed += Capture;

        AnchorRegistry.UnlockChanged -= Capture;
        AnchorRegistry.UnlockChanged += Capture;
    }

    private static void Unsubscribe()
    {
        if (_backpack != null) _backpack.Changed -= Capture;
        if (_warehouse != null) _warehouse.Changed -= Capture;
        if (_quests != null) _quests.Changed -= Capture;
    }

    private static void Capture()
    {
        if (_player != null) PlayerProgress.CaptureFrom(_player);

        WorldState.CaptureFromScene();
    }

    private static void OnGoldChanged(int _) => Capture();

    private static void OnLevelChanged(int _) => Capture();

    private static void OnEquipmentChanged() => Capture();

    // ---------------------------------------------------------------- 退出保存

    private static void EnsureQuitSaver()
    {
        if (Object.FindObjectOfType<AutoSaveOnExit>() != null) return;

        var go = new GameObject("[AutoSave]");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<AutoSaveOnExit>();
    }
}

/// <summary>退出 / 切到后台时写盘一次。</summary>
public sealed class AutoSaveOnExit : MonoBehaviour
{
    private void OnApplicationQuit()
    {
        if (SaveSystem.Save(SaveSystem.Capture()))
        {
            Debug.Log("[SAVE] 退出前已自动保存");
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;

        SaveSystem.Save(SaveSystem.Capture());
    }
}
