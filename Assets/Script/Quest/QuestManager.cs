using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>单个任务的运行时进度（也用于存档）。</summary>
[Serializable]
public sealed class QuestProgress
{
    public string questId;
    public bool accepted;
    public bool completed;

    /// <summary>目标已完成、但还没回 NPC 交付。</summary>
    public bool readyToTurnIn;

    /// <summary>当前正在推进的目标下标（目标按顺序执行）。</summary>
    public int currentObjective;

    public List<int> progress = new List<int>();
}

/// <summary>
/// 任务系统核心：持有任务表，订阅 QuestEvents，按顺序推进目标，全部达成后等待 NPC 交付。
/// </summary>
public sealed class QuestManager : MonoBehaviour
{
    [SerializeField, Tooltip("所有任务；跑一次 Tools/任务/生成示例任务 会自动填好")]
    private List<QuestData> quests = new List<QuestData>();

    [SerializeField] private bool debugLogs = true;

    [SerializeField, Tooltip("场景启动时自动接取勾了 AutoAccept 的任务")]
    private bool acceptAutoQuests = true;

    /// <summary>任何一个任务的进度/状态变化时触发（HUD 用）。</summary>
    public event Action Changed;

    /// <summary>有任务刚交付完成（发奖后触发）。</summary>
    public event Action<QuestData> QuestCompleted;

    private readonly Dictionary<string, QuestData> _byId = new Dictionary<string, QuestData>();
    private readonly Dictionary<string, QuestProgress> _progress = new Dictionary<string, QuestProgress>();

    public IReadOnlyList<QuestData> Quests => quests;

    private void Awake()
    {
        _byId.Clear();

        foreach (var quest in quests)
        {
            if (quest == null || string.IsNullOrEmpty(quest.QuestId)) continue;

            _byId[quest.QuestId] = quest;
        }
    }

    private void OnEnable()
    {
        QuestEvents.Occurred += OnQuestEvent;
        CombatEvents.EnemyDied += OnEnemyDied;
        AnchorRegistry.UnlockChanged += OnAnchorUnlocked;

        Debug.Log($"[QUEST] 订阅击杀事件（{name}，场景 {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}）");
    }

    private void OnDisable()
    {
        QuestEvents.Occurred -= OnQuestEvent;
        CombatEvents.EnemyDied -= OnEnemyDied;
        AnchorRegistry.UnlockChanged -= OnAnchorUnlocked;
    }

    /// <summary>
    /// 把另一个场景里的任务表合并进来（新场景加载时用），保证只有一份进度。
    /// </summary>
    public void AbsorbFrom(QuestManager other)
    {
        if (other == null || other == this) return;

        foreach (var quest in other.quests)
        {
            if (quest == null) continue;

            RegisterQuest(quest);
        }

        Debug.Log($"[QUEST] 已合并另一个场景的任务表，共 {quests.Count} 条");
    }

    private void Start()
    {
        if (!acceptAutoQuests) return;

        foreach (var quest in quests)
        {
            if (quest != null && quest.AutoAccept) Accept(quest.QuestId);
        }
    }

    // ---------------------------------------------------------------- 外部接口

    public QuestProgress GetProgress(string questId)
    {
        return questId != null && _progress.TryGetValue(questId, out var value) ? value : null;
    }

    public bool IsAccepted(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.accepted;
    }

    public bool IsCompleted(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.completed;
    }

    public bool IsReadyToTurnIn(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.readyToTurnIn;
    }

    /// <summary>
    /// 运行时注册一条任务（调试窗口新建的任务资产不在场景预置列表里，用它补进来）。
    /// </summary>
    public void RegisterQuest(QuestData quest)
    {
        if (quest == null || string.IsNullOrEmpty(quest.QuestId)) return;

        if (!quests.Contains(quest)) quests.Add(quest);

        _byId[quest.QuestId] = quest;
    }

