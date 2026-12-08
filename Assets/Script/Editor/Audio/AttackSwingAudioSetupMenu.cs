using UnityEditor;
using UnityEngine;

/// <summary>
/// 给 QianXiao 模型挂 AttackSwingAudio，方便在 Animation 窗口里直接选 Swing1/2/3 事件。
/// 菜单：Tools/音频/给 QianXiao 模型加挥刀接收器
/// </summary>
public static class AttackSwingAudioSetupMenu
{
    private const string PrefabPath = "Assets/Models/QianXiao/QianXiao.prefab";

    [MenuItem("Tools/音频/给 QianXiao 模型加挥刀接收器")]
    public static void AddToQianXiao()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[AUDIO] 找不到模型：{PrefabPath}");
            return;
        }

        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        var animator = contents.GetComponentInChildren<Animator>(true);
        var target = animator != null ? animator.gameObject : contents;

        if (target.GetComponent<AttackSwingAudio>() == null)
        {
            target.AddComponent<AttackSwingAudio>();
        }

        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("挥刀音效", "已给 QianXiao 模型加好 AttackSwingAudio。\n\n动画事件函数名：Swing1 / Swing2 / Swing3", "好");
    }
}
