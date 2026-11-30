using UnityEditor;
using UnityEngine;

/// <summary>
/// 配表工具：把 prefab 上的硬编码数值搬进 ScriptableObject 资产，并把引用接好。
///
/// 设计成菜单而不是自动跑：
/// - 资产路径固定，重复执行只会「补缺失的引用」，**不会覆盖你已经在资产里调过的值**
/// - 只有在资产第一次被创建时，才用 prefab 当前值做初始值，保证迁移前后手感一致
///
/// 菜单：Tools/数据/生成默认数据资产
///       Tools/数据/检查配表（只打印，不改任何东西）
/// </summary>
public static class GameDataSetupMenu
{
    const string PlayerPrefabPath = "Assets/Perfab/Player.prefab";
    const string EnemyPrefabPath = "Assets/Perfab/Enemy.prefab";

    const string DataRoot = "Assets/Data";
    const string CharacterFolder = DataRoot + "/Characters";
    const string EnemyFolder = DataRoot + "/Enemies";
    const string CharacterAssetPath = CharacterFolder + "/Player.asset";
    const string EnemyAssetPath = EnemyFolder + "/Enemy_01.asset";

    [MenuItem("Tools/数据/生成默认数据资产", false, 30)]
    public static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("配表", "Play 模式下改预制体不会保存，请先退出 Play。", "好");
            return;
        }

        EnsureFolder(DataRoot);
        EnsureFolder(CharacterFolder);
        EnsureFolder(EnemyFolder);

        bool playerOk = SetupPlayer();
        bool enemyOk = SetupEnemy();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (playerOk && enemyOk)
        {
            Debug.Log($"[DATA] 完成。角色表 {CharacterAssetPath}，敌人表 {EnemyAssetPath}");
        }
        else
        {
            Debug.LogWarning("[DATA] 有步骤没成功，看上面的警告");
        }
    }

    [MenuItem("Tools/数据/检查配表", false, 31)]
    public static void Inspect()
    {
        var character = AssetDatabase.LoadAssetAtPath<CharacterData>(CharacterAssetPath);
        var enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyAssetPath);

        Debug.Log(character != null
            ? $"[DATA] 角色表：{character.DisplayName} HP {character.MaxHealth} 攻击 {character.Attack} 防御 {character.Defense} 暴击 {character.CritRate:P0}/{character.CritDamage:P0}"
            : "[DATA] 角色表不存在（还没跑过 Tools/数据/生成默认数据资产）");

        Debug.Log(enemy != null
            ? $"[DATA] 敌人表：{enemy.DisplayName} HP {enemy.MaxHealth} 防御 {enemy.Defense} 硬直 {enemy.StaggerTime}s"
            : "[DATA] 敌人表不存在");

        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            var stats = playerPrefab.GetComponent<PlayerStats>();
            var health = playerPrefab.GetComponent<PlayerHealth>();
            Debug.Log($"[DATA] Player.prefab：PlayerStats {(stats != null ? "有" : "缺")}，"
                      + $"PlayerStats.data {(stats != null && stats.Data != null ? "已接" : "为空")}，"
                      + $"PlayerHealth 兜底 HP {(health != null ? health.Max.ToString("0") : "-")}");
        }
    }

    // ---------------------------------------------------------------- 接线

    static bool SetupPlayer()
    {
        var contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (contents == null)
        {
            Debug.LogWarning($"[DATA] 打不开 {PlayerPrefabPath}");
            return false;
        }

        try
        {
            var health = contents.GetComponent<PlayerHealth>();
            var stats = contents.GetComponent<PlayerStats>();
            if (stats == null) stats = contents.AddComponent<PlayerStats>();

            var asset = LoadOrCreate<CharacterData>(CharacterAssetPath, out bool created);

            if (created)
            {
                // 首次创建：用 prefab 现状做初始值，保证迁移前后数值不变
                float maxHealth = ReadFloat(health, "maxHealth", 100f);
                var so = new SerializedObject(asset);
                SetFloat(so, "maxHealth", maxHealth);
                SetFloat(so, "attack", DamageCalculator.ReferenceAttack);
                SetFloat(so, "defense", 0f);
                SetFloat(so, "critRate", 0f);
                SetFloat(so, "critDamage", 0.5f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssignReference(stats, "data", asset);
            AssignReference(health, "stats", stats);

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    static bool SetupEnemy()
    {
        var contents = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);
        if (contents == null)
        {
            Debug.LogWarning($"[DATA] 打不开 {EnemyPrefabPath}");
            return false;
        }

        try
        {
            var health = contents.GetComponent<EnemyHealth>();
            if (health == null)
            {
                Debug.LogWarning($"[DATA] {EnemyPrefabPath} 根节点上没有 EnemyHealth");
                return false;
            }

            var asset = LoadOrCreate<EnemyData>(EnemyAssetPath, out bool created);

            if (created)
            {
                var so = new SerializedObject(asset);
                SetFloat(so, "maxHealth", ReadFloat(health, "maxHealth", 200f));
                SetFloat(so, "defense", ReadFloat(health, "defense", 0f));
                SetFloat(so, "staggerTime", ReadFloat(health, "staggerTime", 0.35f));
                SetFloat(so, "deathLinger", ReadFloat(health, "deathLinger", 2.5f));
                SetFloat(so, "flashIntensity", ReadFloat(health, "flashIntensity", 6f));
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AssignReference(health, "data", asset);

            PrefabUtility.SaveAsPrefabAsset(contents, EnemyPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ---------------------------------------------------------------- 工具

    static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            created = false;
            return existing;
        }

        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        created = true;
        return asset;
    }

    static float ReadFloat(Component component, string field, float fallback)
    {
        if (component == null) return fallback;

        var so = new SerializedObject(component);
        var prop = so.FindProperty(field);
        return prop != null ? prop.floatValue : fallback;
    }

    static void SetFloat(SerializedObject so, string field, float value)
    {
        var prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning($"[DATA] 找不到字段 {field}");
            return;
        }

        prop.floatValue = value;
    }

    static void AssignReference(Component target, string field, Object value)
    {
        if (target == null) return;

        var so = new SerializedObject(target);
        var prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning($"[DATA] {target.GetType().Name} 上没有字段 {field}");
            return;
        }

        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = slash > 0 ? path.Substring(0, slash) : "Assets";
        string leaf = slash > 0 ? path.Substring(slash + 1) : path;

        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, leaf);
    }
}
