using UnityEngine;

/// <summary>
/// 服务器观察相机：右键按住旋转，WASD 平移，Q/E 升降，Shift 加速。
/// 不依赖 Player / CharacterController。
/// </summary>
public sealed class SpectatorCamera : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float moveSpeed = 12f;
    [SerializeField, Min(1f)] private float boostMultiplier = 3f;
    [SerializeField, Min(0.1f)] private float lookSensitivity = 2.2f;

    private float _yaw;
    private float _pitch;

    private void Start()
    {
        Vector3 euler = transform.eulerAngles;
        _yaw = euler.y;
        _pitch = euler.x;
    }

    private void Update()
    {
        if (Input.GetMouseButton(1))
        {
            _yaw += Input.GetAxisRaw("Mouse X") * lookSensitivity;
            _pitch -= Input.GetAxisRaw("Mouse Y") * lookSensitivity;
            _pitch = Mathf.Clamp(_pitch, -85f, 85f);

            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Vector3 move = Vector3.zero;

        if (Input.GetKey(KeyCode.W)) move += transform.forward;
        if (Input.GetKey(KeyCode.S)) move -= transform.forward;
        if (Input.GetKey(KeyCode.D)) move += transform.right;
        if (Input.GetKey(KeyCode.A)) move -= transform.right;
        if (Input.GetKey(KeyCode.E)) move += Vector3.up;
        if (Input.GetKey(KeyCode.Q)) move -= Vector3.up;

        if (move.sqrMagnitude > 0.0001f)
        {
            float speed = moveSpeed * (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                ? boostMultiplier
                : 1f);

            transform.position += move.normalized * speed * Time.unscaledDeltaTime;
        }
    }
}
