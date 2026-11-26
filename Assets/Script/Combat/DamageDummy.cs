using System.Collections;
using UnityEngine;

/// <summary>
/// 测试用受击目标：实现 IDamageable，收到伤害时打日志并闪一下红。
/// 随便找个带 Collider 的物体挂上就能当靶子。
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class DamageDummy : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1)] private int health = 100;

    [SerializeField, Tooltip("留空则用自身或子物体的 Renderer")]
    private Renderer targetRenderer;

    [SerializeField, Min(0.02f)] private float flashDuration = 0.12f;

    private Color _originalColor;
    private Coroutine _flash;

    private void Awake()
    {
        if (targetRenderer == null) targetRenderer = GetComponentInChildren<Renderer>();
        if (targetRenderer != null) _originalColor = targetRenderer.material.color;
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        health -= amount;
        Debug.Log($"[DUMMY] {name} 受到 {amount} 点伤害，剩余 {health}");

        if (targetRenderer != null)
        {
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(Flash());
        }
    }

    private IEnumerator Flash()
    {
        targetRenderer.material.color = Color.red;
        yield return new WaitForSeconds(flashDuration);
        targetRenderer.material.color = _originalColor;
        _flash = null;
    }
}
