using Mirror;
using UnityEngine;

/// <summary>
/// 第三人称移动：WASD 决定移动方向（相对相机），角色转身朝向移动方向；
/// 按住 Shift 奔跑、空格跳跃，带土狼时间与跳跃缓冲。
/// 视角由 PlayerCamera 用鼠标独立控制。
/// 只有本机玩家实例接收输入并驱动位移，其余实例只负责表现。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed partial class Player : NetworkBehaviour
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

    [Header("Dodge")]
    [SerializeField] private KeyCode dodgeKey = KeyCode.LeftControl;

    [SerializeField, Min(0.1f)] private float dodgeDuration = 0.4f;

    [SerializeField, Min(0f)] private float dodgeCooldown = 0.5f;

    [SerializeField, Min(0.05f), Tooltip("Shift 按下不超过这个时长算短按翻滚；超过则进入奔跑")]
    private float shiftTapMax = 0.25f;

    [SerializeField, Range(0f, 1f), Tooltip("无敌帧起始（占闪避时长的比例）")]
    private float invulnerableStart = 0.1f;

    [SerializeField, Range(0f, 1f), Tooltip("无敌帧结束")]
    private float invulnerableEnd = 0.6f;

    [Header("Slope")]
    [SerializeField, Range(0f, 89f), Tooltip("可攀爬的最大坡度，生效时写入 CharacterController")]
    private float maxSlopeAngle = 55f;

    [SerializeField, Min(0.01f), Tooltip("向下探测地面的额外距离")]
    private float groundProbeDistance = 0.2f;

    [SerializeField] private LayerMask groundMask = ~0;

    [Header("References")]
    [SerializeField, Tooltip("相机，留空则取 Camera.main；仅用于把 WASD 换算成相机相对方向")]
    private Transform view;

    [Header("Animation")]
    [SerializeField, Tooltip("留空则取本物体上的 Animator")]
    private Animator animator;

    [SerializeField, Tooltip("混合树的 Float 参数名，直接喂 m/s")]
    private string speedParameter = "Speed";

    [SerializeField, Tooltip("起跳动画的 Trigger 参数名")]
    private string jumpParameter = "IsJump";

    [SerializeField, Tooltip("是否接地的 Bool 参数名")]
    private string groundedParameter = "IsGrounded";

    [SerializeField, Tooltip("闪避的 Trigger 参数名")]
    private string dodgeParameter = "Dodge";

    [SerializeField, Min(0f), Tooltip("速度上升时混合树的平滑时间（秒），越大越慢")]
    private float speedRiseDamping = 0.25f;

    [SerializeField, Min(0f), Tooltip("速度下降时混合树的平滑时间（秒），越大越慢")]
    private float speedFallDamping = 0.1f;

    private float _animatorSpeed;

    private CharacterController _controller;
    private Camera[] _cameraRig;
    private BufferedInput _input;
    private int _speedHash;
    private int _jumpHash;
    private int _groundedHash;
    private int _dodgeHash;
    private static readonly int DodgeStateHash = Animator.StringToHash("Dodge");
    private bool _isGrounded = true;
    private float _dodgeStartAt = float.NegativeInfinity;
    private float _nextDodgeAt;
    private float _shiftDownAt;
    private bool _shiftTapPending;
    private bool _shiftHeld;
    private Vector3 _dodgeDirection;
    private Vector3 _horizontalVelocity;
    private Vector3 _lastPosition;
    private float _verticalVelocity;
    private float _jumpRequestedAt = float.NegativeInfinity;
    private float _lastGroundedAt = float.NegativeInfinity;

    /// <summary>
    /// 没有联机运行时（直接按 Play 在单机场景里调试）也要能操控，
    /// 否则 isLocalPlayer 恒为 false，角色会像被冻住一样。
    /// </summary>
    public bool IsLocallyControlled =>
        isLocalPlayer || (!NetworkClient.active && !NetworkServer.active);

    /// <summary>当前水平速度（米/秒），供脚步/跑步音效判断。</summary>
    public float PlanarSpeed => _horizontalVelocity.magnitude;

    /// <summary>攻击等动作期间由 PlayerCombat 置位，屏蔽方向输入。</summary>
    public bool MovementLocked { get; set; }

    /// <summary>供战斗系统做位移补偿（突进）：直接推动 CharacterController，不改变速度状态。</summary>
    public void MoveExternal(Vector3 worldDelta)
    {
        if (_controller == null || !_controller.enabled) return;

        _controller.Move(worldDelta);
    }

    /// <summary>为真时 PlayerRootMotion 才把动画位移写回 CharacterController（攻击用）。</summary>
    public bool UseRootMotion { get; set; }

    /// <summary>技能等独占动作期间置真：屏蔽跳跃、闪避的起手。</summary>
    public bool ActionsBlocked { get; set; }

    /// <summary>攻击位移等外部速度，由 PlayerCombat 每帧写入，叠加在常规移动之上。</summary>
    public Vector3 ExtraVelocity { get; set; }

    public bool IsDodging
    {
        get
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash == DodgeStateHash) return true;

                // 刚按下、还在过渡到 Dodge 的极短窗口
                return Time.time - _dodgeStartAt < 0.12f;
            }

            return Time.time - _dodgeStartAt < dodgeDuration;
        }
    }

    /// <summary>闪避进度 0~1，不在闪避时返回 0。</summary>
    public float DodgeProgress
    {
        get
        {
            if (!IsDodging) return 0f;

            if (animator != null
                && animator.runtimeAnimatorController != null
                && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == DodgeStateHash)
            {
                return Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            }

            return Mathf.Clamp01((Time.time - _dodgeStartAt) / 0.12f);
        }
    }

    /// <summary>是否踩在地面上，供战斗层判断能否出招。</summary>
    public bool IsGrounded => _isGrounded;

    /// <summary>闪避的无敌帧窗口，后续伤害判定直接查这个。</summary>
    public bool IsInvulnerable
    {
        get
        {
            if (!IsDodging) return false;

            float progress = (Time.time - _dodgeStartAt) / dodgeDuration;
            return progress >= invulnerableStart && progress <= invulnerableEnd;
        }
    }

    public override void OnStartClient()
    {
        // 每个客户端都会为所有玩家建实例，只有自己那台相机该活着
        if (!isLocalPlayer)
        {
            SetCameraRigActive(false);
            ApplySyncedCharacter();
        }
    }

    public override void OnStartServer()
    {
        // 纯服务器没有本地玩家：远端玩家的主相机/AudioListener 不需要，
        // 关掉避免服务器上堆一串相机和监听器（观察相机是单独创建的）。
        if (!isLocalPlayer) SetCameraRigActive(false);
    }

    public override void OnStartLocalPlayer()
    {
        // 光标锁定的唯一负责人是 CursorManager，这里不再抢
        SetCameraRigActive(true);
        InitCharacterSync();
        InitAccountSync();
    }

    private void SetCameraRigActive(bool active)
    {
        foreach (var cam in _cameraRig)
        {
            if (cam == null) continue;

            // 只关相机和监听器，不关 GameObject：
            // 万一 isLocalPlayer 判定异常，角色本身也不会跟着“消失”。
            cam.enabled = active;

            var listener = cam.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = active;

            var controller = cam.GetComponent<PlayerCamera>();
            if (controller != null) controller.enabled = active;
        }
    }

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _controller.slopeLimit = maxSlopeAngle;

        _input = GetComponent<BufferedInput>();
        if (_input == null) _input = gameObject.AddComponent<BufferedInput>();

        _cameraRig = GetComponentsInChildren<Camera>(true);
        _lastPosition = transform.position;

        // 优先用自己身上的相机：多实例时 Camera.main 可能指到别人的相机
        if (view == null && _cameraRig.Length > 0) view = _cameraRig[0].transform;
        if (view == null && Camera.main != null) view = Camera.main.transform;

        ResolveAnimator();
        ResolveJumpParameter();
        ResolveGroundedParameter();
        ResolveDodgeParameter();

        // Animator 可能刚被换模型脚本启停过，参数要等它激活后才有；
        // 这里给 3 秒重试窗口，避免 Awake 时读到 0 个参数就永久停掉动画同步。
        _animatorRetryUntil = Time.time + 3f;

        // 光标由 CursorManager 统一管理（按住 Alt 释放），玩家不再抢占

        if (GetComponent<PlayerRunAudio>() == null) gameObject.AddComponent<PlayerRunAudio>();
    }

    private float _animatorRetryUntil;

    private void Update()
    {
        // 参数为 0 时（模型刚被激活/切换）重试解析，最多 3 秒
        if (animator != null && animator.parameterCount == 0 && Time.time < _animatorRetryUntil)
        {
            ResolveAnimator();
        }

        // 输入与位移只属于本机玩家；远端实例交给 NetworkTransform 摆位置
        if (IsLocallyControlled) Simulate();

        UpdateAnimator();
        UpdateAnimatorSync();
        UpdateRootMotionState();
        _lastPosition = transform.position;
    }

    private void UpdateRootMotionState()
    {
        if (animator == null) return;

        // 只有本机玩家在攻击期间才启用根运动；远端由 NetworkTransform 驱动
        bool shouldUseRootMotion = (UseRootMotion || IsDodging) && IsLocallyControlled;
        if (animator.applyRootMotion != shouldUseRootMotion)
            animator.applyRootMotion = shouldUseRootMotion;
    }

    /// <summary>读输入 → 算速度 → 驱动 CharacterController。</summary>
    private void Simulate()
    {
        // 对话 / 聊天期间屏蔽跳跃/闪避
        if (!DialogueUI.IsOpen && !GachaCinematic.IsPlaying && !SocialUI.IsOpen && !FriendPanel.IsOpen && !PartyPanel.IsOpen && !SocialOverlay.AnyModalOpen)
        {
            if (Input.GetKeyDown(KeyCode.Space)) _input.Push(InputAction.Jump);
            if (Input.GetKeyDown(dodgeKey)) _input.Push(InputAction.Dodge);

            // Shift：短按翻滚，长按奔跑
            bool shiftDown = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            bool shiftUp = Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift);
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (shiftDown)
            {
                _shiftDownAt = Time.time;
                _shiftTapPending = true;
            }

            if (_shiftTapPending && shiftHeld && Time.time - _shiftDownAt > shiftTapMax)
            {
                _shiftTapPending = false;
                _shiftHeld = true;
            }

            if (shiftUp)
            {
                if (_shiftTapPending && Time.time - _shiftDownAt <= shiftTapMax)
                {
                    _input.Push(InputAction.Dodge);
                }

                _shiftTapPending = false;
                _shiftHeld = false;
            }

            if (!shiftHeld) _shiftHeld = false;
        }

        Vector3 wishDirection = ReadWishDirection();

        // 闪避任何时候都能接（技能期间也可以），跳跃会被独占动作挡住；
        // 反过来，翻滚期间不允许跳（见下面的输入拦截与 UpdateVerticalVelocity 的判定）
        if (_input.TryConsume(InputAction.Dodge, out _)) TryStartDodge(wishDirection);

        if (!ActionsBlocked)
        {
            if (IsDodging)
            {
                // 翻滚过程中不允许跳：按下的跳跃直接丢弃，不进缓冲，
                // 避免翻滚刚结束时被残留的缓冲补一次起跳
                _input.TryConsume(InputAction.Jump, out _);
            }
            else if (_input.TryConsume(InputAction.Jump, out _))
            {
                _jumpRequestedAt = Time.time;
            }
        }

        if (IsDodging)
        {
            // 翻滚只走根运动：代码位移清零，避免和动画位移叠加出现滑步
            _horizontalVelocity = Vector3.zero;
        }
        else if (MovementLocked)
        {
            // 攻击中：不接受方向输入，速度快速衰减
            //_horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, deceleration * Time.deltaTime);
            // 攻击中：不接受方向输入，速度清零
            _horizontalVelocity = Vector3.zero;
        }
        else
        {
            FaceWishDirection(wishDirection);
            UpdateHorizontalVelocity(wishDirection);
        }

        bool grounded = ProbeGround(out Vector3 groundNormal);
        UpdateVerticalVelocity(grounded);
        _isGrounded = grounded;

        Vector3 motion = _horizontalVelocity + ExtraVelocity;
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
    /// 闪避：动作是「向前翻滚」，所以永远朝角色当前面向的方向滚。
    /// 有方向输入时，先把角色瞬间转向输入方向，再往前滚——保证动画和位移方向一致。
    /// </summary>
    private void TryStartDodge(Vector3 wishDirection)
    {
        // 攻击中也能闪避：控制器的 Attack → Dodge 过渡会把动画切过去
        // 冷却检查：按键本身已经在缓冲层处理，这里只管能不能放
        if (IsDodging) return;
        if (Time.time < _nextDodgeAt) return;

        // 没输入就保持当前朝向，绝不后退——否则会变成"动画向前、人往后"
        _dodgeDirection = wishDirection != Vector3.zero
            ? wishDirection
            : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        // 瞬间转向，而不是慢慢转：闪避要干脆，且必须赶在动画切过去之前
        if (_dodgeDirection.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(_dodgeDirection, Vector3.up);
        }

        _dodgeStartAt = Time.time;
        _nextDodgeAt = Time.time + dodgeCooldown;
        _horizontalVelocity = Vector3.zero;

        // 翻滚使用动画根运动；代码不再额外推位移
        if (animator != null)
        {
            animator.applyRootMotion = true;
            animator.CrossFadeInFixedTime("Dodge", 0.08f, 0);
        }
    }

    /// <summary>
    /// Speed 直接喂 m/s（混合树阈值按 0/2.5/5/7.5 配），同时写 IsGrounded。
    /// 本地玩家读自己的速度，远端玩家用位置差推算——两边都不需要任何 RPC。
    /// </summary>
    private void UpdateAnimator()
    {
        if (animator == null) return;

        float speed = IsLocallyControlled ? _horizontalVelocity.magnitude : MeasureRemoteSpeed();
        // 加速/减速用各自的时间常数，避免"起步太软、急停太滑"只能二选一
        float damping = speed > _animatorSpeed ? speedRiseDamping : speedFallDamping;

        if (damping <= 0.0001f)
        {
            _animatorSpeed = speed;
        }
        else
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime / damping);
            _animatorSpeed = Mathf.Lerp(_animatorSpeed, speed, k);
        }

        animator.SetFloat(_speedHash, _animatorSpeed);

        if (_groundedHash != 0)
        {
            animator.SetBool(_groundedHash, _isGrounded);
        }
    }

    /// <summary>远端玩家的速度只能从位置变化反推；停下时自然归零，不会卡在奔跑动画。</summary>
    private float MeasureRemoteSpeed()
    {
        Vector3 delta = transform.position - _lastPosition;
        delta.y = 0f; // 跳跃的垂直位移不算进移动速度

        float speed = delta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        return Mathf.Min(speed, runSpeed);
    }

    /// <summary>起跳瞬间打一次 Trigger；没配 Trigger 参数时静默跳过，不影响跳跃本身。</summary>
    private void PlayJumpAnimation()
    {
        if (animator != null && _jumpHash != 0) animator.SetTrigger(_jumpHash);
    }

    /// <summary>解析起跳 Trigger；找不到就把 hash 置 0，避免每帧刷错误日志。</summary>
    private void ResolveJumpParameter()
    {
        _jumpHash = Animator.StringToHash(jumpParameter);
        if (animator == null)
        {
            _jumpHash = 0;
            return;
        }

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash == _jumpHash && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                return;
            }
        }

        Debug.LogWarning($"[Player] Animator 上没有 Trigger 参数 \"{jumpParameter}\"，跳跃动画不会播放。", this);
        _jumpHash = 0;
    }

    /// <summary>解析接地 Bool；没有就置 0，让 Jump 状态只靠 Exit Time 退出。</summary>
    private void ResolveGroundedParameter()
    {
        _groundedHash = Animator.StringToHash(groundedParameter);
        if (animator == null)
        {
            _groundedHash = 0;
            return;
        }

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash == _groundedHash && parameter.type == AnimatorControllerParameterType.Bool)
            {
                return;
            }
        }

        Debug.LogWarning($"[Player] Animator 上没有 Bool 参数 \"{groundedParameter}\"，落地判定将不生效。", this);
        _groundedHash = 0;
    }

    /// <summary>解析闪避 Trigger；没有就置 0，闪避仍然能位移，只是没动画。</summary>
    private void ResolveDodgeParameter()
    {
        _dodgeHash = Animator.StringToHash(dodgeParameter);
        if (animator == null)
        {
            _dodgeHash = 0;
            return;
        }

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash == _dodgeHash && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                return;
            }
        }

        Debug.LogWarning($"[Player] Animator 上没有 Trigger 参数 \"{dodgeParameter}\"，闪避动画不会播放。", this);
        _dodgeHash = 0;
    }

    /// <summary>
    /// 取 Animator 并解析参数名。万一改名或还没建参数，退回“第一个 Float 参数”，
    /// 免得混合树永远停在 0 却查不出原因。
    /// </summary>
    /// <summary>切换角色后由 PlayerCharacterView 调用，把动画器换成新模型上的那个。</summary>
    public void SetAnimator(Animator next)
    {
        if (next == null) return;

        animator = next;

        ResolveAnimator();
        ResolveJumpParameter();
        ResolveGroundedParameter();
        ResolveDodgeParameter();

        _animatorRetryUntil = Time.time + 3f;
    }

    private void ResolveAnimator()
    {
        // 优先取"带控制器的"Animator：模型在子物体上，
        // 根节点如果残留一个空 Animator，GetComponent 会拿到它，导致动画参数全部失效。
        if (animator == null) animator = GetComponent<Animator>();

        if (animator == null || animator.runtimeAnimatorController == null)
        {
            foreach (var candidate in GetComponentsInChildren<Animator>(true))
            {
                if (candidate == null || candidate.runtimeAnimatorController == null) continue;

                animator = candidate;
                break;
            }
        }

        if (animator == null)
        {
            Debug.LogWarning("[PLAYER] 没有找到带控制器的 Animator，动画不会播放", this);
            return;
        }

        var controller = animator.runtimeAnimatorController;

        // 参数为 0：说明挂的不是千晓/守岸人那两个控制器（常见于空控制器或损坏的资产）
        if (animator.parameterCount == 0)
        {
            var fallback = CharacterRoster.Current;

            if (fallback != null && fallback.Controller != null)
            {
                animator.runtimeAnimatorController = fallback.Controller;
                Debug.LogWarning($"[ANIM] 控制器没有参数，已改用 {fallback.DisplayName} 的 "
                                 + $"{fallback.Controller.name}", this);
            }
        }

        //animator.applyRootMotion = false; // 位移由 CharacterController 负责，开 root motion 会推两次

        _speedHash = Animator.StringToHash(speedParameter);

        foreach (var parameter in animator.parameters)
        {
            if (parameter.nameHash == _speedHash && parameter.type == AnimatorControllerParameterType.Float)
            {
                return;
            }
        }

        foreach (var parameter in animator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Float) continue;

            _speedHash = parameter.nameHash;
            Debug.LogWarning($"[Player] 参数 \"{speedParameter}\" 不存在，改用 Float 参数 \"{parameter.name}\"。", this);
            return;
        }

        // 一个 Float 参数都没有：直接停掉动画同步，否则 SetFloat 会每帧刷一条错误日志
        Debug.LogWarning("[Player] Animator 上没有任何 Float 参数，动画同步已停用。", this);
        animator = null;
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
        // 对话/界面占用输入时不移动
        if (DialogueUI.IsOpen || GachaCinematic.IsPlaying || SocialUI.IsOpen || FriendPanel.IsOpen || PartyPanel.IsOpen || SocialOverlay.AnyModalOpen) return Vector3.zero;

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

        // 翻滚期间即使有缓冲的跳跃也不起跳：
        // 缓冲窗口 0.1s 比输入拦截更早，可能夹着翻滚开始前按下的那一次
        if (withinCoyote && hasBufferedJump && !IsDodging)
        {
            _jumpRequestedAt = float.NegativeInfinity;
            _lastGroundedAt = float.NegativeInfinity; // 同一次落地不能被消费两次
            _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
            PlayJumpAnimation();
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

    /// <summary>
    /// 应用一帧根运动。Animator 可能不在根物体上，所以除了这里的 OnAnimatorMove，
    /// 也允许挂在 Animator 同物体上的 Proxy 转发过来。
    /// 只取位移、不取旋转：模型相对根节点有本地偏移，转根节点会让模型绕胶囊中心漂移；
    /// 而且不转才能保证整段连招朝向一致。
    /// </summary>
    public void ApplyRootMotion(Vector3 deltaPosition, Quaternion deltaRotation)
    {
        if (_controller == null) return;

        _controller.Move(deltaPosition);
    }

    private void OnAnimatorMove()
    {
        if (animator == null) return;
        if ((!UseRootMotion && !IsDodging) || !IsLocallyControlled) return;

        ApplyRootMotion(animator.deltaPosition, animator.deltaRotation);
    }

    private bool IsRunning => _shiftHeld;
}
