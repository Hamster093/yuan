using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗 HUD 显隐：只把"战斗相关"的区域接进战斗状态。
/// QuestPanel / TopBar 这类常驻区域不放进列表即可。
/// </summary>
public sealed class CombatHudVisibility : MonoBehaviour
{
    [SerializeField, Tooltip("只在这些区域上显示/隐藏；留空则按名字自动收集")]
    private GameObject[] combatOnly = new GameObject[0];

    [SerializeField, Min(0f), Tooltip("淡入淡出时长")]
    private float fadeDuration = 0.15f;

    [SerializeField, Tooltip("没有战斗时是否也把鼠标光标状态交还给游戏（预留）")]
    private bool releaseCursorOnExit;

    private readonly List<CanvasGroup> _groups = new List<CanvasGroup>();
    private Coroutine _fade;

    private static readonly string[] AutoNames = { "BossBar", "SquadBar", "PlayerStatus", "SkillBar" };

    private const string QuestName = "QuestPanel";
    private const string TopBarName = "TopBar";

    private void Awake()
    {
        if (combatOnly == null || combatOnly.Length == 0) CollectByNames();
        else CollectFromArray();

        if (_groups.Count == 0)
        {
            Debug.LogWarning("[HUD] 没有找到任何战斗区域，显隐不会生效");
        }
    }

    private void OnEnable()
    {
        CombatState.Changed += OnCombatChanged;
    }

    private void OnDisable()
    {
        CombatState.Changed -= OnCombatChanged;
    }

    private void Start()
    {
        Apply(CombatState.IsInCombat, instant: true);
    }

    private void CollectByNames()
    {
        var found = new List<GameObject>();

        var root = transform;
        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            if (System.Array.IndexOf(AutoNames, child.name) >= 0) found.Add(child.gameObject);
        }

        combatOnly = found.ToArray();
        CollectFromArray();
    }

    private void CollectFromArray()
    {
        _groups.Clear();

        foreach (var item in combatOnly)
        {
            if (item == null) continue;

            var group = item.GetComponent<CanvasGroup>();
            if (group == null) group = item.AddComponent<CanvasGroup>();

            _groups.Add(group);
        }
    }

    private void OnCombatChanged(bool inCombat)
    {
        Apply(inCombat, instant: false);
    }

    private void Apply(bool visible, bool instant)
    {
        if (_fade != null)
        {
            StopCoroutine(_fade);
            _fade = null;
        }

        if (instant || fadeDuration <= 0.01f)
        {
            SetAll(visible);
            return;
        }

        _fade = StartCoroutine(FadeTo(visible));
    }

    private IEnumerator FadeTo(bool visible)
    {
        float from = _groups.Count > 0 ? _groups[0].alpha : 0f;
        float to = visible ? 1f : 0f;
        float elapsed = 0f;

        // 淡入时先激活，淡出结束后再隐藏
        if (visible) SetActive(true);

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            float alpha = Mathf.Lerp(from, to, t);

            foreach (var group in _groups)
            {
                if (group != null) group.alpha = alpha;
            }

            yield return null;
        }

        SetAll(visible);
        _fade = null;
    }

    private void SetAll(bool visible)
    {
        foreach (var group in _groups)
        {
            if (group == null) continue;

            group.alpha = visible ? 1f : 0f;
            group.gameObject.SetActive(visible);
        }
    }

    private void SetActive(bool active)
    {
        foreach (var group in _groups)
        {
            if (group == null) continue;

            group.gameObject.SetActive(active);
            if (active) group.alpha = 0f;
        }
    }
}
