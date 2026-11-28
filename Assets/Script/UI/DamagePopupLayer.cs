using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 伤害飘字层：消费 DamagePopup 队列，把数字画在屏幕上。
/// 挂在 HUD 根节点上，会自动创建一个铺满屏幕的容器。
/// </summary>
public sealed class DamagePopupLayer : MonoBehaviour
{
    [SerializeField, Min(0.2f)] private float lifetime = 1f;
    [SerializeField, Min(0f)] private float riseSpeed = 1.2f;
    [SerializeField, Min(0f)] private float fadeStart = 0.5f;
    [SerializeField] private Color normalColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField] private Color criticalColor = new Color(1f, 0.4f, 0.2f);

    private Font _font;
    private RectTransform _container;
    private readonly List<Popup> _popups = new List<Popup>();
    private readonly List<DamagePopup.Entry> _incoming = new List<DamagePopup.Entry>();

    private sealed class Popup
    {
        public Text text;
        public float spawnTime;
        public Vector3 world;
    }

    private void Awake()
    {
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var go = new GameObject("DamagePopups", typeof(RectTransform));
        go.transform.SetParent(transform, false);

        _container = go.GetComponent<RectTransform>();
        _container.anchorMin = Vector2.zero;
        _container.anchorMax = Vector2.one;
        _container.offsetMin = Vector2.zero;
        _container.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        if (DamagePopup.Drain(_incoming) > 0)
        {
            foreach (var entry in _incoming) Create(entry);
            _incoming.Clear();
        }

        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var popup = _popups[i];

            if (popup.text == null)
            {
                _popups.RemoveAt(i);
                continue;
            }

            float age = Time.time - popup.spawnTime;
            if (age >= lifetime)
            {
                Destroy(popup.text.gameObject);
                _popups.RemoveAt(i);
                continue;
            }

            Vector3 world = popup.world + Vector3.up * (age * riseSpeed);
            Vector3 screen = Camera.main != null ? Camera.main.WorldToScreenPoint(world) : world;

            popup.text.rectTransform.position = screen;

            float alpha = age < fadeStart ? 1f : 1f - (age - fadeStart) / Mathf.Max(0.01f, lifetime - fadeStart);
            var color = popup.text.color;
            color.a = Mathf.Clamp01(alpha);
            popup.text.color = color;

            popup.text.fontSize = Mathf.RoundToInt(Mathf.Lerp(44f, 28f, age / lifetime));
        }
    }

    private void Create(DamagePopup.Entry entry)
    {
        var go = new GameObject("Damage", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(_container, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(200f, 60f);

        var text = go.GetComponent<Text>();
        text.font = _font;
        text.fontSize = 44;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = entry.amount.ToString();
        text.color = entry.critical ? criticalColor : normalColor;
        text.raycastTarget = false;

        _popups.Add(new Popup
        {
            text = text,
            spawnTime = Time.time,
            world = entry.worldPosition,
        });
    }
}
