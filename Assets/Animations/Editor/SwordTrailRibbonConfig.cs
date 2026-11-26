using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一次性：把逐帧测出来的拖尾窗口写进 Player.prefab 的 SwordTrailRibbon。
/// 同时按"离武器枢轴的距离"排序刀身采样点（枢轴在刀柄时顺序才对）。
/// 删除 Assets/Perfab/.ribbon_config 可重跑。
/// </summary>
[InitializeOnLoad]
public static class SwordTrailRibbonConfig
{
    const string PlayerPath = "Assets/Perfab/Player.prefab";
    const string Marker = "Assets/Perfab/.ribbon_config";

    // 逐帧测出来的窗口：x = 开始，y = 结束
    static readonly Vector2[] AttackWindows =
    {
        new Vector2(0.18f, 0.35f),
        new Vector2(0.15f, 0.21f),
        new Vector2(0.30f, 0.35f),
    };

    static readonly Vector2[] SkillWindows =
    {
        new Vector2(0.29f, 0.39f),
        new Vector2(0.30f, 0.40f),
    };

    static SwordTrailRibbonConfig()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;
        if (!File.Exists(PlayerPath)) return;

        var contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var points = new List<Transform>();
            foreach (var t in contents.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("BladeTip")) points.Add(t);
            }

            if (points.Count < 2)
            {
                Debug.LogWarning($"[RIBBON-CFG] 找到 {points.Count} 个 BladeTip，至少需要 2 个");
                return;
            }

            var weapon = points[0].parent;
            Vector3 pivot = weapon.position;

            // 刀柄在枢轴附近，按离枢轴的距离从近到远 = 从刀根到刀尖
            points.Sort((a, b) =>
                Vector3.Distance(a.position, pivot).CompareTo(Vector3.Distance(b.position, pivot)));

            var ribbon = weapon.GetComponent<SwordTrailRibbon>();
            if (ribbon == null) ribbon = weapon.gameObject.AddComponent<SwordTrailRibbon>();

            var so = new SerializedObject(ribbon);

            var pointsProp = so.FindProperty("bladePoints");
            pointsProp.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }

            WriteWindows(so, "attackWindows", AttackWindows);
            WriteWindows(so, "skillWindows", SkillWindows);

            so.FindProperty("trailTime").floatValue = 0.16f;
            so.FindProperty("emitStart").floatValue = 0.1f;
            so.FindProperty("emitEnd").floatValue = 0.8f;
            so.FindProperty("emitDuringAttacks").boolValue = true;
            so.FindProperty("emitDuringSkills").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 关掉旧的单点 TrailRenderer 和 SwordTrail
            if (weapon.TryGetComponent<TrailRenderer>(out var oldTrail)) oldTrail.enabled = false;
            if (weapon.TryGetComponent<SwordTrail>(out var oldSwordTrail)) oldSwordTrail.enabled = false;

            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);

            var order = string.Join(" → ", points.ConvertAll(p => p.name));
            Debug.Log($"[RIBBON-CFG] ok. weapon={weapon.name} points={points.Count} 顺序: {order}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void WriteWindows(SerializedObject so, string field, Vector2[] values)
    {
        var prop = so.FindProperty(field);
        if (prop == null) return;

        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).vector2Value = values[i];
        }
    }

    /// <summary>点顺序反了（拖尾扭成麻花）时，用这个一键反转。</summary>
    [MenuItem("Tools/3C/拖尾点反序")]
    static void ReversePoints()
    {
        var go = Selection.activeGameObject;
        if (go == null)
        {
            Debug.LogWarning("[RIBBON] 先在 Hierarchy 里选中带 SwordTrailRibbon 的物体");
            return;
        }

        var ribbon = go.GetComponent<SwordTrailRibbon>() ?? go.GetComponentInChildren<SwordTrailRibbon>();
        if (ribbon == null)
        {
            Debug.LogWarning("[RIBBON] 选中物体上没有 SwordTrailRibbon");
            return;
        }

        var so = new SerializedObject(ribbon);
        var points = so.FindProperty("bladePoints");

        for (int i = 0; i < points.arraySize / 2; i++)
        {
            int j = points.arraySize - 1 - i;
            var a = points.GetArrayElementAtIndex(i).objectReferenceValue;
            var b = points.GetArrayElementAtIndex(j).objectReferenceValue;

            points.GetArrayElementAtIndex(i).objectReferenceValue = b;
            points.GetArrayElementAtIndex(j).objectReferenceValue = a;
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(ribbon);

        Debug.Log($"[RIBBON] 点顺序已反转（{points.arraySize} 个点）");
    }
}