    /// <summary>接取任务；前置没完成或已接过会失败。</summary>
    public bool Accept(string questId)
    {
        if (!_byId.TryGetValue(questId, out var quest))
        {
            if (debugLogs) Debug.LogWarning($"[QUEST] 没有这个任务：{questId}");
            return false;
        }

        if (IsCompleted(questId) || IsAccepted(questId)) return false;

        var prerequisite = quest.PrerequisiteQuestId;
        if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite))
        {
            if (debugLogs) Debug.Log($"[QUEST] {quest.Title} 需要先完成 {prerequisite}");
            return false;
        }

        var progress = GetOrCreate(questId);
        progress.accepted = true;
        progress.completed = false;
        progress.readyToTurnIn = false;
        progress.currentObjective = 0;
        progress.progress.Clear();

        for (int i = 0; i < quest.Objectives.Count; i++) progress.progress.Add(0);

        if (debugLogs) Debug.Log($"[QUEST] 接取：{quest.Title}（共 {quest.Objectives.Count} 个目标）");
        Changed?.Invoke();

        return true;
    }

    /// <summary>调试用：直接给当前目标加进度。</summary>
    public void AddProgress(string questId, int objectiveIndex, int amount)
    {
        if (!_byId.TryGetValue(questId, out var quest)) return;

        var progress = GetOrCreate(questId);
        EnsureSlots(quest, progress);

        if (objectiveIndex < 0 || objectiveIndex >= progress.progress.Count) return;

        int required = quest.Objectives[objectiveIndex].required;
        progress.progress[objectiveIndex] = Mathf.Min(required, progress.progress[objectiveIndex] + amount);

        Advance(quest, progress);
        Changed?.Invoke();
    }

    /// <summary>回 NPC 交付：发奖并标记完成。</summary>
    public bool TurnIn(string questId)
    {
        if (!_byId.TryGetValue(questId, out var quest)) return false;

        var progress = GetProgress(questId);
        if (progress == null || !progress.readyToTurnIn) return false;

        progress.readyToTurnIn = false;
        progress.completed = true;
        progress.accepted = false;

        if (quest.RewardGold > 0)
        {
            var wallet = FindObjectOfType<PlayerWallet>(true);
            if (wallet != null) wallet.Add(quest.RewardGold);
        }

        if (debugLogs) Debug.Log($"[QUEST] 交付完成：{quest.Title}，奖励 {quest.RewardGold} 金币");

        QuestCompleted?.Invoke(quest);
        Changed?.Invoke();

        return true;
    }

    // ---------------------------------------------------------------- 事件来源

    private void OnEnemyDied(EnemyHealth enemy)
    {
        string enemyName = enemy != null ? enemy.name : null;

        if (debugLogs) Debug.Log($"[QUEST] 收到击杀事件：{enemyName}");

        QuestEvents.Report(QuestEventType.Kill, enemyName);
    }

    private void OnAnchorUnlocked()
    {
        QuestEvents.Report(QuestEventType.UnlockAnchor);
    }

    private void OnQuestEvent(QuestEvents.Notice notice)
    {
        foreach (var pair in _progress)
        {
            if (!pair.Value.accepted || pair.Value.completed || pair.Value.readyToTurnIn) continue;

            var quest = _byId.TryGetValue(pair.Key, out var data) ? data : null;
            if (quest == null) continue;
            if (quest.Objectives.Count == 0) continue;

            EnsureSlots(quest, pair.Value);

            int index = Mathf.Clamp(pair.Value.currentObjective, 0, quest.Objectives.Count - 1);
            var objective = quest.Objectives[index];

            if (!objective.Matches(notice.Type, notice.TargetId)) continue;
            if (pair.Value.progress[index] >= objective.required) continue;

            pair.Value.progress[index] = Mathf.Min(objective.required, pair.Value.progress[index] + notice.Amount);
            bool advanced = Advance(quest, pair.Value);

            if (debugLogs)
            {
                Debug.Log($"[QUEST] {quest.Title} 目标{index + 1}：{pair.Value.progress[index]}/{objective.required}"
                          + (advanced ? "（本目标完成）" : string.Empty));
            }

            Changed?.Invoke();
        }
    }

    /// <summary>当前目标达标就往后推，直到遇到未完成目标或全部完成。</summary>
    private bool Advance(QuestData quest, QuestProgress progress)
    {
        bool moved = false;

        while (progress.currentObjective < quest.Objectives.Count)
        {
            int index = progress.currentObjective;
            int required = quest.Objectives[index].required;

            if (index < progress.progress.Count && progress.progress[index] >= required)
            {
                progress.currentObjective++;
                moved = true;
                continue;
            }

            break;
        }

        if (progress.currentObjective >= quest.Objectives.Count && !progress.readyToTurnIn)
        {
            progress.readyToTurnIn = true;
            if (debugLogs) Debug.Log($"[QUEST] 目标全部完成，待交付：{quest.Title}");
        }

        return moved;
    }

    // ---------------------------------------------------------------- 工具

    private QuestProgress GetOrCreate(string questId)
    {
        if (_progress.TryGetValue(questId, out var existing)) return existing;

        var progress = new QuestProgress { questId = questId };
        _progress[questId] = progress;

        return progress;
    }

    private static void EnsureSlots(QuestData quest, QuestProgress progress)
    {
        while (progress.progress.Count < quest.Objectives.Count) progress.progress.Add(0);
    }

    /// <summary>调试用：清掉某个任务的进度，回到未接状态。</summary>
    public void DebugReset(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return;

        _progress.Remove(questId);
        Changed?.Invoke();

        if (debugLogs) Debug.Log($"[QUEST] 调试重置：{questId}");
    }

    /// <summary>HUD 用：取第一条已接未完成的任务。</summary>
    public QuestData TrackedQuest()
    {
        foreach (var quest in quests)
        {
            if (quest == null) continue;

            var progress = GetProgress(quest.QuestId);
            if (progress == null || !progress.accepted || progress.completed) continue;

            return quest;
        }

        return null;
    }

    /// <summary>当前追踪目标（给方向指示器找目标物体用）。</summary>
    public QuestObjective TrackedObjective(out QuestData quest)
    {
        quest = TrackedQuest();
        if (quest == null || quest.Objectives.Count == 0) return null;

        var progress = GetProgress(quest.QuestId);
        if (progress == null) return quest.Objectives[0];

        int index = Mathf.Clamp(progress.currentObjective, 0, quest.Objectives.Count - 1);

        return quest.Objectives[index];
    }

    /// <summary>HUD 追踪条文字：任务名 + 当前目标进度。</summary>
    public string TrackedProgressText(out string title, out string line)
    {
        title = string.Empty;
        line = string.Empty;

        var quest = TrackedQuest();
        if (quest == null) return null;

        title = quest.Title;
        var progress = GetProgress(quest.QuestId);

        if (progress != null && progress.readyToTurnIn)
        {
            line = "目标已完成，回 NPC 交付";
            return line;
        }

        if (quest.Objectives.Count == 0)
        {
            line = quest.Description;
            return line;
        }

        int index = progress != null
            ? Mathf.Clamp(progress.currentObjective, 0, quest.Objectives.Count - 1)
            : 0;

        var objective = quest.Objectives[index];
        int current = progress != null && progress.progress.Count > index ? progress.progress[index] : 0;

        string label = string.IsNullOrEmpty(objective.note) ? QuestData.TypeName(objective.type) : objective.note;

        line = $"{label} {current}/{objective.required}（{index + 1}/{quest.Objectives.Count}）";

        return line;
    }

    // ---------------------------------------------------------------- 存档

    public List<QuestProgress> Snapshot()
    {
        var list = new List<QuestProgress>();

        foreach (var pair in _progress)
        {
            list.Add(new QuestProgress
            {
                questId = pair.Value.questId,
                accepted = pair.Value.accepted,
                completed = pair.Value.completed,
                readyToTurnIn = pair.Value.readyToTurnIn,
                currentObjective = pair.Value.currentObjective,
                progress = new List<int>(pair.Value.progress),
            });
        }

        return list;
    }

    public void LoadFrom(List<QuestProgress> saved)
    {
        _progress.Clear();

        if (saved != null)
        {
            foreach (var entry in saved)
            {
                if (entry == null || string.IsNullOrEmpty(entry.questId)) continue;

                _progress[entry.questId] = new QuestProgress
                {
                    questId = entry.questId,
                    accepted = entry.accepted,
                    completed = entry.completed,
                    readyToTurnIn = entry.readyToTurnIn,
                    currentObjective = entry.currentObjective,
                    progress = entry.progress != null ? new List<int>(entry.progress) : new List<int>(),
                };
            }
        }

        Changed?.Invoke();
    }
}
