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

    [Header("Follow Smoothing")]
    [SerializeField, Min(0f), Tooltip("跟随平滑时间：0 = 硬跟随，0.08~0.12 比较自然")]
    private float followSmoothTime = 0.1f;

    [SerializeField, Min(0f), Tooltip("垂直死区：目标上下移动在这个范围内不跟（米）")]
    private float verticalDeadzone = 0.18f;

    [SerializeField, Min(0f), Tooltip("水平死区：目标左右移动在这个范围内不跟（米）")]
    private float horizontalDeadzone;

    [SerializeField, Min(0f), Tooltip("平滑跟随的速度上限（米/秒）。要高于角色奔跑速度，否则跑起来相机永远追不上")]
    private float followMaxSpeed = 40f;

    [Header("Follow Limit")]
    [SerializeField, Min(0f), Tooltip("枢轴允许落在玩家身后的最大水平距离（米）。0 = 不限位")]
    private float maxFollowDistance = 3f;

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
    [SerializeField, Tooltip("启用遮挡规避：被挡住时把相机拉到障碍物前面。关闭时允许物体直接遮挡角色")]
    private bool avoidWalls;

    [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;

    [SerializeField] private LayerMask collisionMask = ~0;

    private const int HitBufferSize = 8;

    private readonly RaycastHit[] _hits = new RaycastHit[HitBufferSize];
    private float _yaw;
    private float _pitch;

    private Vector3 _smoothedPivot;
    private Vector3 _pivotVelocity;
    private bool _pivotInitialized;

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

        float dt = Time.unscaledDeltaTime;

        // 光标被释放（Alt / 打开面板 / 对话中）时不转视角，避免点 UI 时镜头乱晃
        if (Cursor.lockState == CursorLockMode.Locked && !DialogueUI.IsOpen && !GachaCinematic.IsPlaying)
        {
            _yaw += Input.GetAxisRaw("Mouse X") * sensitivity;
            _pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, minPitch, maxPitch);
        }

        Vector3 rawPivot = target.position + Vector3.up * pivotHeight;

        if (!_pivotInitialized)
        {
            _smoothedPivot = rawPivot;
            _pivotInitialized = true;
        }

        // 死区：小范围抖动不跟，避免挥刀时重心起伏带着相机上下跳
        Vector3 desired = rawPivot;

        if (verticalDeadzone > 0f)
        {
            float deltaY = rawPivot.y - _smoothedPivot.y;
            if (Mathf.Abs(deltaY) <= verticalDeadzone) desired.y = _smoothedPivot.y;
            else desired.y = _smoothedPivot.y + Mathf.Sign(deltaY) * (Mathf.Abs(deltaY) - verticalDeadzone);
        }

        if (horizontalDeadzone > 0f)
        {
            Vector2 raw = new Vector2(rawPivot.x, rawPivot.z);
            Vector2 current = new Vector2(_smoothedPivot.x, _smoothedPivot.z);
            Vector2 diff = raw - current;

            if (diff.magnitude <= horizontalDeadzone)
            {
                desired.x = _smoothedPivot.x;
                desired.z = _smoothedPivot.z;
            }
            else
            {
                Vector2 limited = current + diff.normalized * (diff.magnitude - horizontalDeadzone);
                desired.x = limited.x;
                desired.z = limited.y;
            }
        }

        if (followSmoothTime > 0f)
        {
            _smoothedPivot = Vector3.SmoothDamp(_smoothedPivot, desired, ref _pivotVelocity, followSmoothTime, followMaxSpeed, dt);
        }
        else
        {
            _smoothedPivot = desired;
        }

        if (maxFollowDistance > 0f) ClampPivotLag(rawPivot);

        Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 offset = orbit * Vector3.back * distance;

        if (avoidWalls) offset = ResolveCollision(_smoothedPivot, offset);

        transform.SetPositionAndRotation(_smoothedPivot + offset, orbit);
    }

    /// <summary>
    /// 立刻把相机吸到目标身上（传送后用，避免平滑追赶的丑过渡）。
    /// </summary>
    public void SnapToTarget()
    {
        if (target == null) return;

        _smoothedPivot = target.position + Vector3.up * pivotHeight;
        _pivotVelocity = Vector3.zero;
        _pivotInitialized = true;

        // 立刻应用一次，不等下一帧
        Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 offset = orbit * Vector3.back * distance;

        transform.SetPositionAndRotation(_smoothedPivot + offset, orbit);
    }

    /// <summary>
    /// 跟随距离上限：高速跑动时平滑会把枢轴拖在身后，
    /// 这里做硬性限位，保证相机不会被越落越远。
    /// 只限水平（垂直交给死区），限位后清掉平滑速度，避免到位了还在往回冲。
    /// </summary>
    private void ClampPivotLag(Vector3 rawPivot)
    {
        Vector3 delta = _smoothedPivot - rawPivot;
        delta.y = 0f;

        float lag = delta.magnitude;
        if (lag <= maxFollowDistance) return;

        Vector3 clamped = rawPivot + delta / lag * maxFollowDistance;
        clamped.y = _smoothedPivot.y;   // 垂直方向保持原样，不破坏死区手感

        _smoothedPivot = clamped;
        _pivotVelocity = Vector3.zero;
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