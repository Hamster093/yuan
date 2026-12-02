using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 生成角色配置：
///   Assets/Data/Characters/CharacterData_Lancer.asset（大剑角色属性，占位）
///   Assets/Data/Characters/Playable_QianXiao.asset（现有角色）
///   Assets/Data/Characters/Playable_Lancer.asset（新角色）
///   Assets/Resources/CharacterRoster.asset（名册，运行时读取）
///
/// 模型/控制器/立绘留空，由你拖进去。
///
/// 菜单：Tools/角色/生成角色配置
/// </summary>
public static class CharacterSetupMenu
{
    const string Folder = "Assets/Data/Characters";
    const string ResourcesFolder = "Assets/Resources";
    const string RosterPath = "Assets/Resources/CharacterRoster.asset";

    [MenuItem("Tools/角色/生成角色配置", false, 140)]
    public static void Generate()
    {
        EnsureFolder(Folder);
        EnsureFolder(ResourcesFolder);

        var lancerData = CreateCharacterData("CharacterData_Lancer", "lancer", "大剑使");
        var qianxiao = CreatePlayable("Playable_QianXiao", "character_qianxiao", "千晓", null);
        var lancer = CreatePlayable("Playable_Lancer", "character_lancer", "大剑使", lancerData);

        var roster = CreateRoster(new List<PlayableCharacter> { qianxiao, lancer });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[ROSTER] 生成完成：\n"
                  + "  1. 打开 Playable_QianXiao / Playable_Lancer，把模型、动画控制器、立绘拖进去\n"
                  + "  2. 给 Player 挂 PlayerCharacterView（modelRoot 留空即可）\n"
                  + "  3. Play 后按 1/2 切换角色\n"
                  + $"  名册：{RosterPath}");
    }

    static CharacterData CreateCharacterData(string fileName, string id, string displayName)
    {
        string path = $"{Folder}/{fileName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
        var data = existing != null ? existing : ScriptableObject.CreateInstance<CharacterData>();

        if (existing == null) AssetDatabase.CreateAsset(data, path);

        var so = new SerializedObject(data);
        so.FindProperty("characterId").stringValue = id;
        so.FindProperty("displayName").stringValue = displayName;

        if (existing == null)
        {
            so.FindProperty("maxHealth").floatValue = 120f;
            so.FindProperty("attack").floatValue = 110f;
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        return data;
    }

    static PlayableCharacter CreatePlayable(string fileName, string id, string displayName, CharacterData stats)
    {
        string path = $"{Folder}/{fileName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<PlayableCharacter>(path);
        var character = existing != null ? existing : ScriptableObject.CreateInstance<PlayableCharacter>();

        if (existing == null) AssetDatabase.CreateAsset(character, path);

        var so = new SerializedObject(character);
        so.FindProperty("characterId").stringValue = id;
        so.FindProperty("displayName").stringValue = displayName;

        if (stats != null) so.FindProperty("stats").objectReferenceValue = stats;

        so.ApplyModifiedPropertiesWithoutUndo();

        return character;
    }

    static CharacterRosterAsset CreateRoster(List<PlayableCharacter> characters)
    {
        var existing = AssetDatabase.LoadAssetAtPath<CharacterRosterAsset>(RosterPath);
        var roster = existing != null ? existing : ScriptableObject.CreateInstance<CharacterRosterAsset>();

        if (existing == null) AssetDatabase.CreateAsset(roster, RosterPath);

        var so = new SerializedObject(roster);
        var list = so.FindProperty("characters");
        list.arraySize = characters.Count;

        for (int i = 0; i < characters.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = characters[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        return roster;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        System.IO.Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }
}
