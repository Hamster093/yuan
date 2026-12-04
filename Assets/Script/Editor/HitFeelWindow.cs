using UnityEditor;
using UnityEngine;

/// <summary>
/// 打击感调参：直接编辑实际命中用的 WeaponHitbox（守岸人的武器），
/// 不用在层级里翻武器模型。Play 时优先绑运行实例，否则绑守岸人预制体。
///
/// 菜单：Tools/战斗/打击感调参
/// </summary>
public sealed class HitFeelWindow : EditorWindow
{
    private const string ShorekeeperPrefab = "Assets/Models/Shorekeeper/Shorekeeper.prefab";

    private WeaponHitbox _target;
    private SerializedObject _serialized;
    private Vector2 _scroll;

    [MenuItem("Tools/战斗/打击感调参", false, 166)]
    public static void Open()
    {
        var window = GetWindow<HitFeelWindow>("打击感调参");

        window.minSize = new Vector2(430f, 480f);
        window.Locate();
        window.Show();
    }

    private void OnEnable()
    {
        if (_target == null) Locate();
    }

    private void Locate()
    {
        var runtime = FindObjectOfType<WeaponHitbox>(true);

        if (runtime != null)
        {
            Bind(runtime);
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShorekeeperPrefab);
        var fromPrefab = prefab != null ? prefab.GetComponentInChildren<WeaponHitbox>(true) : null;

        Bind(fromPrefab);
    }

    private void Bind(WeaponHitbox target)
    {
        _target = target;
        _serialized = target != null ? new SerializedObject(target) : null;
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4);

        EditorGUILayout.HelpBox(
            "这里改的是真正命中用的 WeaponHitbox（守岸人武器）。\n"
            + "Play 时优先绑运行实例；拖预制体/场景里的武器过来也可以。",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("找运行实例")) Locate();

            if (GUILayout.Button("找守岸人预制体"))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShorekeeperPrefab);
                Bind(prefab != null ? prefab.GetComponentInChildren<WeaponHitbox>(true) : null);
            }
        }

        EditorGUI.BeginChangeCheck();
        _target = (WeaponHitbox)EditorGUILayout.ObjectField(
            "Weapon Hitbox", _target, typeof(WeaponHitbox), true);

        if (EditorGUI.EndChangeCheck()) _serialized = _target != null ? new SerializedObject(_target) : null;

        if (_target == null)
        {
            EditorGUILayout.HelpBox("没找到 WeaponHitbox：把武器上的组件拖进来。", MessageType.Warning);
            return;
        }

        if (_serialized == null || _serialized.targetObject != _target)
        {
            _serialized = new SerializedObject(_target);
        }

        _serialized.Update();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField(GetPath(_target), EditorStyles.miniLabel);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        Draw("damage", "基础伤害");
        Draw("attackScale", "攻击力缩放");
        Draw("maxOpenTime", "命中窗口最长开启（秒）");

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("命中反馈", EditorStyles.boldLabel);
        Draw("hitStopDuration", "顿帧时长（秒）：只冻结攻击者/受击者");
        Draw("shakeAmount", "震屏强度 0~1");
        Draw("knockbackDistance", "击退距离（米）");
        Draw("knockbackDuration", "击退衰减时长（秒）");
        Draw("showDamagePopup", "伤害飘字");
        Draw("debugLogs", "命中调试日志");

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("暴击 / 弱点", EditorStyles.boldLabel);
        Draw("critHitStopBonus", "暴击额外顿帧（秒）");
        Draw("critShakeBonus", "暴击额外震屏");
        Draw("critKnockbackMultiplier", "暴击击退倍率");
        Draw("critFlash", "暴击闪金色");
        Draw("weakPointKeywords", "弱点名称关键字");
        Draw("forceCrit", "强制暴击（调试：100% 暴击率）");

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("逐段反馈", EditorStyles.boldLabel);
        Draw("segmentFeedback", "逐段覆盖（useCustom 才生效）");

        EditorGUILayout.EndScrollView();

        _serialized.ApplyModifiedProperties();

        var hitStop = _serialized.FindProperty("hitStopDuration");

        if (hitStop != null && hitStop.floatValue > 0.3f)
        {
            EditorGUILayout.HelpBox(
                $"顿帧 {hitStop.floatValue:0.00}s 太长：100 会把角色冻住 100 秒。一般 0.05~0.15s 就够了。",
                MessageType.Warning);
        }

        EditorGUILayout.Space(4);

        if (!Application.isPlaying)
        {
            if (GUILayout.Button("保存资产", GUILayout.Height(26f)))
            {
                EditorUtility.SetDirty(_target);
                AssetDatabase.SaveAssets();
            }
        }
        else
        {
            EditorGUILayout.LabelField("运行中修改直接生效；停止 Play 后丢失。", EditorStyles.miniLabel);
        }
    }

    private void Draw(string property, string label)
    {
        var found = _serialized.FindProperty(property);

        if (found == null)
        {
            EditorGUILayout.LabelField(label, "（这个组件上没有该字段，脚本可能没编译）");
            return;
        }

        EditorGUILayout.PropertyField(found, new GUIContent(label), true);
    }

    private static string GetPath(WeaponHitbox target)
    {
        return target.transform.root != target.transform
            ? $"{target.transform.root.name} / … / {target.name}"
            : target.name;
    }
}
