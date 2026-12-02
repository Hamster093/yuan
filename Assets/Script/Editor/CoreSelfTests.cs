using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 核心逻辑自测（不依赖 Unity Test Framework）。
///
/// 为什么不用 UTF：项目代码都在 Assembly-CSharp（没有 asmdef），
/// 测试程序集无法引用预定义程序集，除非把整个项目拆成 asmdef。
/// 这个运行器覆盖同样的断言，且能一键跑 / 命令行跑。
///
/// 菜单：Tools/测试/运行核心逻辑自测
/// 命令行：
///   Unity.exe -quit -batchmode -projectPath &lt;项目&gt; -executeMethod CoreSelfTests.RunAll -logFile -
/// </summary>
public static class CoreSelfTests
{
    private static int _passed;
    private static int _failed;

    [MenuItem("Tools/测试/运行核心逻辑自测", false, 300)]
    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        var started = DateTime.Now;

        Debug.Log("[TEST] ===== 开始核心逻辑自测 =====");

        RunCase("存档：v1 → v2 迁移补齐字段", TestSaveMigration);
        RunCase("存档：宝箱/采集/任务往返保存", TestSaveRoundtrip);
        RunCase("世界标记：宝箱开启记忆", TestChestFlags);
        RunCase("世界标记：采集冷却往返", TestGatherCooldown);
        RunCase("任务：目标顺序推进 + 待交付", TestQuestProgression);
        RunCase("任务：进度快照往返", TestQuestSnapshot);

        var elapsed = (DateTime.Now - started).TotalMilliseconds;

        string summary = $"[TEST] ===== 结束：通过 {_passed}，失败 {_failed}（{elapsed:0} ms）=====";

        if (_failed == 0) Debug.Log(summary);
        else Debug.LogError(summary);

