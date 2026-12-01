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

    public List<int> progress = new List<int>();
}

/// <summary>
/// 任务系统核心：持有任务表，订阅 QuestEvents，推进进度，完成时发奖。
///
/// 放在场景里任意物体上即可（或用菜单 Tools/任务/生成示例任务 一并创建）。
/// 未来新系统（钓鱼/种植/抽卡）只需要调 QuestEvents.Report，别的都不用动。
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

    /// <summary>有任务刚完成（发奖后触发）。</summary>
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
    }

    private void OnDisable()
    {
        QuestEvents.Occurred -= OnQuestEvent;
        CombatEvents.EnemyDied -= OnEnemyDied;
        AnchorRegistry.UnlockChanged -= OnAnchorUnlocked;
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

    /// <summary>接取任务；前置没完成或已接过会失败。</summary>
    public bool Accept(string questId)
    {
        if (!_byId.TryGetValue(questId, out var quest))
        {
            if (debugLogs) Debug.LogWarning($"[QUEST] 没有这个任务：{questId}");
            return false;
        }

        if (IsCompleted(questId)) return false;
        if (IsAccepted(questId)) return false;

        var prerequisite = quest.PrerequisiteQuestId;
        if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite))
        {
            if (debugLogs) Debug.Log($"[QUEST] {quest.Title} 需要先完成 {prerequisite}");
            return false;
        }

        var progress = GetOrCreate(questId);
        progress.accepted = true;
        progress.progress.Clear();

        for (int i = 0; i < quest.Objectives.Count; i++) progress.progress.Add(0);

        if (debugLogs) Debug.Log($"[QUEST] 接取：{quest.Title}");
        Changed?.Invoke();

        return true;
    }

    /// <summary>可以直接推进某个任务（调试用，也方便脚本化演示）。</summary>
    public void AddProgress(string questId, int objectiveIndex, int amount)
    {
        var quest = _byId.TryGetValue(questId, out var value) ? value : null;
        if (quest == null) return;

        var progress = GetOrCreate(questId);
        EnsureSlots(quest, progress);

        if (objectiveIndex < 0 || objectiveIndex >= progress.progress.Count) return;

        int required = quest.Objectives[objectiveIndex].required;
        progress.progress[objectiveIndex] = Mathf.Min(required, progress.progress[objectiveIndex] + amount);

        CheckComplete(quest, progress);
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- 事件来源

    private void OnEnemyDied(EnemyHealth enemy)
    {
        // 敌人没有配置 id 时用物体名兜底
        QuestEvents.Report(QuestEventType.Kill, enemy != null ? enemy.name : null);
    }

    private void OnAnchorUnlocked()
    {
        QuestEvents.Report(QuestEventType.UnlockAnchor);
    }

    private void OnQuestEvent(QuestEvents.Notice notice)
    {
        foreach (var pair in _progress)
        {
            if (!pair.Value.accepted || pair.Value.completed) continue;

            var quest = _byId.TryGetValue(pair.Key, out var data) ? data : null;
            if (quest == null) continue;

            EnsureSlots(quest, pair.Value);

            bool touched = false;

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                var objective = quest.Objectives[i];
                if (!objective.Matches(notice.Type, notice.TargetId)) continue;
                if (pair.Value.progress[i] >= objective.required) continue;

                pair.Value.progress[i] = Mathf.Min(objective.required, pair.Value.progress[i] + notice.Amount);
                touched = true;

                if (debugLogs)
                {
                    Debug.Log($"[QUEST] {quest.Title}：{i} → {pair.Value.progress[i]}/{objective.required}");
                }
            }

            if (!touched) continue;

            CheckComplete(quest, pair.Value);
            Changed?.Invoke();
        }
    }

    private void CheckComplete(QuestData quest, QuestProgress progress)
    {
        if (progress.completed || progress.readyToTurnIn) return;

        for (int i = 0; i < quest.Objectives.Count; i++)
        {
            if (progress.progress[i] < quest.Objectives[i].required) return;
        }

        // 目标完成 ≠ 任务完成：等玩家回 NPC 交付才发奖
        progress.readyToTurnIn = true;

        if (debugLogs) Debug.Log($"[QUEST] 目标完成，待交付：{quest.Title}");

        Changed?.Invoke();
    }

    /// <summary>回 NPC 交付：发奖并标记任务完成。</summary>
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

    public bool IsReadyToTurnIn(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.readyToTurnIn;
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

    /// <summary>当前正在追踪的任务（HUD 用）：取第一条未完成的已接任务。</summary>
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

    /// <summary>
    /// HUD 追踪条需要的两段文字：
    ///   title = 任务名
    ///   line  = 简报，多目标用「，」拼起来，例如「采集 ×5 3/5，开启宝箱 ×2 0/2」
    /// </summary>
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

        var parts = new List<string>();

        for (int i = 0; i < quest.Objectives.Count; i++)
        {
            var objective = quest.Objectives[i];
            int current = progress != null && progress.progress.Count > i ? progress.progress[i] : 0;

            string label = string.IsNullOrEmpty(objective.note)
                ? QuestData.TypeName(objective.type)
                : objective.note;

            parts.Add($"{label} {current}/{objective.required}");
        }

        line = string.Join("，", parts);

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
                    progress = entry.progress != null ? new List<int>(entry.progress) : new List<int>(),
                };
            }
        }

        Changed?.Invoke();
    }
}
