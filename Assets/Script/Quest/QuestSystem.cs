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
/// 任务系统的唯一入口（静态服务，不依赖场景物体）。
///
/// 设计要点：
///   1. 任务表从 Resources/QuestCatalog 读取，不再存在场景组件上
///   2. 状态只保存在这里，切场景不丢、重复场景不会出现两份
///   3. 事件订阅在首次访问时完成一次，之后一直有效
///   4. 存档只跟这里交换 Snapshot / LoadFrom
///
/// 用法：QuestSystem.Accept("quest_05")、QuestSystem.Changed += ...
/// </summary>
public static class QuestSystem
{
    private static readonly Dictionary<string, QuestData> ById = new Dictionary<string, QuestData>();
    private static readonly Dictionary<string, QuestProgress> Progress = new Dictionary<string, QuestProgress>();

    private static bool _initialized;

    public static bool DebugLogs = true;

    /// <summary>任务进度/状态变化。</summary>
    public static event Action Changed;

    /// <summary>任务交付完成（发奖后）。</summary>
    public static event Action<QuestData> Completed;

    /// <summary>所有任务（来自任务目录）。</summary>
    public static IEnumerable<QuestData> All
    {
        get
        {
            EnsureInitialized();
            return ById.Values;
        }
    }

    // ---------------------------------------------------------------- 初始化

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        EnsureInitialized();
    }

    /// <summary>确保任务表与事件订阅就绪（幂等）。</summary>
    public static void EnsureInitialized()
    {
        if (_initialized) return;

        _initialized = true;

        LoadCatalog();

        QuestEvents.Occurred += OnQuestEvent;
        CombatEvents.EnemyDied += OnEnemyDied;
        AnchorRegistry.UnlockChanged += OnAnchorUnlocked;
        AnchorRegistry.TeleportPerformed += OnTeleportPerformed;

        AutoAcceptAvailable();
    }

    private static void LoadCatalog()
    {
        var catalog = Resources.Load<QuestCatalog>("QuestCatalog");

        if (catalog == null)
        {
            Debug.LogWarning("[QUEST] 没有 Resources/QuestCatalog，任务系统为空。"
                             + "跑一次 Tools/任务/同步任务目录");
            return;
        }

        foreach (var quest in catalog.Quests)
        {
            if (quest == null || string.IsNullOrEmpty(quest.QuestId)) continue;

            ById[quest.QuestId] = quest;
        }
    }

    private static void AutoAcceptAvailable()
    {
        var quests = new List<QuestData>(ById.Values);
        quests.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));

        foreach (var quest in quests)
        {
            if (quest == null || !quest.AutoAccept) continue;
            if (IsAccepted(quest.QuestId) || IsCompleted(quest.QuestId)) continue;

            var prerequisite = quest.PrerequisiteQuestId;
            if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite)) continue;

            Accept(quest.QuestId);
            return;
        }
    }

    /// <summary>运行时补注册（调试窗口/测试用）。</summary>
    public static void Register(QuestData quest)
    {
        if (quest == null || string.IsNullOrEmpty(quest.QuestId)) return;

        ById[quest.QuestId] = quest;
    }

    public static QuestData Find(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return null;

        EnsureInitialized();

        return ById.TryGetValue(questId, out var quest) ? quest : null;
    }

    // ---------------------------------------------------------------- 查询

    public static QuestProgress GetProgress(string questId)
    {
        EnsureInitialized();

        return questId != null && Progress.TryGetValue(questId, out var value) ? value : null;
    }

    public static bool IsAccepted(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.accepted;
    }

    public static bool IsCompleted(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.completed;
    }

    public static bool IsReadyToTurnIn(string questId)
    {
        var progress = GetProgress(questId);
        return progress != null && progress.readyToTurnIn;
    }

    /// <summary>HUD 用：第一条已接未完成的任务。</summary>
    public static QuestData TrackedQuest()
    {
        EnsureInitialized();

        foreach (var quest in ById.Values)
        {
            if (quest == null) continue;

            var progress = GetProgress(quest.QuestId);
            if (progress == null || !progress.accepted || progress.completed) continue;

            return quest;
        }

        return null;
    }

    /// <summary>当前正在推进的目标（方向指示器用）。</summary>
    public static QuestObjective TrackedObjective(out QuestData quest)
    {
        quest = TrackedQuest();
        if (quest == null || quest.Objectives.Count == 0) return null;

        var progress = GetProgress(quest.QuestId);
        if (progress == null) return quest.Objectives[0];

        int index = Mathf.Clamp(progress.currentObjective, 0, quest.Objectives.Count - 1);

        return quest.Objectives[index];
    }

    /// <summary>HUD 追踪条：任务名 + 当前目标进度。</summary>
    public static string TrackedText(out string title, out string line)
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

    // ---------------------------------------------------------------- 变更

    public static bool Accept(string questId)
    {
        EnsureInitialized();

        var quest = Find(questId);

        if (quest == null)
        {
            if (DebugLogs) Debug.LogWarning($"[QUEST] 没有这个任务：{questId}");
            return false;
        }

        if (IsCompleted(questId) || IsAccepted(questId)) return false;

        var prerequisite = quest.PrerequisiteQuestId;
        if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite))
        {
            if (DebugLogs) Debug.Log($"[QUEST] {quest.Title} 需要先完成 {prerequisite}");
            return false;
        }

        var progress = GetOrCreate(questId);
        progress.accepted = true;
        progress.completed = false;
        progress.readyToTurnIn = false;
        progress.currentObjective = 0;
        progress.progress.Clear();

        for (int i = 0; i < quest.Objectives.Count; i++) progress.progress.Add(0);

        if (DebugLogs) Debug.Log($"[QUEST] 接取：{quest.Title}（共 {quest.Objectives.Count} 个目标）");

        Changed?.Invoke();
        return true;
    }

    public static void AddProgress(string questId, int objectiveIndex, int amount)
    {
        var quest = Find(questId);
        if (quest == null) return;

        var progress = GetOrCreate(questId);
        EnsureSlots(quest, progress);

        if (objectiveIndex < 0 || objectiveIndex >= progress.progress.Count) return;

        int required = quest.Objectives[objectiveIndex].required;
        progress.progress[objectiveIndex] = Mathf.Min(required, progress.progress[objectiveIndex] + amount);

        Advance(quest, progress);
        Changed?.Invoke();
    }

    public static bool TurnIn(string questId)
    {
        var quest = Find(questId);
        if (quest == null) return false;

        var progress = GetProgress(questId);
        if (progress == null || !progress.readyToTurnIn) return false;

        progress.readyToTurnIn = false;
        progress.completed = true;
        progress.accepted = false;

        if (quest.RewardGold > 0)
        {
            var wallet = UnityEngine.Object.FindObjectOfType<PlayerWallet>(true);
            if (wallet != null) wallet.Add(quest.RewardGold);
        }

        if (DebugLogs) Debug.Log($"[QUEST] 交付完成：{quest.Title}，奖励 {quest.RewardGold} 金币");

        Completed?.Invoke(quest);
        Changed?.Invoke();

        // 交付后自动接下一环，保证 HUD 始终有指引
        if (!string.IsNullOrEmpty(quest.NextQuestId))
        {
            var next = Find(quest.NextQuestId);
            if (next != null) Accept(next.QuestId);
        }

        return true;
    }

    public static void ResetQuest(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return;

        Progress.Remove(questId);
        Changed?.Invoke();
    }

    /// <summary>下一个可以接的任务（前置满足、未接、未完成）。</summary>
    public static QuestData NextAcceptableQuest()
    {
        EnsureInitialized();

        QuestData best = null;

        foreach (var quest in ById.Values)
        {
            if (quest == null) continue;
            if (IsAccepted(quest.QuestId) || IsCompleted(quest.QuestId)) continue;

            var prerequisite = quest.PrerequisiteQuestId;
            if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite)) continue;

            if (best == null || quest.SortOrder < best.SortOrder) best = quest;
        }

        return best;
    }

    /// <summary>按 npcId 找场景里的 NPC 显示名（找不到就返回 id）。</summary>
    public static string NpcDisplayName(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return "NPC";

        foreach (var npc in UnityEngine.Object.FindObjectsOfType<NpcInteractable>(true))
        {
            if (npc != null && npc.NpcId == npcId) return npc.SpeakerName;
        }

        return npcId;
    }

    /// <summary>没有进行中任务时的提示，例如"去找村长聊聊吧"。</summary>
    public static string HintText()
    {
        var next = NextAcceptableQuest();

        if (next == null) return "暂无任务";

        return $"去找{ NpcDisplayName(next.GiverNpcId) }聊聊吧";
    }

    // ---------------------------------------------------------------- NPC 交互

    /// <summary>
    /// NPC 被交互时的唯一入口：按"待交付 → 进行中 → 可接取 → 闲聊"顺序处理。
    /// NPC 不持有任何任务引用，全部在这里解析。
    /// </summary>
    public static void InteractWithNpc(string npcId, string speaker, System.Collections.Generic.IReadOnlyList<string> idleLines)
    {
        EnsureInitialized();

        if (string.IsNullOrEmpty(npcId)) return;

        var turnIn = FindTurnInFor(npcId);

        if (turnIn != null)
        {
            if (turnIn.HasTurnInLines)
            {
                DialogueUI.PlayLines(speaker, turnIn.TurnInLines, () => CompleteAndChain(turnIn));
            }
            else if (CompleteAndChain(turnIn))
            {
                FloatingToast.Show($"完成任务：{turnIn.Title}");
            }

            return;
        }

        var active = FindActiveFor(npcId);

        if (active != null && active.InProgressLines.Count > 0)
        {
            DialogueUI.PlayLines(speaker, active.InProgressLines, null);
            return;
        }

        var acceptable = FindAcceptableFor(npcId);

        if (acceptable != null)
        {
            if (acceptable.HasAcceptLines)
            {
                DialogueUI.PlayLines(speaker, acceptable.AcceptLines, () => Accept(acceptable.QuestId));
            }
            else if (Accept(acceptable.QuestId))
            {
                FloatingToast.Show($"接受任务：{acceptable.Title}");
            }

            return;
        }

        // 接取/交付如果没有配台词，至少给一条飘字反馈，避免"点了没反应"\n        if (idleLines != null && idleLines.Count > 0) DialogueUI.PlayLines(speaker, idleLines, null);
        else FloatingToast.Show($"{speaker}：暂时没什么事。");
    }

    /// <summary>
    /// 交付完成即可，不自动接下一环。
    /// 下一环由玩家再去找发布者对话接取（HUD 会提示"去找谁接"）。
    /// </summary>
    private static bool CompleteAndChain(QuestData quest)
    {
        return TurnIn(quest.QuestId);
    }

    private static QuestData FindTurnInFor(string npcId)
    {
        QuestData best = null;

        foreach (var quest in ById.Values)
        {
            if (quest == null || quest.TurnInNpcId != npcId) continue;
            if (!IsReadyToTurnIn(quest.QuestId)) continue;

            if (best == null || quest.SortOrder < best.SortOrder) best = quest;
        }

        return best;
    }

    private static QuestData FindActiveFor(string npcId)
    {
        foreach (var quest in ById.Values)
        {
            if (quest == null) continue;
            if (quest.GiverNpcId != npcId && quest.TurnInNpcId != npcId) continue;
            if (!IsAccepted(quest.QuestId)) continue;

            return quest;
        }

        return null;
    }

    private static QuestData FindAcceptableFor(string npcId)
    {
        QuestData best = null;

        foreach (var quest in ById.Values)
        {
            if (quest == null || quest.GiverNpcId != npcId) continue;
            if (IsAccepted(quest.QuestId) || IsCompleted(quest.QuestId)) continue;

            var prerequisite = quest.PrerequisiteQuestId;
            if (!string.IsNullOrEmpty(prerequisite) && !IsCompleted(prerequisite)) continue;

            if (best == null || quest.SortOrder < best.SortOrder) best = quest;
        }

        return best;
    }

    // ---------------------------------------------------------------- 事件

    private static void OnEnemyDied(EnemyHealth enemy)
    {
        string enemyName = enemy != null ? enemy.EnemyId : null;

        if (DebugLogs) Debug.Log($"[QUEST] 收到击杀事件：{enemyName}");

        QuestEvents.Report(QuestEventType.Kill, enemyName);
    }

    private static void OnAnchorUnlocked()
    {
        QuestEvents.Report(QuestEventType.UnlockAnchor);
    }

    private static void OnTeleportPerformed(TeleportAnchor anchor)
    {
        QuestEvents.Report(QuestEventType.Teleport, anchor != null ? anchor.AnchorId : null);
    }

    private static void OnQuestEvent(QuestEvents.Notice notice)
    {
        EnsureInitialized();

        foreach (var pair in Progress)
        {
            if (!pair.Value.accepted || pair.Value.completed || pair.Value.readyToTurnIn) continue;

            var quest = Find(pair.Key);
            if (quest == null || quest.Objectives.Count == 0) continue;

            EnsureSlots(quest, pair.Value);

            int index = Mathf.Clamp(pair.Value.currentObjective, 0, quest.Objectives.Count - 1);
            var objective = quest.Objectives[index];

            if (!objective.Matches(notice.Type, notice.TargetId)) continue;
            if (pair.Value.progress[index] >= objective.required) continue;

            pair.Value.progress[index] = Mathf.Min(objective.required, pair.Value.progress[index] + notice.Amount);
            bool advanced = Advance(quest, pair.Value);

            if (DebugLogs)
            {
                Debug.Log($"[QUEST] {quest.Title} 目标{index + 1}：{pair.Value.progress[index]}/{objective.required}"
                          + (advanced ? "（本目标完成）" : string.Empty));
            }

            Changed?.Invoke();
        }
    }

    private static bool Advance(QuestData quest, QuestProgress progress)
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
            if (DebugLogs) Debug.Log($"[QUEST] 目标全部完成，待交付：{quest.Title}");
        }

        return moved;
    }

    private static QuestProgress GetOrCreate(string questId)
    {
        if (Progress.TryGetValue(questId, out var existing)) return existing;

        var progress = new QuestProgress { questId = questId };
        Progress[questId] = progress;

        return progress;
    }

    private static void EnsureSlots(QuestData quest, QuestProgress progress)
    {
        while (progress.progress.Count < quest.Objectives.Count) progress.progress.Add(0);
    }

    /// <summary>当前进行中的任务（按 sortOrder）。</summary>
    public static System.Collections.Generic.List<QuestData> AcceptedQuests()
    {
        EnsureInitialized();

        var list = new System.Collections.Generic.List<QuestData>();

        foreach (var quest in ById.Values)
        {
            if (quest == null) continue;
            if (!IsAccepted(quest.QuestId)) continue;

            list.Add(quest);
        }

        list.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));

        return list;
    }

    /// <summary>已完成的任务。</summary>
    public static System.Collections.Generic.List<QuestData> CompletedQuests()
    {
        EnsureInitialized();

        var list = new System.Collections.Generic.List<QuestData>();

        foreach (var quest in ById.Values)
        {
            if (quest == null) continue;
            if (!IsCompleted(quest.QuestId)) continue;

            list.Add(quest);
        }

        list.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));

        return list;
    }

    /// <summary>某个目标的进度文字，例如「采集 ×5  3/5」。</summary>
    public static string ObjectiveText(QuestData quest, int index)
    {
        if (quest == null || quest.Objectives.Count == 0) return string.Empty;

        index = Mathf.Clamp(index, 0, quest.Objectives.Count - 1);

        var objective = quest.Objectives[index];
        var progress = GetProgress(quest.QuestId);

        int current = progress != null && progress.progress.Count > index ? progress.progress[index] : 0;

        string done = current >= objective.required ? "✔" : "·";
        string label = string.IsNullOrEmpty(objective.note) ? QuestData.TypeName(objective.type) : objective.note;

        return $"{done} {label}  {current}/{objective.required}";
    }

    // ---------------------------------------------------------------- 存档

    public static List<QuestProgress> Snapshot()
    {
        var list = new List<QuestProgress>();

        foreach (var pair in Progress)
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

    public static void LoadFrom(List<QuestProgress> saved)
    {
        EnsureInitialized();

        Progress.Clear();

        if (saved != null)
        {
            foreach (var entry in saved)
            {
                if (entry == null || string.IsNullOrEmpty(entry.questId)) continue;

                Progress[entry.questId] = new QuestProgress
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

        AutoAcceptAvailable();
        Changed?.Invoke();
    }

    /// <summary>新游戏时清空。</summary>
    public static void ResetAll()
    {
        Progress.Clear();
        AutoAcceptAvailable();
        Changed?.Invoke();
    }
}
