using UnityEditor;
using UnityEngine;

/// <summary>
/// 连招节奏：每段攻击播到多少进度才允许接下一段。
/// 填 0 表示自动跟随 MeleeAttack 的 Hit At（伤害结算时机）。
/// 菜单 Tools/3C/连招节奏。
/// </summary>
public sealed class ComboTimingWindow : EditorWindow
{
    [SerializeField] private PlayerCombat combat;
    private SerializedObject _so;
    private Vector2 _scroll;

    [MenuItem("Tools/3C/连招节奏")]
    public static void Open()
    {
        var window = GetWindow<ComboTimingWindow>("连招节奏");
        window.minSize = new Vector2(420f, 220f);
    }

    private void OnEnable()
    {
        Rebuild();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space();

        var picked = (PlayerCombat)EditorGUILayout.ObjectField(
            "Player Combat", combat, typeof(PlayerCombat), true);

        if (picked != combat)
        {
            combat = picked;
            Rebuild();
        }

        if (combat == null)
        {
            EditorGUILayout.HelpBox(
                "把场景里 Player 上的 PlayerCombat 拖进来（场景实例，不是 prefab）。",
                MessageType.Info);
            return;
        }

        if (_so == null) Rebuild();
        if (_so == null) return;

        _so.Update();

        var segmentsProp = _so.FindProperty("attackStateCount");
        int segmentCount = segmentsProp != null ? Mathf.Max(1, segmentsProp.intValue) : 3;

        var hitAtProp = FindHitAt();
        float hitAt = hitAtProp != null ? hitAtProp.floatValue : 0.3f;

        EditorGUILayout.LabelField(
            $"伤害结算时机（MeleeAttack Hit At）= {hitAt:0.00}；填 0 表示跟随它，填更大值会让连招更慢",
            EditorStyles.miniLabel);

        EditorGUILayout.Space();

        // 3 段攻击只有 2 次衔接：1→2、2→3，最后一段没有"下一段"
        int chainCount = Mathf.Max(1, segmentCount - 1);

        var arrayProp = _so.FindProperty("comboOpenAt");
        if (arrayProp == null)
        {
            EditorGUILayout.HelpBox("找不到 comboOpenAt 字段", MessageType.Error);
            return;
        }

        while (arrayProp.arraySize < chainCount) arrayProp.InsertArrayElementAtIndex(arrayProp.arraySize);
        if (arrayProp.arraySize > chainCount) arrayProp.arraySize = chainCount;

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        for (int i = 0; i < chainCount; i++)
        {
            var cell = arrayProp.GetArrayElementAtIndex(i);
            float value = cell.floatValue;
            float effective = value > 0f ? Mathf.Max(value, hitAt) : hitAt;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"第 {i + 1} 段 → 第 {i + 2} 段", GUILayout.Width(140f));
            cell.floatValue = EditorGUILayout.Slider(cell.floatValue, 0f, 1f, GUILayout.Width(200f));

            EditorGUILayout.LabelField(
                value > 0f ? $"实际 {effective:0.00}" : $"自动 {effective:0.00}",
                GUILayout.Width(90f));

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("全部设为 0（跟随伤害时机）"))
        {
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).floatValue = 0f;
            }
        }

        if (GUILayout.Button("全部设为 0.6"))
        {
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).floatValue = 0.6f;
            }
        }
        EditorGUILayout.EndHorizontal();

        if (_so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(combat);
        }
    }

    private SerializedProperty FindHitAt()
    {
        var melee = combat.GetComponent<MeleeAttack>();
        if (melee == null) return null;

        var so = new SerializedObject(melee);
        return so.FindProperty("hitAt");
    }

    private void Rebuild()
    {
        _so = combat != null ? new SerializedObject(combat) : null;
    }
}
