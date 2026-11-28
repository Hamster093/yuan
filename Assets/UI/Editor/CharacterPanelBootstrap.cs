using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>一次性：编译后自动生成角色 / 装备面板预制体。</summary>
[InitializeOnLoad]
public static class CharacterPanelBootstrap
{
    const string Marker = "Assets/UI/.char_panels";

    static CharacterPanelBootstrap()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        CharacterPanelBuilder.BuildBoth();

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }
}