        if (_failed > 0 && Application.isBatchMode) EditorApplication.Exit(1);
    }

    // ---------------------------------------------------------------- 用例

    private static void TestSaveMigration()
    {
        var path = TempPath("migrate.json");

        var legacy = new SaveData
        {
            version = 1,
            gold = 777,
            inventory = null,
            warehouse = null,
            equipped = null,
            quests = null,
            unlockedAnchors = null,
        };

        File.WriteAllText(path, JsonUtility.ToJson(legacy));

        var loaded = SaveSystem.Load(path);

        Check(loaded != null, "旧存档能读出来");
        Check(loaded.version == SaveSystem.CurrentVersion, $"版本升到 {SaveSystem.CurrentVersion}");
        Check(loaded.inventory != null, "背包列表已补齐");
        Check(loaded.warehouse != null, "仓库列表已补齐");
        Check(loaded.equipped != null, "装备列表已补齐");
        Check(loaded.quests != null, "任务列表已补齐");
        Check(loaded.openedChests != null, "宝箱列表已补齐");
        Check(loaded.gathers != null, "采集冷却列表已补齐");
        Check(loaded.gold == 777, "金币保留");

        File.Delete(path);
    }

    private static void TestSaveRoundtrip()
    {
        var path = TempPath("roundtrip.json");

        var data = new SaveData { version = SaveSystem.CurrentVersion, gold = 123 };
        data.openedChests.Add("scene_chest_1");
        data.gathers.Add(new GatherState { id = "scene_gather_1", readyAtUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks });

        Check(SaveSystem.Save(data, path), "写盘成功");

        var loaded = SaveSystem.Load(path);

        Check(loaded != null, "读盘成功");
        Check(loaded.openedChests.Count == 1 && loaded.openedChests[0] == "scene_chest_1", "宝箱 id 往返一致");
        Check(loaded.gathers.Count == 1 && loaded.gathers[0].id == "scene_gather_1", "采集 id 往返一致");
        Check(loaded.gold == 123, "金币往返一致");

        File.Delete(path);
    }

    private static void TestChestFlags()
    {
        WorldFlags.Reset();

        Check(!WorldFlags.IsChestOpened("c1"), "初始未开启");

        WorldFlags.MarkChestOpened("c1");

        Check(WorldFlags.IsChestOpened("c1"), "标记后为已开启");
        Check(WorldFlags.SnapshotChests().Count == 1, "快照包含 1 条");

        WorldFlags.Reset();
        WorldFlags.LoadChests(new List<string> { "c2" });

        Check(WorldFlags.IsChestOpened("c2"), "读档后已开启");
        Check(!WorldFlags.IsChestOpened("c1"), "未记录的仍为未开启");

        WorldFlags.Reset();
    }

    private static void TestGatherCooldown()
    {
        WorldFlags.Reset();

        Check(Mathf.Approximately(WorldFlags.GatherCooldownLeft("g1"), 0f), "初始无冷却");

        WorldFlags.MarkGathered("g1", 30f);

        float left = WorldFlags.GatherCooldownLeft("g1");
        Check(left > 25f && left <= 30f, $"冷却约 30 秒（实际 {left:0.0}）");

        var snapshot = WorldFlags.SnapshotGather();
        WorldFlags.Reset();
        WorldFlags.LoadGather(snapshot);

        Check(WorldFlags.GatherCooldownLeft("g1") > 20f, "冷却可往返保存");

        WorldFlags.Reset();
    }

    private static void TestQuestProgression()
    {
        QuestSystem.EnsureInitialized();
        QuestSystem.ResetAll();

        var quest = ScriptableObject.CreateInstance<QuestData>();

        try
        {
            var so = new SerializedObject(quest);
            so.FindProperty("questId").stringValue = "test_quest";
            so.FindProperty("title").stringValue = "测试任务";

            var objectives = so.FindProperty("objectives");
            objectives.arraySize = 2;

            var first = objectives.GetArrayElementAtIndex(0);
            first.FindPropertyRelative("type").enumValueIndex = (int)QuestEventType.Gather;
            first.FindPropertyRelative("targetId").stringValue = string.Empty;
            first.FindPropertyRelative("required").intValue = 2;

            var second = objectives.GetArrayElementAtIndex(1);
            second.FindPropertyRelative("type").enumValueIndex = (int)QuestEventType.Talk;
            second.FindPropertyRelative("targetId").stringValue = "npc_chief";
            second.FindPropertyRelative("required").intValue = 1;

            so.ApplyModifiedPropertiesWithoutUndo();

            QuestSystem.Register(quest);

            Check(QuestSystem.Accept("test_quest"), "接取成功");
            Check(!QuestSystem.IsReadyToTurnIn("test_quest"), "刚接取不能交付");

            QuestEvents.Report(QuestEventType.Gather, "mat_011", 1);
            Check(!QuestSystem.IsReadyToTurnIn("test_quest"), "目标 1 只完成一半");

            QuestEvents.Report(QuestEventType.Gather, "mat_011", 1);
            Check(!QuestSystem.IsReadyToTurnIn("test_quest"), "目标 1 完成后不能直接交付（还有目标 2）");

            var progress = QuestSystem.GetProgress("test_quest");
            Check(progress != null && progress.currentObjective == 1, "已推进到目标 2");

            // 错误目标 id 不应计数
            QuestEvents.Report(QuestEventType.Talk, "npc_other", 1);
            Check(!QuestSystem.IsReadyToTurnIn("test_quest"), "错误目标不计数");

            QuestEvents.Report(QuestEventType.Talk, "npc_chief", 1);
            Check(QuestSystem.IsReadyToTurnIn("test_quest"), "全部目标完成 → 待交付");

            Check(QuestSystem.TurnIn("test_quest"), "交付成功");
            Check(QuestSystem.IsCompleted("test_quest"), "标记为已完成");
        }
        finally
        {
            QuestSystem.ResetQuest("test_quest");
            UnityEngine.Object.DestroyImmediate(quest);
        }
    }

    private static void TestQuestSnapshot()
    {
        QuestSystem.EnsureInitialized();
        QuestSystem.ResetAll();

        var quest = ScriptableObject.CreateInstance<QuestData>();

        try
        {
            var so = new SerializedObject(quest);
            so.FindProperty("questId").stringValue = "test_snapshot";

            var objectives = so.FindProperty("objectives");
            objectives.arraySize = 1;

            var first = objectives.GetArrayElementAtIndex(0);
            first.FindPropertyRelative("type").enumValueIndex = (int)QuestEventType.Kill;
            first.FindPropertyRelative("required").intValue = 3;

            so.ApplyModifiedPropertiesWithoutUndo();

            QuestSystem.Register(quest);
            QuestSystem.Accept("test_snapshot");
            QuestEvents.Report(QuestEventType.Kill, "enemy_slime", 2);

            var snapshot = QuestSystem.Snapshot();
            QuestSystem.ResetAll();
            QuestSystem.LoadFrom(snapshot);

            var loaded = QuestSystem.GetProgress("test_snapshot");

            Check(loaded != null && loaded.accepted, "进度恢复为已接取");
            Check(loaded != null && loaded.progress.Count > 0 && loaded.progress[0] == 2, "计数恢复为 2/3");
        }
        finally
        {
            QuestSystem.ResetQuest("test_snapshot");
            UnityEngine.Object.DestroyImmediate(quest);
        }
    }

    // ---------------------------------------------------------------- 工具

    private static void RunCase(string name, Action action)
    {
        int before = _failed;

        try
        {
            action();
        }
        catch (Exception e)
        {
            _failed++;
            Debug.LogError($"[TEST] {name} 抛异常：{e.Message}");
        }

        if (_failed == before) Debug.Log($"[TEST] ✔ {name}");
        else Debug.LogError($"[TEST] ✘ {name}");
    }

    private static void Check(bool condition, string message)
    {
        if (condition)
        {
            _passed++;
            return;
        }

        _failed++;
        Debug.LogError($"[TEST] 断言失败：{message}");
    }

    private static string TempPath(string fileName)
    {
        string folder = Path.Combine(Application.temporaryCachePath, "dsh_tests");

        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

        return Path.Combine(folder, fileName);
    }
}
