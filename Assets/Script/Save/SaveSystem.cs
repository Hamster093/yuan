using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 本地存档：读写在 Application.persistentDataPath/saves 下，JSON 格式。
///
/// 写盘用「先写临时文件再替换」，避免写到一半崩溃把存档写坏。
/// 用 JsonUtility 而不是 Newtonsoft：存档结构是扁平的，内置序列化够了，
/// 也少一个外部依赖要维护。
/// </summary>
public static class SaveSystem
{
    public const int CurrentVersion = 2;

    const string DefaultFileName = "slot0.json";

    public static string SaveFolder => Path.Combine(Application.persistentDataPath, "saves");

    public static string DefaultPath => Path.Combine(SaveFolder, DefaultFileName);

    public static bool Exists(string path = null)
    {
        return File.Exists(path ?? DefaultPath);
    }

    /// <summary>写入存档。成功返回 true，失败会把异常压成日志返回 false。</summary>
    public static bool Save(SaveData data, string path = null)
    {
        if (data == null) return false;

        data.version = CurrentVersion;
        data.savedAtUtc = DateTime.UtcNow.ToString("o");

        string target = path ?? DefaultPath;

        try
        {
            string folder = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string json = JsonUtility.ToJson(data, prettyPrint: true);
            string temp = target + ".tmp";

            File.WriteAllText(temp, json, new UTF8Encoding(false));

            // File.Replace 在目标不存在时会抛异常，所以分两种情况
            if (File.Exists(target)) File.Replace(temp, target, null);
            else File.Move(temp, target);

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SAVE] 存档失败：{e.Message}");
            return false;
        }
    }

    /// <summary>读取存档。文件不存在或解析失败返回 null。</summary>
    public static SaveData Load(string path = null)
    {
        string target = path ?? DefaultPath;

        if (!File.Exists(target)) return null;

        try
        {
            string json = File.ReadAllText(target, Encoding.UTF8);
            var data = JsonUtility.FromJson<SaveData>(json);

            if (data == null) return null;

            if (data.version > CurrentVersion)
            {
                Debug.LogWarning($"[SAVE] 存档版本 {data.version} 高于当前 {CurrentVersion}，可能读不全");
            }
            else if (data.version < CurrentVersion)
            {
                data = Migrate(data);
            }

            return data;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SAVE] 读档失败：{e.Message}");
            return null;
        }
    }

    /// <summary>旧版本存档迁移：补齐新增字段，避免空引用。</summary>
    private static SaveData Migrate(SaveData data)
    {
        int from = data.version;

        if (data.player == null) data.player = new PlayerSnapshot();
        if (data.inventory == null) data.inventory = new List<ItemStack>();
        if (data.warehouse == null) data.warehouse = new List<ItemStack>();
        if (data.equipped == null) data.equipped = new List<EquippedItem>();
        if (data.quests == null) data.quests = new List<QuestProgress>();
        if (data.openedChests == null) data.openedChests = new List<string>();
        if (data.gathers == null) data.gathers = new List<GatherState>();
        if (data.ownedCharacters == null) data.ownedCharacters = new List<string>();
        if (data.unlockedAnchors == null) data.unlockedAnchors = new List<string>();

        data.version = CurrentVersion;

        Debug.Log($"[SAVE] 存档已从 v{from} 迁移到 v{CurrentVersion}");

        return data;
    }

    public static bool Delete(string path = null)
    {
        string target = path ?? DefaultPath;

        try
        {
            if (!File.Exists(target)) return false;
            File.Delete(target);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SAVE] 删除存档失败：{e.Message}");
            return false;
        }
    }

    /// <summary>从当前场景抓一份存档快照（背包已接；锚点/任务等做到对应里程碑再补）。</summary>
    public static SaveData Capture()
    {
        var data = new SaveData
        {
            version = CurrentVersion,
            sceneName = SceneManager.GetActiveScene().name,
        };

        var player = UnityEngine.Object.FindObjectOfType<Player>();
        if (player != null)
        {
            var t = player.transform;
            data.player.position = t.position;
            data.player.yaw = t.eulerAngles.y;
        }

        var health = UnityEngine.Object.FindObjectOfType<PlayerHealth>();
        if (health != null) data.player.health = health.Current;

        CaptureInventory(data);

        return data;
    }

    /// <summary>把存档里的玩家状态应用回场景。返回 false 表示场景里没有玩家。</summary>
    public static bool Apply(SaveData data)
    {
        if (data == null) return false;

        ApplyInventory(data);

        var player = UnityEngine.Object.FindObjectOfType<Player>();
        if (player == null) return false;

        var controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        // 移动 CharacterController 时必须先关掉，否则位置会被它覆盖回去
        if (controller != null) controller.enabled = false;

        player.transform.SetPositionAndRotation(
            data.player.position,
            Quaternion.Euler(0f, data.player.yaw, 0f));

        if (controller != null) controller.enabled = wasEnabled;

        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.RestoreHealth(data.player.health);

        return true;
    }

    /// <summary>抓背包/仓库/金币/等级/装备/锚点快照；场景里缺哪个就跳过哪个。</summary>
    private static void CaptureInventory(SaveData data)
    {
        var backpack = FindInventory("BackpackInventory");
        data.inventory = backpack != null ? backpack.Snapshot() : new List<ItemStack>();

        var warehouse = FindInventory("WarehouseInventory");
        data.warehouse = warehouse != null ? warehouse.Snapshot() : new List<ItemStack>();

        var wallet = UnityEngine.Object.FindObjectOfType<PlayerWallet>(true);
        if (wallet != null) data.gold = wallet.Gold;

        var level = UnityEngine.Object.FindObjectOfType<PlayerLevel>(true);
        if (level != null) data.level = level.Level;

        var equipment = UnityEngine.Object.FindObjectOfType<PlayerEquipment>(true);
        if (equipment != null) data.equipped = equipment.Snapshot();

        data.quests = QuestSystem.Snapshot();
        data.openedChests = WorldFlags.SnapshotChests();
        data.gathers = WorldFlags.SnapshotGather();
        data.ownedCharacters = CharacterRoster.SnapshotOwned();
        data.currentCharacter = CharacterRoster.CurrentId;

        data.unlockedAnchors = AnchorRegistry.Snapshot();
    }

    private static void ApplyInventory(SaveData data)
    {
        var backpack = FindInventory("BackpackInventory");
        if (backpack != null) backpack.LoadFrom(data.inventory);

        var warehouse = FindInventory("WarehouseInventory");
        if (warehouse != null) warehouse.LoadFrom(data.warehouse);

        var wallet = UnityEngine.Object.FindObjectOfType<PlayerWallet>(true);
        if (wallet != null) wallet.SetGold(data.gold);

        var level = UnityEngine.Object.FindObjectOfType<PlayerLevel>(true);
        if (level != null) level.SetLevel(data.level);

        var equipment = UnityEngine.Object.FindObjectOfType<PlayerEquipment>(true);
        if (equipment != null) equipment.LoadFrom(data.equipped);

        QuestSystem.LoadFrom(data.quests);
        WorldFlags.LoadChests(data.openedChests);
        WorldFlags.LoadGather(data.gathers);
        // 旧档没有 ownedCharacters：补全已拥有角色，否则会卡在"只有第一个角色"
        if (data.ownedCharacters == null || data.ownedCharacters.Count == 0)
        {
            CharacterRoster.GrantAll();
            data.ownedCharacters = CharacterRoster.SnapshotOwned();
        }

        CharacterRoster.LoadOwned(data.ownedCharacters, data.currentCharacter);

        AnchorRegistry.LoadUnlocked(data.unlockedAnchors);
    }

    private static Inventory FindInventory(string name)
    {
        foreach (var inventory in UnityEngine.Object.FindObjectsOfType<Inventory>(true))
        {
            if (inventory.name == name) return inventory;
        }

        return null;
    }
}
