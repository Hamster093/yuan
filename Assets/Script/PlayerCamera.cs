using UnityEngine;

/// <summary>
/// 第三人称环绕相机：鼠标控制水平旋转与俯仰，围绕目标头顶的枢轴点旋转。
/// 挂在 Main Camera 上，目标留空时默认取父物体（玩家根节点）。
/// </summary>
public sealed class PlayerCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField, Tooltip("留空则取父物体（玩家根节点）")]
    private Transform target;

    [SerializeField, Tooltip("枢轴点相对目标原点的高度")]
    private float pivotHeight = 1.6f;

    [Header("Orbit")]
    [SerializeField, Min(0.1f), Tooltip("相机到枢轴点的距离")]
    private float distance = 3.5f;

    [SerializeField, Min(0f), Tooltip("鼠标灵敏度（每单位鼠标位移的旋转角度）")]
    private float sensitivity = 2f;

    [SerializeField] private float minPitch = -30f;

    [SerializeField] private float maxPitch = 70f;

    [Header("Input")]
    [SerializeField, Tooltip("运行时锁定并隐藏鼠标指针")]
    private bool lockCursor = true;

    [Header("Collision")]
    [SerializeField, Tooltip("相机碰到墙壁时向内收缩，避免穿模")]
    private bool avoidWalls = true;

    [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;

    [SerializeField] private LayerMask collisionMask = ~0;

    private const int HitBufferSize = 8;

    private readonly RaycastHit[] _hits = new RaycastHit[HitBufferSize];
    private float _yaw;
    private float _pitch;

    private void Awake()
    {
        if (target == null) target = transform.parent;

        // 从当前朝向起步，避免开局镜头跳一下
        _yaw = transform.eulerAngles.y;
        _pitch = NormalizePitch(transform.eulerAngles.x);
        LockCursor(lockCursor);
    }

    private void OnDisable()
    {
        LockCursor(false);
    }

    private void LateUpdate()
    {
        if (target == null) return;

        _yaw += Input.GetAxisRaw("Mouse X") * sensitivity;
        _pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, minPitch, maxPitch);

        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 offset = orbit * Vector3.back * distance;

        if (avoidWalls) offset = ResolveCollision(pivot, offset);

        transform.SetPositionAndRotation(pivot + offset, orbit);
    }

    /// <summary>
    /// 枢轴到相机之间被挡住时，把相机拉到障碍物前面。
    /// 用 NonAlloc 版本避免每帧产生垃圾；玩家自身及其子物体不参与判定。
    /// </summary>
    private Vector3 ResolveCollision(Vector3 pivot, Vector3 offset)
    {
        Vector3 direction = offset.normalized;
        float length = offset.magnitude;
        float nearest = length;

        int count = Physics.SphereCastNonAlloc(
            pivot, collisionRadius, direction, _hits, length, collisionMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Transform hit = _hits[i].collider.transform;
            if (hit == target || hit.IsChildOf(target)) continue;
            if (_hits[i].distance > 0f && _hits[i].distance < nearest) nearest = _hits[i].distance;
        }

        return direction * Mathf.Max(nearest, 0.1f);
    }

    /// <summary>Unity 的欧拉角 x 在 0..360，转成 -180..180 便于钳制俯仰。</summary>
    private static float NormalizePitch(float angle)
    {
        angle %= 360f;
        return angle > 180f ? angle - 360f : angle;
    }

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}