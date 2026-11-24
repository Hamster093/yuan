using UnityEngine;

/// <summary>
/// 第三人称移动：WASD 决定移动方向（相对相机），角色转身朝向移动方向；
/// 按住 Shift 奔跑、空格跳跃，带土狼时间与跳跃缓冲。
/// 视角由 PlayerCamera 用鼠标独立控制。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class Player : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 3.5f;

    [SerializeField, Min(0f)] private float runSpeed = 7f;

    [SerializeField, Min(0f), Tooltip("按下方向键时的加速度（m/s²）")]
    private float acceleration = 30f;

    [SerializeField, Min(0f), Tooltip("松开方向键时的减速度（m/s²）")]
    private float deceleration = 40f;

    [SerializeField, Min(0f), Tooltip("转身速度（度/秒）")]
    private float turnSpeed = 720f;

    [Header("Jump")]
    [SerializeField, Min(0f), Tooltip("跳跃最高点相对起跳点的高度（米）")]
    private float jumpHeight = 1.2f;

    [SerializeField] private float gravity = -20f;

    [SerializeField, Min(0f), Tooltip("离开地面后仍允许起跳的宽限时间")]
    private float coyoteTime = 0.1f;

    [SerializeField, Min(0f), Tooltip("落地前提前按跳跃的记忆时间")]
    private float jumpBuffer = 0.1f;

    [SerializeField, Tooltip("贴地时施加的向下速度，避免在斜坡和台阶上抖动")]
    private float groundStick = -2f;

    [Header("Slope")]
    [SerializeField, Range(0f, 89f), Tooltip("可攀爬的最大坡度，生效时写入 CharacterController")]
    private float maxSlopeAngle = 55f;

    [SerializeField, Min(0.01f), Tooltip("向下探测地面的额外距离")]
    private float groundProbeDistance = 0.2f;

    [SerializeField] private LayerMask groundMask = ~0;

    [Header("References")]
    [SerializeField, Tooltip("相机，留空则取 Camera.main；仅用于把 WASD 换算成相机相对方向")]
    private Transform view;

    private CharacterController _controller;
    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;
    private float _jumpRequestedAt = float.NegativeInfinity;
    private float _lastGroundedAt = float.NegativeInfinity;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _controller.slopeLimit = maxSlopeAngle;

        if (view == null && Camera.main != null) view = Camera.main.transform;
    }

    private void Update()
    {
        // 先记录按键时刻，真正起跳要等落地窗口满足
        if (Input.GetKeyDown(KeyCode.Space)) _jumpRequestedAt = Time.time;

        Vector3 wishDirection = ReadWishDirection();
        FaceWishDirection(wishDirection);
        UpdateHorizontalVelocity(wishDirection);

        bool grounded = ProbeGround(out Vector3 groundNormal);
        UpdateVerticalVelocity(grounded);

        Vector3 motion = _horizontalVelocity;
        if (grounded && _verticalVelocity <= 0f)
        {
            motion = FollowGround(motion, groundNormal);
        }

        // 水平位移与垂直位移分开两次 Move：合成一个向量的话，贴地的下压速度
        // 会抵消掉坡面上的前进分量，坡越陡速度掉得越明显。
        _controller.Move(motion * Time.deltaTime);
        _controller.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
    }

    /// <summary>
    /// 把水平速度转到坡面上，并还原向量长度。
    /// ProjectOnPlane 会按 cosθ 缩短向量（30° 坡只剩 87%），不还原就是“上坡变慢”的直接原因。
    /// </summary>
    private static Vector3 FollowGround(Vector3 velocity, Vector3 groundNormal)
    {
        Vector3 projected = Vector3.ProjectOnPlane(velocity, groundNormal);
        if (projected.sqrMagnitude < 0.0001f) return projected;

        return projected.normalized * velocity.magnitude;
    }

    /// <summary>WASD 以相机朝向为基准换算成世界方向；斜向归一化，避免斜着走更快。</summary>
    private Vector3 ReadWishDirection()
    {
        var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude < 0.01f) return Vector3.zero;

        Vector3 forward = view != null
            ? Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized
            : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        return (forward * input.y + right * input.x).normalized;
    }

    /// <summary>角色朝移动方向平滑转身；停下时不转身。</summary>
    private void FaceWishDirection(Vector3 wishDirection)
    {
        if (wishDirection == Vector3.zero) return;

        Quaternion look = Quaternion.LookRotation(wishDirection, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
    }

    /// <summary>速度朝目标速度逼近：有输入用加速度，无输入用减速度；Shift 切换奔跑速度。</summary>
    private void UpdateHorizontalVelocity(Vector3 wishDirection)
    {
        float speed = IsRunning ? runSpeed : walkSpeed;
        Vector3 target = wishDirection * speed;
        float rate = wishDirection.sqrMagnitude > 0f ? acceleration : deceleration;

        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, target, rate * Time.deltaTime);
    }

    /// <summary>
    /// 起跳判定 + 重力累积；土狼时间与跳跃缓冲都在这里消费。
    /// 上升阶段必须无视地面探测：射线留了 0.2m 余量，起跳后最初几帧仍然“探得到地面”，
    /// 若照常贴地就会把刚赋的起跳速度覆盖成 groundStick，表现就是跳不起来。
    /// </summary>
    private void UpdateVerticalVelocity(bool grounded)
    {
        bool onGround = grounded && _verticalVelocity <= 0f;

        if (onGround) _lastGroundedAt = Time.time;

        bool withinCoyote = Time.time - _lastGroundedAt <= coyoteTime;
        bool hasBufferedJump = Time.time - _jumpRequestedAt <= jumpBuffer;

        if (withinCoyote && hasBufferedJump)
        {
            _jumpRequestedAt = float.NegativeInfinity;
            _lastGroundedAt = float.NegativeInfinity; // 同一次落地不能被消费两次
            _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
            return;
        }

        _verticalVelocity = onGround ? groundStick : _verticalVelocity + gravity * Time.deltaTime;
    }

    /// <summary>从胶囊中心向下探测地面法线；坡度过陡视为不可站立。</summary>
    private bool ProbeGround(out Vector3 groundNormal)
    {
        groundNormal = Vector3.up;

        Vector3 origin = transform.position + _controller.center;
        float distance = _controller.height * 0.5f + groundProbeDistance;

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        groundNormal = hit.normal;
        return Vector3.Angle(groundNormal, Vector3.up) <= maxSlopeAngle;
    }

    private static bool IsRunning =>
        Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
}
