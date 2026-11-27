using UnityEngine;

/// <summary>
/// 索敌触发器：挂在敌人子物体上，半径由 SphereCollider 决定。
/// 玩家进入/离开时通知父级的 EnemyController。
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public sealed class EnemyDetectionZone : MonoBehaviour
{
    private EnemyController _controller;

    private void Awake()
    {
        _controller = GetComponentInParent<EnemyController>();

        var collider = GetComponent<SphereCollider>();
        collider.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_controller == null) return;
        if (other.GetComponentInParent<Player>() == null) return;

        _controller.ReportPlayerInZone(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (_controller == null) return;
        if (other.GetComponentInParent<Player>() == null) return;

        _controller.ReportPlayerInZone(false);
    }
}
